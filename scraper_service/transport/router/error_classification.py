"""Error-text classification helpers for the router.

Hard errors fail identically on every worker; transient errors warrant
failover. Hard-error detection runs BEFORE transient detection because
e.g. "HTTP 500" also matches the transient "HTTP 5" prefix otherwise.
"""

from __future__ import annotations


# Transient HTTP status codes that trigger failover to the next worker.
_TRANSIENT_STATUS = {500, 502, 503, 504, 408, 425, 429}

# Error substrings that indicate a transient failure when we only have
# a string-valued error from TransportResponse.error rather than a
# structured HTTP status. Matches what ``httpx`` raises.
_TRANSIENT_ERROR_MARKERS = (
    "timeout",
    "connect",
    "connection",
    "reset by peer",
    "broken pipe",
    "read error",
    "temporarily unavailable",
    "HTTP 5",
    "HTTP 429",
    "HTTP 408",
    "HTTP 425",
)

# Error substrings that indicate a CLIENT-side / non-retryable failure.
# Failing over to another worker just wastes the next server's slot and
# produces the same error. When we see one of these, surface it to the
# caller immediately without continuing down the chain. Hard-error
# detection runs BEFORE transient detection because e.g. "HTTP 500" also
# matches the transient "HTTP 5" prefix otherwise.
_HARD_ERROR_MARKERS = (
    "input too large",
    "tokens) is too large",
    "is too large to process",
    "context shift",
    "tokenization failed",
    "token count mismatch",
    "model not found",
    "unsupported parameter",
    "chat template",
    "capability not supported",
    "grammars not supported",
)


def is_transient_error(error_text: str) -> bool:
    if not error_text:
        return False
    lowered = error_text.lower()
    for marker in _TRANSIENT_ERROR_MARKERS:
        if marker.lower() in lowered:
            return True
    return False


def is_hard_error(error_text: str) -> bool:
    """Return True when ``error_text`` is a known client-side failure.

    Hard errors will fail identically on every worker; retrying wastes
    the next server's concurrency slot. The dispatch loop returns
    immediately instead of failing over.
    """
    if not error_text:
        return False
    lowered = error_text.lower()
    for marker in _HARD_ERROR_MARKERS:
        if marker in lowered:
            return True
    return False
