"""Tests for CloudLlmTransport.embed provider capability handling."""

from __future__ import annotations

from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock

import pytest

from transport.cloud_transport import CloudLlmTransport
from transport.protocol import EmbedRequest
from transport.providers.base import EmbeddingResponse
from transport.token_budget import TokenBudget


def _make_budget() -> TokenBudget:
    return TokenBudget.derive(
        context_window=8192,
        response_tokens=512,
        prompt_overhead=512,
    )


def _make_req(texts=("hello",)) -> EmbedRequest:
    return EmbedRequest(
        texts=list(texts),
        model="text-embedding-3-small",
        budget=_make_budget(),
    )


def _make_provider(*, supports: bool, response: EmbeddingResponse | None = None):
    provider = MagicMock()
    provider.name = "openai"
    provider.provider_type = "openai"
    provider.config = SimpleNamespace(id=1, base_url="https://api.openai.com")
    provider.supports_embeddings = supports
    if response is not None:
        provider.get_embedding = AsyncMock(return_value=response)
    return provider


def _transport_with(provider) -> CloudLlmTransport:
    pm = MagicMock()
    pm.get_provider_by_id.return_value = provider
    pm.providers = [provider] if provider else []
    return CloudLlmTransport(provider_manager=pm)


@pytest.mark.asyncio
async def test_embed_succeeds_when_provider_supports_embeddings():
    provider = _make_provider(
        supports=True,
        response=EmbeddingResponse(
            success=True,
            embedding=[0.1, 0.2, 0.3],
            model="text-embedding-3-small",
        ),
    )
    transport = _transport_with(provider)

    vectors = await transport.embed(_make_req(("a", "b")), provider_id="1")

    assert vectors == [[0.1, 0.2, 0.3], [0.1, 0.2, 0.3]]
    assert provider.get_embedding.await_count == 2


@pytest.mark.asyncio
async def test_embed_raises_cleanly_when_provider_does_not_support_embeddings():
    provider = _make_provider(supports=False)
    transport = _transport_with(provider)

    with pytest.raises(RuntimeError, match="does not support embeddings"):
        await transport.embed(_make_req(), provider_id="1")


@pytest.mark.asyncio
async def test_embed_raises_when_provider_returns_unsuccessful_response():
    provider = _make_provider(
        supports=True,
        response=EmbeddingResponse(
            success=False,
            error="rate limited",
            error_code="RATE_LIMIT",
        ),
    )
    transport = _transport_with(provider)

    with pytest.raises(RuntimeError, match="rate limited"):
        await transport.embed(_make_req(), provider_id="1")


@pytest.mark.asyncio
async def test_embed_raises_when_no_provider_pinned():
    transport = _transport_with(provider=None)

    with pytest.raises(RuntimeError, match="no provider specified"):
        await transport.embed(_make_req(), provider_id=None)
