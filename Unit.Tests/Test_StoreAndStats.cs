using Batch.File.Executor;
using Batch.File.Executor.Models;
using Batch.File.Executor.Service;

namespace Unit.Tests;

[Collection(AppPathsCollection.Name)]
public class Test_BatchFileStore : IDisposable
{
    private readonly TempDataFolder _data = new();
    private readonly BatchFileStore _store = new();

    public void Dispose() => _data.Dispose();

    [Fact]
    public void AddAndGetAllSortedByName()
    {
        _store.Add("b file", "echo b");
        _store.Add("  a file ", "echo a", runAsAdmin: true, importedFrom: @"C:\Home");

        var all = _store.GetAll();

        Assert.Equal(["a file", "b file"], all.Select(f => f.display_name));
        Assert.True(all[0].run_as_admin);
        Assert.Equal(@"C:\Home", all[0].imported_from);
    }

    [Fact]
    public void UpdateTextSetsLastModified()
    {
        var file = _store.Add("f", "echo 1");

        _store.UpdateText(file, "echo 2");

        var stored = _store.Get(file.Id)!;
        Assert.Equal("echo 2", stored.text);
        Assert.NotNull(stored.last_modified_at);
        Assert.Equal("echo 2", file.text); // caller's copy is updated too
    }

    [Fact]
    public void UpdateSettings()
    {
        var file = _store.Add("f", "echo 1");

        _store.UpdateSettings(file, runAsAdmin: true, addPauseAtEnd: true);

        var stored = _store.Get(file.Id)!;
        Assert.True(stored.run_as_admin);
        Assert.True(stored.add_pause_at_end);
    }

    [Fact]
    public void DeleteKeepsLogLines()
    {
        var file = _store.Add("f", "echo 1");
        new AppLogger().Write(NLog.LogLevel.Info, file.Id, "line for f");
        NLog.LogManager.Flush();

        _store.Delete(file.Id);

        Assert.Null(_store.Get(file.Id));
        var log = Assert.Single(_store.GetRecentLogs(10));
        Assert.Null(log.BatchFileId);
    }

    [Fact]
    public void RecentLogsAreNewestFirstAndFilterable()
    {
        var a = _store.Add("a", "echo");
        var b = _store.Add("b", "echo");
        var logger = new AppLogger();
        logger.Write(NLog.LogLevel.Info, a.Id, "1");
        logger.Write(NLog.LogLevel.Info, b.Id, "2");
        logger.Write(NLog.LogLevel.Info, a.Id, "3");
        NLog.LogManager.Flush();

        Assert.Equal(["3", "2", "1"], _store.GetRecentLogs(10).Select(l => l.Message));
        Assert.Equal(["3", "1"], _store.GetRecentLogs(10, a.Id).Select(l => l.Message));
        Assert.Equal(["3"], _store.GetRecentLogs(1, a.Id).Select(l => l.Message));
    }
}

[Collection(AppPathsCollection.Name)]
public class Test_StatsService : IDisposable
{
    private readonly TempDataFolder _data = new();
    private readonly BatchFileStore _store = new();
    private readonly StatsService _stats = new();

    public void Dispose() => _data.Dispose();

    private static void AddRun(int fileId, DateTime start, int milliseconds)
    {
        using var context = new BatchFileExecutorContext();
        context.ExecutionLogs.Add(new ExecutionLog { BatchFileId = fileId, time_start = start, time_end = start.AddMilliseconds(milliseconds), exit_code = 0 });
        context.SaveChanges();
    }

    [Fact]
    public void EmptyDatabase()
    {
        var app = _stats.GetAppStats();

        Assert.Equal(0, app.TotalFiles);
        Assert.Equal(0, app.TotalExecutions);
        Assert.Null(app.AverageMilliseconds);
        Assert.Null(app.MostExecutedFile);
    }

    [Fact]
    public void FileAndAppStats()
    {
        var hosts = _store.Add("Open hosts", "echo");
        var other = _store.Add("Other", "echo");
        var t = new DateTime(2024, 8, 17, 20, 0, 0, DateTimeKind.Utc);
        AddRun(hosts.Id, t, 100);
        AddRun(hosts.Id, t.AddMinutes(5), 200);
        AddRun(other.Id, t.AddMinutes(1), 600);

        var file = _stats.GetFileStats(hosts.Id);
        Assert.Equal(2, file.TotalExecutions);
        Assert.Equal(150, file.AverageMilliseconds!.Value, precision: 3);
        Assert.Equal(t.AddMinutes(5).AddMilliseconds(200), file.LastExecutedUtc);

        var app = _stats.GetAppStats();
        Assert.Equal(2, app.TotalFiles);
        Assert.Equal(3, app.TotalExecutions);
        Assert.Equal(300, app.AverageMilliseconds!.Value, precision: 3);
        Assert.Equal("Open hosts", app.MostExecutedFile);
    }

    [Fact]
    public void FileWithoutRuns()
    {
        var file = _store.Add("never run", "echo");

        var stats = _stats.GetFileStats(file.Id);

        Assert.Equal(0, stats.TotalExecutions);
        Assert.Null(stats.AverageMilliseconds);
        Assert.Null(stats.LastExecutedUtc);
    }

    [Fact]
    public void DatabaseInfo()
    {
        var info = StatsService.GetDatabaseInfo();

        Assert.Equal("BatchExecutor.db", info.Name);
        Assert.Equal("SQLite", info.Type);
        Assert.StartsWith(_data.Directory, info.Location);
        Assert.NotNull(info.CreatedOnUtc);
    }
}

[Collection(AppPathsCollection.Name)]
public class Test_AppSettings : IDisposable
{
    private readonly TempDataFolder _data = new();

    public void Dispose() => _data.Dispose();

    [Fact]
    public void DefaultsToDarkWhenMissing() => Assert.Equal(AppTheme.Dark, AppSettings.Load().Theme);

    [Fact]
    public void SaveAndLoad()
    {
        new AppSettings { Theme = AppTheme.Light }.Save();

        Assert.Equal(AppTheme.Light, AppSettings.Load().Theme);
        Assert.Contains("\"Light\"", System.IO.File.ReadAllText(AppSettings.FilePath));
    }

    [Fact]
    public void CorruptFileFallsBackToDefaults()
    {
        System.IO.File.WriteAllText(AppSettings.FilePath, "{ not json");

        Assert.Equal(AppTheme.Dark, AppSettings.Load().Theme);
    }
}
