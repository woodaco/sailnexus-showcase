"""Top-level dispatch: strict admin-configured route chain.

The admin configures a route chain per model type (TextGeneration,
Embedding, Vision, ToolCalling) in the UI. Each entry is either a
``LocalServer`` (dispatched via :class:`LlmRouter`) or a ``CloudProvider``
(dispatched via :class:`CloudLlmTransport`). This module walks that
chain in strict priority order and stops on the first success.

There is **no cross-tier fallback**. If the chain contains only local
servers and they all fail, the request fails — the transport will
never silently escalate to a cloud provider the admin did not choose.
Conversely, if the chain contains only cloud providers and they all
fail, the router is not invoked. Walking stops as soon as a chain
entry returns a successful response.

Model Lab and other per-request pinning (``req.metadata["pinned_route"]``)
synthesize a one-entry chain so they flow through the exact same walker.
No parallel code paths.
"""

from __future__ import annotations

import dataclasses
import logging
from typing import Any, AsyncIterator, Awaitable, Callable, Dict, List, Optional

from transport.capability import LlmCapability
from transport.cloud_transport import CloudLlmTransport
from transport.local_transport import LocalLlmTransport
from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    StreamChunk,
    ToolRequest,
    TransportResponse,
    VisionRequest,
)
from transport.provider_routing import get_route_chain
from transport.router import LlmRouter
from transport.router_request import (
    RequestPriority,
    RouterRequest,
    deadline_from_timeout_seconds,
)
from transport.server_config_resolver import _OP_TIMEOUT_FIELDS

logger = logging.getLogger(__name__)


# Type aliases

ExecuteLocal = Callable[[Any, int], Awaitable[Optional[TransportResponse]]]
ExecuteCloud = Callable[[Any, str], Awaitable[Optional[TransportResponse]]]


class CompositeTransport:
    """Dispatch LLM requests strictly along the admin-configured chain.

    Parameters
    ----------
    local_transport:
    Worker-side HTTP layer handed to every ``QueuedServerWorker``.
    Composite never invokes it directly — only the router's workers do.
    cloud_transport:
    :class:`CloudLlmTransport` used for CloudProvider chain entries.
    Composite always passes ``provider_id`` explicitly so cloud never
    picks a provider on its own.
    router:
    :class:`LlmRouter`. Composite builds a :class:`RouterRequest` per
    LocalServer entry and pins the server via ``pinned_route`` metadata.
    provider_manager:
    Used by :func:`provider_routing.get_route_chain` only as a fallback
    data source when admin hasn't configured an explicit chain.
    """

    def __init__(
        self,
        local_transport: LocalLlmTransport,
        cloud_transport: CloudLlmTransport,
        router: Optional[LlmRouter] = None,
        provider_manager: Optional[Any] = None,
    ) -> None:
        self._local = local_transport
        self._cloud = cloud_transport
        self._router = router
        self._provider_manager = provider_manager

    def _require_router(self) -> LlmRouter:
        if self._router is None:
            raise RuntimeError(
                "CompositeTransport has no router — call "
                "transport.transport_lifecycle.ensure_transport_ready() first"
            )
        return self._router

    # ══════════════════════════════════════════════════════════════════
    # Public operations
    # ══════════════════════════════════════════════════════════════════

    # ── chat ──────────────────────────────────────────────────────────

    async def chat(self, req: ChatRequest) -> TransportResponse:
        req, correlation_id = self._ensure_correlation_id(req)
        chain = self._chain_for_request(req, default_op="chat")

        async def execute_local(request: ChatRequest, server_id: int) -> TransportResponse:
            pinned_req = self._with_pinned_local(request, server_id)
            router_req = self._build_router_request_for_chat(pinned_req, correlation_id)
            result = await self._require_router().dispatch(router_req)
            if result.success and result.response is not None:
                return result.response
            return self._router_error_to_response(result, request.model)

        async def execute_cloud(request: ChatRequest, provider_id: str) -> TransportResponse:
            return await self._cloud.chat(request, provider_id=provider_id)

        return await self._dispatch_chain(
            req=req,
            chain=chain,
            execute_local=execute_local,
            execute_cloud=execute_cloud,
            op_label="chat",
        )

    async def chat_stream(self, req: ChatRequest) -> AsyncIterator[StreamChunk]:
        resp = await self.chat(req)
        yield StreamChunk(delta=resp.content, done=True, finish_reason=resp.finish_reason)

    # ── embed ─────────────────────────────────────────────────────────

    async def embed(self, req: EmbedRequest) -> list[list[float]]:
        """Embed a batch of texts using the admin-configured Embedding chain.

        Returns a list of vectors on success. Raises ``RuntimeError`` with
        an aggregated per-entry error summary when every chain entry fails.
        No silent cross-tier fallback.
        """
        req, correlation_id = self._ensure_correlation_id(req)
        chain = self._chain_for_request(req, default_op="embed")

        async def execute_local(request: EmbedRequest, server_id: int) -> TransportResponse:
            op_name = request.operation_type or "embed"
            router_req = RouterRequest(
                op_name=op_name,
                capability=LlmCapability.EMBEDDING,
                priority=RequestPriority.BATCH,
                deadline_monotonic_ns=self._deadline_for_op(op_name),
                payload=self._with_pinned_local(request, server_id),
                correlation_id=correlation_id,
            )
            result = await self._require_router().dispatch(router_req)
            if (
                result.success
                and result.response is not None
                and result.response.embeddings is not None
            ):
                # Server identity contextvars are populated by the
                # router's ``dispatch()`` for every outcome — see
                # ``_publish_last_worker_identity`` in ``transport.router.core``.
                # The audit-log frame (``LoggingMiddleware.embed``)
                # reads them directly; no re-publish needed here.
                return result.response
            # Construct a TransportResponse-shaped error so the walker can
            # surface the per-entry failure in its aggregated error.
            if result.error:
                return self._router_error_to_response(result, request.model)
            return TransportResponse(
                content="", model=request.model, server_url="",
                error="router: empty embedding response",
            )

        async def execute_cloud(request: EmbedRequest, provider_id: str) -> TransportResponse:
            try:
                vectors = await self._cloud.embed(request, provider_id=provider_id)
            except Exception as exc:
                return TransportResponse(
                    content="", model=request.model, server_url="",
                    error=f"cloud: {exc}",
                )
            resp = TransportResponse(
                content="", model=request.model, server_url="",
            )
            resp.embeddings = vectors  # type: ignore[attr-defined]
            return resp

        resp = await self._dispatch_chain(
            req=req,
            chain=chain,
            execute_local=execute_local,
            execute_cloud=execute_cloud,
            op_label="embed",
        )
        embeddings = getattr(resp, "embeddings", None)
        if resp.error or embeddings is None:
            raise RuntimeError(resp.error or "embed: no embeddings returned")
        return embeddings

    # ── vision ────────────────────────────────────────────────────────

    async def describe_image(self, req: VisionRequest) -> TransportResponse:
        req, correlation_id = self._ensure_correlation_id(req)
        chain = self._chain_for_request(req, default_op="vision_analysis")

        async def execute_local(request: VisionRequest, server_id: int) -> TransportResponse:
            router_req = RouterRequest(
                op_name="vision_analysis",
                capability=LlmCapability.VISION,
                priority=RequestPriority.BATCH,
                deadline_monotonic_ns=self._deadline_for_op("vision_analysis"),
                payload=self._with_pinned_local(request, server_id),
                correlation_id=correlation_id,
            )
            result = await self._require_router().dispatch(router_req)
            if result.success and result.response is not None:
                return result.response
            return self._router_error_to_response(result, request.model)

        async def execute_cloud(request: VisionRequest, provider_id: str) -> TransportResponse:
            return await self._cloud.describe_image(request, provider_id=provider_id)

        return await self._dispatch_chain(
            req=req,
            chain=chain,
            execute_local=execute_local,
            execute_cloud=execute_cloud,
            op_label="vision",
        )

    # ── tools ─────────────────────────────────────────────────────────

    async def generate_with_tools(self, req: ToolRequest) -> TransportResponse:
        req, correlation_id = self._ensure_correlation_id(req)
        chain = self._chain_for_request(req, default_op="tool_calling")
        # Wall-clock budget for the entire tool loop comes from the
        # caller's per-operation timeout (analysis_negotiation → 300s,
        # analysis_market_context → 45s, …). ``tool_timeout_seconds`` is
        # the per-tool-execution budget inside ``ToolCallingLoop`` and is
        # NOT the right value to multiply by max_iterations — that
        # formula consistently produced a 120s ceiling that tripped
        # before Qwen3.5-9B could finish even a 2-tool conversation.
        deadline = deadline_from_timeout_seconds(
            self._resolve_op_timeout_seconds(req.operation_type or "tool_calling")
        )
        # User-facing tool calls (analysis_*, negotiation, etc.) must preempt
        # batch fixture/extraction work in the per-worker queue — otherwise a
        # recommendation narrative can sit behind a long-running data
        # extraction and time out client-side. Route priority through the
        # same policy the chat path uses.
        tool_priority = self._priority_for(req)

        async def execute_local(request: ToolRequest, server_id: int) -> TransportResponse:
            router_req = RouterRequest(
                op_name=request.operation_type or "tool_calling",
                capability=LlmCapability.TOOL_CALLING,
                priority=tool_priority,
                deadline_monotonic_ns=deadline,
                payload=self._with_pinned_local(request, server_id),
                correlation_id=correlation_id,
            )
            result = await self._require_router().dispatch(router_req)
            if result.success and result.response is not None:
                return result.response
            return self._router_error_to_response(result, request.model)

        async def execute_cloud(request: ToolRequest, provider_id: str) -> TransportResponse:
            return await self._cloud.generate_with_tools(request, provider_id=provider_id)

        return await self._dispatch_chain(
            req=req,
            chain=chain,
            execute_local=execute_local,
            execute_cloud=execute_cloud,
            op_label="tool_calling",
        )

    async def _chat_with_tools(
        self, chat_req: ChatRequest, tools: list[dict[str, Any]]
    ) -> TransportResponse:
        """Per-turn tool-calling continuation invoked by ``ToolCallingLoop``.

        This is *inside* a tool-calling run that has already been pinned to a
        specific server by the outer ``generate_with_tools`` chain walker;
        therefore it does not re-walk the chain.
        """
        # Inherit the parent generate_with_tools call's correlation_id so
        # every per-turn continuation lands on the same activity-stream
        # request, producing one timeline row in the admin UI per
        # tool-calling run rather than N orphan rows.
        meta = chat_req.metadata if isinstance(chat_req.metadata, dict) else None
        parent_correlation = meta.get("correlation_id") if meta else None
        router_req = RouterRequest(
            op_name="tool_calling",
            capability=LlmCapability.TOOL_CALLING,
            priority=self._priority_for(chat_req),
            deadline_monotonic_ns=self._deadline_for_op("tool_calling"),
            payload=chat_req,
            correlation_id=parent_correlation if isinstance(parent_correlation, str) else None,
        )
        result = await self._require_router().dispatch(router_req)
        if result.success and result.response is not None:
            return result.response
        return self._router_error_to_response(result, chat_req.model)

    # ══════════════════════════════════════════════════════════════════
    # Utility
    # ══════════════════════════════════════════════════════════════════

    async def list_models(self) -> list[dict[str, Any]]:
        local_models: list[dict[str, Any]] = []
        for worker in (self._router._workers.values() if self._router else ()):  # snapshot
            local_models.extend(await self._local.list_models_for_worker(worker))
        cloud_models = await self._cloud.list_models()
        return local_models + cloud_models

    async def health_check(self, quick: bool = False) -> bool:
        # Any local worker admitting traffic counts as healthy. Cloud health
        # only surfaces when no local worker is admitting AND cloud providers
        # are configured — this is observability, not a routing decision.
        for worker in (self._router._workers.values() if self._router else ()):
            if worker.is_admitting():
                ok = await self._local.health_check_worker(worker)
                if ok:
                    return True
        return await self._cloud.health_check(quick=quick)

    async def reload_config(self) -> None:
        """Reload LLM config from the .NET backend."""
        from transport.transport_lifecycle import reset_for_tests, ensure_transport_ready
        reset_for_tests()
        await ensure_transport_ready()

    # ══════════════════════════════════════════════════════════════════
    # Core chain walker
    # ══════════════════════════════════════════════════════════════════

    async def _dispatch_chain(
        self,
        *,
        req: Any,
        chain: List[Dict[str, Any]],
        execute_local: ExecuteLocal,
        execute_cloud: ExecuteCloud,
        op_label: str,
    ) -> TransportResponse:
        """Walk the chain in priority order. Stop on first success.

        Returns a :class:`TransportResponse` with ``error`` set to an aggregated
        summary when every entry fails. **No cross-tier escalation**: if the
        chain contains only LocalServer entries and they all fail, cloud is
        never invoked, and vice versa.
        """
        model = getattr(req, "model", "") or ""

        if not chain:
            return TransportResponse(
                content="", model=model, server_url="",
                error=f"{op_label}: no route chain configured for this operation",
            )

        attempts: list[str] = []
        for entry in chain:
            if not entry.get("is_enabled", True):
                continue
            target = (entry.get("target_type") or "").lower()
            entry_id: Any = None
            try:
                if target == "localserver":
                    entry_id = entry.get("server_id")
                    if entry_id is None:
                        continue
                    # Pre-flight: skip server-offline entries entirely so
                    # their "no eligible servers" tail doesn't pollute
                    # every aggregated error with redundant noise. The
                    # operator already sees the offline state on the
                    # admin dashboard; surfacing it again per request
                    # buries the *real* failure (timeout / DNS /
                    # iteration-cap) that the user needs to act on.
                    if self._localserver_pre_dead(int(entry_id)):
                        continue
                    resp = await execute_local(req, int(entry_id))
                elif target == "cloudprovider":
                    entry_id = entry.get("provider_id")
                    if not entry_id:
                        continue
                    resp = await execute_cloud(req, str(entry_id))
                else:
                    continue
            except Exception as exc:
                attempts.append(f"{target}:{entry_id} raised: {exc}")
                continue

            if resp is None:
                attempts.append(f"{target}:{entry_id} → no response")
                continue
            if not resp.error:
                return resp
            attempts.append(f"{target}:{entry_id} → {resp.error}")

        summary = "; ".join(attempts) if attempts else "no eligible entries"
        return TransportResponse(
            content="", model=model, server_url="",
            error=f"{op_label}: chain exhausted; attempts=[{summary}]",
        )

    def _localserver_pre_dead(self, server_id: int) -> bool:
        """Return True when the local server is provably non-routable
        right now so the walker can skip it without producing an
        ``attempts=[…]`` entry.

        Skip when **either** signal agrees:
          * health monitor says OFFLINE or UNHEALTHY, OR
          * circuit breaker is OPEN.

        Originally this required both, but in practice OFFLINE alone is
        enough — a server that's been unreachable for hundreds of
        consecutive failures (real case: BFG Ollama at a LAN IP that's
        unreachable from inside the docker stack in dev) keeps the
        circuit oscillating between OPEN and HALF_OPEN as the breaker
        probes recovery, so requiring OPEN-right-now misses most of
        the redundant fallback attempts. The router's own admission
        gate catches anything we let through.

        UNKNOWN / DEGRADED still attempt — first-probe warm-up windows
        and slow-but-alive servers shouldn't be skipped by this filter.
        """
        router = self._router
        if router is None:
            return False
        worker = router.worker_for(server_id)
        if worker is None:
            return False
        try:
            from transport.queued_server_worker import CircuitState
            from transport.server_health_monitor import ServerHealthStatus
        except Exception:
            return False
        if getattr(worker.circuit, "state", None) == CircuitState.OPEN:
            return True
        monitor = getattr(router, "_health_monitor", None)
        if monitor is not None:
            try:
                metrics = monitor.get_metrics(server_id)
                if metrics is not None and metrics.health_status in (
                    ServerHealthStatus.OFFLINE,
                    ServerHealthStatus.UNHEALTHY,
                ):
                    return True
            except Exception:
                pass
        return False

    # ══════════════════════════════════════════════════════════════════
    # Chain construction
    # ══════════════════════════════════════════════════════════════════

    def _chain_for_request(
        self,
        req: Any,
        *,
        default_op: str,
    ) -> List[Dict[str, Any]]:
        """Return the effective chain for *req*.

        If the request carries a ``pinned_route`` (Model Lab, specific
        server/provider), synthesize a one-entry chain from it. Otherwise,
        consult the admin-configured chain for this operation.
        """
        pinned = self._get_pinned_route(req)
        if pinned:
            entry = self._pinned_entry(pinned)
            if entry is not None:
                return [entry]

        operation_type = getattr(req, "operation_type", None) or default_op
        return self._fetch_chain(operation_type)

    def _fetch_chain(self, operation_type: str) -> List[Dict[str, Any]]:
        return get_route_chain(
            operation_type,
            router=self._router,
            provider_manager=self._provider_manager,
        )

    @staticmethod
    def _pinned_entry(pinned: Dict[str, Any]) -> Optional[Dict[str, Any]]:
        """Convert a pinned_route dict into a synthetic chain entry."""
        target_type = (pinned.get("target_type") or "").lower()
        if target_type == "localserver" and pinned.get("server_id") is not None:
            return {
                "target_type": "LocalServer",
                "server_id": pinned["server_id"],
                "server_url": pinned.get("server_url"),
                "priority": 1,
                "is_enabled": True,
                "model_id": pinned.get("model_id"),
            }
        if target_type == "cloudprovider" and pinned.get("provider_id"):
            return {
                "target_type": "CloudProvider",
                "provider_id": pinned["provider_id"],
                "priority": 1,
                "is_enabled": True,
                "model_id": pinned.get("model_id"),
            }
        return None

    @staticmethod
    def _get_pinned_route(req: Any) -> Optional[Dict[str, Any]]:
        metadata = getattr(req, "metadata", None)
        if isinstance(metadata, dict):
            pinned = metadata.get("pinned_route")
            if isinstance(pinned, dict):
                return pinned
        return None

    @staticmethod
    def _with_pinned_local(req: Any, server_id: int) -> Any:
        """Return *req* with ``metadata["pinned_route"]`` pinned to *server_id*.

        The router reads ``metadata["pinned_route"]["server_id"]`` during
        worker eligibility filtering. Request dataclasses are frozen; when
        they lack a metadata dict we return a copy via :func:`dataclasses.replace`,
        otherwise we mutate the existing metadata dict in place (its contents
        aren't covered by frozen=True).
        """
        metadata = getattr(req, "metadata", None)
        pinned = {"target_type": "LocalServer", "server_id": server_id}

        if isinstance(metadata, dict):
            existing = metadata.get("pinned_route")
            if isinstance(existing, dict):
                existing.update(pinned)
            else:
                metadata["pinned_route"] = pinned
            return req

        # metadata is None (or not a dict) — construct a fresh copy of the
        # request with a new metadata dict. This works for all frozen
        # dataclass request types that expose a ``metadata`` field.
        try:
            return dataclasses.replace(req, metadata={"pinned_route": pinned})
        except (TypeError, ValueError):
            # Request type lacks a ``metadata`` field — best-effort fallback.
            logger.debug(
                "Could not pin server_id=%s onto request of type %s (no metadata field)",
                server_id, type(req).__name__,
            )
            return req

    # ══════════════════════════════════════════════════════════════════
    # Request building
    # ══════════════════════════════════════════════════════════════════

    # ── deadline resolution ───────────────────────────────────────────

    @staticmethod
    def _resolve_op_timeout_seconds(operation_type: Optional[str]) -> float:
        """Resolve the configured wall-clock timeout for an operation.

        Reads ``LlmConfigSchema.{op}_timeout_seconds`` via the same
        ``_OP_TIMEOUT_FIELDS`` mapping that ``server_config_resolver``
        uses, so the composite-layer deadline and the per-server resolved
        timeout always agree. Falls back to the global
        ``timeout_seconds`` when the op isn't mapped (e.g. ``chat``,
        ``vision_analysis``, ``tool_calling``), and to 300s if config is
        not yet loaded.

        This replaces the previous hard-coded ``deadline_from_timeout_seconds(600)``
        on the chat path, which capped every ``data_extraction`` request
        at 10 minutes regardless of the configured ``LLM_DATA_EXTRACTION_TIMEOUT``
        (default 2700s). Combined with the worker's now-deadline-derived
        max-hold, the configured per-op timeout is the single authority
        for "how long is this request allowed to run".
        """
        try:
            from config.loader import get_config
            llm_cfg = get_config().llm
        except Exception:
            return 300.0

        op = (operation_type or "").lower()
        # Normalize a couple of equivalent labels callers use
        # interchangeably with the canonical _OP_TIMEOUT_FIELDS keys.
        if op == "embed":
            op = "embedding"

        field = _OP_TIMEOUT_FIELDS.get(op)
        if field:
            value = getattr(llm_cfg, field, None)
            if value:
                return float(value)
        global_value = getattr(llm_cfg, "timeout_seconds", None)
        if global_value:
            return float(global_value)
        return 300.0

    @classmethod
    def _deadline_for_op(cls, operation_type: Optional[str]) -> int:
        return deadline_from_timeout_seconds(
            cls._resolve_op_timeout_seconds(operation_type)
        )

    def _capability_for(self, req: ChatRequest) -> LlmCapability:
        op = (req.operation_type or "").lower()
        if op in ("tool_calling", "tools"):
            return LlmCapability.TOOL_CALLING
        if op in ("embedding", "embed"):
            return LlmCapability.EMBEDDING
        if op in ("vision", "vision_analysis", "image_analysis"):
            return LlmCapability.VISION
        return LlmCapability.TEXT_GENERATION

    def _priority_for(self, req: ChatRequest) -> RequestPriority:
        meta = getattr(req, "metadata", None) or {}
        explicit = meta.get("priority")
        if isinstance(explicit, str):
            return RequestPriority.from_string(explicit)
        if isinstance(explicit, int):
            return RequestPriority.INTERACTIVE if explicit == 1 else RequestPriority.BATCH
        # Default policy — batch work for extraction/enrichment;
        # interactive for user-facing paths.
        op = (req.operation_type or "").lower()
        if op in (
            "data_extraction", "sailboatdata_extraction", "enrichment",
            "tool_calling", "boat_research", "embedding", "embed",
            "semantic_recommendations", "semantic_search",
        ):
            return RequestPriority.BATCH
        return RequestPriority.INTERACTIVE

    def _build_router_request_for_chat(
        self,
        req: ChatRequest,
        correlation_id: Optional[str] = None,
    ) -> RouterRequest:
        # Extract the per-worker BudgetBuilder (used by extraction pipeline)
        # from the ChatRequest metadata. Non-extraction callers don't set
        # these; the router's _prepare_request is a no-op in that case.
        metadata = getattr(req, "metadata", None) or {}
        budget_builder = metadata.get("budget_builder") if isinstance(metadata, dict) else None
        raw_content_tokens = 0
        if isinstance(metadata, dict):
            try:
                raw_content_tokens = int(metadata.get("raw_content_tokens") or 0)
            except (TypeError, ValueError):
                raw_content_tokens = 0
            if correlation_id is None:
                meta_cid = metadata.get("correlation_id")
                if isinstance(meta_cid, str) and meta_cid:
                    correlation_id = meta_cid
        return RouterRequest(
            op_name=req.operation_type or "chat",
            capability=self._capability_for(req),
            priority=self._priority_for(req),
            deadline_monotonic_ns=self._deadline_for_op(req.operation_type or "chat"),
            payload=req,
            budget_builder=budget_builder,
            raw_content_tokens=raw_content_tokens,
            correlation_id=correlation_id,
        )

    @staticmethod
    def _ensure_correlation_id(req: Any) -> tuple[Any, str]:
        """Guarantee ``req.metadata['correlation_id']`` is set; return the id.

        Used at the top of every public CompositeTransport method so the
        activity-stream observer can publish events with a non-empty
        ``request_id``. Without this the .NET
        ``LlmActivityStreamConsumerService.PersistTerminalAsync`` short-
        circuits on ``string.IsNullOrEmpty(env.RequestId)`` and the
        entire stream-driven audit path is dead.

        If the caller supplied a correlation_id via metadata, reuse it
        (lets upstream subsystems — enrichment job ids, scraper run ids
        — set the correlation themselves). Otherwise mint a fresh UUID.

        The request types are frozen dataclasses, so we rebuild via
        ``dataclasses.replace`` when ``metadata`` is None; when metadata
        is already a dict, we mutate it in place so per-turn
        continuations (``ToolCallingLoop`` calling ``_chat_with_tools``)
        observe the same id.
        """
        import uuid as _uuid

        existing_meta = getattr(req, "metadata", None)
        if isinstance(existing_meta, dict):
            cid = existing_meta.get("correlation_id")
            if isinstance(cid, str) and cid:
                return req, cid
            new_cid = _uuid.uuid4().hex
            existing_meta["correlation_id"] = new_cid
            return req, new_cid
        new_cid = _uuid.uuid4().hex
        new_req = dataclasses.replace(req, metadata={"correlation_id": new_cid})
        return new_req, new_cid

    @staticmethod
    def _router_error_to_response(
        result: Any, model: str, *, extra: str = "",
    ) -> TransportResponse:
        if result is None or getattr(result, "error", None) is None:
            return TransportResponse(
                content="", model=model, server_url="",
                error="router returned no result" + extra,
            )
        err = result.error
        msg = getattr(err, "message", str(err))
        return TransportResponse(
            content="", model=model, server_url="",
            error=f"router: {msg}" + extra,
        )


__all__ = ["CompositeTransport"]
