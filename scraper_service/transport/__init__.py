"""LLM transport layer.

This package owns all LLM I/O for SailNexus. Every text, vision, embedding,
and tool-calling call goes through the LlmTransport protocol — there are no
sidecar HTTP paths, no duplicate payload builders, and no hardcoded limits.

Current exports:
- :class:`TokenBudget`: the single authority for prompt/response accounting.
- :class:`LlmTransport` protocol + request/response dataclasses.
- :mod:`payload_builder`: the single canonical place LLM payload shapes live.
- :class:`ToolCallingLoop`: the single agentic tool-calling loop.
- Middleware classes: TokenBudget, Logging, Caching.
- :func:`build_transport`: compose the middleware stack over an inner transport.

Future modules (Phase 3e): local_transport.py, cloud_transport.py,
composite_transport.py.
"""

from typing import Optional

from transport.middleware import (
    CachingMiddleware,
    LoggingMiddleware,
    TokenBudgetMiddleware,
)
from transport.payload_builder import (
    build_chat_payload,
    build_embed_payload,
    build_tool_payload,
    build_vision_payload,
    is_ollama_server,
    parse_chat_response,
    parse_embed_response,
)
from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    LlmTransport,
    StreamChunk,
    ToolRequest,
    TransportResponse,
    VisionRequest,
)
from transport.token_budget import (
    TokenBudget,
    TokenBudgetError,
    TokenBudgetExceededError,
)
from transport.tool_loop import (
    ToolCallingLoop,
    ToolInvocation,
    ToolLoopOutcome,
    ToolResult,
)
from transport.http_pool import (
    HttpClientKind,
    get_client,
    close_all,
    get_llm_http_pool,
    close_llm_http_pool,
)
from transport.model_loading import (
    MODEL_LOADING_ERRORS,
    is_model_loading_error,
    wait_for_model_ready,
    trigger_model_load,
)
from transport.provider_routing import (
    model_type_for_operation,
    get_route_chain,
)
from transport.transport_lifecycle import (
    ensure_transport_ready,
    reconfigure_transport,
    shutdown_transport,
)


def build_transport(inner: Optional[LlmTransport] = None) -> LlmTransport:
    """Wrap an inner transport with the middleware stack.

    Order (outermost first):

    1. ``TokenBudgetMiddleware`` — hard fail on oversized prompts.
    2. ``LoggingMiddleware`` — log every request to :class:`LlmRequestLogger`.
    3. ``EmbeddingPreprocessor`` — chunk oversized embed inputs, aggregate
       chunk vectors back to one vector per original input. Only touches
       ``embed``; pass-through for chat/vision/tools.
    4. ``CachingMiddleware`` — reuse prior chat/embed/vision responses.

    The middleware layers are composition, not inheritance. Each one
    implements ``LlmTransport``, so they stack transparently.

    If ``inner`` is not provided, the factory constructs a bare
    :class:`CompositeTransport` with ``LocalLlmTransport`` +
    ``CloudLlmTransport`` but no balancer/providers wired. This is
    the fallback path — production callers should invoke
    :func:`transport.transport_lifecycle.ensure_transport_ready` at
    startup which constructs the stack with balancer + providers
    populated from DB config.
    """
    from transport.response_cache import get_response_cache
    from transport.embedding_preprocessor import EmbeddingPreprocessor
    from config import get_config

    if inner is None:
        from transport.composite_transport import CompositeTransport
        from transport.local_transport import LocalLlmTransport
        from transport.cloud_transport import CloudLlmTransport
        inner = CompositeTransport(
            local_transport=LocalLlmTransport(),
            cloud_transport=CloudLlmTransport(),
        )

    # Embedding preprocessor sits BELOW the cache so cache keys reflect
    # the original caller input (one input = one cache entry), not the
    # chunked intermediate. It sits ABOVE the raw transport so inner
    # layers still see a single flat batch of chunks.
    try:
        cfg = get_config()
        embed_ctx = cfg.llm.embedding_context_size
    except Exception:
        # Config not loaded yet (e.g., import-time build before lifespan
        # runs). Safe default — Nomic v1.5 ceiling. ensure_transport_ready
        # rebuilds the stack once the real config arrives.
        embed_ctx = 8192

    cached = CachingMiddleware(inner, get_response_cache())
    preprocessed = EmbeddingPreprocessor(cached, embedding_context_size=embed_ctx)

    # LoggingMiddleware lazy-resolves the logger singleton on every call
    # (see ``middleware.py``). That means the transport can be built here
    # at import time, and lifespan can install the logger later via
    # ``set_llm_request_logger`` — no re-wiring needed.
    logged = LoggingMiddleware(preprocessed)
    budgeted = TokenBudgetMiddleware(logged)
    return budgeted


_transport_singleton: Optional[LlmTransport] = None


def get_transport() -> LlmTransport:
    """Return the process-wide default :class:`LlmTransport` instance.

    First call constructs the middleware stack wrapping the
    ``LlmClient`` adapter. Subsequent calls return the same instance so
    the cache is shared across call sites.

    Tests can reset via :func:`reset_transport_for_tests`.
    """
    global _transport_singleton
    if _transport_singleton is None:
        _transport_singleton = build_transport()
    return _transport_singleton


def reset_transport_for_tests() -> None:
    """Drop the singleton so the next :func:`get_transport` rebuilds it.

    Only for use in test fixtures; production code should never call this.
    """
    global _transport_singleton
    _transport_singleton = None


__all__ = [
    # Token budget
    "TokenBudget",
    "TokenBudgetError",
    "TokenBudgetExceededError",
    # Protocol + request/response dataclasses
    "LlmTransport",
    "ChatRequest",
    "EmbedRequest",
    "VisionRequest",
    "ToolRequest",
    "TransportResponse",
    "StreamChunk",
    # Payload builder pure functions
    "build_chat_payload",
    "build_tool_payload",
    "build_embed_payload",
    "build_vision_payload",
    "parse_chat_response",
    "parse_embed_response",
    "is_ollama_server",
    # Tool loop
    "ToolCallingLoop",
    "ToolInvocation",
    "ToolResult",
    "ToolLoopOutcome",
    # Middleware
    "TokenBudgetMiddleware",
    "LoggingMiddleware",
    "CachingMiddleware",
    # Factory
    "build_transport",
    "get_transport",
    "reset_transport_for_tests",
    # HTTP pool
    "HttpClientKind",
    "get_client",
    "close_all",
    "get_llm_http_pool",
    "close_llm_http_pool",
    # Model loading
    "MODEL_LOADING_ERRORS",
    "is_model_loading_error",
    "wait_for_model_ready",
    "trigger_model_load",
    # Provider routing
    "model_type_for_operation",
    "get_route_chain",
    # Lifecycle
    "ensure_transport_ready",
    "reconfigure_transport",
    "shutdown_transport",
]
