# Batch.File.Executor

- Install the nuget-packages
- Run the start project
- Make sure you have `X:\` disk to publish using pipeline

## Projects

- `Batch.File.Executor` – WinForms app (UI, Monaco editor, controllers)
- `Batch.File.Executor.Core` – data model, `BatchFileExecutorContext`, logging (`AppLogger`), paths (`AppPaths`)
- `Unit.Tests` – xUnit tests against `Batch.File.Executor.Core`

## Data location

The database and log files are stored per user, independent of the folder the exe is started from:

- Database: `%LOCALAPPDATA%\BatchFileExecutor\BatchExecutor.db` (created on first start)
- Logs: `%LOCALAPPDATA%\BatchFileExecutor\logs\AppLog.<date>.txt`

Logging is configured in code (`AppLogger.Configure`); there is no `NLog.config` file.
Databases from older versions (`batchfileexecutor.db` next to the exe) are not read.
