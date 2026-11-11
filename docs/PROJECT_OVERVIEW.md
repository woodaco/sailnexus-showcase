# SailNexus — Project Overview

SailNexus is a sailboat-marketplace aggregation platform. It scrapes
boat-listing sites, enriches and clusters listings with LLM-based
extraction, and exposes search, market intelligence, alerts, and
personalized recommendations to users.

For the canonical entry point and dev workflow, read
[../CLAUDE.md](../CLAUDE.md). For where any specific feature lives,
[FEATURE_MAP.md](./FEATURE_MAP.md).

## Architecture summary

```
┌───────────────┐    HTTP +     ┌────────────────┐   HTTP cmds      ┌─────────────────┐
│  Svelte 5     │   SignalR     │  ASP.NET Core  │  + lifecycle     │ Python scraper  │
│  frontend     │ ◄───────────► │   backend      │ ◄──────────────► │  (FastAPI)      │
└───────────────┘               │   (master)     │                  │   (worker)      │
                                └────────┬───────┘  Redis Streams   └─────┬───────────┘
                                         │       ◄──────────────────►     │
                                         │                                 │
                  ┌──────────────────────┼────────────────┐                │
                  │                      │                │                │
              ┌───▼────┐         ┌───────▼───────┐  ┌────▼────┐      ┌────▼───────┐
              │SQL Srv │         │ Identity (EF) │  │ Hangfire│      │FlareSolverr│
              │(EF)    │         └───────────────┘  └─────────┘      └────────────┘
              └────────┘                                                  ▲
                                         ┌──────────────────────┐         │
                                         │ Managed llama-server │         │
                                         │ instances (Docker)   │  ◄──────┘
                                         └──────────────────────┘
                                         (also: Redis, Qdrant)
```

## Components

### ASP.NET Core backend (master)
- .NET 9.0, EF Core, ASP.NET Identity + JWT, SignalR, Hangfire.
- Two EF contexts: `SailboatNexusContext` (app data) and
  `IdentityContext` (auth). See
  [EF_MIGRATIONS_TROUBLESHOOTING.md](./EF_MIGRATIONS_TROUBLESHOOTING.md).
- Orchestrates everything: scraping commands, enrichment requests,
  alert matching, recommendation jobs, managed LLM lifecycle.

### Python scraper (worker)
- FastAPI + async. Crawl4AI for browser automation.
- One canonical fetch path through
  [ANTI_BOT.md](./ANTI_BOT.md) (Cloudflare/DataDome/geo-block).
- LLM-based extraction. Adaptive rule cache hydrated from .NET via
  HTTP + invalidated via Redis stream
  ([ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md)).
- Consumes `enrichment:requests`, publishes `enrichment:results`.
- Lifecycle calls home over HTTP at `/api/scrapers/lifecycle/*`.

### Svelte 5 frontend
- SvelteKit, TypeScript, Tailwind, shadcn-svelte.
- Svelte 5 runes for state — one store per domain (see
  [FEATURE_MAP.md](./FEATURE_MAP.md#major-stores)).
- SignalR client across 7 hubs (scrapers, semantic, recs,
  notifications, prices, LLM activity, scheduling).
- 3D globe (Leaflet + GSAP) on the dashboard and Voyage timeline
  ([VOYAGE.md](./VOYAGE.md)).

### External services (all Docker compose)
- **SQL Server 2022** — primary persistence.
- **Redis 7** — streams + cache + cancellation signals.
- **Qdrant** — vector search for semantic similarity.
- **FlareSolverr** — Cloudflare challenge solver
  ([ANTI_BOT.md](./ANTI_BOT.md)).
- **Managed llama-server instances** — dynamically spawned by
  `ManagedLlmOrchestrator` on the `sailnexus-llm` Docker network
  ([MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md)).

## Master ↔ worker communication

- **Commands** (`.NET → Python`): HTTP via
  `IPythonScraperHttpClient` with HMAC signing + Polly retries. Used
  for start/stop/test only.
- **Worker lifecycle** (`Python → .NET`): narrow HTTP surface at
  `/api/scrapers/lifecycle/*` for boot, shutdown, registration.
- **Everything else** flows over **Redis Streams** — status,
  progress, listings, semantic payloads, errors, heartbeats,
  enrichment requests/results, learning-rule events, LLM activity.
  Full inventory: [FEATURE_MAP.md](./FEATURE_MAP.md#redis-streams-canonical-inventory).
- **SignalR fan-out** originates inside the stream consumer
  (`ScraperStreamConsumerService` + `ISemanticBroadcaster`), never
  from inbound HTTP.

See [INTEGRATION_PATTERNS.md](./INTEGRATION_PATTERNS.md) for
wire-level shapes and code examples.

## Key feature areas

| Surface | Deep dive |
|---|---|
| Multi-source scraping (Yachtworld, Boats.com, BoatTrader, Boatshed) | [PYTHON_SCRAPER_ARCHITECTURE.md](./PYTHON_SCRAPER_ARCHITECTURE.md) |
| Anti-bot pipeline | [ANTI_BOT.md](./ANTI_BOT.md) |
| Boat enrichment (specs, ratios, descriptions, validation) | [BOAT_ENRICHMENT.md](./BOAT_ENRICHMENT.md) |
| Adaptive learning (rule proposal → optimization) | [ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md) |
| Recommendations (semantic + CF + per-user) | [RECOMMENDATIONS.md](./RECOMMENDATIONS.md) |
| Alerts + notifications (in-app + email + push) | [ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md) |
| Voyage / journey timeline | [VOYAGE.md](./VOYAGE.md) |
| Managed LLM runtime | [MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md) |

## Tech stack

| Layer | Stack |
|---|---|
| Backend | .NET 9.0, EF Core (SQL Server), ASP.NET Identity, SignalR, Hangfire, Serilog, AutoMapper, FluentValidation, Docker.DotNet, Polly |
| Python  | FastAPI, Crawl4AI, httpx, BeautifulSoup4, sentence-transformers, scikit-learn, Pydantic v2, Redis-py |
| Frontend | SvelteKit, Svelte 5 runes, TypeScript, Tailwind, shadcn-svelte, Vite, Leaflet, GSAP, Chart.js / ECharts |
| Infra | Docker Compose (single host), Redis 7, SQL Server 2022, Qdrant, FlareSolverr, on-demand llama-server containers |
| Deploy | Cloudflare Tunnel + Watchtower image-pull ([LOCAL_DEPLOYMENT.md](./LOCAL_DEPLOYMENT.md)) |

## Project structure (top level)

```
SailNexus/
├── Controllers/              # ASP.NET API — see FEATURE_MAP.md
├── Managers/                 # business-logic orchestrators
├── Services/                 # cross-cutting services + hosted services
│   ├── Alerts/               # AlertMatcher, NotificationDispatcher
│   ├── Enrichment/           # 5-stage pipeline
│   ├── Llm/Managed/          # Docker-based LLM orchestrator
│   └── Semantic/             # clustering, recs, market intel
├── Models/                   # EF entities + configuration models
├── DTOs/                     # wire models (HTTP + stream envelopes)
├── Repositories/             # data access
├── Hubs/                     # SignalR hubs
├── Jobs/                     # Hangfire recurring jobs
├── Migrations/
│   ├── SailboatNexus/        # app-data context
│   └── Identity/             # auth context
├── Tests/                    # xUnit unit + integration + E2E (Reqnroll/Playwright)
├── docs/                     # this directory
├── frontend/                 # SvelteKit app
└── scraper_service/          # Python FastAPI worker
```

## Configuration

| Key | Source |
|---|---|
| `ConnectionStrings__*` | `.env` (gitignored) |
| `Redis:Password`, `Redis:ConnectionString` | `.env` + `dotnet user-secrets` |
| `PythonScraperService:BaseUrl`, `PythonScraperService:SharedSecret` | `appsettings.*.json` + user-secrets |
| `ManagedLlm:*` | `appsettings.json` |
| `Qdrant:Url` | `appsettings.json` |
| Anti-bot tuning | DB-driven via `AntiBotConfiguration` table |
| Adaptive learning thresholds | DB-driven via `AdaptiveLearningConfigurations` table |
| Feature flags | DB-driven via `FeatureFlags` table |

See [SECRETS.md](./SECRETS.md) for the full `.env` → user-secrets
mapping.

## Dev workflow

Everything runs in Docker Compose. There's no host-side `dotnet
run` and no host-side Python venv for primary dev. See
[../CLAUDE.md](../CLAUDE.md#development) for the full command
reference. Quick start:

```bash
./scripts/setup-host.sh    # one-time: fix Docker BuildKit DNS
./scripts/dev.sh up        # start the stack, tail backend + scraper logs
```

## Testing

- **Unit**: `dotnet test --filter "Category!=Integration&Category!=Database&Category!=E2E"`
- **Backend integration**: `./scripts/test-stack.sh test`
- **Python unit**: `./scripts/dev.sh pytest tests/ -q`
- **Frontend**: `cd frontend && npm test`
- **E2E** (Reqnroll BDD + Playwright + xUnit): `./scripts/e2e-stack.sh test`

Three compose projects (`sailnexus`, `sailnexus-test`,
`sailnexus-e2e`) coexist behind a PID-validated mutex
(`scripts/_stack-lock.sh`). Never run two simultaneously.

## Deployment

See [LOCAL_DEPLOYMENT.md](./LOCAL_DEPLOYMENT.md) — the production model
is a single Linux home-server fronted by Cloudflare Tunnel, with
Watchtower polling for new container images pushed by CI.
