# SailNexus Documentation Index

Documentation for the SailNexus platform. Start at the top — these docs
are ordered by how often you'll reach for them.

## Start here

| Doc | What you'll find |
|---|---|
| [../CLAUDE.md](../CLAUDE.md) | Repo-wide guidance: principles, dev workflow, stack mutex, tests, EF, security. The single-page entry point. |
| [ONBOARDING.md](./ONBOARDING.md) | First 30 minutes for a new contributor or AI agent. Clone → stack up → smoke test → make a change. |
| [FEATURE_MAP.md](./FEATURE_MAP.md) | Comprehensive lookup table — every controller, hub, hosted service, Hangfire job, Python router, and Redis stream mapped to its purpose. Reach for this first when looking for where something lives. |
| [PROJECT_OVERVIEW.md](./PROJECT_OVERVIEW.md) | One-page system overview + tech stack. |

## Architecture overviews

| Doc | Audience |
|---|---|
| [BACKEND_ARCHITECTURE.md](./BACKEND_ARCHITECTURE.md) | ASP.NET Core / EF Core / SignalR layout |
| [FRONTEND_ARCHITECTURE.md](./FRONTEND_ARCHITECTURE.md) | SvelteKit + Svelte 5 runes structure |
| [PYTHON_SCRAPER_ARCHITECTURE.md](./PYTHON_SCRAPER_ARCHITECTURE.md) | FastAPI worker + scraping pipeline |
| [INTEGRATION_PATTERNS.md](./INTEGRATION_PATTERNS.md) | Wire-level contracts: HTTP commands + Redis Streams |

## Subsystem deep-dives

| Doc | Subsystem |
|---|---|
| [ANTI_BOT.md](./ANTI_BOT.md) | Anti-bot fetch pipeline (Cloudflare, DataDome, geo-block) |
| [BOAT_ENRICHMENT.md](./BOAT_ENRICHMENT.md) | 5-stage enrichment pipeline + Redis-streams transport |
| [ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md) | Closed-loop rule learning + optimizer + recommendations/insights providers |
| [VOYAGE.md](./VOYAGE.md) | Journey timeline subsystem (collectors → manager → globe UI) |
| [RECOMMENDATIONS.md](./RECOMMENDATIONS.md) | Semantic recommendations + collaborative filtering + feedback loop |
| [ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md) | Alert subscriptions, matcher, dispatcher, push, digest flow |
| [ATLAS.md](./ATLAS.md) | Atlas knowledge base — pillars, codex entries, glossary, labs, Bosun RAG |
| [MARKET_INTELLIGENCE.md](./MARKET_INTELLIGENCE.md) | Deal scoring, segments, market map, price model, demand snapshots |
| [IMAGE_PROCESSING.md](./IMAGE_PROCESSING.md) | Image ingest, content-addressable storage, vision analysis, sweep jobs |
| [BILLING.md](./BILLING.md) | Stripe integration, subscription tiers, Pro+ gating, webhook handling |
| [LLM_RUNTIME.md](./LLM_RUNTIME.md) | LLM routing, transport, tool calling, activity stream, request log |
| [MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md) | Self-hosted llama-server runtime (Docker-orchestrated) |
| [AUTH_SECURITY.md](./AUTH_SECURITY.md) | JWT, refresh tokens, MFA, HMAC service-to-service, CSRF, secrets |

## Scraping system

| Doc | Purpose |
|---|---|
| [SCRAPERS.md](./SCRAPERS.md) | **How to add a new scrape source** — config, template, extraction schema, anti-bot, workflow |
| [SCRAPING_SYSTEM_REQUIREMENTS.md](./SCRAPING_SYSTEM_REQUIREMENTS.md) | Requirements, data flow, verification checklist |
| [SCRAPING_API_REFERENCE.md](./SCRAPING_API_REFERENCE.md) | Python scraper API endpoint reference |
| [crawl4ai-python-guide.md](./crawl4ai-python-guide.md) | Crawl4AI usage reference |

## Repo conventions

| Doc | Topic |
|---|---|
| [TESTING.md](./TESTING.md) | Test taxonomy, stack mutex, fixtures, debugging flaky E2E |
| [CLEANUP_CONVENTIONS.md](./CLEANUP_CONVENTIONS.md) | Code-cleanup rules (no V2 suffixes, no backwards-compat shims, etc.) |
| [EF_MIGRATIONS_TROUBLESHOOTING.md](./EF_MIGRATIONS_TROUBLESHOOTING.md) | Dual-context migration pitfalls + fixes |
| [SECRETS.md](./SECRETS.md) | `.env` → ASP.NET config mapping; `dotnet user-secrets` layout |

## Deployment

| Doc | Purpose |
|---|---|
| [LOCAL_DEPLOYMENT.md](./LOCAL_DEPLOYMENT.md) | Home-server deployment (Cloudflare Tunnel + Watchtower) |
| [DEPLOYMENT.md](./DEPLOYMENT.md) | Deployment reference |

## Architecture at a glance

- **Backend**: ASP.NET Core 9.0, EF Core (dual context), SignalR,
  Hangfire, SQL Server, Redis Streams.
- **Worker**: Python FastAPI + Crawl4AI; consumes/publishes Redis
  Streams.
- **Frontend**: SvelteKit + Svelte 5 runes, Tailwind, shadcn-svelte.
- **External services**: SQL Server, Redis, Qdrant, FlareSolverr, and
  dynamically-spawned managed llama-server instances.
- **Communication**: HTTP for master→worker commands only
  (start/stop/test + worker boot/shutdown/registration). All result,
  status, progress, and event traffic flows over Redis Streams.
