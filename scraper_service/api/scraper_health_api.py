"""
Scraper Health API

Per-scraper reachability checks for the .NET ScraperHealthMonitorService
startup + 15-min sweep. The previous implementation ran every probe
through the production AntiBotFetcher (direct → FlareSolverr → proxy),
which:

  * Spawned a real headless Chromium per probe in FlareSolverr, driving
    the container to >1200% CPU and ~5GiB RAM whenever .NET ran its
    startup sweep across all active scrapers.
  * Fed `browser_error_page` results from probe failures into the same
    per-domain CircuitBreakerRegistry the production scrape path uses,
    so probe noise tripped breakers for yachtworld / sailboatlistings /
    boattrader / sailboatdata and blocked real scraping for 60s+ after
    every backend restart.

This rewrite uses a lightweight direct-HTTP liveness probe (httpx) that:

  1. Never touches FlareSolverr — no Chromium spawn, no CPU runaway.
  2. Never touches the production CircuitBreakerRegistry — probe state
     stays isolated from the scrape path.
  3. Treats a Cloudflare/bot-wall response on the direct probe as
     "site is up, but protected" → HEALTHY, because the production
     scrape path will route through FlareSolverr anyway and the site
     itself is clearly responding.

Response schema is stable — callers in C# depend on it.
"""

import logging
import time
from typing import Optional

import httpx
from fastapi import APIRouter, HTTPException, Query
from pydantic import BaseModel

from integrations.anti_bot.classifier import ResponseClass, ResponseClassifier

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/api/v1/scrapers", tags=["scraper-health"])

# HTTP status code range that counts as "the site responded successfully
# enough for our scraper to proceed". 4xx that signal bot protection
# (403, 503 with cf-mitigated) are handled specially below.
_HTTP_OK_MIN = 200
_HTTP_OK_MAX = 400  # exclusive

# Health-check timeout bounds (ms). Default mirrors the C# caller's contract.
_TIMEOUT_MIN_MS = 1000
_TIMEOUT_MAX_MS = 60000
_TIMEOUT_DEFAULT_MS = 10000
_MS_PER_SECOND = 1000.0

# Hard cap on the direct probe so a hung target can't tie up the worker.
_PROBE_HARD_CAP_MS = 15000


class ScraperHealthResponse(BaseModel):
    """Stable contract for C# ScraperHealthService.HealthCheckResult."""
    scraper_id: int
    healthy: bool
    status_code: Optional[int] = None
    response_time_ms: float
    access_method: str  # "direct", "protected", "unreachable", "unknown"
    error: Optional[str] = None


_classifier = ResponseClassifier()


def _build_probe_headers(user_agent: Optional[str]) -> dict:
    """Browser-shaped headers so a probe doesn't look like a naive scraper.

    The intent is to maximize the chance a healthy site returns its real
    content, not to bypass anti-bot protection. If we get challenged we
    treat that as "site up, protected" rather than "site down".
    """
    headers = {
        "Accept": "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8",
        "Accept-Language": "en-US,en;q=0.9",
        "Accept-Encoding": "gzip, deflate, br",
        "Connection": "keep-alive",
        "Upgrade-Insecure-Requests": "1",
        "Sec-Fetch-Dest": "document",
        "Sec-Fetch-Mode": "navigate",
        "Sec-Fetch-Site": "none",
        "Sec-Fetch-User": "?1",
    }
    if user_agent:
        headers["User-Agent"] = user_agent
    else:
        # A common modern Chrome string. The production scrape path
        # uses a DB-driven UA registry; we don't pull from there because
        # this probe is not allowed to import AntiBotFetcher state.
        headers["User-Agent"] = (
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/131.0.0.0 Safari/537.36"
        )
    return headers


@router.get("/{scraper_id}/health", response_model=ScraperHealthResponse)
async def check_scraper_health(
    scraper_id: int,
    target_url: str = Query(..., description="The URL to test for reachability"),
    user_agent: Optional[str] = Query(None, description="User-Agent to present to the target"),
    timeout_ms: int = Query(
        _TIMEOUT_DEFAULT_MS,
        ge=_TIMEOUT_MIN_MS,
        le=_TIMEOUT_MAX_MS,
        description="Request timeout in ms",
    ),
):
    """
    Test reachability of a scraper's target URL with a lightweight probe.

    Healthy means one of:
      - 2xx/3xx returned from a direct HTTP GET, OR
      - A Cloudflare/bot-protection challenge surfaced. The production
        scrape stack handles those via FlareSolverr; the site itself is
        clearly responding so we don't trip a circuit breaker.

    Unhealthy means: connection error, DNS failure, timeout, 4xx (non-bot),
    or 5xx without bot-protection markers — i.e. things real scrapes would
    fail on the same way.

    No call into AntiBotFetcher or FlareSolverr from this path — that
    coupling was the source of the CPU runaway and the production
    circuit-breaker pollution.
    """
    if not target_url:
        raise HTTPException(status_code=400, detail="target_url is required")

    # Cap whatever the caller requested at the probe hard cap so a single
    # hung target can't pin a worker.
    effective_timeout_ms = min(timeout_ms, _PROBE_HARD_CAP_MS)
    timeout_seconds = effective_timeout_ms / _MS_PER_SECOND

    headers = _build_probe_headers(user_agent)
    start = time.monotonic()

    try:
        timeout = httpx.Timeout(
            connect=min(5.0, timeout_seconds),
            read=timeout_seconds,
            write=min(5.0, timeout_seconds),
            pool=min(5.0, timeout_seconds),
        )
        async with httpx.AsyncClient(timeout=timeout, headers=headers, follow_redirects=True) as client:
            response = await client.get(target_url)
        elapsed_ms = (time.monotonic() - start) * _MS_PER_SECOND
    except httpx.TimeoutException as e:
        elapsed_ms = (time.monotonic() - start) * _MS_PER_SECOND
        logger.info(
            "Scraper %s probe timeout for %s after %.0fms",
            scraper_id, target_url, elapsed_ms,
        )
        return ScraperHealthResponse(
            scraper_id=scraper_id,
            healthy=False,
            status_code=None,
            response_time_ms=elapsed_ms,
            access_method="unreachable",
            error=f"timeout after {elapsed_ms:.0f}ms: {e}",
        )
    except httpx.HTTPError as e:
        elapsed_ms = (time.monotonic() - start) * _MS_PER_SECOND
        logger.info(
            "Scraper %s probe transport error for %s: %s",
            scraper_id, target_url, e,
        )
        return ScraperHealthResponse(
            scraper_id=scraper_id,
            healthy=False,
            status_code=None,
            response_time_ms=elapsed_ms,
            access_method="unreachable",
            error=str(e),
        )
    except Exception as e:  # noqa: BLE001 — best-effort liveness probe
        elapsed_ms = (time.monotonic() - start) * _MS_PER_SECOND
        logger.warning(
            "Scraper %s probe crashed for %s: %s",
            scraper_id, target_url, e,
        )
        return ScraperHealthResponse(
            scraper_id=scraper_id,
            healthy=False,
            status_code=None,
            response_time_ms=elapsed_ms,
            access_method="unknown",
            error=f"probe raised: {e}",
        )

    # Classify what came back. We deliberately use the shared classifier
    # so "is this Cloudflare?" stays consistent with the production path —
    # but we DO NOT feed the result into the CircuitBreakerRegistry.
    classification = _classifier.classify(
        response.text, response.status_code, dict(response.headers)
    )

    status_code = response.status_code
    is_2xx_3xx = _HTTP_OK_MIN <= status_code < _HTTP_OK_MAX

    if is_2xx_3xx and _classifier.is_success(classification):
        access_method = "direct"
        healthy = True
        error = None
    elif classification in (ResponseClass.CLOUDFLARE, ResponseClass.BOT_DETECTION):
        # The site is up — it's actively serving a challenge. Production
        # scrapes route through FlareSolverr and succeed. Reporting this
        # as "unhealthy" would mean every Cloudflare-fronted scraper
        # looks broken every 15 minutes.
        access_method = "protected"
        healthy = True
        error = None
    elif classification == ResponseClass.GEO_BLOCK:
        # Site reachable but blocking our IP. Production path rotates
        # via residential proxy; from a liveness standpoint the site
        # itself is responding.
        access_method = "protected"
        healthy = True
        error = None
    else:
        # 4xx (non-bot), 5xx error pages, empty bodies, etc.
        access_method = "direct"
        healthy = False
        error = (
            f"status={status_code} classification={classification.value}"
        )

    logger.info(
        "Scraper %s health: target=%s healthy=%s status=%s class=%s method=%s time=%.0fms",
        scraper_id,
        target_url,
        healthy,
        status_code,
        classification.value,
        access_method,
        elapsed_ms,
    )

    return ScraperHealthResponse(
        scraper_id=scraper_id,
        healthy=healthy,
        status_code=status_code,
        response_time_ms=elapsed_ms,
        access_method=access_method,
        error=error,
    )
