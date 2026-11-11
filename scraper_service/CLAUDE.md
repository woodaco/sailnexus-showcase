# Python Scraper Service

Area-specific guidance for `scraper_service/`. Supplements the root
`CLAUDE.md` and its anti-bot architecture section.

## Stack

- **FastAPI** + **uvicorn** on port 8001
- **Python 3.14** (venv at `scraper_service/.venv`)
- **Pydantic v2** for all wire models
- **Crawl4AI 0.7.0** for browser fetches
- **FlareSolverr** (sidecar container on 8191) for Cloudflare bypass
- **pytest** with `PYTHON_TEST_MODE=true` for unit tests (no backend dep)

## Key conventions

- **One anti-bot entry point:** `integrations/anti_bot/fetcher.py`
  (`AntiBotFetcher.fetch`). Never reach into `FlareSolverrClient` directly.
- **Config is DB-driven.** Never hard-code rate limits, session TTLs,
  protected domains, or UA strings. They live in `AntiBotConfiguration`
  and are read via `anti_bot_config_provider.py`.
- **Response classification is centralized** in
  `integrations/anti_bot/classifier.py`. Add new signals there, not in
  ad-hoc if/else in callers.
- **Strategy state is persisted** to `DomainStrategyCaches` for
  cold-start survival; if you change strategy shape, plan for migration.
- **No regex post-processing of scraped data.** Fix extraction at the
  source (template / LLM prompt / structural selector).

## Verify commands

```
cd scraper_service && PYTHON_TEST_MODE=true pytest -q
cd scraper_service && PYTHON_TEST_MODE=true pytest tests/anti_bot -q
```

## Deploy lifecycle

Python edits require `docker compose restart python-scraper` (no
uvicorn --reload in the production compose). Rebuilds are needed for:
- `requirements*.txt` changes
- `Dockerfile` changes

## What NOT to do

- No direct `requests.get()` for a scraping URL — always `AntiBotFetcher`
- No hard-coded domain timeouts / retry counts / proxy URLs
- No swallowed exceptions in fetchers — classify and re-raise
- No `asyncio.sleep` in place of the rate limiter — use the rate limiter
- No regex cleanup stacks — see user-preference rule in root CLAUDE.md
