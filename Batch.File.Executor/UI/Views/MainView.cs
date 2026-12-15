using Batch.File.Executor.Models;
using Batch.File.Executor.Service;
using FontAwesome.Sharp;
using NLog;

namespace Batch.File.Executor.UI.Views;

/// <summary>
/// Mockup: Layout - Main view. Header with the file name and actions
/// (run, delete, edit/save, analytics, settings) above the editor or one of the two views.
/// </summary>
public sealed class MainView : RoundedPanel
{
    private enum Page { Editor, Analytics, Settings }

    private readonly BatchFileStore _store;
    private readonly StatsService _stats;
    private readonly ExecutionService _execution;
    private readonly AppLogger _logger = new();

    private readonly Label _title = new() { AutoSize = false, Dock = DockStyle.Fill, Font = ThemeManager.HeaderFont, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly ToolButton _run = new(IconChar.Play, "Run (F5)", TextRole.Success);
    private readonly ToolButton _delete = new(IconChar.TrashCan, "Delete (Del)", TextRole.Danger);
    private readonly ToolButton _edit = new(IconChar.Pen, "Edit (Ctrl+E)", TextRole.Warning);
    private readonly ToolButton _cancelEdit = new(IconChar.Xmark, "Discard changes (Esc)", TextRole.Muted) { Visible = false };
    private readonly ToolButton _analytics = new(IconChar.ClockRotateLeft, "Analytics and logs (Ctrl+H)", TextRole.Muted);
    private readonly ToolButton _settings = new(IconChar.Gear, "File settings (Ctrl+I)", TextRole.Muted);

    private readonly EditorView _editor = new() { Dock = DockStyle.Fill };
    private readonly AnalyticsView _analyticsView = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly FileSettingsView _settingsView = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly StatusLine _editStatus = new() { Dock = DockStyle.Bottom, Visible = false, Padding = new Padding(0, 8, 0, 0), TextWidth = 700 };
    // Not docked: it covers the header and pages (see OnLayout) instead of replacing them in the layout.
    private readonly Label _placeholder = new() { TextAlign = ContentAlignment.MiddleCenter, Tag = TextRole.Muted, Font = new Font("Segoe UI", 11f) };
    private readonly Panel _header = new() { Dock = DockStyle.Top, Height = 52 };
    private readonly Panel _pages = new() { Dock = DockStyle.Fill };

    private readonly Dictionary<int, CancellationTokenSource> _running = new();
    private Page _page = Page.Editor;

    public BatchFile? File { get; private set; }
    public bool IsEditing { get; private set; }
    public bool IsRunning => _running.Count > 0;

    /// <summary>The user wants to delete the shown file (after confirming).</summary>
    public event Action<BatchFile>? DeleteRequested;
    /// <summary>The shown file's text or settings were saved.</summary>
    public event Action<BatchFile>? FileSaved;
    /// <summary>Edit mode started or ended; the sidebar is locked while editing.</summary>
    public event Action<bool>? EditingChanged;

    public MainView(BatchFileStore store, StatsService stats, ExecutionService execution)
    {
        _store = store;
        _stats = stats;
        _execution = execution;
        Padding = new Padding(22, 10, 22, 22);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        toolbar.Controls.AddRange([_run, _delete, _edit, _cancelEdit, _analytics, _settings]);
        _header.Controls.Add(_title);
        _header.Controls.Add(toolbar);

        _pages.Controls.Add(_editor);
        _pages.Controls.Add(_analyticsView);
        _pages.Controls.Add(_settingsView);
        _pages.Controls.Add(_editStatus);

        Controls.Add(_pages);
        Controls.Add(_header);
        Controls.Add(_placeholder);
        _placeholder.BringToFront();

        _run.Click += async (_, _) => await RunAsync();
        _delete.Click += (_, _) => RequestDelete();
        _edit.Click += async (_, _) => await (IsEditing ? SaveAsync() : StartEditingAsync());
        _cancelEdit.Click += async (_, _) => await CancelEditingAsync();
        _analytics.Click += (_, _) => ToggleAnalytics();
        _settings.Click += (_, _) => ToggleSettings();
        _settingsView.SettingsChanged += OnSettingsChanged;
        _editor.CommandReceived += async command =>
        {
            switch (command)
            {
                case "save": await SaveAsync(); break;
                case "cancel": await CancelEditingAsync(); break;
                case "run": await RunAsync(); break;
            }
        };

        ShowFile(null, hasFiles: false);
    }

    /// <summary>Shows a file, or the placeholder when <paramref name="file"/> is null.</summary>
    public void ShowFile(BatchFile? file, bool hasFiles)
    {
        File = file;
        var hasFile = file != null;
        // The header and the editor always stay laid out and visible, so the editor (WebView2) is created
        // with its final bounds when the window opens. With no file, the placeholder simply covers them.
        // (Hiding them at startup and showing them after the first file was added left the header
        // overlapping the top of the editor.)
        _placeholder.Visible = !hasFile;
        if (!hasFile) _title.Text = "";
        _placeholder.Text = hasFiles ? "Select a batch file." : "Add or upload a batch file to get started.";
        if (file == null) return;

        _title.Text = file.display_name;
        _ = _editor.SetContentAsync(file.text);
        UpdateButtons();
        RefreshPage();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        _placeholder.Bounds = DisplayRectangle;
    }

    /// <summary>Reloads analytics after new log lines or runs.</summary>
    public void RefreshPage()
    {
        if (File == null) return;
        switch (_page)
        {
            case Page.Analytics:
                _analyticsView.Show(File, _stats.GetFileStats(File.Id), _store.GetRecentLogs(200, File.Id));
                break;
            case Page.Settings:
                _settingsView.Show(File);
                break;
        }
    }

    public void ToggleAnalytics()
    {
        if (File != null && !IsEditing) ShowPage(_page == Page.Analytics ? Page.Editor : Page.Analytics);
    }

    public void ToggleSettings()
    {
        if (File != null && !IsEditing) ShowPage(_page == Page.Settings ? Page.Editor : Page.Settings);
    }

    private void ShowPage(Page page)
    {
        _page = page;
        _editor.Visible = page == Page.Editor;
        _analyticsView.Visible = page == Page.Analytics;
        _settingsView.Visible = page == Page.Settings;
        _analytics.Active = page == Page.Analytics;
        _settings.Active = page == Page.Settings;
        RefreshPage();
    }

    private void UpdateButtons()
    {
        var running = File != null && _running.ContainsKey(File.Id);
        _run.Enabled = !IsEditing && !running;
        _run.IconChar = running ? IconChar.Hourglass : IconChar.Play;
        _run.SetTooltip(running ? "Running…" : "Run (F5)");
        _delete.Enabled = !IsEditing && !running;
        _analytics.Enabled = !IsEditing;
        _settings.Enabled = !IsEditing;
        _cancelEdit.Visible = IsEditing;
        _edit.IconChar = IsEditing ? IconChar.FloppyDisk : IconChar.Pen;
        _edit.Role = IsEditing ? TextRole.Success : TextRole.Warning;
        _edit.SetTooltip(IsEditing ? "Save (Ctrl+S)" : "Edit (Ctrl+E)");
        _edit.ApplyTheme(ThemeManager.Current);
    }

    #region Run and delete

    public async Task RunAsync()
    {
        if (File == null || IsEditing || _running.ContainsKey(File.Id)) return;
        var file = File;
        using var cancellation = new CancellationTokenSource();
        _running[file.Id] = cancellation;
        UpdateButtons();
        try
        {
            await _execution.RunAsync(file, cancellation.Token);
        }
        finally
        {
            _running.Remove(file.Id);
            if (!IsDisposed)
            {
                UpdateButtons();
                RefreshPage();
            }
        }
    }

    /// <summary>Stops all running scripts (when the app closes).</summary>
    public void CancelAll()
    {
        foreach (var cancellation in _running.Values) cancellation.Cancel();
    }

    public void RequestDelete()
    {
        if (File == null || !_delete.Enabled) return;
        if (Dialogs.ConfirmDialog.Ask(FindForm()!, "Delete file",
                $"Delete \"{File.display_name}\"?\n\nIts run history is deleted too; its log lines are kept.", "Delete"))
        {
            DeleteRequested?.Invoke(File);
        }
    }

    #endregion

    #region Edit and save

    public async Task StartEditingAsync()
    {
        if (File == null || IsEditing) return;
        IsEditing = true;
        ShowPage(Page.Editor);
        _editStatus.Visible = true;
        _editStatus.ShowWarning("Editing – save with Ctrl+S, discard with Esc.");
        UpdateButtons();
        EditingChanged?.Invoke(true);
        await _editor.SetReadOnlyAsync(false);
    }

    public async Task SaveAsync()
    {
        if (File == null || !IsEditing) return;
        var content = await _editor.GetContentAsync();
        if (content == null) return;

        var result = BatchFileValidator.ValidateContent(content);
        if (!result.IsValid)
        {
            _editStatus.Show(false, result.Message);
            return;
        }

        if (content != File.text)
        {
            _store.UpdateText(File, content);
            _logger.Write(LogLevel.Info, File.Id, $"Saved changes to '{File.display_name}'");
            FileSaved?.Invoke(File);
        }
        await StopEditingAsync();
    }

    public async Task CancelEditingAsync()
    {
        if (File == null || !IsEditing) return;
        await _editor.SetContentAsync(File.text);
        await StopEditingAsync();
    }

    private async Task StopEditingAsync()
    {
        IsEditing = false;
        _editStatus.Visible = false;
        UpdateButtons();
        EditingChanged?.Invoke(false);
        await _editor.SetReadOnlyAsync(true);
    }

    #endregion

    private void OnSettingsChanged(bool runAsAdmin, bool addPause)
    {
        if (File == null) return;
        _store.UpdateSettings(File, runAsAdmin, addPause);
        _logger.Write(LogLevel.Info, File.Id,
            $"Settings of '{File.display_name}': run as administrator {(runAsAdmin ? "on" : "off")}, pause at end {(addPause ? "on" : "off")}");
        FileSaved?.Invoke(File);
    }
}
