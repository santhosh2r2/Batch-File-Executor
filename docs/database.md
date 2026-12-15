# Database

SQLite file `BatchExecutor.db` in the data folder (`%LOCALAPPDATA%\BatchFileExecutor` by default). EF Core creates the schema on first start (`BatchFileExecutorContext.EnsureDatabase`). There are no migrations: the schema is version 2, and databases from version 1 (`batchfileexecutor.db`) are not read.

## Diagram

```mermaid
erDiagram
    BatchFile ||--o{ ExecutionLog : "runs (cascade delete)"
    BatchFile |o--o{ Log : "log lines (set null on delete)"

    BatchFile {
        INTEGER Id PK
        TEXT display_name "unique"
        TEXT created_at
        TEXT last_modified_at "nullable"
        TEXT text
        TEXT last_executed_at "nullable"
        TEXT comment "nullable"
        INTEGER run_as_admin
        INTEGER add_pause_at_end
        TEXT imported_from "nullable"
    }
    ExecutionLog {
        INTEGER Id PK
        TEXT time_start
        TEXT time_end
        INTEGER exit_code "nullable"
        INTEGER BatchFileId FK
    }
    Log {
        INTEGER Id PK
        TEXT LogDate
        TEXT Level
        TEXT Message
        INTEGER BatchFileId FK "nullable"
    }
```

## Tables

### BatchFile

| Column | Type | Notes |
|---|---|---|
| `Id` | int, PK | |
| `display_name` | text | Unique index `IX_BatchFile_display_name`. The app also checks it case-insensitively. |
| `created_at` | datetime (UTC) | |
| `last_modified_at` | datetime (UTC), null | Set when the text or settings change |
| `text` | text | The script as entered (line endings are normalised only when it runs) |
| `last_executed_at` | datetime (UTC), null | End of the last completed run |
| `comment` | text, null | Not used by the UI yet |
| `run_as_admin` | bool | Run with UAC elevation |
| `add_pause_at_end` | bool | Append `pause` and run in a console window |
| `imported_from` | text, null | Source folder of an uploaded file; null for files created in the app |

### ExecutionLog

One row per completed run.

| Column | Type | Notes |
|---|---|---|
| `Id` | int, PK | |
| `time_start`, `time_end` | datetime (UTC) | Run time = `time_end - time_start` |
| `exit_code` | int, null | Null when the process gave none |
| `BatchFileId` | int, FK → BatchFile | **ON DELETE CASCADE:** the history goes with the file |

### Log

Everything the app logs, at Info level and above.

| Column | Type | Notes |
|---|---|---|
| `Id` | int, PK | Insert order; the log viewer sorts by it, newest first |
| `LogDate` | datetime (UTC) | Written by NLog as `yyyy-MM-dd HH:mm:ss.fffffff` |
| `Level` | text | `INFO`, `WARN`, `ERROR`, … |
| `Message` | text | |
| `BatchFileId` | int, null, FK → BatchFile | Null for app-level lines (start, exit, skipped uploads). **ON DELETE SET NULL:** the lines stay after the file is deleted |

## Who writes what

| Writer | Table | How |
|---|---|---|
| `BatchFileStore` | BatchFile | EF Core, one short-lived context per call |
| `ExecutionService` | ExecutionLog, `BatchFile.last_executed_at` | EF Core after each completed run |
| NLog database target | Log | Raw SQL `INSERT` through `Microsoft.Data.Sqlite`, set up in `AppLogger.Configure`; an empty file id is stored as NULL |

Dates are stored in UTC. SQLite returns them without a time zone, so `LogItem.LogDateUtc` and the UI's `Format` helpers mark them as UTC before converting to local time for display.

## Inspecting the database

Close the app, then open the file with any SQLite tool (for example *DB Browser for SQLite*). Example: the most-run files.

```sql
SELECT b.display_name, COUNT(*) AS runs,
       AVG((julianday(e.time_end) - julianday(e.time_start)) * 86400000) AS avg_ms
FROM ExecutionLog e JOIN BatchFile b ON b.Id = e.BatchFileId
GROUP BY b.Id ORDER BY runs DESC;
```
