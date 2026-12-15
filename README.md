# Batch.File.Executor

Windows app for storing, editing and running batch files (.NET 8, WinForms, SQLite, Monaco editor).

## Build, test, publish

Requires Windows, the .NET 8 SDK and the Microsoft Edge WebView2 Runtime (included in Windows 10/11).

```powershell
dotnet build Batch.File.Executor.sln
dotnet test Unit.Tests
dotnet publish Batch.File.Executor -c Release -r win-x64 -o publish
```

`publish\` then holds `Batch.File.Executor.exe` (self-contained single file), `editor.html` and `Lib\` (Monaco).
Copy the whole folder; the exe loads the editor from the files next to it.

The GitLab pipeline (`.gitlab-ci.yml`) runs the same steps on a Windows runner tagged `windows`:
build (warnings as errors), test (JUnit report and coverage in the merge request) and, on the default
branch and on tags, publish as a downloadable artifact.

## Projects

- `Batch.File.Executor` – WinForms app. The UI is built in code under `UI/` (no designer files):
  `MainForm`, `Views/` (main view, editor, analytics, file settings, log viewer), `Dialogs/`,
  `Theme.cs` (dark/light palettes), `BorderlessForm.cs` (shared window frame)
- `Batch.File.Executor.Core` – data model, `BatchFileExecutorContext`, logging (`AppLogger`), paths (`AppPaths`),
  `ExecutionService`, `BatchFileStore`, `StatsService`, `BatchFileValidator`, `AppSettings`
- `Unit.Tests` – xUnit tests against `Batch.File.Executor.Core`

## Data location

The database and log files are stored per user, independent of the folder the exe is started from:

- Database: `%LOCALAPPDATA%\BatchFileExecutor\BatchExecutor.db` (created on first start)
- Logs: `%LOCALAPPDATA%\BatchFileExecutor\logs\AppLog.<date>.txt`

- Settings (theme): `%LOCALAPPDATA%\BatchFileExecutor\settings.json`

Set the environment variable `BATCH_EXECUTOR_DATA` to a folder to keep all of this somewhere else
(for testing, or a portable copy).

Logging is configured in code (`AppLogger.Configure`); there is no `NLog.config` file.
Databases from older versions (`batchfileexecutor.db` next to the exe) are not read.

## Running batch files

| Mode | When | Output |
|---|---|---|
| Captured | default | hidden window; stdout/stderr lines go to the log |
| Console window | "Add pause at the end of file" is on, or the script itself contains `pause` | visible window; close it to finish |
| Administrator | "Run as administrator" is on | UAC prompt, visible window; only start, end and exit code are logged |

Every run is recorded in `ExecutionLog` (start, end, exit code) and shown in the analytics view.

## Keyboard shortcuts

| Key | Action |
|---|---|
| F5 | Run the selected file |
| Ctrl+E / Ctrl+S / Esc | Edit / save / discard changes |
| Ctrl+H | Analytics and logs of the file |
| Ctrl+I | File settings |
| Ctrl+N / Ctrl+U | New file / upload files |
| Ctrl+, | App settings (stats, database, theme) |
| Del | Delete the selected file (asks first) |
