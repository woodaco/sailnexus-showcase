# Admin Database Managers

The original 1922-LOC `AdminDatabaseManager` was split into three
responsibility-aligned managers. There is no facade — every caller
depends directly on the split interface that owns the operation it
needs.

## `AdminDatabaseDiagnosticsManager` — read-only status & diagnostics

Interface: `Managers/Abstract/Admin/IAdminDatabaseDiagnosticsManager.cs`

| Method | Purpose |
| --- | --- |
| `GetEnvironmentInfoAsync` | Environment + data-store snapshot for the admin landing card |
| `GetDataStoreStatusAsync` | Redis / Qdrant / Python-service connectivity (composed of the three private helpers) |
| `GetDatabaseStatusAsync` | Aggregate row counts per domain area for the admin dashboard |
| `VerifyCleanAsync` | Post-reset cross-store snapshot — non-empty reasons surface in the UI |
| `IsDestructiveOperationsAllowed` | Env-flag gate used by the controller before reset/clear endpoints |

Owns private helpers: `GetRedisStatusAsync`, `GetQdrantStatusAsync`, `GetQdrantCollectionInfoAsync`, `CheckPythonServiceStatusAsync`. (`FormatBytes` lives in `AdminDatabaseHelpers` since both Diagnostics and any future caller can use it.)

## `AdminDatabaseResetManager` — destructive reset / reseed

Interface: `Managers/Abstract/Admin/IAdminDatabaseResetManager.cs`

| Method | Purpose |
| --- | --- |
| `ResetAllDatabasesAsync` | Full system reset — drops + recreates main and identity DBs, clears Redis / Python data, reseeds everything, audits the action |
| `ResetMainDatabaseAsync` | Same flow but identity DB / users preserved; refresh tokens cleared |
| `ReseedBoatsAsync` | Six-phase clear of boat-related tables in correct FK order, then reseeds from `extracted_listings.json` |
| `UpdateScraperConfigsAsync` | Push the latest seed-driven scraper config onto existing rows |

Owns private helpers: `ForceDropDatabaseAsync` (master-connection drop to avoid deadlocks), `SeedIdentityDataAsync`, `ResetPythonServiceDataAsync`, `FillPythonResetFallbackAsync`, `ReloadPythonServiceConfigAsync`. Calls `AdminDatabaseHelpers.ClearQdrantDirectAsync` for the python-down fallback path.

## `AdminDatabaseClearManager` — targeted clears + maintenance triggers

Interface: `Managers/Abstract/Admin/IAdminDatabaseClearManager.cs`

| Method | Purpose |
| --- | --- |
| `ClearVisitedUrlsAsync` | POST `/api/v1/admin/clear-visited-urls` on python-scraper |
| `ClearRedisCacheAsync` | Flush ASP.NET Redis + ask python-scraper to flush its Redis |
| `ClearQdrantAsync` | Clear vector collections via python-scraper, fall back to direct HTTP |
| `ClearPatternsAsync` | POST `/api/v1/admin/clear-patterns` (keeps visited URLs) |
| `ClearAnalyticsAsync` | Wipe analytics / metrics / quality / LLM-log tables in one transaction |
| `ClearScraperDataAsync` | Wipe captures / runs / activity / template-iter rows in correct FK order |
| `TriggerGeocodingAsync` | Hangfire-enqueue `GeocodingBackgroundJob` for boats with missing coords |

Owns private helper: `ClearQdrantDirectResultAsync` (wraps `AdminDatabaseHelpers.ClearQdrantDirectAsync` into the public DTO shape).

## `AdminDatabaseHelpers`

`Managers/Concrete/Admin/AdminDatabaseHelpers.cs` — `internal static`. Holds genuinely shared logic used by more than one manager:

- `ClearQdrantDirectAsync` — direct HTTP fallback used by the reset path (`FillPythonResetFallbackAsync`) and the clear path (`ClearQdrantDirectResultAsync`).
- `FormatBytes` — pretty-print byte counts for status DTOs.

## DI

Registered in `Extensions/ServiceCollectionExtensions.cs` — one
`AddScoped` per interface, no facade.
