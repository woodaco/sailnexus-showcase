"""ASP.NET HTTP Client — non-streaming HTTP calls from the Python scraper.

This module is a thin re-export shim. The implementation lives in
:mod:`integrations.aspnet_client_pkg`, split across focused mixin modules:

- ``base``: circuit breaker, signing, low-level _make_request / retry plumbing
- ``llm_routing``: LLM server / provider / model-type-route / seed-URL fetch
- ``scraper_lifecycle``: scraper config, cancellation ack, managed-LLM
  instance lifecycle, LLM logs / usage / health reporting
- ``semantic_fixtures``: CF interactions, rejections, fixture seeding,
  anti-bot domain strategies, model-lab callbacks
- ``monitoring``: close, metrics, circuit-breaker status, health check

Stream-eligible callbacks (status, progress, listings, heartbeat, analysis,
market, recommendations, learning, captures, enrichment, fixtures, workers)
live in ``integrations.callback_publisher.CallbackPublisher`` and are
delivered via Redis Streams — *not* via this client.

Run-cancellation polling (`should_continue_run`) is also removed — use
``integrations.cancellation_signal.CancellationSignal.is_cancel_requested``
instead. The HTTP endpoint for *acknowledging* a cancellation still lives
here because .NET needs to transition the run state from "Cancelling" to
"Cancelled" once Python has wound down.
"""
from integrations.aspnet_client_pkg import (
    AspNetHttpClient,
    CircuitBreaker,
    CircuitState,
    cleanup_aspnet_http_client,
    get_aspnet_http_client,
    set_aspnet_http_client,
)

__all__ = [
    "AspNetHttpClient",
    "CircuitBreaker",
    "CircuitState",
    "cleanup_aspnet_http_client",
    "get_aspnet_http_client",
    "set_aspnet_http_client",
]
