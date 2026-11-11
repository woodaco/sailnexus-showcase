"""Native transport for local LLM servers — worker-side execution only.

After the router refactor, this module contains no server-selection
logic at all. ``LocalLlmTransport`` is invoked by
``QueuedServerWorker._run_one`` with an already-acquired worker slot,
and the single public method ``_execute_on_server(worker, req)``
dispatches to chat / vision / embed / tool-loop helpers based on the
payload type in the ``RouterRequest``.

Callers never construct a ``LocalLlmTransport`` directly — it lives as
an instance attribute on the router and is handed to each worker on
construction. All server selection, queueing, failover, and capability
filtering happens in ``transport.router.LlmRouter``.
"""

from __future__ import annotations

import contextvars
import logging
from dataclasses import replace as _dc_replace
from typing import Any, Optional, TYPE_CHECKING

import httpx

from config import get_config
from integrations.llm_endpoint_utils import get_chat_urls
from integrations.llm_model_utils import format_model_for_server
from transport.http_pool import get_llm_http_pool
from transport.model_loading import is_model_loading_error, wait_for_model_ready
from transport.payload_builder import (
    build_chat_payload,
    build_embed_payload,
    build_vision_payload,
    is_ollama_server,
    parse_chat_response,
    parse_embed_response,
)
from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    ToolRequest,
    TransportResponse,
    VisionRequest,
)
from transport.router_request import RequestPriority
from transport.server_config_resolver import (
    find_model_config,
    resolve as resolve_params,
)

if TYPE_CHECKING:
    from transport.queued_server_worker import QueuedServerWorker
    from transport.router_request import RouterRequest

logger = logging.getLogger(__name__)


def _pick_server_model_tag(server_config: Any, requested_model: str) -> Optional[str]:
    """Return the per-server model-name override for ``requested_model``.

    Reads ``server_config["model_configs"]`` (or camelCase equivalent) —
    the ``LlmServerModelConfig`` rows for this server — and returns the
    server-native tag **only if it's a canonical match for the requested
    model**. Matching uses ``models_match`` so backend-naming quirks
    (Ollama ``qwen3.5:9b`` vs llama-server ``Qwen3.5-9B-Q4_K_M``) all
    collapse to the same logical model.

    Returns ``None`` when:
    - there are no ``model_configs`` for this server, or
    - no enabled entry canonically matches ``requested_model``.

    A ``None`` return tells the caller "send the requested name as-is";
    we deliberately refuse to substitute a completely different model
    (e.g. Devstral) just because it happens to be the first enabled row.
    If the operator configured a server with unrelated models, that's
    data they control — silently swapping to something they didn't
    pick would be wrong.
    """
    if not isinstance(server_config, dict):
        return None
    configs = (
        server_config.get("model_configs")
        or server_config.get("modelConfigs")
        or []
    )
    if not configs or not requested_model:
        return None

    from integrations.llm_model_utils import models_match

    for entry in configs:
        if not isinstance(entry, dict):
            continue
        if not entry.get("is_enabled", entry.get("isEnabled", True)):
            continue
        name = entry.get("model_name") or entry.get("modelName")
        if not name:
            continue
        try:
            if models_match(requested_model, name):
                return name
        except Exception:
            continue

    return None


#: Header the estate's fleet-scheduler gate reads to rank a request
#: (``interactive | agent | batch``; unset = ``agent``).
FLEET_CLASS_HEADER = "X-Fleet-Class"

# Fleet class of the request the current task is executing. Set by
# ``_execute_on_server`` for the duration of one RouterRequest, so every
# HTTP call it makes (streaming, buffered fallback, every tool-loop turn)
# carries the same class. A ContextVar keeps concurrent worker slots on
# one event loop from seeing each other's value.
_fleet_class: contextvars.ContextVar[Optional[str]] = contextvars.ContextVar(
    "sailnexus_fleet_class", default=None,
)


def fleet_class_for(priority: Any) -> Optional[str]:
    """Map a router priority to the gate's ``X-Fleet-Class`` value.

    BATCH work (extraction, enrichment, embedding batches, tool-calling
    research) is unattended, so it is marked ``batch`` and waits behind
    someone watching a cursor. INTERACTIVE work sends no header and takes
    the gate's default class. Servers that aren't the gate ignore it.
    """
    return "batch" if priority == RequestPriority.BATCH else None


def _auth_headers(worker: "QueuedServerWorker") -> dict[str, str]:
    """Per-request headers: the server's Bearer token and the fleet class.

    Managed llama-server instances are always spawned with --api-key and
    refuse /v1/* requests without a matching Authorization: Bearer. BYO
    servers may have an empty key (trusted LAN deployments) — no
    Authorization header in that case so the request still lands unchanged.
    """
    headers: dict[str, str] = {}
    if worker.api_key:
        headers["Authorization"] = f"Bearer {worker.api_key}"
    fleet_class = _fleet_class.get()
    if fleet_class:
        headers[FLEET_CLASS_HEADER] = fleet_class
    return headers


_STREAMABLE_SERVER_TYPES = frozenset({
    "openaicompatible",
    "openai_compatible",
    "openai",
    "llamacpp",
    "llama_cpp",
    "llama-server",
    "vllm",
    "lmstudio",
})


def _supports_streaming(server_type: str) -> bool:
    """True iff the server type advertises OpenAI-style ``stream=true``.

    Ollama uses its own ``/api/chat`` envelope with a different stream
    framing and isn't worth the second code path right now; the buffered
    fallback handles it. Cloud providers (Anthropic, Azure) are routed
    via CloudLlmTransport and never reach this module.
    """
    if not server_type:
        return False
    return server_type.lower().replace("-", "").replace("_", "") in {
        s.replace("-", "").replace("_", "") for s in _STREAMABLE_SERVER_TYPES
    }


def _apply_params_to_request(req: ChatRequest, params) -> ChatRequest:
    """Return a copy of ``req`` with sampling fields filled from ``params``.

    The resolver returns concrete values from the server override chain.
    If the caller already set explicit values on the ChatRequest (e.g.
    Vision requests with temperature=0.1), those win — we only fill in
    the fields that are still ``None``.
    """
    return _dc_replace(
        req,
        temperature=req.temperature if req.temperature is not None else params.temperature,
        top_p=req.top_p if req.top_p is not None else params.top_p,
        top_k=req.top_k if req.top_k is not None else params.top_k,
        max_tokens=req.max_tokens if req.max_tokens is not None else (params.max_tokens or None),
    )


class LocalLlmTransport:
    """Worker-side execution for local LLM servers.

    Constructed once by ``transport.transport_lifecycle.ensure_transport_ready``
    and passed to every ``QueuedServerWorker``. Has no state beyond the
    optional health monitor reference — workers drive all calls via
    ``_execute_on_server``.
    """

    def __init__(
        self,
        health_monitor: Optional[Any] = None,
    ) -> None:
        self._health_monitor = health_monitor

    # ── single worker-side entry point ───────────────────────────

    async def _execute_on_server(
        self,
        worker: "QueuedServerWorker",
        req: "RouterRequest",
    ) -> TransportResponse:
        """Run the request's payload on the given worker.

        Called by ``QueuedServerWorker._run_one`` with the slot already
        held. Dispatches on payload type.
        """
        token = _fleet_class.set(fleet_class_for(getattr(req, "priority", None)))
        try:
            return await self._dispatch_payload(worker, req.payload)
        finally:
            _fleet_class.reset(token)

    async def _dispatch_payload(
        self,
        worker: "QueuedServerWorker",
        payload: Any,
    ) -> TransportResponse:
        if isinstance(payload, ChatRequest):
            return await self._execute_chat(worker, payload)
        if isinstance(payload, VisionRequest):
            return await self._execute_vision(worker, payload)
        if isinstance(payload, EmbedRequest):
            return await self._execute_embed(worker, payload)
        if isinstance(payload, ToolRequest):
            return await self._execute_tool_loop(worker, payload)
        return TransportResponse(
            content="",
            model=getattr(payload, "model", ""),
            server_url=worker.url,
            error=f"LocalLlmTransport: unsupported payload type {type(payload).__name__}",
        )

    # ── chat execution ───────────────────────────────────────────

    async def _execute_chat(
        self,
        worker: "QueuedServerWorker",
        req: ChatRequest,
        *,
        tools: Optional[list[dict[str, Any]]] = None,
    ) -> TransportResponse:
        server_url = worker.url
        server_type = worker.server_type or self._server_type_for(server_url)

        pinned = (req.metadata or {}).get("pinned_route") if hasattr(req, "metadata") and req.metadata else None
        model_id_override = pinned.get("model_id") if pinned else None

        effective_model = await self._resolve_model(
            model_id_override or req.model, server_url, server_type, worker,
        )

        cfg = get_config().llm
        model_cfg = find_model_config(
            worker.server_config, model_id_override or effective_model,
        )
        params = resolve_params(
            model_cfg,
            worker.server_config,
            cfg,
            operation_type=req.operation_type,
            model_override=model_id_override,
        )
        effective_model = params.model or effective_model
        req_resolved = _apply_params_to_request(req, params)

        payload = build_chat_payload(
            req_resolved,
            server_type=server_type,
            context_window_size=params.context_window or None,
            num_predict=params.num_predict if params.num_predict > 0 else None,
            tools=tools,
            tool_choice="auto" if tools else None,
        )
        payload["model"] = effective_model

        pool = get_llm_http_pool()
        request_timeout = params.timeout_seconds
        auth = _auth_headers(worker)

        # Streaming path. When the server is OpenAI-compatible-style
        # (llama-server, vLLM, LM Studio, OpenAI proxy) and no tools are
        # in play, try a streaming POST first so the activity dashboard
        # can show a live token cascade. Falls back to buffered POST if
        # the server doesn't speak SSE.
        if tools is None and _supports_streaming(server_type):
            try:
                from transport.chat_streaming import stream_chat_completion
                chat_urls = get_chat_urls(server_url, server_type)
                req_id_md = (req.metadata or {}).get("correlation_id") if hasattr(req, "metadata") else None
                streamed = await stream_chat_completion(
                    client=pool,
                    url=chat_urls[0],
                    payload=payload,
                    headers=auth,
                    timeout=request_timeout if isinstance(request_timeout, (int, float)) else 60.0,
                    request_id=str(req_id_md) if req_id_md else None,
                    server_id=worker.server_id,
                    server_url=server_url,
                    server_type=server_type,
                    model=effective_model,
                )
                if streamed is not None:
                    return streamed
            except Exception as exc:
                logger.debug(
                    "streaming chat path failed on %s; falling back to buffered: %s",
                    server_url, exc,
                )

        try:
            chat_urls = get_chat_urls(server_url, server_type)
            response = None
            for chat_url in chat_urls:
                response = await pool.post(
                    chat_url, json=payload, timeout=request_timeout, headers=auth,
                )
                if response.status_code != 404:
                    break
                logger.warning("Got 404 from %s, trying fallback endpoint", chat_url)

            if response is None:
                return TransportResponse(
                    content="", model=effective_model, server_url=server_url,
                    error="No chat endpoint responded",
                )

            if response.status_code == 200:
                tr = parse_chat_response(
                    response.json(), server_type=server_type,
                    model=effective_model, server_url=server_url,
                )
                return tr

            if response.status_code == 500 and is_model_loading_error(response.text):
                logger.debug("Model loading on %s, waiting...", server_url)
                # Activity: announce that the model is warming up so the
                # dashboard can show a shimmer instead of an apparent stall.
                try:
                    from transport.observability import get_observer as _get_obs
                    await _get_obs().on_model_loading(
                        server_id=worker.server_id,
                        model=effective_model,
                        eta_ms=90_000,
                    )
                except Exception:
                    pass
                _load_started_ns = __import__("time").monotonic_ns()
                if await wait_for_model_ready(server_url, effective_model, timeout=90.0):
                    try:
                        from transport.observability import get_observer as _get_obs
                        load_ms = int((__import__("time").monotonic_ns() - _load_started_ns) / 1_000_000)
                        await _get_obs().on_model_ready(
                            server_id=worker.server_id,
                            model=effective_model,
                            load_ms=load_ms,
                            loaded_ctx=params.context_window or None,
                        )
                    except Exception:
                        pass
                    # Single retry within the same slot — the model was
                    # loading and is now ready; re-POST once.
                    response = await pool.post(
                        chat_urls[0], json=payload, timeout=request_timeout, headers=auth,
                    )
                    if response.status_code == 200:
                        return parse_chat_response(
                            response.json(), server_type=server_type,
                            model=effective_model, server_url=server_url,
                        )
                return TransportResponse(
                    content="", model=effective_model, server_url=server_url,
                    error="Model failed to load within timeout",
                )

            return TransportResponse(
                content="", model=effective_model, server_url=server_url,
                error=f"HTTP {response.status_code}: {response.text[:500]}",
            )

        except httpx.TimeoutException as exc:
            logger.warning("LLM request timeout on %s: %s", server_url, exc)
            return TransportResponse(
                content="", model=effective_model, server_url=server_url,
                error=f"Request timeout: {exc}",
            )
        except httpx.ConnectError as exc:
            logger.warning("LLM connection error on %s: %s", server_url, exc)
            return TransportResponse(
                content="", model=effective_model, server_url=server_url,
                error=f"Connection error: {exc}",
            )
        except Exception as exc:
            logger.error("Unexpected error on %s: %s", server_url, exc)
            return TransportResponse(
                content="", model=effective_model, server_url=server_url,
                error=str(exc),
            )

    # ── embed execution ──────────────────────────────────────────

    async def _execute_embed(
        self,
        worker: "QueuedServerWorker",
        req: EmbedRequest,
    ) -> TransportResponse:
        server_url = worker.url
        server_type = worker.server_type or self._server_type_for(server_url)
        pool = get_llm_http_pool()
        payload = build_embed_payload(req, server_type=server_type)

        try:
            if is_ollama_server(server_type):
                url = f"{server_url}/api/embed"
            else:
                url = f"{server_url}/v1/embeddings"

            resp = await pool.post(
                url,
                json=payload,
                timeout=httpx.Timeout(
                    connect=10.0, read=60.0, write=30.0, pool=10.0,
                ),
                headers=_auth_headers(worker),
            )
            if resp.status_code != 200:
                return TransportResponse(
                    content="", model=req.model, server_url=server_url,
                    error=f"HTTP {resp.status_code}: {resp.text[:500]}",
                )
            vectors = parse_embed_response(resp.json(), server_type=server_type)
            return TransportResponse(
                content="",
                model=req.model,
                server_url=server_url,
                embeddings=vectors,
            )
        except Exception as exc:
            logger.warning("LocalLlmTransport._execute_embed error: %s", exc)
            return TransportResponse(
                content="", model=req.model, server_url=server_url,
                error=str(exc),
            )

    # ── vision execution ─────────────────────────────────────────

    async def _execute_vision(
        self,
        worker: "QueuedServerWorker",
        req: VisionRequest,
    ) -> TransportResponse:
        server_url = worker.url
        server_type = worker.server_type or self._server_type_for(server_url)
        pool = get_llm_http_pool()
        payload = build_vision_payload(req, server_type=server_type)

        try:
            chat_urls = get_chat_urls(server_url, server_type)
            response = None
            auth = _auth_headers(worker)
            for chat_url in chat_urls:
                response = await pool.post(
                    chat_url,
                    json=payload,
                    timeout=httpx.Timeout(
                        connect=10.0, read=120.0, write=30.0, pool=10.0,
                    ),
                    headers=auth,
                )
                if response.status_code != 404:
                    break
            if response is None or response.status_code != 200:
                return TransportResponse(
                    content="", model=req.model, server_url=server_url,
                    error=f"Vision request failed: HTTP {getattr(response, 'status_code', 'none')}",
                )
            return parse_chat_response(
                response.json(), server_type=server_type,
                model=req.model, server_url=server_url,
            )
        except Exception as exc:
            logger.warning("LocalLlmTransport._execute_vision error: %s", exc)
            return TransportResponse(
                content="", model=req.model, server_url=server_url,
                error=str(exc),
            )

    # ── tool loop execution ──────────────────────────────────────

    async def _execute_tool_loop(
        self,
        worker: "QueuedServerWorker",
        req: ToolRequest,
    ) -> TransportResponse:
        """Run a tool-calling loop against the held worker.

        The entire loop executes within one slot — every iteration hits
        the same server, matching the semantics we had before the
        refactor. ``ToolCallingLoop`` calls back into this transport's
        ``_chat_with_tools`` for each turn (the hook every other
        transport + middleware implements — name has to match or
        ``_call_transport_with_tools`` falls through to ``chat()`` which
        doesn't exist on LocalLlmTransport).
        """
        from transport.tool_loop import ToolCallingLoop
        from tools.tool_executor import get_tool_executor

        try:
            # The tool executor is the singleton that actually runs
            # web_search / search_market_data / search_sailing_forums
            # etc. Passing ``None`` here (the previous default) made
            # every tool invocation raise
            # ``'NoneType' object has no attribute 'execute_tools_parallel'``
            # — the model received error strings for every tool, kept
            # retrying, and burned the entire iteration budget without
            # producing a terminal JSON response. Wiring the real
            # executor in is what makes tool-enabled analysis endpoints
            # functional at all.
            loop = ToolCallingLoop(transport=self, tool_executor=get_tool_executor())
            # Stash the held worker so ``_chat_with_tools`` can find it.
            # The loop is async but single-threaded; the assignment /
            # clear bracket is safe.
            self._pinned_tool_worker = worker
            try:
                outcome = await loop.run(req)
            finally:
                self._pinned_tool_worker = None
            return TransportResponse(
                content=outcome.response_text,
                model=req.model,
                server_url=worker.url,
                prompt_tokens=outcome.total_prompt_tokens,
                completion_tokens=outcome.total_completion_tokens,
                finish_reason="stop" if outcome.success else "error",
                error=outcome.error,
            )
        except Exception as exc:
            logger.warning("LocalLlmTransport._execute_tool_loop error: %s", exc)
            return TransportResponse(
                content="", model=req.model, server_url=worker.url,
                error=str(exc),
            )

    async def _chat_with_tools(
        self, chat_req: ChatRequest, tools: list[dict[str, Any]]
    ) -> TransportResponse:
        """Single-turn chat with tools — called by ``ToolCallingLoop``.

        Uses the worker pinned by ``_execute_tool_loop``. Never called
        from any other path.

        Name MUST be ``_chat_with_tools`` — tool_loop._call_transport_with_tools
        looks up this exact attribute via getattr. Every other transport
        (composite, cloud, middleware) also exposes this same name; the
        earlier ``_execute_chat_with_tools`` typo silently fell through to
        ``transport.chat(...)`` which doesn't exist on LocalLlmTransport,
        producing "'LocalLlmTransport' object has no attribute 'chat'"
        and killing every tool-calling request.
        """
        worker = getattr(self, "_pinned_tool_worker", None)
        if worker is None:
            return TransportResponse(
                content="", model=chat_req.model, server_url="",
                error="tool loop called without a pinned worker — bug in router dispatch",
            )
        return await self._execute_chat(worker, chat_req, tools=tools)

    # ── model / server-type resolution ───────────────────────────

    async def _resolve_model(
        self,
        model: str,
        server_url: str,
        server_type: str,
        worker: "QueuedServerWorker",
    ) -> str:
        """Resolve the effective model name for a specific worker.

        Resolution order:

        1. **Per-server override** — if ``worker.server_config`` carries a
        matching enabled ``model_configs`` entry, use its ``model_name``.
        This is how heterogeneous fleets work: the global
        ``LlmConfiguration.ModelName`` (e.g. ``Qwen3.5-9B-Q4_K_M``) maps
        to whatever tag each backend actually serves — llama-server
        might have it loaded as ``Devstral-Small-2-24B-Instruct-2512-Q4_K_M``
        and Ollama as ``qwen3.5:9b``. Without this step the chat call
        sends the global name verbatim and a server with a different
        tag loaded responds 500/404.

        2. **Format conversion** — ``format_model_for_server`` adapts the
        resolved name to the server's native API shape (Ollama
        ``name:tag`` vs OpenAI-compatible full string).
        """
        resolved = _pick_server_model_tag(worker.server_config, model) or model
        try:
            return await format_model_for_server(resolved, server_url, server_type)
        except Exception:
            return resolved

    def _server_type_for(self, server_url: str) -> str:
        try:
            return get_config().llm.get_server_type_for_url(server_url)
        except Exception:
            return "OpenAICompatible"

    # ── router-facing health/list helpers ────────────────────────

    async def list_models_for_worker(self, worker: "QueuedServerWorker") -> list[dict[str, Any]]:
        url = worker.url
        if not url:
            return []
        try:
            pool = get_llm_http_pool()
            resp = await pool.get(
                f"{url}/v1/models",
                timeout=httpx.Timeout(
                    connect=5.0, read=5.0, write=5.0, pool=5.0,
                ),
                headers=_auth_headers(worker),
            )
            if resp.status_code == 200:
                return resp.json().get("data", [])
        except Exception as exc:
            logger.debug("list_models_for_worker(%s) failed: %s", worker.server_id, exc)
        return []

    async def health_check_worker(self, worker: "QueuedServerWorker") -> bool:
        url = worker.url
        if not url:
            return False
        try:
            pool = get_llm_http_pool()
            resp = await pool.get(
                f"{url}/v1/models",
                timeout=httpx.Timeout(
                    connect=3.0, read=3.0, write=3.0, pool=3.0,
                ),
                headers=_auth_headers(worker),
            )
            return resp.status_code == 200
        except Exception:
            return False


__all__ = ["LocalLlmTransport"]
