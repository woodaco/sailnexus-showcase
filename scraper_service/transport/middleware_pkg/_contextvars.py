"""Shared contextvars used to bridge worker → middleware signals.

A ``QueuedServerWorker`` knows which server it ran a request on, but by
the time the response reaches ``LoggingMiddleware`` we either don't have
a response object at all (failure / timeout / exception paths) or it has
been unwrapped to a raw type (embed returns ``list[list[float]]``). A
contextvar is the asyncio-safe way to pass the worker's identity up to
the logging frame in the same task.

Set by ``QueuedServerWorker._run_one`` before invoking the execute
coroutine; read by ``LoggingMiddleware._submit_audit_log`` and
``LoggingMiddleware._submit_embed_audit_log`` as the failure-path
fallback when the response object lacks metadata.
"""

from __future__ import annotations

import contextvars
from typing import Optional

# Cache-hit signal — embed-only because the chat/vision/tool paths can
# attach ``cache_hit`` directly to their ``TransportResponse`` object.
# Embed returns ``list[list[float]]`` so we need this bridge.
_embed_cache_hit: contextvars.ContextVar[bool] = contextvars.ContextVar(
    "_embed_cache_hit", default=False,
)

# Server identity, set by the worker for every op. The chat / vision /
# tool paths also stamp identity onto ``response.metadata`` on success;
# the contextvars are the source of truth on failure paths and the
# embed path (which unwraps the response before LoggingMiddleware sees it).
_resp_server_id: contextvars.ContextVar[Optional[int]] = contextvars.ContextVar(
    "_resp_server_id", default=None,
)
_resp_server_name: contextvars.ContextVar[Optional[str]] = contextvars.ContextVar(
    "_resp_server_name", default=None,
)
_resp_server_url: contextvars.ContextVar[Optional[str]] = contextvars.ContextVar(
    "_resp_server_url", default=None,
)
