"""Transport middleware stack.

Three middleware classes wrap any ``LlmTransport`` and add a cross-cutting
concern without forcing every call site to know about it:

- :class:`TokenBudgetMiddleware` — hard-fails requests that would exceed
 the usable token window. Replaces the old per-request warn-and-clamp
 behavior inside ``llm_client``.

- :class:`LoggingMiddleware` — funnels every request through
 ``LlmRequestLogger`` so every call is observable from the admin UI.
 No call site can bypass logging by construction.

- :class:`CachingMiddleware` — wraps chat / embed / vision calls in
 the existing ``llm_response_cache``. Streaming and tool calling are NOT
 cached: streams are uncacheable and tool loops carry hidden state.

All three implement :class:`transport.protocol.LlmTransport` so they
compose transparently. The wiring order (from the outside in) is:

 TokenBudgetMiddleware
 LoggingMiddleware
 CachingMiddleware
 CompositeTransport # concrete inner, Phase 3e

Token budget validation happens FIRST so we never pay a cache lookup or
a log round-trip for a prompt we already know is too large.
"""

from transport.middleware_pkg.budget import TokenBudgetMiddleware
from transport.middleware_pkg.logging import LoggingMiddleware
from transport.middleware_pkg.caching import CachingMiddleware

__all__ = [
    "TokenBudgetMiddleware",
    "LoggingMiddleware",
    "CachingMiddleware",
]
