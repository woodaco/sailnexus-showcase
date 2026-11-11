"""Module-level helpers shared across the callback publisher mixins."""
from __future__ import annotations

import html
import logging
from typing import Any, Optional, Union

import pydantic
import redis.exceptions as _redis_exc

logger = logging.getLogger(__name__)

# Errors that can be raised when building a Pydantic payload or publishing
# to a Redis stream. Used as the narrow ``except`` tuple across every
# callback-publisher mixin.
PUBLISH_ERRORS = (
    pydantic.ValidationError,
    _redis_exc.RedisError,
    TypeError,
    ValueError,
    KeyError,
    AttributeError,
)


def _coerce_run_id(run_id: Union[int, str]) -> int:
    """Coerce a run_id to int for the int-only streams schema."""
    if isinstance(run_id, int):
        return run_id
    s = str(run_id)
    if s.isdigit():
        return int(s)
    return abs(hash(s)) % (10 ** 8)


def _decode_entities(value: Optional[str]) -> Optional[str]:
    """Decode HTML entities in extracted text fields (T-0429).

    Some upstream sources (RSS, JSON-LD, OpenGraph, BS4 fragments) deliver
    HTML-encoded strings such as ``S&amp;S 46``. The frontend renders user
    text via Svelte's text interpolation which (correctly) escapes ``&``
    to ``&amp;`` again — so an encoded value lands as ``&amp;`` on screen.
    The "stop bad data at the source" rule says decode once at the wire
    boundary, before listings ever cross into .NET. This is the single
    canonical fix point: every Python → .NET listings stream message
    flows through ``report_listings_found`` here, regardless of which
    extractor (LLM, JSON-LD, BS4, OpenGraph) produced it.

    Idempotent: at most two passes to absorb double-encoded inputs
    (``&amp;amp;`` → ``&amp;`` → ``&``); a bare ``&`` is left alone.
    """
    if value is None:
        return None
    if not isinstance(value, str):
        return value
    decoded = value
    for _ in range(2):
        nxt = html.unescape(decoded)
        if nxt == decoded:
            break
        decoded = nxt
    return decoded


def _model_dump(obj: Any) -> Any:
    """Best-effort conversion of a Pydantic/dataclass/dict to a plain dict."""
    if obj is None:
        return None
    if isinstance(obj, dict):
        return obj
    if hasattr(obj, "model_dump"):
        return obj.model_dump()
    if hasattr(obj, "__dict__"):
        return dict(obj.__dict__)
    return obj
