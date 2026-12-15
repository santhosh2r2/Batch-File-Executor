using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Batch.File.Executor.Models;

namespace Batch.File.Executor.Service;

/// <summary>Turns a stored batch file into the script that cmd.exe actually runs.</summary>
public static partial class BatchScript
{
    static BatchScript()
    {
        // Makes the OEM code pages (437, 850, ...) available on .NET.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>
    /// cmd.exe reads .bat files and writes its output in the console (OEM) code page,
    /// so the script is written and its output read in that code page.
    /// Then paths such as C:\Users\Müller work as they do in a .bat saved by hand.
    /// </summary>
    public static Encoding ConsoleEncoding =>
        Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);

    /// <summary>
    /// The text to run: line endings normalised to CRLF (cmd mis-parses labels and
    /// GOTO in LF-only files) and, if set, a trailing "pause".
    /// </summary>
    public static string Prepare(BatchFile file)
    {
        var text = NormalizeLineEndings(file.text).TrimEnd('\r', '\n');
        if (file.add_pause_at_end)
        {
            text += "\r\npause";
        }
        return text + "\r\n";
    }

    public static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");

    /// <summary>
    /// True when the script runs the PAUSE command itself, which needs a console window
    /// to continue. Ignores comments and text such as "echo paused".
    /// </summary>
    public static bool ContainsPause(string text)
    {
        foreach (var rawLine in NormalizeLineEndings(text).Split("\r\n"))
        {
            var line = rawLine.Trim().TrimStart('@').Trim();
            if (line.Length == 0 || line.StartsWith("::") || RemLine().IsMatch(line))
            {
                continue;
            }

            foreach (var segment in CommandSeparator().Split(line))
            {
                var command = segment.Trim().TrimStart('@').Trim();
                if (PauseCommand().IsMatch(command) || PauseAfterKeyword().IsMatch(command))
                {
                    return true;
                }
            }
        }
        return false;
    }

    [GeneratedRegex(@"^rem(\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex RemLine();

    // &, &&, ||, | and parentheses start a new command.
    [GeneratedRegex(@"&&|\|\||[&|()]")]
    private static partial Regex CommandSeparator();

    [GeneratedRegex(@"^pause(\s|>|$)", RegexOptions.IgnoreCase)]
    private static partial Regex PauseCommand();

    // "if errorlevel 1 pause", "for ... do pause", "else pause", and "do pause" after "for ... (list)"
    [GeneratedRegex(@"^(if\s.*?\s|for\s.*?\sdo\s+|do\s+|else\s+)pause(\s|>|$)", RegexOptions.IgnoreCase)]
    private static partial Regex PauseAfterKeyword();
}
