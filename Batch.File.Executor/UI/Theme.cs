using System.Runtime.InteropServices;
using Batch.File.Executor.Service;

namespace Batch.File.Executor.UI;

/// <summary>Colours of one theme. Roles, not hues: views never hard-code a colour.</summary>
public sealed record Palette(
    AppTheme Theme,
    Color Window,       // form background behind the panels
    Color Surface,      // panel fill
    Color Border,       // panel outline
    Color WindowBorder, // outer window outline
    Color Input,        // text box fill
    Color Text,
    Color MutedText,
    Color Selection,
    Color SelectionBorder,
    Color Accent,       // primary button outline
    Color Heading,      // green section headings
    Color Success,
    Color Danger,
    Color Warning,
    Color Hover)
{
    public static readonly Palette Dark = new(
        AppTheme.Dark,
        Window: Color.FromArgb(0x1B, 0x1B, 0x1B),
        Surface: Color.FromArgb(0x1B, 0x1B, 0x1B),
        Border: Color.FromArgb(0x6E, 0x6E, 0x6E),
        WindowBorder: Color.FromArgb(0x4A, 0x7B, 0xD0),
        Input: Color.FromArgb(0x26, 0x26, 0x26),
        Text: Color.FromArgb(0xED, 0xED, 0xED),
        MutedText: Color.FromArgb(0xA3, 0xA3, 0xA3),
        Selection: Color.FromArgb(0x22, 0x3A, 0x5E),
        SelectionBorder: Color.FromArgb(0x9F, 0xB8, 0xE0),
        Accent: Color.FromArgb(0x3B, 0x82, 0xF6),
        Heading: Color.FromArgb(0x4A, 0xDE, 0x80),
        Success: Color.FromArgb(0x4A, 0xDE, 0x80),
        Danger: Color.FromArgb(0xEF, 0x44, 0x44),
        Warning: Color.FromArgb(0xF5, 0x9E, 0x0B),
        Hover: Color.FromArgb(0x2C, 0x2C, 0x2C));

    public static readonly Palette Light = new(
        AppTheme.Light,
        Window: Color.FromArgb(0xF3, 0xF3, 0xF3),
        Surface: Color.White,
        Border: Color.FromArgb(0xC8, 0xC8, 0xC8),
        WindowBorder: Color.FromArgb(0x3B, 0x82, 0xF6),
        Input: Color.White,
        Text: Color.FromArgb(0x1F, 0x1F, 0x1F),
        MutedText: Color.FromArgb(0x6B, 0x6B, 0x6B),
        Selection: Color.FromArgb(0xDC, 0xE8, 0xFA),
        SelectionBorder: Color.FromArgb(0x3B, 0x82, 0xF6),
        Accent: Color.FromArgb(0x25, 0x63, 0xEB),
        Heading: Color.FromArgb(0x15, 0x80, 0x3D),
        Success: Color.FromArgb(0x16, 0xA3, 0x4A),
        Danger: Color.FromArgb(0xDC, 0x26, 0x26),
        Warning: Color.FromArgb(0xD9, 0x77, 0x06),
        Hover: Color.FromArgb(0xEA, 0xEA, 0xEA));

    public static Palette For(AppTheme theme) => theme == AppTheme.Light ? Light : Dark;
}

/// <summary>Colour roles for labels and icons, set through <see cref="Control.Tag"/>.</summary>
public enum TextRole { Normal, Muted, Heading, Success, Danger, Warning }

/// <summary>A control that paints itself from the palette.</summary>
public interface IThemed
{
    void ApplyTheme(Palette palette);
}

public static class ThemeManager
{
    private static AppSettings _settings = new();

    public static Palette Current { get; private set; } = Palette.Dark;

    public static event Action? Changed;

    public static readonly Font UiFont = new("Segoe UI", 10f);
    public static readonly Font TitleFont = new("Segoe UI", 10.5f);
    public static readonly Font HeaderFont = new("Segoe UI Semibold", 11f);
    public static readonly Font MonoFont = CreateMonoFont();

    public static void Load()
    {
        _settings = AppSettings.Load();
        Current = Palette.For(_settings.Theme);
    }

    public static void Set(AppTheme theme)
    {
        if (Current.Theme == theme) return;
        Current = Palette.For(theme);
        _settings.Theme = theme;
        try { _settings.Save(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Changed?.Invoke();
    }

    public static Color For(TextRole role, Palette p) => role switch
    {
        TextRole.Muted => p.MutedText,
        TextRole.Heading => p.Heading,
        TextRole.Success => p.Success,
        TextRole.Danger => p.Danger,
        TextRole.Warning => p.Warning,
        _ => p.Text,
    };

    /// <summary>Colours a control tree. <paramref name="background"/> is the fill behind it.</summary>
    public static void Apply(Control control, Palette p, Color background)
    {
        switch (control)
        {
            case IThemed themed:
                themed.ApplyTheme(p);
                break;
            case TextBox box:
                box.BackColor = p.Input;
                box.ForeColor = p.Text;
                ApplyScrollBarTheme(box, p);
                break;
            case ListBox list:
                list.BackColor = background;
                list.ForeColor = p.Text;
                ApplyScrollBarTheme(list, p);
                break;
            case CheckBox check:
                // Flat style so the box follows the theme instead of the light Windows default.
                check.FlatStyle = FlatStyle.Flat;
                check.FlatAppearance.BorderColor = p.Border;
                check.FlatAppearance.CheckedBackColor = p.Input;
                check.FlatAppearance.MouseOverBackColor = p.Hover;
                check.BackColor = background;
                check.ForeColor = p.Text;
                break;
            case RadioButton radio:
                radio.FlatStyle = FlatStyle.Flat;
                radio.FlatAppearance.BorderColor = p.Border;
                radio.FlatAppearance.CheckedBackColor = p.Accent;
                radio.BackColor = background;
                radio.ForeColor = p.Text;
                break;
            case LinkLabel link:
                link.BackColor = background;
                link.ForeColor = p.Text;
                link.LinkColor = p.Accent;
                link.ActiveLinkColor = p.Accent;
                break;
            case Label label:
                label.BackColor = background;
                label.ForeColor = For(label.Tag is TextRole r ? r : TextRole.Normal, p);
                break;
            default:
                control.BackColor = background;
                control.ForeColor = p.Text;
                break;
        }

        var childBackground = control is RoundedPanel panel ? panel.FillColor : control.BackColor;
        foreach (Control child in control.Controls)
        {
            Apply(child, p, childBackground);
        }
    }

    /// <summary>Native scroll bars follow the theme (Windows 10 1809+ "DarkMode_Explorer").</summary>
    private static void ApplyScrollBarTheme(Control control, Palette p)
    {
        void Set() => SetWindowTheme(control.Handle, p.Theme == AppTheme.Dark ? "DarkMode_Explorer" : "Explorer", null);
        if (control.IsHandleCreated) Set();
        else control.HandleCreated += (_, _) => SetWindowTheme(control.Handle,
            Current.Theme == AppTheme.Dark ? "DarkMode_Explorer" : "Explorer", null);
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? subAppName, string? subIdList);

    private static Font CreateMonoFont()
    {
        foreach (var name in new[] { "Cascadia Mono", "Consolas" })
        {
            using var probe = new Font(name, 9.75f);
            if (probe.Name == name) return new Font(name, 9.75f);
        }
        return new Font(FontFamily.GenericMonospace, 9.75f);
    }
}
