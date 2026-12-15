using Batch.File.Executor;
using Batch.File.Executor.Models;
using Batch.File.Executor.Service;
using NLog;

namespace Unit.Tests;

/// <summary>
/// Test classes that change the static <see cref="AppPaths"/> or NLog configuration
/// share this collection, so xUnit never runs them in parallel.
/// </summary>
[CollectionDefinition(Name)]
public class AppPathsCollection
{
    public const string Name = "AppPaths";
}

/// <summary>
/// Points the app at a new temp folder with its own database and logging,
/// and removes it again on dispose. Never touches the user's real data.
/// </summary>
public sealed class TempDataFolder : IDisposable
{
    public string Directory { get; } = Path.Combine(Path.GetTempPath(), "bfe-tests-" + Guid.NewGuid().ToString("N"));

    public TempDataFolder()
    {
        AppPaths.UseDataDirectory(Directory);
        BatchFileExecutorContext.EnsureDatabase();
        AppLogger.Configure(NLog.LogLevel.Trace);
    }

    public void Dispose()
    {
        LogManager.Shutdown();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { System.IO.Directory.Delete(Directory, recursive: true); } catch (IOException) { }
    }
}
