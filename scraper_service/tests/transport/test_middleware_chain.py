"""Transport middleware: CachingMiddleware cache-poisoning guard, key
hashing stability, cache-bypass on TTL=0, TokenBudgetMiddleware
pass-through for vision/embed. Uses in-memory fakes.
"""
from __future__ import annotations

import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from transport.middleware import (
    CachingMiddleware,
    TokenBudgetMiddleware,
    _hash_chat_request,
    _hash_embed_request,
    _hash_vision_request,
    _ttl_for_operation,
)
from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    StreamChunk,
    ToolRequest,
    TransportResponse,
    VisionRequest,
)
from transport.token_budget import TokenBudget


class _FakeCache:
    DEFAULT_TTLS = {"default": 1800, "data_extraction": 0}

    def __init__(self):
        self.store: dict = {}
        self.gets = 0
        self.sets = 0

    async def get_by_key(self, key):
        self.gets += 1
        return self.store.get(key)

    async def set_by_key(self, key, value, ttl_seconds=1800):
        self.sets += 1
        self.store[key] = value


class _FakeInner:
    def __init__(self, chat_response=None, embed_response=None):
        self._chat_response = chat_response
        self._embed_response = embed_response or [[0.1, 0.2]]
        self.chat_calls = 0
        self.embed_calls = 0

    async def chat(self, req):
        self.chat_calls += 1
        return self._chat_response or TransportResponse(
            content='{"ok": true}', model=req.model, server_url="http://x",
            prompt_tokens=10, completion_tokens=5,
        )

    async def chat_stream(self, req):
        async def _gen():
            yield StreamChunk(content="hi", role="assistant")
        return _gen()

    async def embed(self, req):
        self.embed_calls += 1
        return self._embed_response

    async def describe_image(self, req):
        return TransportResponse(content="desc", model=req.model, server_url="http://x")

    async def generate_with_tools(self, req):
        return TransportResponse(content="tool", model=req.model, server_url="http://x")

    async def list_models(self):
        return []

    async def health_check(self, quick=False):
        return True

    async def reload_config(self):
        return None


def _chat_req(messages=None, operation_type="default", model="m1"):
    return ChatRequest(
        messages=messages or [{"role": "user", "content": "hi"}],
        model=model,
        budget=TokenBudget.derive(context_window=32768, response_tokens=2048,
                                  prompt_overhead=100),
        operation_type=operation_type,
    )


def test_chat_hash_is_deterministic():
    r1 = _chat_req()
    r2 = _chat_req()
    assert _hash_chat_request(r1) == _hash_chat_request(r2)


def test_chat_hash_changes_on_message_change():
    r1 = _chat_req([{"role": "user", "content": "one"}])
    r2 = _chat_req([{"role": "user", "content": "two"}])
    assert _hash_chat_request(r1) != _hash_chat_request(r2)


def test_chat_hash_changes_on_operation_type():
    r1 = _chat_req(operation_type="a")
    r2 = _chat_req(operation_type="b")
    assert _hash_chat_request(r1) != _hash_chat_request(r2)


def _budget():
    return TokenBudget.derive(context_window=32768, response_tokens=2048, prompt_overhead=100)


def test_embed_hash_stable():
    r1 = EmbedRequest(texts=["a", "b"], model="e1", budget=_budget(), operation_type="embed")
    r2 = EmbedRequest(texts=["a", "b"], model="e1", budget=_budget(), operation_type="embed")
    assert _hash_embed_request(r1) == _hash_embed_request(r2)


def test_vision_hash_changes_with_image():
    r1 = VisionRequest(image_source="img1", model="v1", budget=_budget(), operation_type="v",
                        prompt="p", system_prompt="s", max_tokens=100)
    r2 = VisionRequest(image_source="img2", model="v1", budget=_budget(), operation_type="v",
                        prompt="p", system_prompt="s", max_tokens=100)
    assert _hash_vision_request(r1) != _hash_vision_request(r2)


@pytest.mark.asyncio
async def test_caching_does_not_store_response_with_error():
    cache = _FakeCache()
    inner = _FakeInner(chat_response=TransportResponse(
        content="", model="m1", server_url="x",
        error="upstream timeout",
    ))
    mw = CachingMiddleware(inner, cache)
    req = _chat_req()
    await mw.chat(req)
    assert cache.sets == 0, "errored responses must not be cached"


@pytest.mark.asyncio
async def test_caching_does_not_store_response_with_empty_content():
    cache = _FakeCache()
    inner = _FakeInner(chat_response=TransportResponse(
        content="", model="m1", server_url="x",
    ))
    mw = CachingMiddleware(inner, cache)
    await mw.chat(_chat_req())
    assert cache.sets == 0, "empty-content responses must not be cached"


@pytest.mark.asyncio
async def test_caching_does_not_store_whitespace_only_content():
    cache = _FakeCache()
    inner = _FakeInner(chat_response=TransportResponse(
        content="   \n\t  ", model="m1", server_url="x",
    ))
    mw = CachingMiddleware(inner, cache)
    await mw.chat(_chat_req())
    assert cache.sets == 0


@pytest.mark.asyncio
async def test_caching_stores_good_response():
    cache = _FakeCache()
    inner = _FakeInner()
    mw = CachingMiddleware(inner, cache)
    await mw.chat(_chat_req())
    assert cache.sets == 1
    resp2 = await mw.chat(_chat_req())
    assert inner.chat_calls == 1
    assert resp2.cache_hit is True


@pytest.mark.asyncio
async def test_ttl_zero_bypasses_cache_entirely():
    cache = _FakeCache()
    inner = _FakeInner()
    mw = CachingMiddleware(inner, cache)
    await mw.chat(_chat_req(operation_type="data_extraction"))
    await mw.chat(_chat_req(operation_type="data_extraction"))
    assert inner.chat_calls == 2
    assert cache.sets == 0


def test_ttl_lookup_falls_back_to_default():
    cache = _FakeCache()
    assert _ttl_for_operation(cache, "unknown_op") == 1800


@pytest.mark.asyncio
async def test_tool_calls_never_cached():
    cache = _FakeCache()
    inner = _FakeInner()
    mw = CachingMiddleware(inner, cache)
    req = ToolRequest(
        messages=[{"role": "user", "content": "t"}],
        model="m1",
        tools=[{"name": "search"}],
        budget=_budget(),
        operation_type="tool_calling",
        max_iterations=5,
        max_tool_calls_per_iteration=3,
        max_tool_result_length=10000,
        tool_timeout_seconds=30,
    )
    await mw.generate_with_tools(req)
    await mw.generate_with_tools(req)
    assert cache.sets == 0


@pytest.mark.asyncio
async def test_token_budget_middleware_passes_vision_through_unchecked():
    inner = _FakeInner()
    mw = TokenBudgetMiddleware(inner)
    req = VisionRequest(
        image_source="x" * 1000000, model="v1", budget=_budget(), operation_type="v",
        prompt="p", system_prompt="s", max_tokens=100,
    )
    result = await mw.describe_image(req)
    assert result.content == "desc"


@pytest.mark.asyncio
async def test_token_budget_middleware_passes_embed_through_unchecked():
    inner = _FakeInner()
    mw = TokenBudgetMiddleware(inner)
    req = EmbedRequest(texts=["t1"], model="e1", budget=_budget(), operation_type="embed")
    vecs = await mw.embed(req)
    assert vecs == [[0.1, 0.2]]
