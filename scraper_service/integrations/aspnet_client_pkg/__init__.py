"""Sub-package implementation of :mod:`integrations.aspnet_http_client`.

The original 1162-line module was split into focused mixins. The public
import path (``from integrations.aspnet_http_client import AspNetHttpClient,
get_aspnet_http_client, set_aspnet_http_client, cleanup_aspnet_http_client,
CircuitBreaker, CircuitState``) continues to work unchanged via re-export.
"""
from .base import CircuitBreaker, CircuitState, _AspNetClientBase
from .llm_routing import _LlmRoutingMixin
from .scraper_lifecycle import _ScraperLifecycleMixin
from .semantic_fixtures import _SemanticFixturesMixin
from .monitoring import _MonitoringMixin


class AspNetHttpClient(
    _LlmRoutingMixin,
    _ScraperLifecycleMixin,
    _SemanticFixturesMixin,
    _MonitoringMixin,
    _AspNetClientBase,
):
    """HTTP client for non-streaming calls to the ASP.NET backend.

    All stream-based callbacks (status, progress, listings, heartbeat,
    captures, analysis, enrichment, fixtures…) live on
    :class:`integrations.callback_publisher.CallbackPublisher`.
    """


# ── Process-global singleton ───────────────────────────────────────

import logging
from typing import Optional

logger = logging.getLogger(__name__)
_aspnet_http_client: Optional[AspNetHttpClient] = None


def get_aspnet_http_client() -> AspNetHttpClient:
    """Return the process-global :class:`AspNetHttpClient`, creating it lazily."""
    global _aspnet_http_client
    if _aspnet_http_client is None:
        _aspnet_http_client = AspNetHttpClient()
        logger.info("Global AspNetHttpClient initialized")
    return _aspnet_http_client


def set_aspnet_http_client(client: AspNetHttpClient) -> None:
    """Install a pre-built client as the process-global instance (used by DI)."""
    global _aspnet_http_client
    _aspnet_http_client = client


async def cleanup_aspnet_http_client() -> None:
    global _aspnet_http_client
    if _aspnet_http_client is not None:
        try:
            await _aspnet_http_client.close()
        finally:
            _aspnet_http_client = None


__all__ = [
    "AspNetHttpClient",
    "CircuitBreaker",
    "CircuitState",
    "get_aspnet_http_client",
    "set_aspnet_http_client",
    "cleanup_aspnet_http_client",
]
