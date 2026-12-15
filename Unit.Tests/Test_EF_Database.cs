using Batch.File.Executor.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace Unit.Tests;

/// <summary>
/// Runs against a real SQLite engine in memory, so foreign keys, cascades and
/// unique indexes behave as they do in the app (the EF InMemory provider ignores them).
/// A new database is created for each test.
/// </summary>
public class Test_EF_Database : IDisposable
{
    private readonly ITestOutputHelper _testOutputHelper;
    private readonly SqliteConnection _connection;
    private readonly BatchFileExecutorContext _context;

    public Test_EF_Database(ITestOutputHelper testOutputHelper)
    {
        _testOutputHelper = testOutputHelper;
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _context = NewContext();
        _context.Database.EnsureCreated();
    }

    private BatchFileExecutorContext NewContext() =>
        new(new DbContextOptionsBuilder<BatchFileExecutorContext>().UseSqlite(_connection).Options);

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private BatchFile AddFile(string name = "Batch file 1")
    {
        var file = new BatchFile { display_name = name, created_at = DateTime.UtcNow, text = "@echo off\necho Hello" };
        _context.BatchFiles.Add(file);
        _context.SaveChanges();
        return file;
    }

    [Fact]
    public void CreateAnEntryInTableBatchFile()
    {
        AddFile();

        var stored = _context.BatchFiles.Single();
        Assert.Equal("Batch file 1", stored.display_name);
        Assert.False(stored.run_as_admin);
        Assert.False(stored.add_pause_at_end);
        Assert.Null(stored.imported_from);
    }

    [Fact]
    public void FileSettingsAreStored()
    {
        var file = AddFile();
        file.run_as_admin = true;
        file.add_pause_at_end = true;
        file.imported_from = @"C:\Home";
        _context.SaveChanges();

        using var other = NewContext();
        var stored = other.BatchFiles.Single();
        Assert.True(stored.run_as_admin);
        Assert.True(stored.add_pause_at_end);
        Assert.Equal(@"C:\Home", stored.imported_from);
    }

    [Fact]
    public void CreateAnEntryInTableExecutionLog()
    {
        var file = AddFile();
        var startTime = DateTime.UtcNow.AddDays(-2);

        _context.ExecutionLogs.Add(new ExecutionLog
        {
            time_start = startTime,
            time_end = DateTime.UtcNow,
            exit_code = 0,
            BatchFileId = file.Id
        });
        _context.SaveChanges();

        var stored = _context.ExecutionLogs.Single();
        _testOutputHelper.WriteLine(stored.ToString());
        Assert.Equal(startTime, stored.time_start);
        Assert.Equal(0, stored.exit_code);
    }

    [Fact]
    public void AddExecutionLogsToBatchFile()
    {
        var file = AddFile();
        file.ExecutionLogs.Add(new ExecutionLog { time_start = DateTime.UtcNow.AddDays(-2), time_end = DateTime.UtcNow.AddDays(-1) });
        file.ExecutionLogs.Add(new ExecutionLog { time_start = DateTime.UtcNow.AddDays(-1), time_end = DateTime.UtcNow });
        _context.SaveChanges();

        using var other = NewContext();
        var stored = other.BatchFiles.Include(b => b.ExecutionLogs).Single(x => x.Id == file.Id);
        Assert.Equal(2, stored.ExecutionLogs.Count);
    }

    [Fact]
    public void ExecutionLogWithoutExistingFileIsRejected()
    {
        _context.ExecutionLogs.Add(new ExecutionLog { time_start = DateTime.UtcNow, time_end = DateTime.UtcNow, BatchFileId = 999 });

        Assert.Throws<DbUpdateException>(() => _context.SaveChanges());
    }

    [Fact]
    public void AppLevelLogHasNoBatchFile()
    {
        _context.Logs.Add(new Log { LogDate = DateTime.UtcNow, Level = "INFO", Message = "App started" });
        _context.SaveChanges();

        Assert.Null(_context.Logs.Single().BatchFileId);
    }

    [Fact]
    public void DeletingFileKeepsLogsAndRemovesExecutions()
    {
        var file = AddFile();
        file.Logs.Add(new Log { LogDate = DateTime.UtcNow, Level = "INFO", Message = "Execution started" });
        file.ExecutionLogs.Add(new ExecutionLog { time_start = DateTime.UtcNow, time_end = DateTime.UtcNow });
        _context.SaveChanges();

        // Delete from a fresh context that has not loaded the children,
        // so the database's ON DELETE rules do the work, as in the app.
        using (var other = NewContext())
        {
            other.BatchFiles.Remove(other.BatchFiles.Single());
            other.SaveChanges();
        }

        using var check = NewContext();
        Assert.Empty(check.BatchFiles);
        Assert.Empty(check.ExecutionLogs);
        var log = Assert.Single(check.Logs);
        Assert.Null(log.BatchFileId);
        Assert.Equal("Execution started", log.Message);
    }

    [Fact]
    public void DisplayNameMustBeUnique()
    {
        AddFile("Same name");

        Assert.Throws<DbUpdateException>(() => AddFile("Same name"));
    }

    [Fact]
    public void LogItemShowsIsoUtcTimestamp()
    {
        var stored = new DateTime(2024, 8, 17, 20, 25, 0, DateTimeKind.Unspecified); // as read from SQLite
        var item = new LogItem(new Log { LogDate = stored, Level = "INFO", Message = "Execution finished" });

        Assert.Equal("2024-08-17T20:25:00Z", item.Timestamp);
        Assert.Equal("2024-08-17T20:25:00Z  Execution finished", item.FullMessage);
        Assert.Equal(DateTimeKind.Utc, item.LogDateUtc.Kind);
    }
}
