"""Service-availability cache and background poller for the fixture pipeline.

The /status endpoint previously called ``_check_service_available`` twice
synchronously (flaresolverr + LLM) on every request. Each call has a 5s
HTTP timeout, so /status could block up to 10s. The admin dashboard polls
/status every ~3s, which caused every poll to time out with
"Request to Python service timed out" banners. Fix: a single background
poller updates the shared cache every 10s; the hot /status path reads cache.

The cache itself lives in :mod:`._state` so every consumer (status route,
poller, lifespan-shutdown handler) shares one source of truth.
"""

import asyncio
import logging
import time

from transport.http_pool import HttpClientKind, get_client

from . import _state

logger = logging.getLogger(__name__)


def _compute_llm_models_url() -> str:
    """Canonical LLM /v1/models URL from the current config.

    Mirrors the normalization the /status handler used to do inline; hoisted
    so the background poller and the endpoint read the same value.
    """
    from config import config
    llm_raw = config.get("LLM_URL") or ""
    llm_url = llm_raw.replace("/v1/completions", "").replace("/v1/chat/completions", "")
    if llm_url and not llm_url.endswith("/v1/models"):
        base = llm_url.rstrip("/")
        if "/v1/" in base:
            base = base.split("/v1/")[0]
        return base + "/v1/models"
    return llm_url or ""


async def _refresh_service_cache_once() -> None:
    """One-shot refresh of the service-availability cache.

    Runs the two probes in PARALLEL (was sequential in the old endpoint
    body) to cap wall time at the slowest probe instead of the sum.
    """
    from config import config
    flaresolverr_url = config.get("FLARESOLVERR_URL") or ""
    llm_models_url = _compute_llm_models_url()

    # Run both probes in parallel; cap total wall time at the slowest.
    flare_task = asyncio.create_task(
        _check_service_available(flaresolverr_url, service_type="flaresolverr")
        if flaresolverr_url else asyncio.sleep(0, result=False)  # type: ignore[arg-type]
    )
    llm_task = asyncio.create_task(
        _check_service_available(llm_models_url, service_type="llm")
        if llm_models_url else asyncio.sleep(0, result=False)  # type: ignore[arg-type]
    )
    flare_ok, llm_ok = await asyncio.gather(
        flare_task, llm_task, return_exceptions=True
    )

    _state._service_cache["flaresolverr_available"] = (
        bool(flare_ok) if not isinstance(flare_ok, BaseException) else False
    )
    _state._service_cache["llm_available"] = (
        bool(llm_ok) if not isinstance(llm_ok, BaseException) else False
    )
    _state._service_cache["last_flaresolverr_url"] = flaresolverr_url
    _state._service_cache["last_llm_url"] = llm_models_url
    _state._service_cache["last_update"] = time.time()


async def _service_cache_poller(interval_seconds: float = 10.0) -> None:
    """Background task: refresh the service cache every `interval_seconds`.

    Silently swallows errors per iteration so a transient failure doesn't
    kill the loop. Cancelled on app shutdown via its parent Task.
    """
    while True:
        try:
            await _refresh_service_cache_once()
        except asyncio.CancelledError:
            raise
        except Exception as exc:
            logger.debug(f"Service cache refresh failed: {exc}")
        await asyncio.sleep(interval_seconds)


def start_service_cache_poller() -> None:
    """Idempotent: launch the background poller if not already running.

    Called from the app lifespan in main.py. Doing an immediate synchronous
    first refresh would block startup; instead the task kicks off, runs
    its first iteration within ~0s of the event loop picking it up, and
    the first /status call that arrives before the first refresh sees
    last_update=0 and treats both services as down — exactly the behavior
    we want during cold boot.
    """
    if _state._service_cache_poller_task is not None and not _state._service_cache_poller_task.done():
        return
    loop = asyncio.get_event_loop()
    _state._service_cache_poller_task = loop.create_task(_service_cache_poller())
    logger.info("Fixture pipeline: started background service-availability poller")


async def _check_service_available(url: str, timeout: float = 5.0,
                                   service_type: str = "generic") -> bool:
    """Check if a service is reachable via HTTP.

    Args:
        url: Service URL to check.
        timeout: HTTP request timeout in seconds.
        service_type: One of "flaresolverr", "llm", or "generic".
            Determines the health-check protocol used.
    """
    try:
        client = get_client(HttpClientKind.Internal)
        if service_type == "flaresolverr":
            # Solver health via root GET — works for BOTH FlareSolverr (200) and
            # Byparr (301 -> /docs). Anything < 500 means the solver is up. Do
            # NOT probe sessions.list: Byparr returns HTTP 500 for it, which
            # wrongly reported a healthy Byparr as down.
            base = url.rstrip("/")
            try:
                resp = await client.get(base + "/", timeout=timeout, follow_redirects=True)
                if resp.status_code < 500:
                    return True
            except Exception as e:
                logger.debug(f"solver GET health check failed for {base}/, trying POST fallback: {e}")
            # Fallback for a solver that doesn't serve a root page: a stateless
            # request.get probe (Byparr-safe; never sessions.list).
            try:
                resp = await client.post(
                    base + "/v1",
                    json={"cmd": "request.get", "url": "https://example.com", "maxTimeout": 30000},
                    timeout=timeout,
                )
                return resp.status_code == 200
            except Exception:
                return False
        else:
            resp = await client.get(url)
            return resp.status_code == 200
    except Exception as e:
        logger.debug(f"Service check failed for {url} (type={service_type}): {e}")
        return False
