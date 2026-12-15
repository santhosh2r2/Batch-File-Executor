using Batch.File.Executor.Models;
using Microsoft.EntityFrameworkCore;

namespace Batch.File.Executor.Service;

/// <summary>
/// All reads and writes of batch files and logs. Each call uses its own short-lived
/// context and returns detached objects, so the UI never holds a tracking context.
/// </summary>
public class BatchFileStore(Func<BatchFileExecutorContext>? contextFactory = null)
{
    private readonly Func<BatchFileExecutorContext> _contextFactory = contextFactory ?? (() => new BatchFileExecutorContext());

    public List<BatchFile> GetAll()
    {
        using var context = _contextFactory();
        return context.BatchFiles.AsNoTracking().OrderBy(b => b.display_name).ToList();
    }

    public BatchFile? Get(int id)
    {
        using var context = _contextFactory();
        return context.BatchFiles.AsNoTracking().SingleOrDefault(b => b.Id == id);
    }

    public BatchFile Add(string name, string text, bool runAsAdmin = false, string? importedFrom = null)
    {
        using var context = _contextFactory();
        var file = new BatchFile
        {
            display_name = name.Trim(),
            text = text,
            created_at = DateTime.UtcNow,
            run_as_admin = runAsAdmin,
            imported_from = importedFrom,
        };
        context.BatchFiles.Add(file);
        context.SaveChanges();
        return file;
    }

    public void UpdateText(BatchFile file, string text)
    {
        var now = DateTime.UtcNow;
        Update(file.Id, b => { b.text = text; b.last_modified_at = now; });
        file.text = text;
        file.last_modified_at = now;
    }

    public void UpdateSettings(BatchFile file, bool runAsAdmin, bool addPauseAtEnd)
    {
        var now = DateTime.UtcNow;
        Update(file.Id, b => { b.run_as_admin = runAsAdmin; b.add_pause_at_end = addPauseAtEnd; b.last_modified_at = now; });
        file.run_as_admin = runAsAdmin;
        file.add_pause_at_end = addPauseAtEnd;
        file.last_modified_at = now;
    }

    private void Update(int id, Action<BatchFile> change)
    {
        using var context = _contextFactory();
        var stored = context.BatchFiles.Single(b => b.Id == id);
        change(stored);
        context.SaveChanges();
    }

    /// <summary>Deletes the file and its run history; its log lines stay, without the file link.</summary>
    public void Delete(int id)
    {
        using var context = _contextFactory();
        context.BatchFiles.Where(b => b.Id == id).ExecuteDelete();
    }

    /// <summary>Newest first.</summary>
    public List<Log> GetRecentLogs(int limit, int? batchFileId = null)
    {
        using var context = _contextFactory();
        var query = context.Logs.AsNoTracking();
        if (batchFileId.HasValue) query = query.Where(l => l.BatchFileId == batchFileId);
        return query.OrderByDescending(l => l.Id).Take(limit).ToList();
    }
}
