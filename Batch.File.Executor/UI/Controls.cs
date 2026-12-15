using System.Drawing.Drawing2D;
using FontAwesome.Sharp;

namespace Batch.File.Executor.UI;

internal static class Drawing
{
    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>A panel with a rounded outline, like the boxes in the mockups.</summary>
public class RoundedPanel : Panel, IThemed
{
    public int Radius { get; set; } = 12;
    public Color FillColor { get; set; } = Color.Black;
    public Color BorderColor { get; set; } = Color.Gray;
    /// <summary>Optional role that overrides the theme's border colour (e.g. Warning).</summary>
    public TextRole? BorderRole { get; set; }

    public RoundedPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Padding = new Padding(16);
    }

    public virtual void ApplyTheme(Palette p)
    {
        FillColor = p.Surface;
        BorderColor = BorderRole is { } role ? ThemeManager.For(role, p) : p.Border;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Corners outside the outline show the parent's colour.
        e.Graphics.Clear(Parent?.BackColor ?? FillColor);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Drawing.RoundedRect(rect, Radius);
        using var fill = new SolidBrush(FillColor);
        using var pen = new Pen(BorderColor, 1.2f);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(pen, path);
    }
}

/// <summary>A flat icon-only toolbar button (FontAwesome) with a hover background and tooltip.</summary>
public class ToolButton : IconButton, IThemed
{
    private static readonly ToolTip Tips = new();
    private bool _active;

    public TextRole Role { get; set; } = TextRole.Normal;

    /// <summary>Highlights the button while the view it opens is shown.</summary>
    public bool Active
    {
        get => _active;
        set { _active = value; ApplyTheme(ThemeManager.Current); }
    }

    public ToolButton(IconChar icon, string tooltip, TextRole role = TextRole.Normal, int size = 26)
    {
        IconChar = icon;
        IconFont = IconFont.Auto;
        IconSize = size;
        Role = role;
        Size = new Size(size + 14, size + 14);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Margin = new Padding(2);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleName = tooltip;
        Tips.SetToolTip(this, tooltip);
    }

    public void SetTooltip(string text)
    {
        AccessibleName = text;
        Tips.SetToolTip(this, text);
    }

    public void ApplyTheme(Palette p)
    {
        var background = Parent is RoundedPanel rp ? rp.FillColor : Parent?.BackColor ?? p.Surface;
        BackColor = _active ? p.Selection : background;
        FlatAppearance.MouseOverBackColor = _active ? p.Selection : p.Hover;
        FlatAppearance.MouseDownBackColor = p.Selection;
        IconColor = Enabled ? ThemeManager.For(Role, p) : Color.FromArgb(110, p.MutedText);
        ForeColor = p.Text;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        ApplyTheme(ThemeManager.Current);
    }
}

/// <summary>Outlined text button used in dialogs (Cancel / Save).</summary>
public class DialogButton : Button, IThemed
{
    public bool Primary { get; }

    public DialogButton(string text, bool primary = false)
    {
        Text = text;
        Primary = primary;
        FlatStyle = FlatStyle.Flat;
        Size = new Size(140, 40);
        Font = ThemeManager.UiFont;
        Cursor = Cursors.Hand;
        Margin = new Padding(12, 0, 0, 0);
    }

    public void ApplyTheme(Palette p)
    {
        BackColor = Parent?.BackColor ?? p.Surface;
        ForeColor = Enabled ? p.Text : p.MutedText;
        FlatAppearance.BorderColor = Primary && Enabled ? p.Accent : p.Border;
        FlatAppearance.BorderSize = Primary ? 2 : 1;
        FlatAppearance.MouseOverBackColor = p.Hover;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        ApplyTheme(ThemeManager.Current);
    }
}

/// <summary>Icon + message line: "✓ File is valid" / "⊗ File is not valid ...".</summary>
public class StatusLine : FlowLayoutPanel, IThemed
{
    private readonly IconPictureBox _icon = new() { IconSize = 20, Size = new Size(20, 20), Margin = new Padding(0, 2, 6, 0) };
    private readonly Label _text = new() { AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = new Font("Segoe UI", 9.5f) };
    private TextRole _role = TextRole.Muted;

    public StatusLine()
    {
        AutoSize = true;
        WrapContents = false;
        Controls.Add(_icon);
        Controls.Add(_text);
        Clear();
    }

    public int TextWidth { set => _text.MaximumSize = new Size(value, 0); }

    public void Show(bool ok, string message) =>
        Set(ok ? IconChar.CircleCheck : IconChar.CircleXmark, ok ? TextRole.Success : TextRole.Danger, message);

    public void ShowWarning(string message) => Set(IconChar.TriangleExclamation, TextRole.Warning, message);

    public void Clear()
    {
        _icon.Visible = false;
        _text.Text = "";
    }

    private void Set(IconChar icon, TextRole role, string message)
    {
        _role = role;
        _icon.IconChar = icon;
        _icon.Visible = true;
        _text.Text = message;
        ApplyTheme(ThemeManager.Current);
    }

    public void ApplyTheme(Palette p)
    {
        var bg = Parent is RoundedPanel rp ? rp.FillColor : Parent?.BackColor ?? p.Surface;
        BackColor = bg;
        _icon.BackColor = bg;
        _text.BackColor = bg;
        _icon.IconColor = ThemeManager.For(_role, p);
        _text.ForeColor = p.Text;
    }
}

/// <summary>Big number + caption card used in the analytics view.</summary>
public class StatCard : RoundedPanel
{
    private readonly Label _value = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomCenter, Font = new Font("Segoe UI Semibold", 20f), AutoEllipsis = true };
    private readonly Label _caption = new() { Dock = DockStyle.Bottom, Height = 44, TextAlign = ContentAlignment.TopCenter, Font = ThemeManager.UiFont };

    public StatCard(string caption)
    {
        Padding = new Padding(10, 6, 10, 6);
        _caption.Text = caption;
        Controls.Add(_value);
        Controls.Add(_caption);
    }

    public string Value
    {
        get => _value.Text;
        set => _value.Text = value;
    }

    /// <summary>Smaller font for long values such as dates.</summary>
    public bool Compact
    {
        set => _value.Font = value ? new Font("Segoe UI", 12f) : new Font("Segoe UI Semibold", 20f);
    }
}

/// <summary>Two-column "Label   value" grid used by About, App settings and File settings.</summary>
public class InfoGrid : TableLayoutPanel
{
    public InfoGrid(int labelWidth = 170)
    {
        AutoSize = true;
        ColumnCount = 2;
        ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, labelWidth));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Dock = DockStyle.Top;
        Margin = new Padding(0);
    }

    public Label AddHeading(string text)
    {
        var heading = new Label
        {
            Text = text, AutoSize = true, Tag = TextRole.Heading,
            Font = new Font("Segoe UI", 10.5f), Margin = new Padding(0, RowCount == 0 ? 0 : 14, 0, 6),
        };
        Controls.Add(heading, 0, RowCount);
        SetColumnSpan(heading, 2);
        RowCount++;
        return heading;
    }

    public Label AddRow(string label, string value = "")
    {
        Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(0, 3, 0, 3), Font = ThemeManager.UiFont }, 0, RowCount);
        var valueLabel = new Label { Text = value, AutoSize = true, Margin = new Padding(0, 3, 0, 3), Font = ThemeManager.UiFont, MaximumSize = new Size(420, 0) };
        Controls.Add(valueLabel, 1, RowCount);
        RowCount++;
        return valueLabel;
    }

    public void AddControl(Control control)
    {
        Controls.Add(control, 0, RowCount);
        SetColumnSpan(control, 2);
        RowCount++;
    }
}

internal static class Format
{
    public static string Duration(double? milliseconds) => milliseconds switch
    {
        null => "–",
        < 1000 => $"{milliseconds:0} ms",
        < 60_000 => $"{milliseconds / 1000:0.0} s",
        _ => TimeSpan.FromMilliseconds(milliseconds.Value).ToString(@"h\:mm\:ss"),
    };

    /// <summary>"17 August 2024, 9:25 PM" in local time, as in the mockups.</summary>
    public static string DateTime(DateTime? utc) =>
        utc is { } d ? LocalLong(System.DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime()) : "–";

    // In a custom format "t" is the AM/PM letter, so the time uses the standard short-time pattern.
    private static string LocalLong(DateTime local) => $"{local:d MMMM yyyy}, {local.ToShortTimeString()}";

    /// <summary>"24.08.2024" style short date in local time.</summary>
    public static string Date(DateTime? utc) =>
        utc is { } d ? System.DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime().ToString("d") : "–";
}
