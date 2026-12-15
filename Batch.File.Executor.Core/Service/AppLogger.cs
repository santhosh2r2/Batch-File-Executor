using System.Data;
using NLog;
using NLog.Config;
using NLog.Targets;

namespace Batch.File.Executor.Service;

public class AppLogger
{
    private static readonly Logger Logger = LogManager.GetLogger("BatchFileExecutor");

    /// <summary>
    /// Raised after a line was written (on the writing thread), so views can refresh.
    /// The argument is the batch file id, or null for app-level messages.
    /// </summary>
    public static event Action<int?>? MessageWritten;

    /// <summary>Writes a log line. Pass null for app-level messages that belong to no batch file.</summary>
    public void Write(LogLevel logLevel, int? batchFileId, string message)
    {
        var logEventInfo = new LogEventInfo(logLevel, Logger.Name, message);
        if (batchFileId.HasValue)
        {
            logEventInfo.Properties["BatchFileId"] = batchFileId.Value;
        }

        Logger.Log(logEventInfo);
        MessageWritten?.Invoke(batchFileId);
    }

    /// <summary>
    /// Configures NLog in code, so the log targets always point at <see cref="AppPaths"/>
    /// and no NLog.config file has to ship next to the exe.
    /// Call after <see cref="Models.BatchFileExecutorContext.EnsureDatabase"/>, because the Log table must exist.
    /// </summary>
    public static void Configure(LogLevel? minLevel = null)
    {
        minLevel ??= LogLevel.Info;
        var config = new LoggingConfiguration();

        var file = new FileTarget("file")
        {
            FileName = Path.Combine(AppPaths.LogDirectory, "AppLog.${shortdate}.txt"),
            Layout = "${longdate} | ${level:uppercase=true} | ${event-properties:item=BatchFileId} | ${message}${onexception:${newline}${exception:format=ToString}}",
            MaxArchiveFiles = 4,
            ArchiveAboveSize = 1024 * 1024,
        };

        var database = new DatabaseTarget("database")
        {
            DBProvider = "Microsoft.Data.Sqlite.SqliteConnection, Microsoft.Data.Sqlite",
            ConnectionString = AppPaths.ConnectionString,
            CommandType = CommandType.Text,
            CommandText = "INSERT INTO Log (LogDate, Level, BatchFileId, Message) VALUES (@logdate, @level, @batchfileid, @message)",
        };
        database.Parameters.Add(new DatabaseParameterInfo("@logdate", "${date:universalTime=true:format=yyyy-MM-dd HH\\:mm\\:ss.fffffff}"));
        database.Parameters.Add(new DatabaseParameterInfo("@level", "${level:uppercase=true}"));
        database.Parameters.Add(new DatabaseParameterInfo("@batchfileid", "${event-properties:item=BatchFileId}")
        {
            DbType = nameof(DbType.Int32),
            AllowDbNull = true, // missing property => NULL instead of ''
        });
        database.Parameters.Add(new DatabaseParameterInfo("@message", "${message}"));

        config.AddRule(minLevel, LogLevel.Fatal, database);
        config.AddRule(minLevel, LogLevel.Fatal, file);
        LogManager.Configuration = config;
    }
}
