# Anti-Bot Architecture

> **Solver = Byparr (migrated from FlareSolverr).** The Cloudflare-bypass
> solver is now **Byparr** (`ghcr.io/thephaseless/byparr`, Camoufox-based,
> FlareSolverr-`/v1`-compatible) in every compose file. The docker **service
> name stays `flaresolverr`** (so DNS `http://flaresolverr:8191`, `depends_on`,
> `FlareSolverr__BaseUrl`, the seeded `ServiceUrlConfiguration` URL, and the
> `fetchStrategy='flaresolverr'` API/DB enum are all unchanged contracts) — only
> the image changed. Byparr has **no `sessions.*` RPCs** (they HTTP-500, and a
> doomed `sessions.create` poisons its single Camoufox browser), so
> `FlareSolverrClient` now defaults to **STATELESS** mode: session ids are
> synthetic client-side uuids and the `SessionPool`'s cookie cache-back supplies
> cf_clearance reuse. Health probes use root `GET /` (Byparr 301→/docs), not
> `sessions.list`. Pass `use_server_sessions=True` only against a real
> FlareSolverr. Camoufox cold-boot is slower, so request timeouts were raised.

The scraper has ONE canonical path for getting past bot protection
(Cloudflare, DataDome, PerimeterX, Incapsula, Akamai, geo-blocking):
`scraper_service/integrations/anti_bot/`. All fetches go through
`AntiBotFetcher.fetch(url, strategy)` — no exceptions, no sidecar fetch
helpers. All prior sidecar fetch / browser-manager / anti-detection
helper modules were removed in full during the anti-bot consolidation.

## Components

- **`AntiBotFetcher`** (`integrations/anti_bot/fetcher.py`): single public
  entry point. Composes the classifier, circuit breaker, rate limiter,
  strategy learner, session pool, and thin FlareSolverr client into one
  fetch call.
- **`FlareSolverrClient`** (`integrations/anti_bot/flaresolverr_client.py`):
  thin transport — `sessions.create/destroy/list`, `request.get/post`,
  `health_check`. No retry logic, no circuit breaker, no strategy
  decisions (those live in sibling modules).
- **`SessionPool`** (`integrations/anti_bot/session_pool.py`): per-domain
  session handling with cookie cache-back, configurable TTL
  (default 1500s — 25 min, just under cf_clearance's 30 min life). Byparr has
  no server-side sessions, so session ids are synthetic and the cookie
  cache-back is what carries cf_clearance reuse.
- **`CircuitBreakerRegistry`** (`integrations/anti_bot/circuit_breaker.py`):
  per-domain breakers with differentiated thresholds per error class
  (geo-block = 2 failures, bot detection = 3, generic = 5). Geo-block
  breakers stay open until proxy rotation.
- **`RateLimiter`** (`integrations/anti_bot/rate_limiter.py`): per-domain
  token bucket + concurrency semaphore. All values DB-driven via
  `AntiBotConfig`.
- **`StrategyLearner`** (`integrations/anti_bot/strategy_learner.py`):
  Layer 1 (direct vs FlareSolverr) + Layer 2 (proxy vs no-proxy)
  adaptive cache. Persists to `DomainStrategyCaches` table for cold-start
  survival.
- **`ResponseClassifier`** (`integrations/anti_bot/classifier.py`): single
  source of truth for `OK | CLOUDFLARE | BOT_DETECTION | GEO_BLOCK |
  RATE_LIMIT | EMPTY | ERROR_PAGE`. Checks Cloudflare structural markers
  BEFORE any positive-content heuristic so challenge pages with boat
  keywords in the `<head>` never slip through.
- **`AntiBotConfig`** (`Models/Configuration/AntiBotConfiguration.cs` +
  `scraper_service/config/schema.py::AntiBotConfigSchema` loaded via
  `scraper_service/config/loader.py::get_config()`): single-row DB
  config for every anti-bot knob (rate limits, session TTL, circuit
  breaker thresholds, domain timeout multipliers, protected domains,
  current UA strings). No hard-coded values anywhere.
- **`browser/stealth.py` + `browser/user_agents.py`**: one stealth init
  script, one UA registry. Installed pre-navigation on Crawl4AI via
  Playwright's `BrowserContext.add_init_script` so all fingerprint
  overrides fire before the first page script runs.

## Solver container (Byparr)

The Docker service is named `flaresolverr` (unchanged contract) but runs the
**Byparr** image `ghcr.io/thephaseless/byparr:latest` in every compose file.
It is tuned in `docker-compose.yml` with: `TZ=America/New_York`,
`LANG=en_US.UTF-8`, `shm_size: 2gb` (Camoufox/Firefox needs a large /dev/shm),
port `127.0.0.1:8191:8191`, and a `/docs` healthcheck (Byparr's root 301s to
/docs). TZ/LANG match the stealth injection fingerprint family (timezone,
locale) so there's no inside-vs-outside drift. The old FlareSolverr-only env
(`BROWSER_TIMEOUT`, `PROMETHEUS_ENABLED` :8192) was dropped — Byparr sets its
own timeouts and exposes no Prometheus port.

## Fetch strategy

`ScrapingRequest.anti_bot_strategy` is threaded end-to-end from the
.NET DTO → Python Pydantic wire model → orchestrator dataclass →
`PageNavigator.fetch_page_content` → `AntiBotFetcher.fetch`. Values:
`"auto"` (adaptive learner, default), `"force_flaresolverr"` (skip
direct HTTP), `"direct_only"` (never touch FlareSolverr). The legacy
`use_flaresolverr` bool on the .NET side is auto-mapped to this enum
by the Pydantic `model_validator`.

## Observability

- `GET /api/v1/anti-bot/status` (Python) + `GET /api/anti-bot/status`
  (.NET passthrough with 10s cache) — per-domain learner state, circuit
  breaker state, session pool snapshot, rate limiter snapshot.
- `POST /api/anti-bot/reset/{domain}` and `POST /api/anti-bot/reset-all`
  for operator-initiated cache invalidation.
- Admin UI: `frontend/src/lib/components/admin/scrapers/AntiBotStatusPanel.svelte`
  polls the status endpoint every 10s and surfaces per-domain health
  with a reset button per row.
- `AntiBotConfiguration` and `DomainStrategyCaches` tables expose
  learner state for durable inspection via EF queries or
  `/api/antibotconfiguration/domain-strategies`.
