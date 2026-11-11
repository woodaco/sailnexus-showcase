"""LoggingMiddleware — funnel every call through LlmRequestLogger."""

from __future__ import annotations

import dataclasses
import logging
import uuid
from typing import Any, AsyncIterator, Optional, TypeVar

from transport.middleware_pkg._contextvars import (
    _embed_cache_hit,
    _resp_server_id,
    _resp_server_name,
    _resp_server_url,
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

logger = logging.getLogger(__name__)

_RequestT = TypeVar("_RequestT")


def _ensure_correlation_id(req: _RequestT) -> _RequestT:
    """Stamp ``req.metadata['correlation_id']`` if not already set.

    Idempotent — re-applying inside ``CompositeTransport._ensure_correlation_id``
    is a dict-mutation no-op. Done at the outermost middleware layer so
    the audit-log ``request_id`` (which keys the .NET
    ``LlmRequestLog.RequestId`` column) is the same value the inner
    chain walker stamps onto every ``RouterRequest.correlation_id`` —
    which in turn is what the activity-stream observer publishes to
    Redis and the .NET ``LlmActivityStreamConsumerService.PersistTerminalAsync``
    uses to look up / update the row. With matching ids, one row per
    logical call gets Caller / CorrelationId / WorkerAttemptCount
    enriched in place; with mismatched ids we get two orphan rows.
    """
    existing = getattr(req, "metadata", None)
    if isinstance(existing, dict):
        cid = existing.get("correlation_id")
        if isinstance(cid, str) and cid:
            return req
        existing["correlation_id"] = uuid.uuid4().hex
        return req
    return dataclasses.replace(req, metadata={"correlation_id": uuid.uuid4().hex})


# LoggingMiddleware — funnel every call through LlmRequestLogger


class LoggingMiddleware:
    """Log every request to :class:`LlmRequestLogger`.

    Captures request start/end, latency, token counts, server URL, and
    cache-hit status. A caller that bypasses ``LoggingMiddleware`` is a
    bug by construction — the public transport factory
    (:func:`transport.build_transport`) always wraps the inner stack in
    this middleware before handing it out.
    """

    def __init__(self, inner: LlmTransport, request_logger: Any = None) -> None:
        self._inner = inner
        # An explicit ``request_logger`` wins (tests inject fakes here).
        # Default ``None`` means "lazy-resolve the process-wide singleton
        # on every call" — this lets the transport be built before
        # lifespan finishes initializing the logger.
        self._explicit_logger = request_logger

    @property
    def _request_logger(self) -> Any:
        if self._explicit_logger is not None:
            return self._explicit_logger
        try:
            from integrations.llm_request_logger import get_llm_request_logger
            return get_llm_request_logger()
        except Exception:
            return None

    async def chat(self, req: ChatRequest) -> TransportResponse:
        req = _ensure_correlation_id(req)
        return await self._log_and_forward("chat", req, lambda: self._inner.chat(req))

    async def chat_stream(self, req: ChatRequest) -> AsyncIterator[StreamChunk]:
        # Streaming: log the request start only; the stream collector
        # aggregates tokens before calling log_request_end.
        async for chunk in self._inner.chat_stream(req):
            yield chunk

    async def embed(self, req: EmbedRequest) -> list[list[float]]:
        req = _ensure_correlation_id(req)
        """Emit a full audit-log entry per embed call.

        Embeddings are LLM calls too — every time the vector service,
        semantic search, or any analysis pipeline embeds text we want a
        row in the admin UI's LLM Request Logs tab with the model, the
        input text (capped), vector count, and latency. Previously this
        path only wrote a debug line to stdout, so embeddings never
        showed up in observability at all.
        """
        import time
        import uuid

        start = time.time()
        request_id = uuid.uuid4().hex
        error_exc: Optional[Exception] = None
        result: Optional[list[list[float]]] = None
        # Reset per-call contextvars so stale values from a prior call
        # on the same asyncio task can't leak through.
        _embed_cache_hit.set(False)
        _resp_server_id.set(None)
        _resp_server_name.set(None)
        _resp_server_url.set(None)
        try:
            result = await self._inner.embed(req)
            logger.debug(
                "embed: %d texts → %d vectors via %s",
                len(req.texts), len(result), req.model,
            )
            return result
        except Exception as exc:
            error_exc = exc
            # Bucket well-known transient router states down to debug so
            # we don't spam WARN per request during startup before the
            # LLM server list has propagated. Real failures (timeouts,
            # remote 5xx) still surface at WARN.
            msg = str(exc)
            if "chain exhausted" in msg and "no eligible servers" in msg:
                logger.debug("embed skipped — transport not ready (%s)", req.model)
            else:
                logger.warning("embed failed (%s): %s", req.model, exc)
            raise
        finally:
            # Same rationale as the chat path: a cached embed is not a
            # new LLM call and should not produce an audit-log row.
            cache_hit = _embed_cache_hit.get()
            if self._request_logger is not None and not cache_hit:
                try:
                    await self._submit_embed_audit_log(
                        request_id=request_id,
                        req=req,
                        result=result,
                        error=error_exc,
                        duration_ms=(time.time() - start) * 1000.0,
                    )
                except Exception as log_exc:
                    logger.debug("audit log emit failed for embed: %s", log_exc)

    async def _submit_embed_audit_log(
        self,
        *,
        request_id: str,
        req: EmbedRequest,
        result: Optional[list[list[float]]],
        error: Optional[Exception],
        duration_ms: float,
    ) -> None:
        """Build and emit a request-log entry for an embed call."""
        if self._request_logger is None:
            return
        emit = getattr(self._request_logger, "log_request_simple", None)
        if emit is None:
            return

        texts = getattr(req, "texts", None) or []
        combined = "\n---\n".join(str(t) for t in texts if t is not None)
        prompt_preview = combined[:10000]
        vector_count = len(result) if result else 0
        vector_dim = len(result[0]) if result and result[0] else 0

        operation_type = getattr(req, "operation_type", None) or "embed"

        # Read server identity published by ``QueuedServerWorker._run_one``
        # via the shared contextvars. The embed path unwraps the
        # ``TransportResponse`` before we see it, so we can't read
        # metadata off a response object here like the chat path does.
        server_id = _resp_server_id.get()
        server_name = _resp_server_name.get()
        server_url = _resp_server_url.get() or ""

        await emit(
            request_id=request_id,
            server_id=server_id if isinstance(server_id, int) else None,
            server_name=server_name if isinstance(server_name, str) and server_name else None,
            server_url=server_url,
            model=getattr(req, "model", "") or "",
            operation_type=operation_type,
            prompt=prompt_preview,
            response=(
                f"embed ok: {vector_count} vectors × {vector_dim} dims"
                if error is None and result is not None
                else None
            ),
            prompt_size_chars=len(combined),
            total_duration_ms=duration_ms,
            success=error is None and result is not None,
            error_message=str(error) if error else None,
        )

    async def describe_image(self, req: VisionRequest) -> TransportResponse:
        req = _ensure_correlation_id(req)
        return await self._log_and_forward(
            "vision_analysis", req, lambda: self._inner.describe_image(req)
        )

    async def generate_with_tools(self, req: ToolRequest) -> TransportResponse:
        req = _ensure_correlation_id(req)
        return await self._log_and_forward(
            "tool_calling", req, lambda: self._inner.generate_with_tools(req)
        )

    async def _chat_with_tools(
        self, req: ChatRequest, tools: list[dict[str, Any]]
    ) -> TransportResponse:
        req = _ensure_correlation_id(req)

        async def _call() -> TransportResponse:
            inner_hook = getattr(self._inner, "_chat_with_tools", None)
            if inner_hook is not None:
                return await inner_hook(req, tools)
            return await self._inner.chat(req)

        return await self._log_and_forward("chat_with_tools", req, _call)

    async def list_models(self) -> list[dict[str, Any]]:
        return await self._inner.list_models()

    async def health_check(self, quick: bool = False) -> bool:
        return await self._inner.health_check(quick=quick)

    async def reload_config(self) -> None:
        await self._inner.reload_config()

    async def _log_and_forward(
        self,
        op_type: str,
        req: Any,
        call: Any,
    ) -> TransportResponse:
        """Generic log-around-call wrapper for operations returning TransportResponse.

        Beyond the stdout debug line, this funnels every request through
        the injected :class:`LlmRequestLogger` so the admin UI's "LLM
        Request Logs" tab is fed. Prior to this fix the middleware
        stored ``request_logger`` but never called it — every extraction
        happened, succeeded, and vanished from observability.

        Captures :class:`asyncio.CancelledError` separately from
        ``Exception`` because the former inherits from ``BaseException``
        and otherwise slips past ``except Exception`` — the audit row
        ends up with ``Success=False, ErrorMessage=NULL`` and no
        diagnostic value. The outer ``asyncio.wait_for`` in the analysis
        endpoints is the dominant source of cancellations here.
        """
        import asyncio
        import time
        import uuid

        start = time.time()
        # Prefer the caller-stamped correlation_id (set by
        # ``CompositeTransport._ensure_correlation_id`` at chain-walker
        # entry) so this Python-side audit row shares its primary key
        # with the activity-stream events the .NET
        # ``LlmActivityStreamConsumerService`` later persists. When they
        # match, the stream consumer enriches the row in place
        # (Caller/CorrelationId/WorkerAttemptCount). When they don't,
        # we get two orphan rows per call.
        meta = getattr(req, "metadata", None)
        meta_cid = meta.get("correlation_id") if isinstance(meta, dict) else None
        request_id = meta_cid if isinstance(meta_cid, str) and meta_cid else uuid.uuid4().hex
        response: Optional[TransportResponse] = None
        err_exc: Optional[BaseException] = None
        # Reset per-call contextvars so a prior request's server identity
        # (e.g. from the previous attempt in a chain walk) can't leak
        # into this audit row. The worker re-publishes the correct
        # identity inside _run_one before executing.
        _resp_server_id.set(None)
        _resp_server_name.set(None)
        _resp_server_url.set(None)
        try:
            response = await call()
            duration_ms = (time.time() - start) * 1000.0
            resp_err = getattr(response, "error", None)
            if resp_err:
                logger.warning(
                    "%s: failed model=%s duration=%.0fms err=%s",
                    op_type, getattr(req, "model", "?"), duration_ms, resp_err,
                )
            else:
                logger.debug(
                    "%s: ok model=%s tokens=%d/%d duration=%.0fms cache_hit=%s",
                    op_type,
                    getattr(req, "model", "?"),
                    response.prompt_tokens,
                    response.completion_tokens,
                    duration_ms,
                    response.cache_hit,
                )
            return response
        except asyncio.CancelledError as exc:
            err_exc = exc
            duration_ms = (time.time() - start) * 1000.0
            logger.warning(
                "%s: cancelled model=%s duration=%.0fms (outer timeout or shutdown)",
                op_type, getattr(req, "model", "?"), duration_ms,
            )
            raise
        except Exception as exc:
            err_exc = exc
            duration_ms = (time.time() - start) * 1000.0
            logger.warning(
                "%s: failed model=%s duration=%.0fms err=%s",
                op_type, getattr(req, "model", "?"), duration_ms, exc,
            )
            raise
        finally:
            # Suppress audit logging for cache hits. ``CachingMiddleware``
            # sits *inside* ``LoggingMiddleware``, so a cache-served response
            # would otherwise produce a second row in the admin UI's "LLM
            # Request Logs" tab — with duration=0ms and identical
            # prompt/response — for every call that happens to match a
            # cached entry. Cache hits are not new LLM calls and should
            # not pollute observability.
            cache_hit = bool(getattr(response, "cache_hit", False)) if response else False
            if self._request_logger is not None and not cache_hit:
                try:
                    await self._submit_audit_log(
                        request_id=request_id,
                        op_type=op_type,
                        req=req,
                        response=response,
                        error=err_exc,
                        duration_ms=(time.time() - start) * 1000.0,
                    )
                except Exception as log_exc:
                    # Audit logging must never break the real call path.
                    logger.debug("audit log emit failed: %s", log_exc)

    async def _submit_audit_log(
        self,
        *,
        request_id: str,
        op_type: str,
        req: Any,
        response: Optional[TransportResponse],
        error: Optional[Exception],
        duration_ms: float,
    ) -> None:
        """Build an entry and hand it to the injected request logger."""
        logger_obj = self._request_logger
        if logger_obj is None:
            return

        # Prefer the simple-method API since we have flat primitives.
        emit = getattr(logger_obj, "log_request_simple", None)
        if emit is None:
            return

        # Pull fields from request / response with wide compatibility —
        # chat vs vision vs tool requests share most shape but not all.
        model = getattr(req, "model", "") or ""
        prompt = None
        system_prompt = None
        messages = getattr(req, "messages", None)
        if isinstance(messages, list) and messages:
            try:
                first_system = next(
                    (m for m in messages if (m.get("role") if isinstance(m, dict) else None) == "system"),
                    None,
                )
                first_user = next(
                    (m for m in messages if (m.get("role") if isinstance(m, dict) else None) == "user"),
                    None,
                )
                if first_system and isinstance(first_system, dict):
                    system_prompt = str(first_system.get("content", ""))[:10000]
                if first_user and isinstance(first_user, dict):
                    prompt = str(first_user.get("content", ""))[:10000]
            except Exception as exc:
                logger.debug("log-middleware: prompt extraction failed: %s", exc)
        prompt_chars = len(prompt) if isinstance(prompt, str) else None

        # Response-derived fields. Missing response = failure path.
        resp_text = getattr(response, "content", None) if response else None
        prompt_tokens = getattr(response, "prompt_tokens", None) if response else None
        completion_tokens = getattr(response, "completion_tokens", None) if response else None
        server_url = getattr(response, "server_url", None) if response else None
        resp_model = getattr(response, "model", None) if response else None
        metadata = (getattr(response, "metadata", None) if response else None) or {}

        # Server identity: prefer the stamped response.metadata (success
        # path), fall back to the worker-published contextvars (failure
        # path — timeout, exception, no response object). Without the
        # fallback every failed row in the admin UI shows "Unknown" for
        # server, which is what the user reported on the 180s
        # data_extraction timeouts.
        server_id = metadata.get("server_id")
        if server_id is None:
            server_id = _resp_server_id.get()
        server_name = metadata.get("server_name")
        if server_name is None:
            server_name = _resp_server_name.get()
        if not server_url:
            server_url = _resp_server_url.get()
        queue_wait_ms = metadata.get("queue_wait_ms")

        operation_type = (
            getattr(req, "operation_type", None) or op_type
        )

        # Build a meaningful (error_message, error_code) tuple. Without
        # this, a cancelled call (outer ``asyncio.wait_for`` firing)
        # produces ``str(CancelledError())`` = ``""``, which lands as a
        # NULL ErrorMessage row in the admin UI with no diagnostic info.
        error_message, error_code = self._classify_audit_error(error, response)

        await emit(
            request_id=request_id,
            server_id=server_id if isinstance(server_id, int) else None,
            server_name=server_name if isinstance(server_name, str) and server_name else None,
            server_url=str(server_url) if server_url else "",
            model=resp_model or model,
            operation_type=operation_type,
            prompt=prompt,
            system_prompt=system_prompt,
            response=str(resp_text)[:10000] if resp_text else None,
            prompt_tokens=prompt_tokens,
            completion_tokens=completion_tokens,
            queue_wait_ms=queue_wait_ms if isinstance(queue_wait_ms, (int, float)) else None,
            total_duration_ms=duration_ms,
            success=error is None and (response is not None) and not getattr(response, "error", None),
            error_message=error_message,
            error_code=error_code,
            prompt_size_chars=prompt_chars,
            temperature=getattr(req, "temperature", None),
            top_p=getattr(req, "top_p", None),
            top_k=getattr(req, "top_k", None),
            max_tokens=getattr(req, "num_predict", None) or getattr(req, "max_tokens", None),
        )

    @staticmethod
    def _classify_audit_error(
        error: Optional[BaseException],
        response: Optional[TransportResponse],
    ) -> tuple[Optional[str], Optional[str]]:
        """Return ``(message, code)`` for the audit row.

        Resolution order:
          1. Cancellation (outer timeout / shutdown) — code ``timeout``,
             message ``cancelled (outer timeout)``. ``str(CancelledError())``
             is empty so we substitute a description.
          2. Any other exception — its ``str()``, code ``exception``.
          3. ``response.error`` (router/transport-level failure surfaced
             into TransportResponse.error) — code ``transport_error``.
          4. No error.
        """
        import asyncio
        if isinstance(error, asyncio.CancelledError):
            return ("cancelled (outer timeout or shutdown)", "timeout")
        if error is not None:
            msg = str(error)
            return (msg if msg else type(error).__name__, "exception")
        resp_err = getattr(response, "error", None) if response else None
        if resp_err:
            return (str(resp_err), "transport_error")
        return (None, None)
