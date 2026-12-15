using Batch.File.Executor.Service;

namespace Batch.File.Executor.UI.Dialogs;

/// <summary>Mockup: Dialog - New file.</summary>
public sealed class NewFileDialog : DialogForm
{
    private readonly string[] _existingNames;
    private readonly TextBox _name = new() { Dock = DockStyle.Fill, PlaceholderText = "Enter filename", BorderStyle = BorderStyle.FixedSingle };
    private readonly TextBox _content = new()
    {
        Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, AcceptsTab = true,
        ScrollBars = ScrollBars.Both, WordWrap = false, Font = ThemeManager.MonoFont,
        BorderStyle = BorderStyle.FixedSingle, Text = "@echo off\r\necho Hello world\r\n",
    };
    private readonly StatusLine _status = new() { Margin = new Padding(0, 6, 0, 6), TextWidth = 400 };
    private readonly CheckBox _runAsAdmin = new() { Text = "", AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
    private readonly DialogButton _save = new("Save", primary: true) { DialogResult = DialogResult.OK };

    public string FileName => _name.Text.Trim();
    public string FileContent => _content.Text;
    public bool RunAsAdmin => _runAsAdmin.Checked;

    public NewFileDialog(IEnumerable<string> existingNames) : base("New file", new Size(620, 520))
    {
        _existingNames = existingNames.ToArray();

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        grid.Controls.Add(FieldLabel("Filename"), 0, 0);
        grid.Controls.Add(_name, 1, 0);
        grid.Controls.Add(FieldLabel("Content"), 0, 1);
        grid.Controls.Add(_content, 1, 1);
        grid.Controls.Add(_status, 1, 2);
        grid.Controls.Add(FieldLabel("Run as administrator"), 0, 3);
        grid.Controls.Add(_runAsAdmin, 1, 3);
        Content.Controls.Add(grid);

        var cancel = new DialogButton("Cancel") { DialogResult = DialogResult.Cancel };
        AddFooterButtons(cancel, _save);
        CancelButton = cancel;
        AcceptButton = _save; // Enter in the Filename box saves; the Content box keeps Enter for new lines

        _name.TextChanged += (_, _) => Validate();
        _content.TextChanged += (_, _) => Validate();
        Shown += (_, _) => _name.Focus();
        Validate();
    }

    private static Label FieldLabel(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(0, 8, 0, 0) };

    private new void Validate()
    {
        // Show "Enter a filename" only once the user has typed something somewhere.
        var result = BatchFileValidator.Validate(_name.Text, _content.Text, _existingNames);
        _save.Enabled = result.IsValid;
        if (_name.Text.Length == 0 && result.Message == "Enter a filename.")
            _status.Clear();
        else
            _status.Show(result.IsValid, result.Message);
    }
}
