# Batch File Executor

A Windows app to keep all your batch files in one place, and to edit, run and track them.

![Main window, dark theme](docs/images/main-dark.png)

## Features

- **One place for your scripts:** create batch files in the app, or upload existing `.bat` / `.cmd` files (several at once). Everything is stored in a local SQLite database.
- **Editor with syntax highlighting:** a built-in Monaco editor (the editor of VS Code), read-only until you choose Edit.
- **Run with one key:** press F5. Output and errors appear live in the log. Files can also run in a console window or as administrator.
- **Analytics:** total runs, average run time and last run for each file, plus app-wide stats.
- **Checks before saving:** names must be unique, and `pause` commands are flagged (there is a per-file "Add pause at the end of file" option instead).
- **Light and dark theme**, plus keyboard shortcuts for every action.

| Analytics | File settings (light theme) |
|---|---|
| ![Analytics view](docs/images/analytics-dark.png) | ![File settings, light theme](docs/images/file-settings-light.png) |

| New file | App settings |
|---|---|
| ![New file dialog](docs/images/new-file-dialog.png) | ![App settings dialog](docs/images/app-settings-dialog.png) |

## Getting started

**Requirements:** Windows 10 or 11 (64-bit) with the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), which Windows 10/11 usually include. You don't need to install .NET; the exe includes it.

1. Download `BatchFileExecutor-<version>-win-x64.zip` from the [latest release](https://github.com/santhosh2r2/Batch-File-Executor/releases/latest), or [build it yourself](docs/development.md#publish).
2. Extract the zip and keep the folder together: `Batch.File.Executor.exe` loads the editor from `editor.html` and `Lib\` next to it.
3. Start `Batch.File.Executor.exe`, then add a file with **New file** (Ctrl+N) or **Upload** (Ctrl+U).

Every merged pull request is released automatically as version `YYYY.MM-N`, for example `2026.12-1`; see [Releases](docs/development.md#releases).

Your data is stored in `%LOCALAPPDATA%\BatchFileExecutor`, separately from the exe, so replacing the exe with a newer version keeps your files.

## Documentation

| Guide | For |
|---|---|
| [User guide](docs/user-guide.md) | Working with files, run modes, analytics, settings, shortcuts, where data is stored |
| [Architecture](docs/architecture.md) | Projects, main classes, how a run works, UI structure |
| [Database](docs/database.md) | Tables, relationships, delete rules, logging into the database |
| [Development](docs/development.md) | Build, test, publish, CI pipeline, releasing a version |

Background, design mockups and the build series: [project page](https://santhosh2r2.github.io/youtube/projects/batch-executor/01-introduction/).

## Quick build

```powershell
dotnet build Batch.File.Executor.sln
dotnet test Unit.Tests
dotnet publish Batch.File.Executor -c Release -r win-x64 -o publish
```

Requires the .NET 8 SDK on Windows. Details: [Development](docs/development.md).

## License

[MIT](LICENSE.txt) © Santhosh Balaji Ramesh
