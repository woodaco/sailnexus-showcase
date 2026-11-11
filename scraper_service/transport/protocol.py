"""Transport protocol and request/response dataclasses.

The `LlmTransport` Protocol is the single public API every caller uses to
talk to an LLM. Text, vision, embedding, and tool-calling flows all go
through a `LlmTransport` instance.

There are no sidecar HTTP paths, no duplicate payload builders, and no
hardcoded limits. Middleware layers (TokenBudgetMiddleware,
LoggingMiddleware, CachingMiddleware) compose around the protocol to add
concerns without forcing every call site to know about them.

Phase 3c ships the protocol + the extracted payload builder. The concrete
implementations (LocalLlmTransport, CloudLlmTransport, CompositeTransport)
land in Phase 3e. In the meantime, `llm_client.py` hosts an adapter that
exposes its existing public surface behind the protocol so the middleware
stack can start wrapping real calls.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, AsyncIterator, Optional, Protocol, runtime_checkable

from transport.token_budget import TokenBudget


@dataclass(frozen=True)
class ChatRequest:
    """A single chat-completion request.

    The `budget` field is required — callers cannot construct a ChatRequest
    without an explicit TokenBudget. This prevents the old "optional budget,
    silently clamp at 70%" pattern from reappearing in new code.
    """

    messages: list[dict[str, Any]]
    model: str
    budget: TokenBudget
    operation_type: str = "chat"
    response_format: Optional[dict[str, Any]] = None
    json_mode: bool = False
    temperature: Optional[float] = None
    top_p: Optional[float] = None
    top_k: Optional[int] = None
    max_tokens: Optional[int] = None
    stop: Optional[list[str]] = None
    stream: bool = False
    metadata: Optional[dict[str, Any]] = None
    # Reasoning-capable models (Qwen3, DeepSeek-R1, QwQ, GLM-Flash) emit
    # an inline ``<think>…</think>`` block by default. For structured
    # extraction / tool calling / deterministic analysis we want the
    # model to skip reasoning and emit the answer directly. Default False
    # turns thinking OFF for every caller unless they explicitly opt in.
    enable_thinking: bool = False


@dataclass(frozen=True)
class EmbedRequest:
    """A single embedding request (possibly batched on the inside)."""

    texts: list[str]
    model: str
    budget: TokenBudget
    operation_type: str = "embed"
    metadata: Optional[dict[str, Any]] = None


@dataclass(frozen=True)
class VisionRequest:
    """A single image-analysis request.

    `image_source` may be a URL, a `data:image/...` URI, or a raw base64
    string. Payload building handles the server-specific shape.

    `max_tokens` is required — there is no default. The caller reads from
    `get_config().tool_calling.vision_max_tokens` and passes it in.
    """

    image_source: str
    prompt: str
    model: str
    budget: TokenBudget
    max_tokens: int
    system_prompt: Optional[str] = None
    temperature: float = 0.1
    operation_type: str = "vision_analysis"
    enable_thinking: bool = False
    metadata: Optional[dict[str, Any]] = None


@dataclass(frozen=True)
class ToolRequest:
    """A single tool-calling request.

    Unlike the other request types, this one represents a multi-round
    interaction: the transport's `generate_with_tools` implementation runs
    an iteration loop, invoking tools and feeding results back until the
    model produces a terminal response or `max_iterations` is reached.

    All the limit fields (`max_iterations`, `max_tool_calls_per_iteration`,
    `max_tool_result_length`) come from DB config via
    `get_config().tool_calling`. Callers read them and pass them in — the
    transport does not read config itself.
    """

    messages: list[dict[str, Any]]
    tools: list[dict[str, Any]]
    model: str
    budget: TokenBudget
    max_iterations: int
    max_tool_calls_per_iteration: int
    max_tool_result_length: int
    tool_timeout_seconds: int
    temperature: float = 0.1
    operation_type: str = "tool_calling"
    enable_thinking: bool = False
    metadata: Optional[dict[str, Any]] = None


@dataclass
class TransportResponse:
    """The single response type returned by every transport method.

    Not frozen — middlewares may mutate `cache_hit` or annotate
    `raw` without rebuilding the whole object. In practice, only
    `CachingMiddleware` writes to `cache_hit`.

    `embeddings` is populated only on embedding requests; other
    callers ignore it. This keeps embed routing inside the same
    `_execute_on_server` path as chat/vision/tools without forcing
    a second response dataclass.
    """

    content: str
    model: str
    server_url: str
    prompt_tokens: int = 0
    completion_tokens: int = 0
    finish_reason: str = "stop"
    cache_hit: bool = False
    tool_calls: Optional[list[dict[str, Any]]] = None
    error: Optional[str] = None
    raw: Optional[dict[str, Any]] = None
    metadata: dict[str, Any] = field(default_factory=dict)
    embeddings: Optional[list[list[float]]] = None


@dataclass(frozen=True)
class StreamChunk:
    """A single chunk yielded by `LlmTransport.chat_stream`."""

    delta: str
    done: bool
    finish_reason: Optional[str] = None
    raw: Optional[dict[str, Any]] = None


@runtime_checkable
class LlmTransport(Protocol):
    """The single public LLM I/O interface.

    Every caller in the scraper service uses this protocol. Concrete
    implementations live in `transport/local_transport.py` (llama-server,
    Ollama, LM Studio, vLLM), `transport/cloud_transport.py` (OpenAI,
    Anthropic), and `transport/composite_transport.py` (routing and
    failover).

    Middleware wrappers (TokenBudgetMiddleware, LoggingMiddleware,
    CachingMiddleware) also implement this protocol so they compose
    transparently with concrete transports.
    """

    async def chat(self, req: ChatRequest) -> TransportResponse: ...

    async def chat_stream(self, req: ChatRequest) -> AsyncIterator[StreamChunk]: ...

    async def embed(self, req: EmbedRequest) -> list[list[float]]: ...

    async def describe_image(self, req: VisionRequest) -> TransportResponse: ...

    async def generate_with_tools(self, req: ToolRequest) -> TransportResponse: ...

    async def list_models(self) -> list[dict[str, Any]]: ...

    async def health_check(self, quick: bool = False) -> bool: ...

    async def reload_config(self) -> None: ...


__all__ = [
    "ChatRequest",
    "EmbedRequest",
    "VisionRequest",
    "ToolRequest",
    "TransportResponse",
    "StreamChunk",
    "LlmTransport",
]
