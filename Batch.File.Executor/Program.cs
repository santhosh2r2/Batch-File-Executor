using Batch.File.Executor.Models;
using Batch.File.Executor.Service;
using Batch.File.Executor.UI;

namespace Batch.File.Executor;

internal static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main()
    {
        // To customize application configuration such as set high DPI settings or default font,
        // see https://aka.ms/applicationconfiguration.
        ApplicationConfiguration.Initialize();

        // Optional: BATCH_EXECUTOR_DATA=<folder> keeps the database, logs and settings elsewhere
        // (testing, or a portable copy on a USB stick).
        var dataDirectory = Environment.GetEnvironmentVariable("BATCH_EXECUTOR_DATA");
        if (!string.IsNullOrWhiteSpace(dataDirectory)) AppPaths.UseDataDirectory(Path.GetFullPath(dataDirectory));

        // Database first: the NLog database target writes into its Log table.
        BatchFileExecutorContext.EnsureDatabase();
        AppLogger.Configure();
        ThemeManager.Load();
        ExecutionService.CleanupStaleScripts(TimeSpan.FromDays(1));

        Application.Run(new MainForm());
        NLog.LogManager.Shutdown();
    }
}
