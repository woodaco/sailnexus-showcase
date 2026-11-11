# Onboarding — First 30 Minutes

You (a new contributor or AI agent) just got dropped into the
SailNexus repo. This is the shortest path to "I can make a change
and verify it."

## TL;DR — the four canonical entry-point docs

1. [../CLAUDE.md](../CLAUDE.md) — repo principles + dev commands.
   **Read first**.
2. [PROJECT_OVERVIEW.md](./PROJECT_OVERVIEW.md) — what the system
   does + tech stack.
3. [FEATURE_MAP.md](./FEATURE_MAP.md) — the lookup table. Where any
   controller/hub/job/store lives.
4. [DOCUMENTATION_INDEX.md](./DOCUMENTATION_INDEX.md) — full doc TOC
   grouped by audience.

If you only read one thing, read CLAUDE.md.

## Step 0 — environment check

- Linux host (CachyOS / Arch / Ubuntu work; macOS works but DNS
  shim differs).
- Docker Engine ≥ 24 + Compose v2.
- ~30 GB free disk (SQL Server + LLM models + image cache).
- `fish` or `bash` shell.

## Step 1 — clone + one-time host setup

```bash
git clone <repo-url> SailNexus
cd SailNexus
./scripts/setup-host.sh        # adds 1.1.1.1/8.8.8.8 to /etc/docker/daemon.json
                                #  (idempotent; fixes BuildKit apt-mirror DNS on systemd-resolved hosts)
```

If your host can already build Docker images that hit apt mirrors,
this is a no-op.

## Step 2 — secrets

`.env` lives at repo root (gitignored). Copy the template, fill it
in:

```bash
cp config/secrets.env.template .env
$EDITOR .env
```

You need at minimum: `SQL_PASSWORD`, `REDIS_PASSWORD`,
`JWT_SECRET_KEY` (≥32 chars), `PYTHON_SCRAPER_API_KEY`,
`PYTHON_SCRAPER_SIGNING_SECRET`. See [SECRETS.md](./SECRETS.md) for
the full key → ASP.NET config mapping.

For local dev, **don't enable** Stripe/SendGrid/Twilio keys — those
are no-ops without valid live keys, and the services gracefully
degrade.

## Step 3 — bring the stack up

```bash
./scripts/dev.sh up
```

This builds backend + Python scraper images on first run (~5 min),
brings up SQL Server, Redis, Qdrant, FlareSolverr, backend
(`dotnet watch`), Python scraper (FastAPI), and tails backend +
scraper logs.

**Do not** run `dotnet run` or `docker compose up` directly — both
bypass the stack mutex and confuse the reconciler. The wrappers
(`dev.sh`, `e2e-stack.sh`, `test-stack.sh`) enforce single-stack
ownership via `scripts/_stack-lock.sh`. See
[CLAUDE.md](../CLAUDE.md#stack-mutex--only-one-compose-stack-at-a-time).

## Step 4 — smoke test

Once `dev.sh up` is tailing logs:

- **Backend**: `curl http://127.0.0.1:7107/api/health` → `200`.
- **Python scraper**: `curl http://127.0.0.1:8001/health` → `200`.
- **Frontend**: open `http://127.0.0.1:5173` (Vite dev server
  started separately: `cd frontend && npm install && npm run dev`).
- **Admin**: login with the `ADMIN_EMAIL` / `ADMIN_PASSWORD` from
  `.env` — that account is seeded on first boot.

## Step 5 — make a trivial change

The fastest way to confirm hot-reload works end-to-end:

1. Find any backend file (e.g. `Controllers/HealthController.cs`).
2. Add an `ILogger` line — `_logger.LogInformation("hello sailor");`.
3. Save. The backend container's `dotnet watch` rebuilds in-place
   (~2s). Watch the log line appear.
4. For frontend: edit any `.svelte` file under `frontend/src/`.
   Vite HMR picks it up instantly.

## Step 6 — run a test

Three flavors, three commands:

```bash
# Backend unit (no stack needed)
dotnet test --filter "Category!=Integration&Category!=Database&Category!=E2E"

# Python unit (mutex-aware; --no-deps)
./scripts/dev.sh pytest tests/ -q

# E2E (Reqnroll + Playwright + xUnit; needs the e2e stack)
./scripts/e2e-stack.sh test
```

Full taxonomy + fixtures + flaky-test debugging: [TESTING.md](./TESTING.md).

## Step 7 — find the right doc

| Task | Doc |
|---|---|
| "Where is feature X?" | [FEATURE_MAP.md](./FEATURE_MAP.md) |
| Adding a new scrape source | [SCRAPERS.md](./SCRAPERS.md) |
| Adding a recommendation card | [RECOMMENDATIONS.md](./RECOMMENDATIONS.md) |
| Adding a new alert kind | [ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md) |
| Adding an Atlas content pack | [ATLAS.md](./ATLAS.md) |
| Adding an enrichment stage | [BOAT_ENRICHMENT.md](./BOAT_ENRICHMENT.md) |
| Adding an adaptive-learning rule type | [ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md) |
| Adding a Voyage event collector | [VOYAGE.md](./VOYAGE.md) |
| Adding an LLM provider/server | [LLM_RUNTIME.md](./LLM_RUNTIME.md) + [MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md) |
| Adding a Hangfire job | [FEATURE_MAP.md](./FEATURE_MAP.md#hangfire-recurring-jobs) (find the pattern) |
| Adding an auth gate | [AUTH_SECURITY.md](./AUTH_SECURITY.md) |
| Stripe / subscription / Pro+ work | [BILLING.md](./BILLING.md) |
| Image pipeline / vision | [IMAGE_PROCESSING.md](./IMAGE_PROCESSING.md) |
| Deal scores, market map | [MARKET_INTELLIGENCE.md](./MARKET_INTELLIGENCE.md) |
| EF migration trouble | [EF_MIGRATIONS_TROUBLESHOOTING.md](./EF_MIGRATIONS_TROUBLESHOOTING.md) |
| Repo coding conventions | [CLEANUP_CONVENTIONS.md](./CLEANUP_CONVENTIONS.md) |
| Wire-level service contracts | [INTEGRATION_PATTERNS.md](./INTEGRATION_PATTERNS.md) |

## Operating rules — read these from CLAUDE.md

The repo has hard rules. Skim the **Working principles** section of
[CLAUDE.md](../CLAUDE.md#working-principles) and the cleanup
conventions before opening a PR:

- **Solve root causes**, not symptoms. No placeholders, no
  comment-outs, no "temporary" workarounds.
- **No backwards-compat shims, no V2 suffixes, no down-migration
  recreations** — replace broken code completely.
- **No `dotnet run` on host**. Stack is Docker-only.
- **One compose stack at a time**. Use the wrappers.
- **HTTP for commands, Redis Streams for results** —
  the Python ↔ .NET communication rule. Don't add an HTTP callback
  endpoint.
- **Migrations under `Migrations/SailboatNexus/` or
  `Migrations/Identity/`** with `--output-dir`. Run inside the
  backend container.
- **No new dependencies without asking** — package adds touch
  Dockerfile + lockfile and need explicit sign-off.

## When you're stuck

1. `./scripts/dev.sh status` — what's actually running?
2. `./scripts/dev.sh logs backend` (or `python-scraper`) — last
   500 lines.
3. `./scripts/dev.sh shell` — interactive shell in the backend
   container to inspect filesystem / run EF commands.
4. `docker ps -a` — find dead containers (managed LLM, others) to
   inspect with `docker logs <id>`.
5. `./scripts/dev.sh reset` — **last resort**. Wipes volumes (DB,
   models, NuGet cache). Requires typing `reset` to confirm.

If a doc you reach for has stale info, fix it in the same PR — the
docs are part of the codebase.
