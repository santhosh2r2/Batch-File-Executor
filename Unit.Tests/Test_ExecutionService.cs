using Batch.File.Executor;
using Batch.File.Executor.Models;
using Batch.File.Executor.Service;
using NLog;

namespace Unit.Tests;

/// <summary>
/// Runs real scripts through cmd.exe in Captured mode (hidden window, no prompts),
/// against a throw-away database. Interactive and elevated modes open windows and
/// are covered by <see cref="Test_BatchScript.ChoosesExecutionMode"/> only.
/// </summary>
[Collection(AppPathsCollection.Name)]
public class Test_ExecutionService : IDisposable
{
    private readonly TempDataFolder _data = new();
    private readonly ExecutionService _service = new();

    public void Dispose() => _data.Dispose();

    private static BatchFile AddFile(string text)
    {
        using var context = new BatchFileExecutorContext();
        var file = new BatchFile { display_name = "Test " + Guid.NewGuid().ToString("N")[..8], created_at = DateTime.UtcNow, text = text };
        context.BatchFiles.Add(file);
        context.SaveChanges();
        return file;
    }

    private static List<Log> LogsFor(int id)
    {
        LogManager.Flush();
        using var context = new BatchFileExecutorContext();
        return context.Logs.Where(l => l.BatchFileId == id).OrderBy(l => l.Id).ToList();
    }

    [Fact]
    public async Task CapturesOutputAndExitCode()
    {
        var file = AddFile("@echo off\necho hello from script\nexit /b 3");

        var result = await _service.RunAsync(file);

        Assert.Equal(ExecutionStatus.Completed, result.Status);
        Assert.Equal(ExecutionMode.Captured, result.Mode);
        Assert.Equal(3, result.ExitCode);
        var logs = LogsFor(file.Id);
        Assert.Contains(logs, l => l.Message == "hello from script" && l.Level == "INFO");
        Assert.StartsWith("Execution started", logs.First().Message);
        Assert.Contains("exit code 3", logs.Last().Message);
        Assert.Equal("WARN", logs.Last().Level); // non-zero exit code
    }

    [Fact]
    public async Task StandardErrorIsLoggedAsWarning()
    {
        var file = AddFile("@echo off\necho something failed 1>&2");

        await _service.RunAsync(file);

        Assert.Contains(LogsFor(file.Id), l => l.Message == "something failed" && l.Level == "WARN");
    }

    [Fact]
    public async Task RecordsExecutionLogAndLastExecuted()
    {
        var file = AddFile("@echo off\necho ok");

        var result = await _service.RunAsync(file);

        using var context = new BatchFileExecutorContext();
        var run = Assert.Single(context.ExecutionLogs.Where(e => e.BatchFileId == file.Id));
        Assert.Equal(0, run.exit_code);
        Assert.True(run.time_end >= run.time_start);
        Assert.Equal(result.EndUtc, context.BatchFiles.Single(b => b.Id == file.Id).last_executed_at);
        Assert.Equal(result.EndUtc, file.last_executed_at);
    }

    [Fact]
    public async Task DeletesTheTemporaryScript()
    {
        var file = AddFile("@echo off\necho ok");

        var result = await _service.RunAsync(file);

        Assert.False(System.IO.File.Exists(result.ScriptPath));
    }

    [Fact]
    public async Task LfOnlyScriptWithLabelsRunsCorrectly()
    {
        var file = AddFile("@echo off\ngoto :target\necho skipped\n:target\necho reached");

        await _service.RunAsync(file);

        var messages = LogsFor(file.Id).Select(l => l.Message).ToList();
        Assert.Contains("reached", messages);
        Assert.DoesNotContain("skipped", messages);
    }

    [Fact]
    public async Task NonAsciiTextSurvivesTheRoundTrip()
    {
        var file = AddFile("@echo off\necho Grüße Müller");

        await _service.RunAsync(file);

        Assert.Contains(LogsFor(file.Id), l => l.Message == "Grüße Müller");
    }

    [Fact]
    public async Task DoesNotBlockTheCaller()
    {
        var file = AddFile("@echo off\nping -n 3 127.0.0.1 >nul");

        var task = _service.RunAsync(file);

        Assert.False(task.IsCompleted);
        await task;
    }

    [Fact]
    public async Task CancellationStopsTheScript()
    {
        var file = AddFile("@echo off\nping -n 30 127.0.0.1 >nul");
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        var result = await _service.RunAsync(file, cts.Token);

        Assert.Equal(ExecutionStatus.Cancelled, result.Status);
        Assert.True(result.Duration < TimeSpan.FromSeconds(10));
        using var context = new BatchFileExecutorContext();
        Assert.Empty(context.ExecutionLogs.Where(e => e.BatchFileId == file.Id));
    }
}

public class Test_StaleScriptCleanup : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("bfe-cleanup-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void DeletesOnlyOldScriptsWithThePrefix()
    {
        var old = Path.Combine(_dir, "bfe_old.bat");
        var fresh = Path.Combine(_dir, "bfe_fresh.bat");
        var other = Path.Combine(_dir, "other.bat");
        foreach (var f in new[] { old, fresh, other }) System.IO.File.WriteAllText(f, "echo");
        System.IO.File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-2));
        System.IO.File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddDays(-2));

        var deleted = ExecutionService.CleanupStaleScripts(TimeSpan.FromDays(1), _dir);

        Assert.Equal(1, deleted);
        Assert.False(System.IO.File.Exists(old));
        Assert.True(System.IO.File.Exists(fresh));
        Assert.True(System.IO.File.Exists(other));
    }
}
