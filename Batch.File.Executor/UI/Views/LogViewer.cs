using Batch.File.Executor.Models;

namespace Batch.File.Executor.UI.Views;

/// <summary>
/// Mockup: Layout - Log viewer. "2024-08-17T20:25:00Z   Execution finished", newest first;
/// warnings and errors are coloured. Ctrl+C or the context menu copies the selected line.
/// </summary>
public sealed class LogViewer : RoundedPanel
{
    private readonly ListBox _list = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed,
        IntegralHeight = false, Font = ThemeManager.MonoFont, SelectionMode = SelectionMode.One,
    };

    public LogViewer()
    {
        Padding = new Padding(12, 10, 12, 10);
        _list.ItemHeight = (int)(ThemeManager.MonoFont.GetHeight() + 8);
        _list.DrawItem += DrawLine;
        _list.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C) CopySelected();
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Copy line", null, (_, _) => CopySelected());
        _list.ContextMenuStrip = menu;
        Controls.Add(_list);
    }

    public void SetLogs(IEnumerable<Log> logs)
    {
        var top = _list.TopIndex;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var log in logs) _list.Items.Add(new LogItem(log));
        _list.EndUpdate();
        // Stay at the newest line unless the user scrolled down to read older ones.
        if (top > 0 && top < _list.Items.Count) _list.TopIndex = top;
    }

    private void CopySelected()
    {
        if (_list.SelectedItem is LogItem item) Clipboard.SetText(item.FullMessage);
    }

    private void DrawLine(object? sender, DrawItemEventArgs e)
    {
        var p = ThemeManager.Current;
        var selected = (e.State & DrawItemState.Selected) != 0;
        using (var background = new SolidBrush(selected ? p.Selection : FillColor))
        {
            e.Graphics.FillRectangle(background, e.Bounds);
        }
        if (e.Index < 0 || e.Index >= _list.Items.Count) return;

        var item = (LogItem)_list.Items[e.Index];
        var messageColor = item.Log.Level switch
        {
            "WARN" => p.Warning,
            "ERROR" or "FATAL" => p.Danger,
            _ => p.Text,
        };

        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        var timestampWidth = TextRenderer.MeasureText(e.Graphics, "0000-00-00T00:00:00Z", _list.Font).Width + 18;
        var timeRect = new Rectangle(e.Bounds.X, e.Bounds.Y, timestampWidth, e.Bounds.Height);
        var messageRect = new Rectangle(e.Bounds.X + timestampWidth, e.Bounds.Y, e.Bounds.Width - timestampWidth, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, item.Timestamp, _list.Font, timeRect, p.Text, flags);
        TextRenderer.DrawText(e.Graphics, item.Log.Message, ThemeManager.UiFont, messageRect, messageColor, flags | TextFormatFlags.EndEllipsis);
    }
}
