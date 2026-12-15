namespace Batch.File.Executor.UI.Dialogs;

/// <summary>Fixed-size dialog with a content area and a right-aligned button row.</summary>
public class DialogForm : BorderlessForm
{
    protected readonly FlowLayoutPanel Footer = new()
    {
        Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft,
        WrapContents = false, Padding = new Padding(0, 10, 0, 0),
    };

    /// <summary>Scrollable area for the dialog's controls.</summary>
    protected readonly Panel Content = new() { Dock = DockStyle.Fill, AutoScroll = true };

    public DialogForm(string title, Size size) : base(title, isDialog: true)
    {
        ClientSize = size;
        Body.Controls.Add(Content);
        Body.Controls.Add(Footer);
    }

    /// <summary>Adds buttons in reading order (left to right).</summary>
    protected void AddFooterButtons(params DialogButton[] buttons)
    {
        foreach (var button in buttons.Reverse())
        {
            Footer.Controls.Add(button);
        }
    }
}

/// <summary>Yes/no question in the app's style, e.g. before deleting a file.</summary>
public sealed class ConfirmDialog : DialogForm
{
    public ConfirmDialog(string title, string message, string confirmText) : base(title, new Size(460, 200))
    {
        Content.Controls.Add(new Label { Text = message, Dock = DockStyle.Fill, Font = ThemeManager.UiFont });
        var cancel = new DialogButton("Cancel") { DialogResult = DialogResult.Cancel };
        var confirm = new DialogButton(confirmText, primary: true) { DialogResult = DialogResult.OK };
        AddFooterButtons(cancel, confirm);
        AcceptButton = confirm;
        CancelButton = cancel;
    }

    public static bool Ask(IWin32Window owner, string title, string message, string confirmText)
    {
        using var dialog = new ConfirmDialog(title, message, confirmText);
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }
}
