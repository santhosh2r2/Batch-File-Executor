using Batch.File.Executor.Models;

namespace Batch.File.Executor.UI.Views;

/// <summary>Mockup: View - File settings. Changes are saved as soon as a box is ticked.</summary>
public sealed class FileSettingsView : RoundedPanel
{
    private readonly Label _name, _created, _modified, _imported;
    private readonly CheckBox _runAsAdmin = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
    private readonly CheckBox _addPause = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
    private readonly StatusLine _adminNote = new() { Margin = new Padding(0, 2, 0, 2), TextWidth = 460 };
    private readonly StatusLine _selfElevationNote = new() { Margin = new Padding(0, 0, 0, 8), TextWidth = 600 };
    private bool _selfElevates;
    private readonly RoundedPanel _pauseWarning = new() { BorderRole = TextRole.Warning, Height = 76, Width = 470, Padding = new Padding(12, 8, 12, 8) };
    private bool _loading;

    /// <summary>Raised when the user changed a setting: (run as admin, add pause at end).</summary>
    public event Action<bool, bool>? SettingsChanged;

    public FileSettingsView()
    {
        Padding = new Padding(24, 18, 24, 18);
        AutoScroll = true;

        var grid = new InfoGrid(labelWidth: 230);
        grid.AddHeading("General Information");
        _name = grid.AddRow("Name:");
        _created = grid.AddRow("Created on:");
        _modified = grid.AddRow("Last modified on:");
        _imported = grid.AddRow("Imported from:");

        grid.AddHeading("File execution settings");
        grid.AddControl(_selfElevationNote);
        grid.Controls.Add(new Label { Text = "Run as administrator", AutoSize = true, Margin = new Padding(0, 6, 0, 4) }, 0, grid.RowCount);
        grid.Controls.Add(_runAsAdmin, 1, grid.RowCount++);
        grid.AddControl(_adminNote);
        grid.Controls.Add(new Label { Text = "Add \"pause\" at the end of file", AutoSize = true, Margin = new Padding(0, 6, 0, 4) }, 0, grid.RowCount);
        grid.Controls.Add(_addPause, 1, grid.RowCount++);

        var warning = new StatusLine { Dock = DockStyle.Fill, TextWidth = 430 };
        warning.ShowWarning("The shell window needs to be closed in order to end the batch file execution.");
        _pauseWarning.Controls.Add(warning);
        grid.AddControl(_pauseWarning);

        Controls.Add(grid);

        _runAsAdmin.CheckedChanged += (_, _) => OnChanged();
        _addPause.CheckedChanged += (_, _) => OnChanged();
    }

    public void Show(BatchFile file)
    {
        _loading = true;
        _name.Text = file.display_name;
        _created.Text = Format.Date(file.created_at);
        _modified.Text = Format.Date(file.last_modified_at ?? file.created_at);
        _imported.Text = file.imported_from ?? "Created in the app";
        _runAsAdmin.Checked = file.run_as_admin;
        _addPause.Checked = file.add_pause_at_end;
        _selfElevates = Service.BatchScript.RestartsItselfElevated(file.text);
        _loading = false;
        UpdateNotes();
    }

    private void OnChanged()
    {
        UpdateNotes();
        if (!_loading) SettingsChanged?.Invoke(_runAsAdmin.Checked, _addPause.Checked);
    }

    private void UpdateNotes()
    {
        _pauseWarning.Visible = _addPause.Checked;
        if (_selfElevates)
            _selfElevationNote.ShowWarning(Service.BatchScript.SelfElevationMessage);
        else
            _selfElevationNote.Clear();
        if (_runAsAdmin.Checked)
            _adminNote.ShowWarning("Runs in its own console window after a UAC prompt; its output is not shown in the log.");
        else
            _adminNote.Clear();
    }
}
