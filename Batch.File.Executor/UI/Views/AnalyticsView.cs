using Batch.File.Executor.Models;
using Batch.File.Executor.Service;

namespace Batch.File.Executor.UI.Views;

/// <summary>Mockup: View - Analytics. Three stat cards and this file's log lines.</summary>
public sealed class AnalyticsView : Panel
{
    private readonly StatCard _total = new("Total executions");
    private readonly StatCard _average = new("Average execution time");
    private readonly StatCard _last = new("Last executed on") { Compact = true };
    private readonly LogViewer _logs = new() { Dock = DockStyle.Fill };

    public AnalyticsView()
    {
        var cards = new TableLayoutPanel { Dock = DockStyle.Top, Height = 130, ColumnCount = 3, Padding = new Padding(0, 0, 0, 12) };
        for (var i = 0; i < 3; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        foreach (var card in new[] { _total, _average, _last })
        {
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, 12, 0);
            cards.Controls.Add(card);
        }
        _last.Margin = new Padding(0);

        Controls.Add(_logs);
        Controls.Add(cards);
    }

    public void Show(BatchFile file, FileStats stats, IEnumerable<Log> logs)
    {
        _total.Value = stats.TotalExecutions.ToString("N0");
        _average.Value = Format.Duration(stats.AverageMilliseconds);
        _last.Value = Format.DateTime(stats.LastExecutedUtc ?? file.last_executed_at);
        _logs.SetLogs(logs);
    }
}
