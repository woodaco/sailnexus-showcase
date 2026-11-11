# SailNexus

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-9.0-purple.svg)](https://dotnet.microsoft.com/)
[![Svelte](https://img.shields.io/badge/Svelte-5-orange.svg)](https://svelte.dev/)
[![Python](https://img.shields.io/badge/Python-3.11-green.svg)](https://python.org/)

SailNexus is a sailboat marketplace aggregator. It collects listings from several
boat marketplaces into one searchable site, uses a language model to turn messy
listing text into structured specifications, and scores each boat against the
market so buyers can spot good deals. It runs live at
[sailboatnexus.com](https://sailboatnexus.com).

---

## What it does

**Listing collection**
- Pulls listings from multiple marketplaces on a schedule, with per-site rate limits,
  backoff and retry so collection stays polite and survives slow or flaky sites
- A headless-browser fetch path for pages that only render with JavaScript
- Live run status and progress in the admin console over SignalR

**Enrichment and analytics**
- LLM extraction of structured specs (dimensions, rig, engine, equipment) from free text
- Five-stage boat enrichment pipeline (spec resolution, performance ratios,
  description, validation, persistence) over Redis Streams
- Market intelligence: price trends, segment clustering and deal scoring
- Listing quality scoring and vector similarity search (Qdrant)

**User experience**
- Interactive 3D globe of boat locations (Globe.gl / Three.js)
- Voyage timeline that gathers a buyer's favorites, views, inquiries and surveys
- Saved searches, price alerts and notifications
- Responsive SvelteKit SPA

**Administration**
- Role-based admin panel, scheduled jobs (Hangfire), health checks
- Optional managed LLM runtime that starts and supervises llama-server containers
- Stripe subscriptions with webhook idempotency

---

## Architecture

```mermaid
flowchart LR
    user([Browser]) --> spa[SvelteKit SPA]
    spa -->|REST + SignalR| api[ASP.NET Core API<br/>master]
    api --> sql[(SQL Server<br/>app + identity contexts)]
    api --> redis[(Redis<br/>cache + Streams)]
    api -->|signed HTTP commands| worker[Python FastAPI<br/>scraper worker]
    worker -->|Redis Streams callbacks| redis
    redis -->|consumer groups| api
    worker --> sites[(Marketplace sites)]
    worker --> browser[Headless browser<br/>fetch fallback]
    worker --> qdrant[(Qdrant<br/>vectors)]
    worker --> llm[OpenAI-compatible<br/>LLM endpoint]
    api --> llm
```

The ASP.NET Core backend is the master and the Python service is the worker.
Commands go master to worker over HMAC-signed HTTP with Polly retries. Everything
the worker reports back (status, progress, listings, semantic results, enrichment)
travels over typed Redis Streams, consumed with consumer groups, idempotency keys
and `XAUTOCLAIM` recovery of stalled messages. SignalR broadcasts originate inside
the stream consumers, so real-time updates and persistence share one source of
truth. More detail in [docs/BACKEND_ARCHITECTURE.md](./docs/BACKEND_ARCHITECTURE.md),
[docs/PYTHON_SCRAPER_ARCHITECTURE.md](./docs/PYTHON_SCRAPER_ARCHITECTURE.md) and
[docs/INTEGRATION_PATTERNS.md](./docs/INTEGRATION_PATTERNS.md).

---

## Stack

| Layer | Technologies |
|-------|-------------|
| Backend | ASP.NET Core 9, Entity Framework Core (two DbContexts), SignalR, Hangfire, Polly |
| Frontend | Svelte 5, SvelteKit, TypeScript, Tailwind CSS, Globe.gl / Three.js |
| Worker | Python 3.11, FastAPI, Playwright, Crawl4AI |
| Data | SQL Server 2022, Redis 7 (cache + Streams), Qdrant |
| AI | Any OpenAI-compatible LLM server (llama.cpp, vLLM, hosted APIs), nomic embeddings |
| Tests | xUnit, Reqnroll + Playwright (BDD E2E), Vitest, pytest |
| Delivery | Docker Compose, GitHub Actions, GHCR images |

---

## Run it locally

Requirements: Docker with Compose v2. Node.js 24 is only needed for host-side
frontend checks.

```bash
git clone <repository-url> SailNexus
cd SailNexus
cp .env.example .env      # then fill in passwords and endpoints
./scripts/dev.sh up       # builds images on first run and tails logs
```

`.env.example` documents every variable. The ones you must set are the SQL Server
and Redis passwords; the LLM gateway (`LLM_GATE_URL`), embedding server
(`LLM_EMBED_URL`) and SearXNG (`SEARXNG_BASE_URL`) endpoints default to
placeholder `*.example.internal` hosts, so LLM features stay idle until you point
them at real servers.

Other lifecycle commands:

```bash
./scripts/dev.sh status       # per-service health
./scripts/dev.sh logs backend # recent logs
./scripts/dev.sh stop         # stop containers, keep volumes
./scripts/dev.sh down         # remove containers, keep volumes
```

All ports bind to `127.0.0.1`: frontend http://localhost:3456, API
http://localhost:7107, worker http://localhost:8001. EF Core migrations run on
backend startup.

---

## Tests

| Suite | Command | Needs |
|-------|---------|-------|
| Backend unit | `dotnet test SailNexus.ci.slnf --filter "Category!=Integration&Category!=E2E"` | .NET 9 SDK |
| Frontend unit | `cd frontend && npm ci && npm test` | Node.js |
| Frontend types | `cd frontend && npm run check` | Node.js |
| Python unit | `cd scraper_service && python -m pytest tests/ --ignore=tests/integration` | Python 3.11 venv |
| Backend integration | `./scripts/test-stack.sh test` | Docker (SQL Server + Redis stack) |
| End-to-end | `./scripts/e2e-stack.sh test` | Docker (full stack) + Playwright |

The stack wrappers hold a lock so only one compose stack runs at a time.
See [docs/TESTING.md](./docs/TESTING.md) for the full handbook.

---

## Project layout

```
Controllers/ Services/ Managers/ Engines/   ASP.NET Core API by domain
Models/ Data/ Migrations/                   EF Core entities, maps, migrations
Hubs/                                       SignalR hubs
frontend/                                   SvelteKit SPA
scraper_service/                            Python worker (fetching, extraction, streams)
Tests/                                      Unit, integration and E2E (.NET)
docs/                                       Architecture and subsystem docs
docs/history/                               Past refactor plans and audits
```

---

## Status

- In production at [sailboatnexus.com](https://sailboatnexus.com), deployed with
  Docker Compose on a single self-hosted server behind a tunnel.
- Unit suites (.NET, frontend, Python) and code-quality checks run on every push.
  Integration and end-to-end suites need the full container stack and run on a
  self-hosted runner; in forks and mirrors without that runner those jobs are
  skipped with a notice. A handful of end-to-end scenarios are currently red and
  being worked through.
- The Python worker depends on a separate, not yet published browser-fetch
  package, so its tests run only where that package is available.
- Actively developed; history of larger refactors is in [docs/history/](./docs/history/).

---

## Documentation

| Document | Description |
|----------|-------------|
| [Project Overview](./docs/PROJECT_OVERVIEW.md) | System architecture and design |
| [Feature Map](./docs/FEATURE_MAP.md) | Where each feature lives |
| [Backend Architecture](./docs/BACKEND_ARCHITECTURE.md) | ASP.NET Core implementation |
| [Frontend Architecture](./docs/FRONTEND_ARCHITECTURE.md) | Svelte 5 patterns |
| [Python Worker](./docs/PYTHON_SCRAPER_ARCHITECTURE.md) | Worker design |
| [LLM Runtime](./docs/LLM_RUNTIME.md) | Routing, transport, tools |
| [Deployment](./docs/DEPLOYMENT.md) | Production deployment |
| [Secrets](./docs/SECRETS.md) | Environment and user-secrets conventions |

---

## License

MIT. See [LICENSE](LICENSE).
