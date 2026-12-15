# User guide

## The main window

![Main window](images/main-dark.png)

| Area | What it does |
|---|---|
| **Sidebar** (left) | Your batch files, sorted by name. The buttons above the list are **New file**, **Upload** and **App settings**. A shield icon marks files that run as administrator. |
| **Main view** (right) | The selected file. The toolbar has **Run**, **Delete**, **Edit**, **Analytics** and **File settings**. |
| **Log** (bottom) | The latest 200 log lines from all files, newest first. Times are in UTC (`2026-12-15T18:00:31Z`), warnings are orange and errors are red. Right-click a line, or press Ctrl+C, to copy it. |

The ⓘ button next to the title opens **About** (version, release date, links).

## Adding files

### New file (Ctrl+N)

![New file dialog](images/new-file-dialog.png)

Enter a name and the script. The line under the content shows whether the file is valid; **Save** stays disabled until it is. Tick **Run as administrator** if the script needs it.

### Upload (Ctrl+U)

Choose one or more `.bat` or `.cmd` files.
- **One file:** the preview shows its content, and you can change the name before uploading.
- **Several files:** the preview lists each file with ✓ or ✗ and the reason. Valid files are uploaded and invalid ones are skipped (each skip is written to the log).

Files are read as UTF-8 when possible, otherwise in the console code page that older batch files use, so characters such as umlauts survive. The folder a file came from is kept as **Imported from**.

### Rules for a valid file

| Rule | Message |
|---|---|
| A name is required (at most 100 characters) | Enter a filename. |
| Names are unique (not case-sensitive) | A file named "…" already exists. |
| The script isn't empty | The file has no content. |
| No `pause` command | File is not valid. Remove the "pause" command … |

`pause` waits for a keypress, which would block a run that has no window. Instead, switch on **Add "pause" at the end of file** in the file settings. Comments (`rem pause`, `:: pause`) and text such as `echo paused` are allowed.

## Editing

Press **Edit** (pencil, Ctrl+E). The sidebar and the other actions are locked until you finish.
- **Save** (floppy disk, Ctrl+S) saves the text and sets *Last modified on*. The `pause` rule applies here too.
- **Discard** (✕, Esc) restores the saved text.

## Running

Press **Run** (▶, F5). While a file runs, its Run button shows an hourglass. You can keep working and switch files; several files can run at the same time.

| Mode | When | What you see |
|---|---|---|
| **Captured** | Default | No window. Each output line goes to the log (errors as warnings). |
| **Console window** | "Add pause at the end of file" is on, or the script has `pause` | A console window opens. The run ends when you close it or press a key at the pause. |
| **Administrator** | "Run as administrator" is on | A UAC prompt, then a console window. Only start, end and exit code are logged, because Windows doesn't let the app read output from an elevated window. Declining the prompt is logged as a cancelled run. |

Every completed run is recorded with its start, end and exit code. A non-zero exit code is logged as a warning.

If you close the app while a file runs, it asks first and then stops the run.

## Analytics (Ctrl+H)

![Analytics view](images/analytics-dark.png)

Shows the total runs, the average run time and the last run of the selected file, and below them this file's log lines. Press the button again to return to the editor.

## File settings (Ctrl+I)

![File settings](images/file-settings-light.png)

- **General information:** name, created on, last modified on, imported from.
- **Run as administrator** and **Add "pause" at the end of file:** changes are saved as soon as you tick a box.

## App settings (Ctrl+,)

![App settings dialog](images/app-settings-dialog.png)

- **Stats:** total files, total runs, average run time, most-run file.
- **Database:** file name, creation date, type, and a link that opens the data folder.
- **Appearance:** dark or light theme, applied straight away and remembered.

## Keyboard shortcuts

| Key | Action |
|---|---|
| F5 | Run the selected file (also works inside the editor) |
| Ctrl+E | Edit |
| Ctrl+S | Save (while editing) |
| Esc | Discard changes (while editing), close a dialog |
| Ctrl+H | Analytics and logs |
| Ctrl+I | File settings |
| Ctrl+N | New file |
| Ctrl+U | Upload files |
| Ctrl+, | App settings |
| Del | Delete the selected file (asks first) |

## Deleting a file

**Delete** (trash can, Del) asks for confirmation. It removes the file and its run history; its log lines stay, without the file link.

## Where your data is stored

| What | Where |
|---|---|
| Database | `%LOCALAPPDATA%\BatchFileExecutor\BatchExecutor.db` |
| Log files | `%LOCALAPPDATA%\BatchFileExecutor\logs\AppLog.<date>.txt` (max 1 MB each, 4 archives) |
| Settings | `%LOCALAPPDATA%\BatchFileExecutor\settings.json` |
| Editor cache | `%LOCALAPPDATA%\BatchFileExecutor\WebView2\` |

To back up your files, copy `BatchExecutor.db` while the app is closed.

To keep the data somewhere else, for example for a portable copy on a USB stick, set the environment variable `BATCH_EXECUTOR_DATA` to a folder before starting the app:

```powershell
$env:BATCH_EXECUTOR_DATA = "D:\BatchExecutorData"; .\Batch.File.Executor.exe
```

Databases from versions before 2026.12 (`batchfileexecutor.db` next to the exe) are not read.
