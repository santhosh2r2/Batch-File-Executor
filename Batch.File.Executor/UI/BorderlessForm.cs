using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using FontAwesome.Sharp;

namespace Batch.File.Executor.UI;

/// <summary>
/// Base for the main window and all dialogs: no Windows frame, own title bar,
/// rounded outline, drag to move, optional resize from the edges, theme support.
/// </summary>
public class BorderlessForm : Form, IThemed
{
    private const int CornerRadius = 10;
    private const int ResizeGrip = 6;

    protected readonly Panel TitleBar = new() { Dock = DockStyle.Top, Height = 48 };
    protected readonly Label TitleLabel = new() { AutoSize = true, Font = ThemeManager.TitleFont, Location = new Point(18, 14) };
    /// <summary>Buttons on the left, next to the title (e.g. About).</summary>
    protected readonly FlowLayoutPanel TitleExtras = new() { AutoSize = true, WrapContents = false, Top = 6 };
    /// <summary>Buttons on the right (window buttons), laid out right to left.</summary>
    protected readonly FlowLayoutPanel WindowButtons = new()
    {
        Dock = DockStyle.Right, AutoSize = true, WrapContents = false,
        FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 5, 8, 0),
    };
    /// <summary>Content area below the title bar.</summary>
    protected readonly Panel Body = new() { Dock = DockStyle.Fill, Padding = new Padding(18, 4, 18, 18) };

    protected readonly ToolButton CloseButton = new(IconChar.Xmark, "Close", size: 22);

    private readonly bool _isDialog;
    private bool _nativeCorners;

    /// <summary>Allows resizing by dragging the window edges.</summary>
    public bool Resizable { get; set; }

    public BorderlessForm(string title, bool isDialog)
    {
        _isDialog = isDialog;
        FormBorderStyle = FormBorderStyle.None;
        DoubleBuffered = true;
        Font = ThemeManager.UiFont;
        Text = title;
        TitleLabel.Text = title;
        AutoScaleMode = AutoScaleMode.Dpi;
        Padding = new Padding(isDialog ? 1 : ResizeGrip);
        KeyPreview = true;
        ShowInTaskbar = !isDialog;
        StartPosition = isDialog ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;

        CloseButton.Click += (_, _) => Close();
        WindowButtons.Controls.Add(CloseButton);

        TitleBar.Controls.Add(WindowButtons);
        TitleBar.Controls.Add(TitleLabel);
        TitleBar.Controls.Add(TitleExtras);
        TitleBar.Layout += (_, _) => TitleExtras.Left = TitleLabel.Right + 4;

        Controls.Add(Body);
        Controls.Add(TitleBar);

        foreach (var dragHandle in new Control[] { TitleBar, TitleLabel })
        {
            dragHandle.MouseDown += OnTitleMouseDown;
            dragHandle.DoubleClick += (_, _) => { if (Resizable) ToggleMaximize(); };
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x20000;            // WS_MINIMIZEBOX: minimise/restore from the taskbar
            cp.ClassStyle |= 0x20000;       // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Windows 11 draws smooth native rounded corners; older versions fall back to a region.
        var preference = 2; // DWMWCP_ROUND
        _nativeCorners = DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int)) == 0 && Environment.OSVersion.Version.Build >= 22000;
        ThemeManager.Changed += OnThemeChanged;
        ApplyTheme(ThemeManager.Current);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        ThemeManager.Changed -= OnThemeChanged;
        base.OnHandleDestroyed(e);
    }

    private void OnThemeChanged() => ApplyTheme(ThemeManager.Current);

    public virtual void ApplyTheme(Palette p)
    {
        BackColor = _isDialog ? p.Surface : p.Window;
        foreach (Control child in Controls)
        {
            ThemeManager.Apply(child, p, BackColor);
        }
        Invalidate(true);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_isDialog && e.KeyCode == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    #region Outline and corners

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!_nativeCorners && WindowState != FormWindowState.Minimized)
        {
            if (WindowState == FormWindowState.Maximized)
            {
                Region = null;
            }
            else
            {
                using var path = Drawing.RoundedRect(new RectangleF(0, 0, Width, Height), CornerRadius);
                Region = new Region(path);
            }
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (WindowState == FormWindowState.Maximized) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(ThemeManager.Current.WindowBorder, 1.5f);
        using var path = Drawing.RoundedRect(new RectangleF(0.75f, 0.75f, Width - 2f, Height - 2f), CornerRadius);
        e.Graphics.DrawPath(pen, path);
    }

    #endregion

    #region Move, resize, maximise

    private void OnTitleMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || e.Clicks > 1) return;
        ReleaseCapture();
        SendMessage(Handle, 0xA1, 0x2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
    }

    protected void ToggleMaximize()
    {
        if (WindowState == FormWindowState.Maximized)
        {
            WindowState = FormWindowState.Normal;
            return;
        }
        // Keep the taskbar visible: limit the maximised size to the monitor's working area.
        var screen = Screen.FromHandle(Handle);
        var area = screen.WorkingArea;
        MaximizedBounds = new Rectangle(area.Left - screen.Bounds.Left, area.Top - screen.Bounds.Top, area.Width, area.Height);
        WindowState = FormWindowState.Maximized;
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x84;
        base.WndProc(ref m);
        if (m.Msg != WM_NCHITTEST || !Resizable || WindowState == FormWindowState.Maximized) return;

        // LParam holds signed 16-bit screen coordinates (negative on monitors left of / above the primary).
        var lParam = m.LParam.ToInt64();
        var cursor = PointToClient(new Point((short)(lParam & 0xFFFF), (short)((lParam >> 16) & 0xFFFF)));
        bool left = cursor.X < ResizeGrip, right = cursor.X >= ClientSize.Width - ResizeGrip;
        bool top = cursor.Y < ResizeGrip, bottom = cursor.Y >= ClientSize.Height - ResizeGrip;

        var hit = (top, bottom, left, right) switch
        {
            (true, _, true, _) => 13,  // HTTOPLEFT
            (true, _, _, true) => 14,  // HTTOPRIGHT
            (_, true, true, _) => 16,  // HTBOTTOMLEFT
            (_, true, _, true) => 17,  // HTBOTTOMRIGHT
            (true, _, _, _) => 12,     // HTTOP
            (_, true, _, _) => 15,     // HTBOTTOM
            (_, _, true, _) => 10,     // HTLEFT
            (_, _, _, true) => 11,     // HTRIGHT
            _ => 0,
        };
        if (hit != 0) m.Result = (IntPtr)hit;
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    #endregion
}
