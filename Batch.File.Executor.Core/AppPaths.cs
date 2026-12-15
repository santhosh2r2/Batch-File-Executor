namespace Batch.File.Executor;

/// <summary>
/// Absolute locations used by the app. Nothing depends on the current working directory,
/// so the app behaves the same when started from a shortcut or a published single-file exe.
/// </summary>
public static class AppPaths
{
    public const string DatabaseFileName = "BatchExecutor.db";

    /// <summary>Folder of the running executable: read-only assets such as editor.html and Lib/.</summary>
    public static string AppDirectory => AppContext.BaseDirectory;

    /// <summary>Writable per-user folder for the database and log files.</summary>
    public static string DataDirectory { get; private set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BatchFileExecutor");

    public static string DatabaseFile => Path.Combine(DataDirectory, DatabaseFileName);
    public static string LogDirectory => Path.Combine(DataDirectory, "logs");
    public static string ConnectionString => $"Data Source={DatabaseFile}";

    /// <summary>Redirects all data to another folder (used by tests).</summary>
    public static void UseDataDirectory(string directory) => DataDirectory = directory;

    public static void EnsureDataDirectory() => Directory.CreateDirectory(DataDirectory);
}
