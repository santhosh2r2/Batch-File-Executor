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

    /// <summary>
    /// Reads a .bat file from disk: UTF-8 (with or without BOM) when the bytes are valid UTF-8,
    /// otherwise the console code page that Notepad-era and cmd-written batch files use.
    /// </summary>
    public static string ReadFile(string path)
    {
        var bytes = System.IO.File.ReadAllBytes(path);
        var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        try
        {
            var text = strictUtf8.GetString(bytes);
            return text.Length > 0 && text[0] == '\uFEFF' ? text[1..] : text;
        }
        catch (DecoderFallbackException)
        {
            return ConsoleEncoding.GetString(bytes);
        }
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

    public const string SelfElevationMessage =
        "This script restarts itself as administrator. The app only sees the first part, which ends at once, " +
        "so the restarted part runs untracked and its \"pause\" is not added. Remove that block and switch on " +
        "\"Run as administrator\" in the file settings instead.";

    /// <summary>
    /// True when the script relaunches itself elevated, e.g.
    /// <c>powershell Start-Process -Verb RunAs -FilePath '%0'</c> or <c>runas ... %0</c>.
    /// Comment lines are ignored.
    /// </summary>
    public static bool RestartsItselfElevated(string text)
    {
        foreach (var rawLine in NormalizeLineEndings(text).Split("\r\n"))
        {
            var line = rawLine.Trim().TrimStart('@').Trim();
            if (line.Length == 0 || line.StartsWith("::") || RemLine().IsMatch(line)) continue;
            if (SelfElevation().IsMatch(line)) return true;
        }
        return false;
    }

    // "-Verb RunAs" (PowerShell Start-Process) or the runas.exe command.
    [GeneratedRegex(@"-verb\s+['""]?runas\b|(^|[\s&|(])runas(\.exe)?\s", RegexOptions.IgnoreCase)]
    private static partial Regex SelfElevation();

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
