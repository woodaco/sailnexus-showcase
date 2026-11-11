# Cleanup Conventions

This document defines the coding conventions enforced by the comprehensive
cleanup plan at `~/.claude/plans/dont-fuckign-quoite-hours-steady-puppy.md`.
These rules are enforced by:

- Pre-commit hooks (`.pre-commit-config.yaml`)
- Roslyn analyzers (`Directory.Build.props` — phase B0)
- NetArchTest rules (`Tests/Unit/Architecture/` — phase B0)
- ESLint rules (`frontend/eslint.config.js` — phase F8)
- Audit scripts (`scripts/audit/`)

---

## Manager / Service direction (.NET)

- **Manager** = orchestrator. Composes services, owns transactions, emits domain events.
- **Service** = leaf. CRUD + transforms + single external integration. No cross-domain coordination.
- A `*Manager` may inject `*Service` and other `*Manager` instances.
- A `*Service` may **NOT** inject any `*Manager`.
- All `*Manager` classes live in `Managers/Concrete/<Domain>/` with interfaces in `Managers/Interfaces/<Domain>/`.
- All `*Service` classes live in `Services/<Domain>/`.

## File size caps (.NET)

| Layer | Cap |
|-------|-----|
| `Managers/Concrete/**` | 800 LOC |
| `Services/**` | 800 LOC |
| `Controllers/**` | 800 LOC, ≤ 15 actions per controller |
| `Engines/Concrete/**` | 600 LOC |
| `Repositories/Concrete/**` | 600 LOC |
| `Hubs/*Hub.cs` | 800 LOC |
| `Program.cs` | 120 LOC |
| `Extensions/ServiceCollectionExtensions.cs` | 200 LOC |
| `Tests/**/*Tests.cs` | 2000 LOC (E2E feature steps + fixtures legitimately group scenarios) |
| `Services/Atlas/SeedContent/*` | exempt (pure data packs; JSON externalization is the canonical fix) |

## Async correctness (.NET)

- No `.Result`, `.Wait()`, or `GetAwaiter().GetResult()` outside `Migrations/` and explicit `[StartupOnly]`-attributed paths.
- Every public `async Task` / `async Task<T>` method takes `CancellationToken ct = default` as its last parameter.
- Use `await ... .ConfigureAwait(false)` in library code.

## DTO conventions (.NET)

All types under `DTOs/**` are `sealed record`. Suffix taxonomy:

| Suffix | Meaning |
|--------|---------|
| `*Request` | HTTP input. Implements `IApiRequest`. |
| `*Response` | Top-level HTTP output. Always wrapped by `ApiResult<T>`. |
| `*Result` | Internal cross-layer return value. |
| `*Summary` | Read-projection record. ≤ 10 fields, no nested collections. |
| `Comparison<T>` | Generic before/after pair. Replaces every domain-specific `XYZComparison`. |

Single canonical `PagedResult<T>` lives in `DTOs/Common/PagedResult.cs`.

## Hub coupling (.NET)

- A `Hubs/*Hub` class may only inject `IHubContext<TSelf>`.
- Cross-hub fan-out goes through `Services/Notifications/IRealtimeBroadcaster`.

## Entity Framework conventions (.NET)

- All `decimal` properties have explicit precision (default `(18,2)`; `(18,6)` for `Rate`/`Factor`/`Score`; `(12,4)` for lat/long).
- All foreign-key relationships have explicit `OnDelete(DeleteBehavior.X)`.
- Frequently-filtered columns (`Status`, `CreatedAt`, `UpdatedAt`, `UserId`, `TenantId`, `IsDeleted`) have explicit `HasIndex`.
- All `string` properties default to `MaxLength(256)` unless attributed `[LongText]`.

## Anti-bot canonical path (Python)

- All public-internet HTTP fetches go through `scraper_service/integrations/anti_bot/AntiBotFetcher.fetch()` (see [ANTI_BOT.md](./ANTI_BOT.md)).
- The single documented exemption is `scraper_service/integrations/aspnet_http_client.py` — inter-service HMAC-signed channel to the ASP.NET host at `/api/scrapers/lifecycle/*` and similar narrow surfaces. **Not** for fetching scraped sites.
- Direct `httpx.AsyncClient`, `aiohttp.ClientSession`, `requests.*` calls anywhere else are forbidden.

## Configuration access (Python)

- All env-var reads go through `scraper_service/config/loader.py::Settings` (Pydantic `BaseSettings`) and `get_settings()` accessor.
- FastAPI handlers use `Depends(get_settings)`.
- Modules use constructor injection of a narrowed `Settings` slice.
- Direct `os.getenv(...)` / `os.environ[...]` outside `loader.py` is forbidden.

## TEST_MODE (Python)

- `settings.test_mode` enables a configured mock API key (`settings.test_mode_mock_api_key`).
- Test mode does **NOT** disable authentication. Failed/missing keys still return 401.

## File size caps (Python)

| Path pattern | Cap |
|--------------|-----|
| `scraper_service/**/*.py` (production) | 500 LOC |
| `scraper_service/tests/**/*.py` | 2000 LOC (test classes legitimately group cases) |
| Mixin / sub-package children of prior splits (e.g. `*_pkg/`, `*_parts/`, `<feature>/<mixin>.py`) | 1500 LOC (leaves of partial-class/mixin splits) |

## Logging (Python)

- Use `logging.getLogger(__name__)`. No `print()` outside `scraper_service/tools/` and `scraper_service/scripts/`.
- No bare `except:` without `# noqa: bare-except` and a rationale comment.
- Use structured logging: `logger.info("X %s", value)`, never string concatenation.

## Logging (.NET)

- Use `ILogger<T>` with named placeholders: `_logger.LogInformation("X {Var}", var)`.
- No string concatenation in log messages (`CA2254` enforced).

## Frontend component naming

| Suffix | Size guidance | Purpose |
|--------|---------------|---------|
| `*Card` | ≤ 300 LOC | Single entity render |
| `*Panel` | 300–800 LOC | Focused interactive region |
| `*Dashboard` | 800+ LOC | Top-level page coordinator |
| `*View` / `*Viewer` | — | Read-only data presentation |
| `*Modal` / `*Drawer` / `*Dialog` | — | Overlay UI |
| `*Wizard` | — | Multi-step flow |
| `*Form` / `*FormDialog` | — | Form input |

- Plural file names = collection routes (`/boats`, `/listings`, `/alerts`).
- Singular file names = action routes (`submit-listing`, `edit-profile`).

## Frontend file size caps

| Path pattern | Cap |
|--------------|-----|
| `frontend/src/**/*.svelte` (production) | 500 LOC (coordinators may exceed when state ownership is irreducible — Leaflet/Three.js closure-bound state, discriminated-union bindings) |
| `frontend/src/lib/stores/*.svelte.ts` (production) | 300 LOC (facades may exceed to preserve test contract) |
| `frontend/src/lib/stores/__tests__/*.test.ts` | 2000 LOC |

## Frontend HTTP

- All HTTP goes through `frontend/src/lib/services/`. No inline `fetch(` in components, routes, or stores.
- Backend response casing is normalized once in `frontend/src/lib/services/backendDtoNormalizer.ts`. Components consume camelCase.

## TypeScript strictness

- No `as any` outside `__tests__/` and `tests/`. Use `unknown` + type guards.
- No `@ts-ignore` / `@ts-nocheck`.
- SignalR event types are generated from the backend hub definitions (`frontend/src/lib/types/signalr/hubEvents.generated.ts`).

---

## Verifying compliance

```bash
# Pre-commit hooks (warn-only initially, error after their respective phase)
pre-commit run --all-files

# Audit baselines
bash scripts/audit/run-all.sh

# .NET architecture tests
dotnet test --filter "Category=Architecture"

# Frontend
cd frontend && npm run check && npm run lint
```
