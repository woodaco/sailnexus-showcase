"""CallbackPublisher — the single stream-based callback surface for Python.

Every scraper → backend event flows through this class to Redis Streams.
.NET consumes the streams and updates its DB / SignalR / domain services
from there.

Residual HTTP concerns (config polling, LLM log batches, CF interaction
persistence, model-lab callbacks, domain-strategy learner persistence,
cancellation acknowledgement) live in
:class:`integrations.aspnet_http_client.AspNetHttpClient`.

This module is a compatibility shim: the implementation has been split
into the ``integrations.callback_publisher_parts`` sub-package
(helpers / run_lifecycle / progress / listings_captures / worker_errors
/ semantic_results / broadcasts / fixtures). ``CallbackPublisher`` is
composed from those leaves; the public surface (class,
``get_callback_publisher``/``set_callback_publisher`` and
``_decode_entities``) is unchanged.
"""
from __future__ import annotations

from typing import Optional

from integrations.callback_publisher_parts import (  # noqa: F401
    CallbackPublisher,
    _coerce_run_id,
    _decode_entities,
    _model_dump,
)


# ── Process-global singleton ───────────────────────────────────────

_callback_publisher: Optional[CallbackPublisher] = None


def get_callback_publisher() -> Optional[CallbackPublisher]:
    """Return the process-global :class:`CallbackPublisher`, or ``None``
    if it has not been wired up yet (test mode / Redis unavailable).

    Callers should handle ``None`` gracefully: the stream is optional
    and its absence means "backend won't see this event" — not "crash".
    """
    return _callback_publisher


def set_callback_publisher(publisher: Optional[CallbackPublisher]) -> None:
    """Install a pre-built publisher as the process-global instance."""
    global _callback_publisher
    _callback_publisher = publisher


__all__ = [
    "CallbackPublisher",
    "get_callback_publisher",
    "set_callback_publisher",
    "_coerce_run_id",
    "_decode_entities",
    "_model_dump",
]
