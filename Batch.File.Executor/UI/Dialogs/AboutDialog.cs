using System.Diagnostics;
using FontAwesome.Sharp;

namespace Batch.File.Executor.UI.Dialogs;

/// <summary>Mockup: Page - About.</summary>
public sealed class AboutDialog : DialogForm
{
    public const string RepositoryUrl = "https://github.com/santhosh2r2/batch-file-executor";
    public const string VideoUrl = "https://santhosh2r2.github.io/youtube/projects/batch-executor/01-introduction/";

    public AboutDialog() : base("About", new Size(500, 470))
    {
        var grid = new InfoGrid(labelWidth: 150);
        grid.AddRow("Version", AppInfo.Version);
        grid.AddRow("Release date", Format.DateTime(AppInfo.ReleaseDateUtc));
        grid.AddRow("Author", AppInfo.Author);

        var video = new ToolButton(IconChar.Youtube, "Open the project page", TextRole.Danger, size: 30) { Margin = new Padding(150, 4, 0, 4) };
        video.Click += (_, _) => Open(VideoUrl);
        grid.AddControl(video);

        grid.AddHeading("Disclaimer");
        var box = new RoundedPanel { Height = 150, Dock = DockStyle.Top, Margin = new Padding(0, 4, 0, 0), Padding = new Padding(16, 12, 16, 12) };
        box.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "The main purpose of this project is to make the execution of batch files easier. " +
                   "It was born out of the need to store batch files in one location.\n\n" +
                   "The source code of this project can be found on GitHub.",
        });
        var link = new LinkLabel { Text = "Source code on GitHub", AutoSize = true, Dock = DockStyle.Bottom };
        link.LinkClicked += (_, _) => Open(RepositoryUrl);
        box.Controls.Add(link);
        grid.AddControl(box);
        box.Width = 440;

        Content.Controls.Add(grid);
        var close = new DialogButton("Close", primary: true) { DialogResult = DialogResult.OK };
        AddFooterButtons(close);
        AcceptButton = close;
        CancelButton = close;
    }

    private static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
