using Batch.File.Executor.Models;
using Microsoft.EntityFrameworkCore;

namespace Batch.File.Executor.Service;

/// <summary>Figures for one file (mockup: View - Analytics).</summary>
public sealed record FileStats(int TotalExecutions, double? AverageMilliseconds, DateTime? LastExecutedUtc);

/// <summary>Figures for the whole app (mockup: Dialog - App settings, "Stats").</summary>
public sealed record AppStats(int TotalFiles, int TotalExecutions, double? AverageMilliseconds, string? MostExecutedFile);

/// <summary>Mockup: Dialog - App settings, "Database".</summary>
public sealed record DatabaseInfo(string Name, string Location, DateTime? CreatedOnUtc, string Type);

public class StatsService(Func<BatchFileExecutorContext>? contextFactory = null)
{
    private readonly Func<BatchFileExecutorContext> _contextFactory = contextFactory ?? (() => new BatchFileExecutorContext());

    public FileStats GetFileStats(int batchFileId)
    {
        using var context = _contextFactory();
        var runs = context.ExecutionLogs.AsNoTracking()
            .Where(e => e.BatchFileId == batchFileId)
            .Select(e => new { e.time_start, e.time_end })
            .ToList();

        return new FileStats(
            runs.Count,
            runs.Count == 0 ? null : runs.Average(r => (r.time_end - r.time_start).TotalMilliseconds),
            runs.Count == 0 ? null : runs.Max(r => r.time_end));
    }

    public AppStats GetAppStats()
    {
        using var context = _contextFactory();
        // SQLite stores dates as text, so durations are computed here rather than in SQL.
        var runs = context.ExecutionLogs.AsNoTracking()
            .Select(e => new { e.BatchFileId, e.time_start, e.time_end })
            .ToList();

        string? mostExecuted = null;
        if (runs.Count > 0)
        {
            var topId = runs.GroupBy(r => r.BatchFileId)
                .OrderByDescending(g => g.Count())
                .First().Key;
            mostExecuted = context.BatchFiles.Where(b => b.Id == topId).Select(b => b.display_name).SingleOrDefault();
        }

        return new AppStats(
            context.BatchFiles.Count(),
            runs.Count,
            runs.Count == 0 ? null : runs.Average(r => (r.time_end - r.time_start).TotalMilliseconds),
            mostExecuted);
    }

    public static DatabaseInfo GetDatabaseInfo()
    {
        var path = AppPaths.DatabaseFile;
        DateTime? created = System.IO.File.Exists(path) ? System.IO.File.GetCreationTimeUtc(path) : null;
        return new DatabaseInfo(AppPaths.DatabaseFileName, path, created, "SQLite");
    }
}
