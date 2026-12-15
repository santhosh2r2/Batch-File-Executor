using System.Text;
using Batch.File.Executor.Service;
using FontAwesome.Sharp;

namespace Batch.File.Executor.UI.Dialogs;

/// <summary>A file chosen for upload, with its validation result.</summary>
public sealed record UploadItem(string Name, string Text, string SourceDirectory, ValidationResult Validation);

/// <summary>Mockup: Dialog - Upload file. Supports selecting several .bat files at once.</summary>
public sealed class UploadDialog : DialogForm
{
    private readonly string[] _existingNames;
    private readonly TextBox _name = new() { Dock = DockStyle.Fill, PlaceholderText = "Choose a .bat file", BorderStyle = BorderStyle.FixedSingle };
    private readonly ToolButton _browse = new(IconChar.Folder, "Choose files", TextRole.Warning, size: 24);
    private readonly TextBox _preview = new()
    {
        Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
        WordWrap = false, Font = ThemeManager.MonoFont, BorderStyle = BorderStyle.FixedSingle,
    };
    private readonly StatusLine _status = new() { Margin = new Padding(0, 6, 0, 6), TextWidth = 400 };
    private readonly DialogButton _upload = new("Upload", primary: true) { DialogResult = DialogResult.OK };

    private List<(string Path, string Text)> _files = [];

    /// <summary>Valid files to add, after the dialog returned OK.</summary>
    public IReadOnlyList<UploadItem> Items => BuildItems().Where(i => i.Validation.IsValid).ToList();

    /// <summary>Files that will be skipped, with the reason.</summary>
    public IReadOnlyList<UploadItem> SkippedItems => BuildItems().Where(i => !i.Validation.IsValid).ToList();

    public UploadDialog(IEnumerable<string> existingNames) : base("Upload", new Size(620, 520))
    {
        _existingNames = existingNames.ToArray();

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        grid.Controls.Add(FieldLabel("Filename"), 0, 0);
        grid.Controls.Add(_name, 1, 0);
        grid.Controls.Add(_browse, 2, 0);
        grid.Controls.Add(FieldLabel("Preview"), 0, 1);
        grid.Controls.Add(_preview, 1, 1);
        grid.SetColumnSpan(_preview, 2);
        grid.Controls.Add(_status, 1, 2);
        grid.SetColumnSpan(_status, 2);
        Content.Controls.Add(grid);

        var cancel = new DialogButton("Cancel") { DialogResult = DialogResult.Cancel };
        AddFooterButtons(cancel, _upload);
        CancelButton = cancel;

        _browse.Click += (_, _) => Browse();
        _name.TextChanged += (_, _) => Refresh();
        Shown += (_, _) => Browse();
        Refresh();
    }

    private static Label FieldLabel(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(0, 8, 0, 0) };

    private void Browse()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Choose batch files",
            Filter = "Batch files (*.bat;*.cmd)|*.bat;*.cmd",
            Multiselect = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _files = dialog.FileNames.Select(p => (p, BatchScript.ReadFile(p))).ToList();
        _name.ReadOnly = _files.Count > 1;
        _name.Text = _files.Count == 1
            ? Path.GetFileNameWithoutExtension(_files[0].Path)
            : $"{_files.Count} files selected";
        Refresh();
    }

    private List<UploadItem> BuildItems()
    {
        var items = new List<UploadItem>();
        var taken = _existingNames.ToList();
        foreach (var (path, text) in _files)
        {
            // A single file can be renamed in the Filename box; several keep their own names.
            var name = _files.Count == 1 ? _name.Text.Trim() : Path.GetFileNameWithoutExtension(path);
            var validation = BatchFileValidator.Validate(name, text, taken);
            if (validation.IsValid) taken.Add(name); // two selected files with the same name
            items.Add(new UploadItem(name, text, Path.GetDirectoryName(path) ?? "", validation));
        }
        return items;
    }

    private new void Refresh()
    {
        var items = BuildItems();
        if (items.Count == 0)
        {
            _preview.Text = "";
            _status.Clear();
            _upload.Enabled = false;
            return;
        }

        if (items.Count == 1)
        {
            _preview.Text = BatchScript.NormalizeLineEndings(items[0].Text);
            _status.Show(items[0].Validation.IsValid, items[0].Validation.Message);
        }
        else
        {
            var preview = new StringBuilder();
            foreach (var item in items)
            {
                preview.AppendLine(item.Validation.IsValid ? $"✓ {item.Name}" : $"✗ {item.Name} – {item.Validation.Message}");
            }
            _preview.Text = preview.ToString();
            var valid = items.Count(i => i.Validation.IsValid);
            if (valid == items.Count) _status.Show(true, $"All {valid} files are valid");
            else if (valid == 0) _status.Show(false, "None of the files is valid");
            else _status.ShowWarning($"{valid} of {items.Count} files are valid; the others will be skipped");
        }
        _upload.Enabled = items.Any(i => i.Validation.IsValid);
    }
}
