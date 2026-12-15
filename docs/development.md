# Development

## Requirements

- Windows 10/11 with the **.NET 8 SDK**. The app targets `net8.0-windows`, and the tests run `cmd.exe`.
- Microsoft Edge **WebView2 Runtime**, for the editor.
- Visual Studio 2022, Rider or VS Code. The UI is written in code, so no WinForms designer is needed.

## Build and run

```powershell
dotnet build Batch.File.Executor.sln
dotnet run --project Batch.File.Executor
```

To try things without touching your real data, point the app at a scratch folder:

```powershell
$env:BATCH_EXECUTOR_DATA = "$env:TEMP\bfe-dev"; dotnet run --project Batch.File.Executor
```

## Test

```powershell
dotnet test Unit.Tests
```

- About 70 xUnit tests against `Batch.File.Executor.Core`, around 87% line coverage.
- Database tests use SQLite in memory, so foreign keys, cascades and the unique index really apply.
- Execution tests run real scripts through `cmd.exe` in captured mode (no windows, no prompts) and check output, exit code, the `ExecutionLog` row and temp-file cleanup.
- Tests that change the static `AppPaths` or the NLog configuration use `TempDataFolder` and the `AppPaths` collection. They run one after another, each against its own temp folder, and never touch your real data.

## Publish

```powershell
dotnet publish Batch.File.Executor -c Release -r win-x64 -o publish
```

| File | |
|---|---|
| `Batch.File.Executor.exe` | Self-contained single file (~75 MB, compressed). Includes .NET, the SQLite and WebView2 native libraries, and symbols. |
| `editor.html`, `Lib\` | Monaco editor, loaded by WebView2 from disk. These are deliberately kept out of the bundle (`ExcludeFromSingleFile`), because WebView2 can't load files from inside the exe. |

Ship the whole folder.

## CI on GitHub Actions

`.github/workflows/release.yml`:

| Event | What runs |
|---|---|
| Pull request to `main` | Build (`-warnaserror`), test, package. The zip is kept as a run artifact with a preview version such as `2026.12-1-pr3`. |
| Merge / push to `main` | The same, then a [release](#releases) |
| Manual run (Actions → *Build and release* → *Run workflow*) | The same as a merge, for the selected branch |

## Releases

Every merge into `main` is released automatically. There's nothing to bump by hand.

- **Version:** `YYYY.MM-N` in UTC. `N` counts up within the month and starts again at 1 the next month: `2026.12-1`, `2026.12-2`, `2027.01-1`.
- The workflow finds the highest `YYYY.MM-N` tag of the current month, adds 1, and builds that version into the exe: `InformationalVersion` = `2026.12-2` (title bar and About), `Version` = `2026.12.2`.
- It creates the git tag on the merge commit and a GitHub release named *Batch File Executor 2026.12-2*. The release has the files `BatchFileExecutor-2026.12-2-win-x64.zip` and `….zip.sha256`, and its notes list the PRs merged since the previous release.
- Releases are queued one after another, so two merges never get the same number.
- Re-running the workflow for a commit that already has a version keeps that version and replaces the release files.

Checking a download:

```powershell
(Get-FileHash .\BatchFileExecutor-2026.12-2-win-x64.zip -Algorithm SHA256).Hash.ToLower()   # compare with the .sha256 file
```

## CI pipeline (GitLab)

`.gitlab-ci.yml` runs on a **Windows** runner tagged `windows` (self-hosted shell executor with PowerShell). For GitLab.com hosted runners, change the tag to `saas-windows-medium-amd64`.

| Job | Stage | Does |
|---|---|---|
| `build` | build | `dotnet build -warnaserror` (Release) |
| `test` | test | `dotnet test` with a JUnit report and Cobertura coverage, both shown in merge requests |
| `publish` | publish | On the default branch and on tags: `dotnet publish`, checks that `editor.html` and Monaco are in the output, and keeps `publish/` as an artifact for 3 months |

NuGet packages are cached per `.csproj` hash.

## Version in local builds

`Batch.File.Executor.csproj` holds a default version for local and GitLab builds; the GitHub workflow overrides it for releases:

```xml
<Version>2026.12.1</Version>
<InformationalVersion>2026.12-1</InformationalVersion>
```

The release date in About is the build time (assembly metadata `ReleaseDate`).

## Conventions

- **Core vs. app:** logic and anything testable goes in Core; the app only builds UI and calls services.
- **Paths:** always go through `AppPaths`, never the current directory.
- **Dates:** stored in UTC; convert to local time only for display (`Format.DateTime`, `Format.Date`).
- **Colours:** use `Palette` roles or `TextRole`, never hard-coded colours, so both themes keep working.
- **Logging:** use `AppLogger.Write(level, batchFileId, message)`, with `null` for app-level messages. Don't pass the id of a deleted file: the foreign key rejects it.

## Known limitations

- Runs as administrator: output isn't captured (a Windows limitation for elevated processes started by a non-elevated app).
- The log list's native scroll bar stays light in the dark theme; text boxes follow the theme.
- `BatchFile.comment` exists in the schema but isn't shown in the UI yet.
- NLog 5.3.3 pulls in an outdated SQLite driver through `NLog.Database`; upgrade NLog before release.
