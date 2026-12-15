using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Batch.File.Executor.Models;

[Table("BatchFile")]
public class BatchFile
{
    public int Id { get; set; }
    public string display_name { get; set; } = "";
    public DateTime created_at { get; set; }
    public DateTime? last_modified_at { get; set; }
    public string text { get; set; } = "";
    public DateTime? last_executed_at { get; set; }
    public string? comment { get; set; }

    // File execution settings (mockup: View - File settings)
    public bool run_as_admin { get; set; }
    public bool add_pause_at_end { get; set; }

    /// <summary>Folder the file was uploaded from; null for files created in the app.</summary>
    public string? imported_from { get; set; }

    public ICollection<ExecutionLog> ExecutionLogs { get; set; } = new List<ExecutionLog>();
    public ICollection<Log> Logs { get; set; } = new List<Log>();
}

[Table("ExecutionLog")]
public class ExecutionLog
{
    public int Id { get; set; }
    public DateTime time_start { get; set; }
    public DateTime time_end { get; set; }
    public int? exit_code { get; set; }
    public int BatchFileId { get; set; }
    public BatchFile? BatchFile { get; set; }

    public override string ToString() => $"Execution ID ({Id}): {time_start} - {time_end}";
}

[Table("Log")]
public class Log
{
    public int Id { get; set; }
    public DateTime LogDate { get; set; }
    public string Level { get; set; } = "";
    public string Message { get; set; } = "";

    /// <summary>Null for app-level messages (start, exit, uploads) and after the file was deleted.</summary>
    public int? BatchFileId { get; set; }
    public BatchFile? BatchFile { get; set; }
}

/// <summary>A log row as shown in the log viewer: "2024-08-17T20:25:00Z  Execution finished".</summary>
public class LogItem(Log log)
{
    public Log Log => log;
    public int Id => Log.Id;

    /// <summary>LogDate is stored in UTC; SQLite returns it without a kind.</summary>
    public DateTime LogDateUtc => DateTime.SpecifyKind(Log.LogDate, DateTimeKind.Utc);
    public string Timestamp => LogDateUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
    public string FullMessage => $"{Timestamp}  {Log.Message}";
}

public class BatchFileExecutorContext : DbContext
{
    public BatchFileExecutorContext() { }
    public BatchFileExecutorContext(DbContextOptions<BatchFileExecutorContext> options) : base(options) { }

    public DbSet<BatchFile> BatchFiles { get; set; } = null!;
    public DbSet<ExecutionLog> ExecutionLogs { get; set; } = null!;
    public DbSet<Log> Logs { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite(AppPaths.ConnectionString);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BatchFile>()
            .HasIndex(b => b.display_name)
            .IsUnique();

        // Execution history belongs to the file and goes with it.
        modelBuilder.Entity<ExecutionLog>()
            .HasOne(e => e.BatchFile)
            .WithMany(b => b.ExecutionLogs)
            .HasForeignKey(e => e.BatchFileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Log lines outlive the file: the link is cleared instead.
        modelBuilder.Entity<Log>()
            .HasOne(l => l.BatchFile)
            .WithMany(b => b.Logs)
            .HasForeignKey(l => l.BatchFileId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }

    /// <summary>Creates the data folder and the database schema if they do not exist yet.</summary>
    public static void EnsureDatabase()
    {
        AppPaths.EnsureDataDirectory();
        using var context = new BatchFileExecutorContext();
        context.Database.EnsureCreated();
    }
}
