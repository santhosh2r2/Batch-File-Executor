using Batch.File.Executor.Models;
using Batch.File.Executor.Service;

namespace Unit.Tests;

public class Test_BatchScript
{
    [Theory]
    [InlineData("pause")]
    [InlineData("PAUSE")]
    [InlineData("@pause")]
    [InlineData("@echo off\necho hi\npause")]
    [InlineData("  pause >nul")]
    [InlineData("echo done & pause")]
    [InlineData("echo done && pause")]
    [InlineData("if errorlevel 1 pause")]
    [InlineData("if exist x (pause)")]
    [InlineData("for %%f in (a b) do pause")]
    public void DetectsPauseCommand(string text) => Assert.True(BatchScript.ContainsPause(text));

    [Theory]
    [InlineData("echo paused")]
    [InlineData("echo pause")]
    [InlineData("rem pause here")]
    [InlineData(":: pause")]
    [InlineData("set pausetime=5")]
    [InlineData("call pauser.bat")]
    [InlineData("")]
    public void IgnoresTextThatIsNotAPause(string text) => Assert.False(BatchScript.ContainsPause(text));

    [Fact]
    public void PrepareNormalisesLineEndingsToCrLf()
    {
        var script = BatchScript.Prepare(new BatchFile { text = "@echo off\necho a\r\necho b\r" });

        Assert.Equal("@echo off\r\necho a\r\necho b\r\n", script);
    }

    [Fact]
    public void PrepareAppendsPauseWhenSet()
    {
        var script = BatchScript.Prepare(new BatchFile { text = "echo a\n\n", add_pause_at_end = true });

        Assert.Equal("echo a\r\npause\r\n", script);
    }

    [Theory]
    [InlineData(false, false, "echo a", ExecutionMode.Captured)]
    [InlineData(false, true, "echo a", ExecutionMode.Interactive)]
    [InlineData(false, false, "pause", ExecutionMode.Interactive)]
    [InlineData(true, false, "echo a", ExecutionMode.Elevated)]
    [InlineData(true, true, "echo a", ExecutionMode.Elevated)]
    public void ChoosesExecutionMode(bool admin, bool addPause, string text, ExecutionMode expected)
    {
        var file = new BatchFile { run_as_admin = admin, add_pause_at_end = addPause, text = text };

        Assert.Equal(expected, ExecutionService.GetMode(file));
    }
}

public class Test_BatchFileValidator
{
    private static readonly string[] Existing = ["Batch file 1", "Open hosts"];

    [Fact]
    public void ValidFile() =>
        Assert.True(BatchFileValidator.Validate("Batch file 3", "@echo off\necho hi", Existing).IsValid);

    [Theory]
    [InlineData("", "echo hi", "Enter a filename.")]
    [InlineData("   ", "echo hi", "Enter a filename.")]
    [InlineData("batch FILE 1", "echo hi", "already exists")]
    [InlineData("New", "", "no content")]
    [InlineData("New", "@echo off\npause", "Remove the \"pause\" command")]
    public void InvalidFile(string name, string content, string expectedMessagePart)
    {
        var result = BatchFileValidator.Validate(name, content, Existing);

        Assert.False(result.IsValid);
        Assert.Contains(expectedMessagePart, result.Message);
    }

    [Fact]
    public void NameTooLong() =>
        Assert.False(BatchFileValidator.ValidateName(new string('x', 101), Existing).IsValid);

    [Fact]
    public void RenamingToOwnNameIsAllowed() =>
        Assert.True(BatchFileValidator.ValidateName("Open hosts", Existing, currentName: "Open hosts").IsValid);
}

public class Test_BatchScriptReadFile : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"bfe_read_{Guid.NewGuid():N}.bat");

    public void Dispose() => System.IO.File.Delete(_path);

    [Fact]
    public void ReadsUtf8WithBom()
    {
        System.IO.File.WriteAllText(_path, "echo Grüße", new System.Text.UTF8Encoding(true));
        Assert.Equal("echo Grüße", BatchScript.ReadFile(_path));
    }

    [Fact]
    public void ReadsUtf8WithoutBom()
    {
        System.IO.File.WriteAllText(_path, "echo Grüße", new System.Text.UTF8Encoding(false));
        Assert.Equal("echo Grüße", BatchScript.ReadFile(_path));
    }

    [Fact]
    public void FallsBackToConsoleCodePage()
    {
        System.IO.File.WriteAllBytes(_path, BatchScript.ConsoleEncoding.GetBytes("echo Grüße"));
        Assert.Equal("echo Grüße", BatchScript.ReadFile(_path));
    }
}

public class Test_SelfElevation
{
    [Theory]
    [InlineData("powershell -Command \"Start-Process -Verb RunAs -FilePath '%0' -ArgumentList 'am_admin'\"")]
    [InlineData("if not \"%1\"==\"am_admin\" (\n    powershell -Command \"Start-Process -Verb RunAs -FilePath '%0'\"\n    exit /b\n)")]
    [InlineData("powershell start-process cmd -verb 'runas'")]
    [InlineData("runas /user:Administrator \"%0\"")]
    [InlineData("@runas.exe /user:admin cmd")]
    public void DetectsSelfElevation(string text) => Assert.True(BatchScript.RestartsItselfElevated(text));

    [Theory]
    [InlineData("echo hello")]
    [InlineData("rem powershell Start-Process -Verb RunAs")]
    [InlineData(":: runas /user:admin")]
    [InlineData("echo The runas_log file")]
    [InlineData("start notepad")]
    public void IgnoresOtherScripts(string text) => Assert.False(BatchScript.RestartsItselfElevated(text));
}
