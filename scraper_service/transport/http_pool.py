"""Single process-wide HTTP client pool for the scraper service.

Every outbound HTTP call (LLM providers, internal backend, image downloads,
FlareSolverr, webhooks, tool/definitions/web-search, adaptive discovery)
goes through one of the kind-tuned :class:`httpx.AsyncClient` instances
managed here. The canonical scraping fetch path
(``integrations/anti_bot/fetcher.py``) is the only exception — it has its
own tuning and owns the anti-bot lifecycle.

Lifecycle:
  - clients are created lazily on first :func:`get_client` call
  - :func:`close_all` is wired into the FastAPI shutdown hook
  - legacy aliases :func:`get_llm_http_pool` / :func:`close_llm_http_pool`
    remain for one iteration and resolve to :data:`HttpClientKind.Llm`
"""

from __future__ import annotations

import asyncio
import logging
from enum import Enum

import httpx

logger = logging.getLogger(__name__)


class HttpClientKind(str, Enum):
    """Purpose-tagged client kinds.

    Each kind maps to a single process-wide ``httpx.AsyncClient`` with
    timeouts, pool limits, and HTTP/2 chosen for that workload class.
    """

    Llm = "llm"                    # 120s+ read, HTTP/2 off, high pool
    Internal = "internal"          # 10s, internal service-to-service
    Image = "image"                # 30s, large read buffers for binary
    Flaresolverr = "flaresolverr"  # 240s, matches anti-bot maxTimeout
    Provider = "provider"          # 60s, LLM provider API calls
    Webhook = "webhook"            # 15s, external webhooks (n8n, etc.)
    Discovery = "discovery"        # 30s, adaptive-discovery crawls
    Tool = "tool"                  # 30s, tool/definitions/web_search


def _build(kind: HttpClientKind) -> httpx.AsyncClient:
    """Construct the client for ``kind`` with its bespoke tuning."""
    if kind is HttpClientKind.Llm:
        # Long generations: read up to 300s (matches prior LLM pool).
        return httpx.AsyncClient(
            timeout=httpx.Timeout(connect=10.0, read=300.0, write=30.0, pool=10.0),
            limits=httpx.Limits(max_connections=40, max_keepalive_connections=20),
            http2=False,
        )
    if kind is HttpClientKind.Internal:
        return httpx.AsyncClient(
            timeout=httpx.Timeout(connect=5.0, read=10.0, write=10.0, pool=5.0),
            limits=httpx.Limits(max_connections=50, max_keepalive_connections=20),
            http2=False,
        )
    if kind is HttpClientKind.Image:
        return httpx.AsyncClient(
            timeout=httpx.Timeout(connect=10.0, read=30.0, write=10.0, pool=10.0),
            limits=httpx.Limits(max_connections=50, max_keepalive_connections=20),
            follow_redirects=True,
            http2=True,
        )
    if kind is HttpClientKind.Flaresolverr:
        return httpx.AsyncClient(
            timeout=httpx.Timeout(connect=10.0, read=240.0, write=30.0, pool=10.0),
            limits=httpx.Limits(max_connections=20, max_keepalive_connections=10),
            http2=False,
        )
    if kind is HttpClientKind.Provider:
        return httpx.AsyncClient(
            timeout=httpx.Timeout(connect=10.0, read=60.0, write=30.0, pool=10.0),
            limits=httpx.Limits(max_connections=30, max_keepalive_connections=15),
            http2=True,
        )
    if kind is HttpClientKind.Webhook:
        return httpx.AsyncClient(
            timeout=httpx.Timeout(connect=5.0, read=15.0, write=10.0, pool=5.0),
            limits=httpx.Limits(max_connections=20, max_keepalive_connections=10),
            follow_redirects=True,
            http2=False,
        )
    if kind is HttpClientKind.Discovery:
        return httpx.AsyncClient(
            timeout=httpx.Timeout(connect=10.0, read=30.0, write=10.0, pool=10.0),
            limits=httpx.Limits(max_connections=30, max_keepalive_connections=15),
            follow_redirects=True,
            http2=True,
        )
    if kind is HttpClientKind.Tool:
        return httpx.AsyncClient(
            timeout=httpx.Timeout(connect=10.0, read=30.0, write=10.0, pool=10.0),
            limits=httpx.Limits(max_connections=20, max_keepalive_connections=10),
            follow_redirects=True,
            http2=True,
        )
    raise ValueError(f"Unknown HttpClientKind: {kind!r}")


_clients: dict[HttpClientKind, httpx.AsyncClient] = {}
_lock = asyncio.Lock()


def get_client(kind: HttpClientKind) -> httpx.AsyncClient:
    """Return the process-wide :class:`httpx.AsyncClient` for ``kind``.

    First call for a kind lazily constructs the client. Subsequent calls
    reuse the same instance so connections and HTTP/2 sessions are
    shared.
    """
    existing = _clients.get(kind)
    if existing is not None and not existing.is_closed:
        return existing
    client = _build(kind)
    _clients[kind] = client
    logger.info("Created HTTP client pool kind=%s", kind.value)
    return client


async def close_all() -> None:
    """Close every cached client. Called from FastAPI shutdown."""
    async with _lock:
        to_close = list(_clients.items())
        _clients.clear()
    for kind, client in to_close:
        try:
            if not client.is_closed:
                await client.aclose()
                logger.info("Closed HTTP client pool kind=%s", kind.value)
        except Exception as exc:  # best-effort during shutdown
            logger.debug("Error closing pool kind=%s: %s", kind.value, exc)


# ---------------------------------------------------------------------------
# Backwards-compatible aliases (one-iteration shim — do not add new callers)
# ---------------------------------------------------------------------------

def get_llm_http_pool() -> httpx.AsyncClient:
    """Deprecated alias for ``get_client(HttpClientKind.Llm)``."""
    return get_client(HttpClientKind.Llm)


async def close_llm_http_pool() -> None:
    """Deprecated alias that closes only the LLM pool."""
    client = _clients.pop(HttpClientKind.Llm, None)
    if client is not None and not client.is_closed:
        await client.aclose()


__all__ = [
    "HttpClientKind",
    "get_client",
    "close_all",
    "get_llm_http_pool",
    "close_llm_http_pool",
]
