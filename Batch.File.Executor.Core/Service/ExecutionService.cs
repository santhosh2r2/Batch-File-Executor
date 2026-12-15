using System.ComponentModel;
using System.Diagnostics;
using Batch.File.Executor.Models;
using Microsoft.EntityFrameworkCore;
using NLog;

namespace Batch.File.Executor.Service;

public enum ExecutionMode
{
    /// <summary>Hidden window; stdout and stderr go to the log.</summary>
    Captured,
    /// <summary>Visible console window (the script pauses); output stays in the window.</summary>
    Interactive,
    /// <summary>Visible console window started as administrator (UAC prompt); output stays in the window.</summary>
    Elevated,
}

public enum ExecutionStatus { Completed, Cancelled, Failed }

public sealed record ExecutionResult(
    ExecutionStatus Status,
    ExecutionMode Mode,
    DateTime StartUtc,
    DateTime EndUtc,
    int? ExitCode,
    string ScriptPath)
{
    public TimeSpan Duration => EndUtc - StartUtc;
}

/// <summary>
/// Runs a batch file without blocking the caller, logs its output, and records the run
/// in the ExecutionLog table and BatchFile.last_executed_at.
/// </summary>
public class ExecutionService(Func<BatchFileExecutorContext>? contextFactory = null, AppLogger? logger = null)
{
    private const int ErrorCancelled = 1223; // ERROR_CANCELLED: the user declined the UAC prompt

    private readonly Func<BatchFileExecutorContext> _contextFactory = contextFactory ?? (() => new BatchFileExecutorContext());
    private readonly AppLogger _logger = logger ?? new AppLogger();

    public const string ScriptPrefix = "bfe_";

    /// <summary>
    /// Deletes temporary scripts left behind when the app was killed during a run.
    /// Only files older than <paramref name="minimumAge"/> are touched, so a second
    /// running instance keeps its scripts.
    /// </summary>
    public static int CleanupStaleScripts(TimeSpan minimumAge, string? directory = null)
    {
        var deleted = 0;
        foreach (var path in Directory.EnumerateFiles(directory ?? Path.GetTempPath(), ScriptPrefix + "*.bat"))
        {
            if (DateTime.UtcNow - System.IO.File.GetLastWriteTimeUtc(path) < minimumAge) continue;
            if (TryDelete(path)) deleted++;
        }
        return deleted;
    }

    public static ExecutionMode GetMode(BatchFile file)
    {
        if (file.run_as_admin) return ExecutionMode.Elevated;
        if (file.add_pause_at_end || BatchScript.ContainsPause(file.text)) return ExecutionMode.Interactive;
        return ExecutionMode.Captured;
    }

    public async Task<ExecutionResult> RunAsync(BatchFile file, CancellationToken cancellationToken = default)
    {
        var mode = GetMode(file);
        var scriptPath = Path.Combine(Path.GetTempPath(), $"{ScriptPrefix}{Guid.NewGuid():N}.bat");
        var start = DateTime.UtcNow;
        int? exitCode = null;
        var status = ExecutionStatus.Completed;

        _logger.Write(LogLevel.Info, file.Id, $"Execution started - '{file.display_name}'" + ModeSuffix(mode));
        if (BatchScript.RestartsItselfElevated(file.text))
        {
            _logger.Write(LogLevel.Warn, file.Id, BatchScript.SelfElevationMessage);
        }
        try
        {
            await System.IO.File.WriteAllTextAsync(scriptPath, BatchScript.Prepare(file), BatchScript.ConsoleEncoding, cancellationToken)
                .ConfigureAwait(false);

            exitCode = mode == ExecutionMode.Captured
                ? await RunCapturedAsync(file, scriptPath, cancellationToken).ConfigureAwait(false)
                : await RunInWindowAsync(scriptPath, mode == ExecutionMode.Elevated, cancellationToken).ConfigureAwait(false);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            status = ExecutionStatus.Cancelled;
            _logger.Write(LogLevel.Warn, file.Id, $"Execution cancelled - '{file.display_name}': administrator rights were not granted");
        }
        catch (OperationCanceledException)
        {
            status = ExecutionStatus.Cancelled;
            _logger.Write(LogLevel.Warn, file.Id, $"Execution cancelled - '{file.display_name}'");
        }
        catch (Exception ex)
        {
            status = ExecutionStatus.Failed;
            _logger.Write(LogLevel.Error, file.Id, $"Execution failed - '{file.display_name}': {ex.Message}");
        }
        finally
        {
            // A script in a window may have started another process that still reads this file,
            // e.g. a copy of itself as administrator ("Start-Process -Verb RunAs '%0'"). Deleting
            // the file now would break that copy, so the startup cleanup removes it a day later.
            if (mode == ExecutionMode.Captured || status != ExecutionStatus.Completed)
            {
                TryDelete(scriptPath);
            }
        }

        var end = DateTime.UtcNow;
        var result = new ExecutionResult(status, mode, start, end, exitCode, scriptPath);

        if (status == ExecutionStatus.Completed)
        {
            await RecordAsync(file, result).ConfigureAwait(false);
            var level = exitCode is 0 or null ? LogLevel.Info : LogLevel.Warn;
            _logger.Write(level, file.Id,
                $"Execution finished - '{file.display_name}' (exit code {exitCode?.ToString() ?? "unknown"}, {result.Duration.TotalMilliseconds:0} ms)");
        }
        return result;
    }

    private async Task<int> RunCapturedAsync(BatchFile file, string scriptPath, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo("cmd.exe", $"/d /c \"\"{scriptPath}\"\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true, // a stray prompt reads end-of-input instead of hanging
            StandardOutputEncoding = BatchScript.ConsoleEncoding,
            StandardErrorEncoding = BatchScript.ConsoleEncoding,
            WorkingDirectory = Path.GetTempPath(),
        };

        using var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) => LogLine(file.Id, LogLevel.Info, e.Data);
        process.ErrorDataReceived += (_, e) => LogLine(file.Id, LogLevel.Warn, e.Data);

        process.Start();
        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        await WaitOrKillAsync(process, cancellationToken).ConfigureAwait(false);
        return process.ExitCode;
    }

    private static async Task<int?> RunInWindowAsync(string scriptPath, bool elevated, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(scriptPath)
        {
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Normal,
            WorkingDirectory = Path.GetTempPath(),
        };
        if (elevated) startInfo.Verb = "runas";

        using var process = Process.Start(startInfo);
        if (process == null) return null;

        await WaitOrKillAsync(process, cancellationToken).ConfigureAwait(false);
        return process.ExitCode;
    }

    private static async Task WaitOrKillAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }
        // Make sure the asynchronous output readers have delivered their last lines.
        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private void LogLine(int batchFileId, LogLevel level, string? line)
    {
        if (!string.IsNullOrWhiteSpace(line)) _logger.Write(level, batchFileId, line.TrimEnd());
    }

    private async Task RecordAsync(BatchFile file, ExecutionResult result)
    {
        await using var context = _contextFactory();
        context.ExecutionLogs.Add(new ExecutionLog
        {
            BatchFileId = file.Id,
            time_start = result.StartUtc,
            time_end = result.EndUtc,
            exit_code = result.ExitCode,
        });
        await context.SaveChangesAsync().ConfigureAwait(false);
        await context.BatchFiles
            .Where(b => b.Id == file.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.last_executed_at, result.EndUtc))
            .ConfigureAwait(false);

        file.last_executed_at = result.EndUtc;
    }

    private static string ModeSuffix(ExecutionMode mode) => mode switch
    {
        ExecutionMode.Elevated => " as administrator",
        ExecutionMode.Interactive => " in a console window",
        _ => "",
    };

    private static bool TryDelete(string path)
    {
        try
        {
            System.IO.File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
