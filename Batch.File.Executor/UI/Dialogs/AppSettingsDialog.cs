using System.Diagnostics;
using Batch.File.Executor.Service;

namespace Batch.File.Executor.UI.Dialogs;

/// <summary>Mockup: Dialog - App settings (Stats, Database), plus the light/dark theme switch.</summary>
public sealed class AppSettingsDialog : DialogForm
{
    public AppSettingsDialog() : base("Settings", new Size(520, 520))
    {
        var stats = new StatsService().GetAppStats();
        var db = StatsService.GetDatabaseInfo();

        var grid = new InfoGrid(labelWidth: 190);
        grid.AddHeading("Stats");
        grid.AddRow("Total files", stats.TotalFiles.ToString("N0"));
        grid.AddRow("Total executions", stats.TotalExecutions.ToString("N0"));
        grid.AddRow("Avg. execution time", Format.Duration(stats.AverageMilliseconds));
        grid.AddRow("Most executed file", stats.MostExecutedFile ?? "–");

        grid.AddHeading("Database");
        grid.AddRow("Name", db.Name);
        grid.AddRow("Created on", Format.DateTime(db.CreatedOnUtc));
        grid.AddRow("DB type", db.Type);
        var folder = new LinkLabel { Text = "Open data folder", AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        folder.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(AppPaths.DataDirectory) { UseShellExecute = true });
        grid.AddControl(folder);

        grid.AddHeading("Appearance");
        var themes = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        var dark = new RadioButton { Text = "Dark", AutoSize = true, Checked = ThemeManager.Current.Theme == AppTheme.Dark };
        var light = new RadioButton { Text = "Light", AutoSize = true, Checked = ThemeManager.Current.Theme == AppTheme.Light, Margin = new Padding(24, 3, 3, 3) };
        dark.CheckedChanged += (_, _) => { if (dark.Checked) ThemeManager.Set(AppTheme.Dark); };
        light.CheckedChanged += (_, _) => { if (light.Checked) ThemeManager.Set(AppTheme.Light); };
        themes.Controls.Add(dark);
        themes.Controls.Add(light);
        grid.AddControl(themes);

        Content.Controls.Add(grid);
        var close = new DialogButton("Close", primary: true) { DialogResult = DialogResult.OK };
        AddFooterButtons(close);
        AcceptButton = close;
        CancelButton = close;
    }
}
