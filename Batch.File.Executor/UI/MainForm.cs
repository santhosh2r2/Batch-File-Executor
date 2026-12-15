using Batch.File.Executor.Models;
using Batch.File.Executor.Service;
using Batch.File.Executor.UI.Dialogs;
using Batch.File.Executor.UI.Views;
using FontAwesome.Sharp;
using NLog;

namespace Batch.File.Executor.UI;

/// <summary>Mockup: UI overview. Sidebar with the files, main view, log viewer at the bottom.</summary>
public sealed class MainForm : BorderlessForm
{
    private const int LogLines = 200;

    private readonly BatchFileStore _store = new();
    private readonly AppLogger _logger = new();
    private readonly MainView _mainView;
    private readonly LogViewer _logViewer = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 14, 0, 0) };

    private readonly RoundedPanel _sidebar = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 0), Padding = new Padding(14, 10, 14, 14) };
    private readonly ToolButton _newFile = new(IconChar.FileCirclePlus, "New file (Ctrl+N)");
    private readonly ToolButton _upload = new(IconChar.ArrowUpFromBracket, "Upload files (Ctrl+U)");
    private readonly ToolButton _appSettings = new(IconChar.Gear, "Settings (Ctrl+,)");
    private readonly ListBox _files = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = 42, IntegralHeight = false, Font = ThemeManager.UiFont,
    };

    private readonly ToolButton _maximize = new(IconChar.Expand, "Maximize", size: 20);
    private readonly ToolButton _minimize = new(IconChar.WindowMinimize, "Minimize", size: 20);
    private readonly System.Windows.Forms.Timer _logRefresh = new() { Interval = 150 };

    private List<BatchFile> _items = [];

    public MainForm() : base($"Batch file executor ({AppInfo.Version})", isDialog: false)
    {
        Resizable = true;
        MinimumSize = new Size(900, 580);
        // Preferred 1240x780, but never larger than the screen's working area (small laptop screens).
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1240, 780);
        Size = new Size(Math.Min(1240, area.Width - 40), Math.Min(780, area.Height - 40));
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        _mainView = new MainView(_store, new StatsService(), new ExecutionService()) { Dock = DockStyle.Fill };

        BuildTitleBar();
        BuildLayout();
        WireEvents();

        // Log first, then load: the window has no handle yet, so this line would not trigger a refresh.
        _logger.Write(LogLevel.Info, null, "App started");
        LoadFiles(selectId: null);
        RefreshLogs();
        Shown += (_, _) => ActiveControl = _files; // start in the file list, not on a title-bar button
    }

    private void BuildTitleBar()
    {
        var about = new ToolButton(IconChar.CircleInfo, "About", TextRole.Muted, size: 20);
        about.Click += (_, _) => { using var d = new AboutDialog(); d.ShowDialog(this); };
        TitleExtras.Controls.Add(about);

        _maximize.Click += (_, _) => ToggleMaximize();
        _minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        // Laid out right to left: close, maximize, minimize.
        WindowButtons.Controls.Add(_maximize);
        WindowButtons.Controls.Add(_minimize);
    }

    private void BuildLayout()
    {
        var sidebarTools = new Panel { Dock = DockStyle.Top, Height = 50 };
        var left = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false };
        left.Controls.Add(_newFile);
        left.Controls.Add(_upload);
        _appSettings.Dock = DockStyle.Right;
        sidebarTools.Controls.Add(left);
        sidebarTools.Controls.Add(_appSettings);

        _sidebar.Controls.Add(_files);
        _sidebar.Controls.Add(new Divider { Dock = DockStyle.Top, Height = 14 });
        _sidebar.Controls.Add(sidebarTools);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));
        layout.Controls.Add(_sidebar, 0, 0);
        layout.Controls.Add(_mainView, 1, 0);
        layout.Controls.Add(_logViewer, 0, 1);
        layout.SetColumnSpan(_logViewer, 2);
        _mainView.Margin = new Padding(0);
        Body.Controls.Add(layout);
    }

    private void WireEvents()
    {
        _newFile.Click += (_, _) => AddNewFile();
        _upload.Click += (_, _) => UploadFiles();
        _appSettings.Click += (_, _) => ShowAppSettings();
        _files.DrawItem += DrawFileItem;
        _files.SelectedIndexChanged += (_, _) => _mainView.ShowFile(_files.SelectedItem as BatchFile, _items.Count > 0);

        _mainView.DeleteRequested += DeleteFile;
        _mainView.FileSaved += _ => _files.Invalidate();
        _mainView.EditingChanged += editing =>
        {
            // Lock the file list while editing so unsaved changes cannot be lost by switching files.
            _files.Enabled = !editing;
            _newFile.Enabled = !editing;
            _upload.Enabled = !editing;
        };

        // Log lines are written on background threads while scripts run; refresh in batches.
        AppLogger.MessageWritten += OnMessageWritten;
        _logRefresh.Tick += (_, _) =>
        {
            _logRefresh.Stop();
            RefreshLogs();
            _mainView.RefreshPage();
        };
        Resize += (_, _) =>
        {
            var maximized = WindowState == FormWindowState.Maximized;
            _maximize.IconChar = maximized ? IconChar.Compress : IconChar.Expand;
            _maximize.SetTooltip(maximized ? "Restore" : "Maximize");
        };
    }

    private void OnMessageWritten(int? batchFileId)
    {
        if (!IsHandleCreated || IsDisposed) return;
        BeginInvoke(() => { if (!_logRefresh.Enabled) _logRefresh.Start(); });
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.F5: _ = _mainView.RunAsync(); return true;
            case Keys.Control | Keys.E when !_mainView.IsEditing: _ = _mainView.StartEditingAsync(); return true;
            case Keys.Control | Keys.S when _mainView.IsEditing: _ = _mainView.SaveAsync(); return true;
            case Keys.Escape when _mainView.IsEditing: _ = _mainView.CancelEditingAsync(); return true;
            case Keys.Control | Keys.N when !_mainView.IsEditing: AddNewFile(); return true;
            case Keys.Control | Keys.U when !_mainView.IsEditing: UploadFiles(); return true;
            case Keys.Delete when _files.Focused: _mainView.RequestDelete(); return true;
            case Keys.Control | Keys.H: _mainView.ToggleAnalytics(); return true;
            case Keys.Control | Keys.I: _mainView.ToggleSettings(); return true;
            case Keys.Control | Keys.Oemcomma when !_mainView.IsEditing: ShowAppSettings(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    #region Files

    private void LoadFiles(int? selectId)
    {
        _items = _store.GetAll();
        _files.BeginUpdate();
        _files.Items.Clear();
        foreach (var item in _items) _files.Items.Add(item);
        _files.EndUpdate();

        var index = selectId is { } id ? _items.FindIndex(f => f.Id == id) : (_items.Count > 0 ? 0 : -1);
        _files.SelectedIndex = index;
        if (index < 0) _mainView.ShowFile(null, _items.Count > 0);
    }

    private IEnumerable<string> ExistingNames => _items.Select(f => f.display_name);

    private void AddNewFile()
    {
        using var dialog = new NewFileDialog(ExistingNames);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var file = _store.Add(dialog.FileName, dialog.FileContent, dialog.RunAsAdmin);
        _logger.Write(LogLevel.Info, file.Id, $"Created a new file '{file.display_name}'");
        LoadFiles(file.Id);
    }

    private void UploadFiles()
    {
        using var dialog = new UploadDialog(ExistingNames);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        BatchFile? last = null;
        foreach (var item in dialog.Items)
        {
            last = _store.Add(item.Name, item.Text, importedFrom: item.SourceDirectory);
            _logger.Write(LogLevel.Info, last.Id, $"Uploaded '{item.Name}' from {item.SourceDirectory}");
        }
        foreach (var skipped in dialog.SkippedItems)
        {
            _logger.Write(LogLevel.Warn, null, $"Skipped '{skipped.Name}': {skipped.Validation.Message}");
        }
        if (last != null) LoadFiles(last.Id);
    }

    private void DeleteFile(BatchFile file)
    {
        var index = _files.SelectedIndex;
        _store.Delete(file.Id);
        // The file row is gone, so this line is logged without a file link.
        _logger.Write(LogLevel.Info, null, $"Removed '{file.display_name}' from database");

        LoadFiles(selectId: null);
        if (_items.Count > 0) _files.SelectedIndex = Math.Min(index, _items.Count - 1);
    }

    private void DrawFileItem(object? sender, DrawItemEventArgs e)
    {
        var p = ThemeManager.Current;
        using (var background = new SolidBrush(_sidebar.FillColor))
        {
            e.Graphics.FillRectangle(background, e.Bounds);
        }
        if (e.Index < 0 || e.Index >= _files.Items.Count) return;

        var file = (BatchFile)_files.Items[e.Index];
        var selected = (e.State & DrawItemState.Selected) != 0;
        var box = new Rectangle(e.Bounds.X + 1, e.Bounds.Y + 3, e.Bounds.Width - 3, e.Bounds.Height - 6);
        if (selected)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = Drawing.RoundedRect(box, 6);
            using var fill = new SolidBrush(p.Selection);
            using var pen = new Pen(p.SelectionBorder, 1.2f);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }
        var textRect = new Rectangle(box.X + 12, box.Y, box.Width - 40, box.Height);
        var color = _files.Enabled || selected ? p.Text : p.MutedText;
        TextRenderer.DrawText(e.Graphics, file.display_name, _files.Font, textRect, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (file.run_as_admin)
        {
            // Small shield marks files that run as administrator.
            TextRenderer.DrawText(e.Graphics, "🛡", _files.Font, new Rectangle(box.Right - 28, box.Y, 24, box.Height),
                p.MutedText, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
    }

    #endregion

    private void ShowAppSettings()
    {
        using var dialog = new AppSettingsDialog();
        dialog.ShowDialog(this);
    }

    private void RefreshLogs() => _logViewer.SetLogs(_store.GetRecentLogs(LogLines));

    public override void ApplyTheme(Palette p)
    {
        base.ApplyTheme(p);
        _files.Invalidate();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_mainView.IsEditing && !ConfirmDialog.Ask(this, "Unsaved changes", "Discard the unsaved changes and exit?", "Exit"))
        {
            e.Cancel = true;
            return;
        }
        if (_mainView.IsRunning)
        {
            if (!ConfirmDialog.Ask(this, "Batch file running", "A batch file is still running. Stop it and exit?", "Stop and exit"))
            {
                e.Cancel = true;
                return;
            }
            _mainView.CancelAll();
        }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        AppLogger.MessageWritten -= OnMessageWritten;
        _logRefresh.Stop();
        _logger.Write(LogLevel.Info, null, "App exited");
        base.OnFormClosed(e);
    }
}

/// <summary>Thin horizontal line under the sidebar toolbar.</summary>
internal sealed class Divider : Control, IThemed
{
    private Color _line = Color.Gray;

    public Divider()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
    }

    public void ApplyTheme(Palette p)
    {
        BackColor = (Parent as RoundedPanel)?.FillColor ?? p.Surface;
        _line = p.Border;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        using var pen = new Pen(_line, 1.5f);
        var y = Height / 2;
        e.Graphics.DrawLine(pen, 0, y, Width, y);
    }
}
