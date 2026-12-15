# Architecture

## Projects

```
Batch.File.Executor.sln
├── Batch.File.Executor.Core   net8.0          data, services (no UI)
├── Batch.File.Executor        net8.0-windows  WinForms app (UI only)
└── Unit.Tests                 net8.0          xUnit tests against Core
```

```mermaid
flowchart LR
    App[Batch.File.Executor<br/>WinForms UI] --> Core[Batch.File.Executor.Core]
    Tests[Unit.Tests] --> Core
    Core --> EF[EF Core 8 + SQLite]
    Core --> NLog[NLog 5]
    App --> WebView2[WebView2 + Monaco]
```

The rule is that everything testable lives in **Core**. The app project only builds the screens and calls Core services, so `Unit.Tests` can target plain `net8.0` and run without a UI.

## Core

| Class | Responsibility |
|---|---|
| `AppPaths` | Absolute paths: the exe folder (`editor.html`, `Lib\`) and the per-user data folder (database, logs, settings). `UseDataDirectory` redirects the data folder (tests, `BATCH_EXECUTOR_DATA`). |
| `Models/Datamodel.cs` | Entities `BatchFile`, `ExecutionLog`, `Log`, the display helper `LogItem`, and `BatchFileExecutorContext` (EF Core). See [Database](database.md). |
| `BatchFileStore` | All reads and writes of files and logs. Each call uses its own short-lived `DbContext` and returns detached objects. |
| `ExecutionService` | Runs a file (see [How a run works](#how-a-run-works)) and records it. Also deletes stale temp scripts on startup. |
| `BatchScript` | Prepares the script text (CRLF line endings, optional trailing `pause`), detects `pause`, reads uploaded files (UTF-8 or console code page). |
| `BatchFileValidator` | Name and content rules used by the dialogs and the editor. |
| `StatsService` | Per-file and app-wide statistics, database info. |
| `AppLogger` | Writes log lines with an optional file id. `Configure()` sets up NLog in code (database and file targets). Raises `MessageWritten` so the UI can refresh. |
| `AppSettings` | `settings.json` (theme). |

## How a run works

```mermaid
sequenceDiagram
    participant UI as MainView
    participant ES as ExecutionService
    participant cmd as cmd.exe
    participant DB as SQLite
    UI->>ES: RunAsync(file, token)
    ES->>DB: Log "Execution started"
    ES->>ES: write %TEMP%\bfe_<guid>.bat (console code page, CRLF)
    alt Captured
        ES->>cmd: cmd /d /c script (hidden, stdout/stderr redirected)
        cmd-->>ES: each line → Log (INFO / WARN)
    else Console window / Administrator
        ES->>cmd: ShellExecute script (visible; verb "runas" for admin)
    end
    cmd-->>ES: exit code
    ES->>ES: delete temp script
    ES->>DB: ExecutionLog (start, end, exit code), BatchFile.last_executed_at
    ES->>DB: Log "Execution finished (exit code, ms)"
    ES-->>UI: ExecutionResult
```

- The mode comes from the file: `run_as_admin` → Elevated, otherwise `add_pause_at_end` or a `pause` in the script → Interactive, otherwise Captured.
- Runs are fully asynchronous, and the UI thread never waits on the process. Cancelling (closing the app during a run) kills the process tree.
- Cancelled and failed runs are logged but not recorded in `ExecutionLog`.
- The script is written in the OEM console code page because cmd.exe parses `.bat` files in that code page; output is decoded the same way.

## App (UI)

All forms are built in code under `UI/`; there are no designer files.

| File | Content |
|---|---|
| `Theme.cs` | `Palette` (dark and light colour roles), `ThemeManager` (current theme, fonts, applies colours to a control tree), `TextRole` for coloured labels. |
| `BorderlessForm.cs` | Base for every window: own title bar, rounded outline (native on Windows 11), drag, edge resize, maximise to the working area, Esc closes dialogs. |
| `Controls.cs` | `RoundedPanel`, `ToolButton` (FontAwesome icons), `DialogButton`, `StatusLine` (✓/⊗/⚠ message), `StatCard`, `InfoGrid`, formatting helpers. |
| `MainForm.cs` | Layout (sidebar, main view, log), file list, shortcuts, upload/new/delete, debounced log refresh. |
| `Views/MainView.cs` | Header toolbar and the switch between editor, analytics and file settings; edit/save; tracks running files. |
| `Views/EditorView.cs` | Hosts `editor.html` (Monaco) in WebView2; content, read-only and theme are set through small JS functions. |
| `Views/AnalyticsView.cs`, `FileSettingsView.cs`, `LogViewer.cs` | The two views and the owner-drawn log list. |
| `Dialogs/` | `NewFileDialog`, `UploadDialog`, `AboutDialog`, `AppSettingsDialog`, `ConfirmDialog` on a shared `DialogForm`. |

### Theming

Every control gets its colours from `ThemeManager.Apply`. Custom controls implement `IThemed`, and labels pick a colour role via `Tag = TextRole.X`. Switching the theme raises `ThemeManager.Changed`, and every open window re-applies its colours. Monaco switches between `vs-dark` and `vs`.

### Editor bridge

Keys pressed inside WebView2 never reach WinForms. So `editor.html` registers Monaco commands for Ctrl+S, Esc and F5 and posts `save` / `cancel` / `run` to the app (`EditorView.CommandReceived`). Browser shortcuts (F5 reload, Ctrl+P) are switched off. Calls made before Monaco has loaded are queued in the page.

### Live log

Script output is logged on background threads. `AppLogger.MessageWritten` → `MainForm` restarts a 150 ms timer on the UI thread, which then reloads the log list and the analytics view once per burst instead of once per line.
