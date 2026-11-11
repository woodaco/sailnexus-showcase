"""JSON parsing helpers that swallow empty-body and malformed-JSON noise.

Several backend endpoints return HTTP 200 with an empty body when the
requested resource has no data yet (e.g. user preferences that haven't
been set, tool-calling config that hasn't been configured, market
history that hasn't been populated). Calling ``response.json()`` on an
empty body raises ``json.JSONDecodeError: Expecting value: line 1
column 1 (char 0)`` — a misleading message that made operators think
something was corrupt.

This module centralizes the empty-body + malformed-JSON guard so every
caller gets the same defensive behavior with a single source of truth
for what counts as "not data" vs. "broken data".
"""

from __future__ import annotations

import json
import logging
from typing import Any, Optional

logger = logging.getLogger(__name__)

# Length of the body slice included in DEBUG logs when JSON parsing fails.
# Long enough to identify the source, short enough to avoid log spam.
_PARSE_FAIL_PREVIEW_CHARS = 200

# Prefixes that indicate the response body is HTML (an app-shell 404 served
# in place of a missing JSON endpoint). Detected up front so operators get
# an actionable "endpoint missing" diagnostic instead of a JSON parse error.
_HTML_PREFIXES = ("<!DOCTYPE", "<!doctype", "<html", "<HTML")


def safe_parse_response(response: Any, *, context: str = "") -> Optional[Any]:
    """Parse a response-like object's body as JSON, returning ``None`` on
    empty body or malformed content.

    Accepts any object with a ``.text`` attribute (httpx Response, requests
    Response, aiohttp ClientResponse after ``.text()``). Empty or
    whitespace-only bodies return ``None`` silently at DEBUG level.
    Malformed JSON returns ``None`` and logs at DEBUG with the context
    tag so operators can locate the source if needed.

    Args:
    response: Object exposing ``.text`` (str). Pass the awaited body
    for async clients.
    context: Optional label for log messages (e.g.
    ``"tool_calling_config"``). Defaults to empty string.

    Returns:
    Parsed JSON value (dict/list/primitive) on success, ``None`` on
    empty body or parse failure.
    """
    try:
        text = getattr(response, "text", None)
    except Exception:
        text = None

    if text is None:
        # Some async response objects expose.text as a coroutine — callers
        # should have awaited it first. Log once and bail.
        logger.debug(
            "safe_parse_response: response has no .text attribute%s",
            f" ({context})" if context else "",
        )
        return None

    if not isinstance(text, str):
        # Defensive: some wrappers return bytes. Decode or bail.
        try:
            text = text.decode("utf-8") if hasattr(text, "decode") else str(text)
        except Exception:
            logger.debug(
                "safe_parse_response: response.text is %s, not decodeable%s",
                type(text).__name__, f" ({context})" if context else "",
            )
            return None

    if not text.strip():
        logger.debug(
            "safe_parse_response: empty body%s — returning None",
            f" ({context})" if context else "",
        )
        return None

    # Short-circuit: the SvelteKit app serves an HTML 404 page for unknown
    # routes on the shared host, so probing a non-existent .NET endpoint
    # returns the app shell instead of a JSON error. Detecting this up
    # front gives operators an actionable "endpoint missing" diagnostic
    # instead of a misleading "JSON parse failed".
    stripped = text.lstrip()
    if stripped.startswith(_HTML_PREFIXES):
        logger.debug(
            "safe_parse_response: backend returned HTML%s — endpoint likely "
            "missing on .NET side; skipping",
            f" ({context})" if context else "",
        )
        return None

    try:
        return json.loads(text)
    except json.JSONDecodeError as exc:
        # Log first _PARSE_FAIL_PREVIEW_CHARS of the malformed payload at
        # DEBUG so the failure is discoverable without polluting WARNING logs.
        preview = text[:_PARSE_FAIL_PREVIEW_CHARS].replace("\n", " ")
        logger.debug(
            "safe_parse_response: JSON parse failed%s: %s; body preview=%r",
            f" ({context})" if context else "",
            exc, preview,
        )
        return None


def safe_parse_text(text: Optional[str], *, context: str = "") -> Optional[Any]:
    """Same as :func:`safe_parse_response` but for a raw string body.

    Useful when the caller has already read the body (e.g. loaded from
    disk, or awaited a coroutine) and just wants the tolerant parser.
    """
    if text is None or not text.strip():
        logger.debug(
            "safe_parse_text: empty input%s",
            f" ({context})" if context else "",
        )
        return None
    try:
        return json.loads(text)
    except json.JSONDecodeError as exc:
        preview = text[:_PARSE_FAIL_PREVIEW_CHARS].replace("\n", " ")
        logger.debug(
            "safe_parse_text: parse failed%s: %s; preview=%r",
            f" ({context})" if context else "",
            exc, preview,
        )
        return None


__all__ = ["safe_parse_response", "safe_parse_text"]
