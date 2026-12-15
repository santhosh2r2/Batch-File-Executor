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

        // Database first: the NLog database target writes into its Log table.
        Models.BatchFileExecutorContext.EnsureDatabase();
        Service.AppLogger.Configure();

        Application.Run(new MainForm());
        NLog.LogManager.Shutdown();
    }
}