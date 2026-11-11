"""TokenBudgetMiddleware — hard fail on oversized prompts."""

from __future__ import annotations

from typing import Any, AsyncIterator

from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    LlmTransport,
    StreamChunk,
    ToolRequest,
    TransportResponse,
    VisionRequest,
)


# TokenBudgetMiddleware — hard fail on oversized prompts


class TokenBudgetMiddleware:
    """Enforce the token budget invariant before the request hits the wire.

    Calls :meth:`TokenBudget.validate_before_call` on every chat and tool
    request. Vision and embed requests skip validation because their
    budget semantics are provider-specific (image tokens are opaque;
    embedding inputs are short by construction).

    Raises
    ------
    TokenBudgetExceededError
    If the assembled prompt exceeds the usable window. The caller
    must catch this and reduce content before retrying — there is
    no silent clamping.
    """

    def __init__(self, inner: LlmTransport) -> None:
        self._inner = inner

    async def chat(self, req: ChatRequest) -> TransportResponse:
        req.budget.validate_before_call(req.messages)
        return await self._inner.chat(req)

    async def chat_stream(self, req: ChatRequest) -> AsyncIterator[StreamChunk]:
        req.budget.validate_before_call(req.messages)
        async for chunk in self._inner.chat_stream(req):
            yield chunk

    async def embed(self, req: EmbedRequest) -> list[list[float]]:
        return await self._inner.embed(req)

    async def describe_image(self, req: VisionRequest) -> TransportResponse:
        return await self._inner.describe_image(req)

    async def generate_with_tools(self, req: ToolRequest) -> TransportResponse:
        req.budget.validate_before_call(req.messages)
        return await self._inner.generate_with_tools(req)

    # Tool-aware chat hook used by ToolCallingLoop. Forwarding is
    # transparent — the inner middleware or transport handles tools.
    async def _chat_with_tools(
        self, req: ChatRequest, tools: list[dict[str, Any]]
    ) -> TransportResponse:
        req.budget.validate_before_call(req.messages)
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
