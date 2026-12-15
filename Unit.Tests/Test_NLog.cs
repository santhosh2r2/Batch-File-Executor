using Batch.File.Executor;
using Batch.File.Executor.Models;
using Batch.File.Executor.Service;
using NLog;

namespace Unit.Tests;

/// <summary>
/// Writes through the app's real NLog configuration into a throw-away database
/// in a temp folder, never into the user's own BatchExecutor.db.
/// </summary>
public class Test_NLog : IDisposable
{
    private readonly string _dataDirectory;
    private readonly AppLogger _logger = new();

    public Test_NLog()
    {
        _dataDirectory = Path.Combine(Path.GetTempPath(), "bfe-tests-" + Guid.NewGuid().ToString("N"));
        AppPaths.UseDataDirectory(_dataDirectory);
        BatchFileExecutorContext.EnsureDatabase();
        AppLogger.Configure(NLog.LogLevel.Trace);
    }

    public void Dispose()
    {
        LogManager.Shutdown();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dataDirectory, recursive: true); } catch (IOException) { }
    }

    private static List<Log> ReadLogs()
    {
        LogManager.Flush();
        using var context = new BatchFileExecutorContext();
        return context.Logs.OrderBy(l => l.Id).ToList();
    }

    [Fact]
    public void AppLevelMessageIsStoredWithoutBatchFile()
    {
        _logger.Write(NLog.LogLevel.Info, null, "App started");

        var log = Assert.Single(ReadLogs());
        Assert.Null(log.BatchFileId);
        Assert.Equal("INFO", log.Level);
        Assert.Equal("App started", log.Message);
    }

    [Fact]
    public void FileMessageIsLinkedToItsBatchFile()
    {
        int id;
        using (var context = new BatchFileExecutorContext())
        {
            var file = new BatchFile { display_name = "Batch file 1", created_at = DateTime.UtcNow, text = "@echo off" };
            context.BatchFiles.Add(file);
            context.SaveChanges();
            id = file.Id;
        }

        _logger.Write(NLog.LogLevel.Warn, id, "Execution started");

        var log = Assert.Single(ReadLogs());
        Assert.Equal(id, log.BatchFileId);
        Assert.Equal("WARN", log.Level);
        Assert.True((DateTime.UtcNow - log.LogDate).Duration() < TimeSpan.FromMinutes(1), "LogDate should be stored in UTC");
    }

    [Fact]
    public void LogFileIsWrittenToDataFolder()
    {
        _logger.Write(NLog.LogLevel.Info, null, "to file");
        LogManager.Flush();

        var files = Directory.GetFiles(AppPaths.LogDirectory, "AppLog.*.txt");
        // NLog keeps the file open for writing, so read it with shared access.
        using var stream = new FileStream(Assert.Single(files), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        Assert.Contains("to file", new StreamReader(stream).ReadToEnd());
    }
}
