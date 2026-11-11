"""CachingMiddleware — reuse prior responses for identical requests."""

from __future__ import annotations

import logging
from typing import Any, AsyncIterator, Optional

from transport.middleware_pkg._contextvars import _embed_cache_hit
from transport.middleware_pkg._hashing import (
    _hash_chat_request,
    _hash_embed_request,
    _hash_vision_request,
    _is_async,
    _ttl_for_operation,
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


# CachingMiddleware — reuse prior responses for identical requests


class CachingMiddleware:
    """Cache chat, embed, and vision responses by request hash.

    Wraps the ``transport.response_cache.ResponseCache`` singleton. Streaming and tool
    calling are never cached: streams can't be replayed and tool loops
    have variable external state.

    Cache keys are SHA256 of the serialized request shape:
    ``model + operation_type + messages/texts/image_source + response_format``.
    """

    def __init__(self, inner: LlmTransport, response_cache: Any) -> None:
        self._inner = inner
        self._cache = response_cache

    async def chat(self, req: ChatRequest) -> TransportResponse:
        # Operations with TTL=0 bypass cache entirely (Model Lab needs fresh measurements)
        if _ttl_for_operation(self._cache, req.operation_type) <= 0:
            return await self._inner.chat(req)

        key = _hash_chat_request(req)
        cached = await self._get_cached(key)
        if cached is not None:
            cached.cache_hit = True
            return cached
        response = await self._inner.chat(req)
        # Only cache *useful* responses. A transport error or an empty
        # content string is almost always a transient failure (upstream
        # timeout, LLM returned nothing, circuit breaker tripped) and
        # caching it poisons every subsequent retry with the same
        # garbage — the caller would re-fetch the identical failure
        # from cache in ~1ms and never actually retry the upstream call.
        if self._is_cacheable(response):
            await self._store_cached(key, response, req.operation_type)
        return response

    async def chat_stream(self, req: ChatRequest) -> AsyncIterator[StreamChunk]:
        # Streams are never cached — pass through.
        async for chunk in self._inner.chat_stream(req):
            yield chunk

    async def embed(self, req: EmbedRequest) -> list[list[float]]:
        # Embedding caching uses a separate code path because the result
        # is list[list[float]], not TransportResponse. We store the raw
        # vectors under an embed-specific key.
        if _ttl_for_operation(self._cache, req.operation_type) <= 0:
            return await self._inner.embed(req)

        key = _hash_embed_request(req)
        cached = await self._get_cached_raw(key)
        if cached is not None:
            logger.debug("embed cache hit for %d texts", len(req.texts))
            # Signal up to ``LoggingMiddleware.embed`` so it skips the
            # audit-log row. See module-level ``_embed_cache_hit``.
            _embed_cache_hit.set(True)
            return cached
        vectors = await self._inner.embed(req)
        await self._store_cached_raw(key, vectors, req.operation_type)
        return vectors

    async def describe_image(self, req: VisionRequest) -> TransportResponse:
        if _ttl_for_operation(self._cache, req.operation_type) <= 0:
            return await self._inner.describe_image(req)

        key = _hash_vision_request(req)
        cached = await self._get_cached(key)
        if cached is not None:
            cached.cache_hit = True
            return cached
        response = await self._inner.describe_image(req)
        if self._is_cacheable(response):
            await self._store_cached(key, response, req.operation_type)
        return response

    async def generate_with_tools(self, req: ToolRequest) -> TransportResponse:
        # Tool calling is never cached — the loop has external state.
        return await self._inner.generate_with_tools(req)

    async def _chat_with_tools(
        self, req: ChatRequest, tools: list[dict[str, Any]]
    ) -> TransportResponse:
        # Never cached for the same reason.
        inner_hook = getattr(self._inner, "_chat_with_tools", None)
        if inner_hook is not None:
            return await inner_hook(req, tools)
        return await self._inner.chat(req)

    async def list_models(self) -> list[dict[str, Any]]:
        return await self._inner.list_models()

    async def health_check(self, quick: bool = False) -> bool:
        return await self._inner.health_check(quick=quick)

    async def reload_config(self) -> None:
        await self._inner.reload_config()

    # ── Cache adapter layer ──────────────────────────────────────

    @staticmethod
    def _is_cacheable(response: TransportResponse) -> bool:
        """True when a response is worth caching.

        Skip caching when:
        - ``response.error`` is truthy (upstream failure).
        - ``response.content`` is None / empty / whitespace (LLM
        returned nothing useful — common symptom of an upstream
        timeout that got swallowed).

        Without this guard, a single transient failure poisons every
        retry with the same bad result, because the cache key is a
        pure function of the request. Retries then silently pull the
        error out of cache in <1ms instead of hitting the real LLM,
        so the caller never actually recovers.
        """
        if getattr(response, "error", None):
            return False
        content = getattr(response, "content", None)
        if not content or not str(content).strip():
            return False
        return True

    async def _get_cached(self, key: str) -> Optional[TransportResponse]:
        """Fetch a cached TransportResponse by key, or None."""
        try:
            getter = getattr(self._cache, "get_by_key", None)
            if getter is None:
                return None
            cached = await getter(key) if _is_async(getter) else getter(key)
        except Exception as exc:
            logger.debug("cache get failed: %s", exc)
            return None

        if cached is None:
            return None
        if isinstance(cached, TransportResponse):
            return cached
        # If the cache stores dicts, we can't rebuild a TransportResponse safely.
        return None

    async def _store_cached(
        self, key: str, response: TransportResponse, operation_type: str
    ) -> None:
        try:
            setter = getattr(self._cache, "set_by_key", None)
            if setter is None:
                return
            ttl = _ttl_for_operation(self._cache, operation_type)
            if _is_async(setter):
                await setter(key, response, ttl_seconds=ttl)
            else:
                setter(key, response, ttl_seconds=ttl)
        except Exception as exc:
            logger.debug("cache set failed: %s", exc)

    async def _get_cached_raw(self, key: str) -> Optional[Any]:
        try:
            getter = getattr(self._cache, "get_by_key", None)
            if getter is None:
                return None
            return await getter(key) if _is_async(getter) else getter(key)
        except Exception as exc:
            logger.debug("cache raw get failed: %s", exc)
            return None

    async def _store_cached_raw(self, key: str, value: Any, operation_type: str) -> None:
        try:
            setter = getattr(self._cache, "set_by_key", None)
            if setter is None:
                return
            ttl = _ttl_for_operation(self._cache, operation_type)
            if _is_async(setter):
                await setter(key, value, ttl_seconds=ttl)
            else:
                setter(key, value, ttl_seconds=ttl)
        except Exception as exc:
            logger.debug("cache raw set failed: %s", exc)
