using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Batch.File.Executor.UI.Views;

/// <summary>Monaco editor (editor.html) hosted in WebView2. Read-only unless editing.</summary>
public sealed class EditorView : RoundedPanel
{
    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private readonly Label _error = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Visible = false, Tag = TextRole.Muted };
    private Task? _initialization;

    /// <summary>Ctrl+S, Esc or F5 pressed inside the editor.</summary>
    public event Action<string>? CommandReceived;

    public EditorView()
    {
        Padding = new Padding(6);
        Controls.Add(_webView);
        Controls.Add(_error);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _initialization ??= InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            // Keep WebView2's cache in the writable data folder, not next to the exe.
            var environment = await CoreWebView2Environment.CreateAsync(
                userDataFolder: Path.Combine(AppPaths.DataDirectory, "WebView2"));
            await _webView.EnsureCoreWebView2Async(environment);
            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            // No browser shortcuts such as F5 (reload) or Ctrl+P (print) inside the editor.
            _webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = false;
            _webView.CoreWebView2.WebMessageReceived += (_, e) =>
            {
                var message = e.TryGetWebMessageAsString();
                if (message is "save" or "cancel" or "run") CommandReceived?.Invoke(message);
            };
            _webView.DefaultBackgroundColor = ThemeManager.Current.Surface;
            // Scripts can only run once the page has loaded.
            var loaded = new TaskCompletionSource();
            _webView.NavigationCompleted += (_, _) => loaded.TrySetResult();
            _webView.Source = new Uri(Path.Combine(AppPaths.AppDirectory, "editor.html"));
            await loaded.Task;
            await _webView.ExecuteScriptAsync($"setTheme({Json(ThemeManager.Current.Theme == Service.AppTheme.Dark)})");
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or COMException or InvalidOperationException)
        {
            _webView.Visible = false;
            _error.Visible = true;
            _error.Text = "The editor needs the Microsoft Edge WebView2 Runtime.\n" + ex.Message;
        }
    }

    private async Task RunAsync(string script)
    {
        if (_initialization != null) await _initialization;
        if (_webView.CoreWebView2 == null) return;
        await _webView.ExecuteScriptAsync(script);
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value);

    public Task SetContentAsync(string content) => RunAsync($"setEditorContent({Json(content)})");

    public async Task SetReadOnlyAsync(bool readOnly)
    {
        await RunAsync($"setReadOnly({Json(readOnly)})");
        // Move keyboard focus into the browser control so typing reaches Monaco.
        if (!readOnly && _webView.Visible) _webView.Focus();
    }

    public async Task<string?> GetContentAsync()
    {
        if (_initialization != null) await _initialization;
        if (_webView.CoreWebView2 == null) return null;
        var result = await _webView.ExecuteScriptAsync("getEditorContent()");
        return JsonSerializer.Deserialize<string>(result);
    }

    public override void ApplyTheme(Palette p)
    {
        base.ApplyTheme(p);
        _webView.DefaultBackgroundColor = p.Surface;
        _ = RunAsync($"setTheme({Json(p.Theme == Service.AppTheme.Dark)})");
    }
}
