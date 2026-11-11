"""Native transport for cloud LLM providers (OpenAI, Anthropic, Azure, etc.).

Replaces the ``_generate_cloud`` path that lived inside
``integrations.llm_client.LlmClient``. Delegates to the existing
``ProviderManager`` and its concrete provider implementations (which
already handle provider-specific payload quirks, auth, and retries).

Phase 3e — this file is the ``CloudProvider`` leg of the composite
transport. ``CompositeTransport`` calls into it per route-chain entry.
"""

from __future__ import annotations

import dataclasses
import logging
import time
from typing import Any, AsyncIterator, Optional

from config import get_config
from transport.provider_gate import ProviderGate
from transport.providers.base import LlmResponse as CloudLlmResponse
from transport.providers.factory import ProviderManager
from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    StreamChunk,
    ToolRequest,
    TransportResponse,
    VisionRequest,
)

logger = logging.getLogger(__name__)


class CloudLlmTransport:
    """Talk to cloud LLM providers via the existing ProviderManager.

    Constructed once by :func:`transport.transport_lifecycle.ensure_transport_ready`
    and handed to ``CompositeTransport``.

    Parameters
    ----------
    provider_manager:
    The ``ProviderManager`` singleton built from DB config.
    May be ``None`` if no cloud providers are configured.
    """

    def __init__(self, provider_manager: Optional[ProviderManager] = None) -> None:
        self._provider_manager = provider_manager
        # One concurrency+retry gate per provider, built lazily from its config.
        self._gates: dict[Any, ProviderGate] = {}

    def _gate_for(self, provider: Any) -> ProviderGate:
        """Lazily build/cache the per-provider concurrency gate."""
        pid = getattr(provider.config, "id", None)
        gate = self._gates.get(pid)
        if gate is None:
            gate = ProviderGate.from_config(provider.config)
            self._gates[pid] = gate
        return gate

    @staticmethod
    def _deadline_for(provider: Any) -> float:
        return float(getattr(provider.config, "timeout_seconds", 120) or 120)

    # ── chat ──────────────────────────────────────────────────────

    async def chat(
        self,
        req: ChatRequest,
        *,
        provider_id: Optional[str] = None,
    ) -> TransportResponse:
        """Send a chat request to a cloud provider.

        Provider selection order:
        1. Explicit ``provider_id`` argument (chain walker in CompositeTransport).
        2. ``req.metadata["pinned_route"]["provider_id"]`` (Model Lab pinning).

        No silent default. If neither is supplied, returns an error response —
        the caller (composite transport chain walker) must always specify which
        cloud provider from the admin's chain to use.
        """
        provider = self._resolve_provider(req, pinned_provider_id=provider_id)
        if provider is None:
            return TransportResponse(
                content="", model=req.model, server_url="",
                error="cloud: no provider specified (composite must pin a provider from the route chain)",
            )

        system_prompt, user_prompt = _split_messages(req.messages)
        model = self._resolve_model(req, provider)
        cfg = get_config().llm

        temperature = req.temperature if req.temperature is not None else (cfg.temperature or 0.0)
        max_tokens = req.max_tokens or (cfg.num_predict if cfg.num_predict and cfg.num_predict > 0 else 4096)

        start = time.monotonic()
        gate = self._gate_for(provider)
        est_tokens = _estimate_tokens(system_prompt, user_prompt, max_tokens=max_tokens)
        try:
            response: CloudLlmResponse = await gate.run(
                lambda: provider.generate(
                    prompt=user_prompt,
                    system_prompt=system_prompt,
                    model=model,
                    temperature=temperature,
                    max_tokens=max_tokens,
                ),
                est_tokens=est_tokens,
                deadline_s=self._deadline_for(provider),
            )
        except Exception as exc:
            logger.error("Cloud LLM generation error via %s: %s", provider.name, exc)
            return TransportResponse(
                content="", model=model, server_url=provider.config.base_url or "",
                error=str(exc),
            )
        duration_ms = int((time.monotonic() - start) * 1000)

        if not response.success:
            return TransportResponse(
                content="",
                model=response.model or model,
                server_url=provider.config.base_url or "",
                prompt_tokens=response.prompt_tokens,
                completion_tokens=response.completion_tokens,
                error=response.error or "Cloud generation failed",
                raw=response.raw_response,
            )

        cost_usd = self._compute_cost(provider, response)

        return TransportResponse(
            content=response.response,
            model=response.model or model,
            server_url=provider.config.base_url or "",
            prompt_tokens=response.prompt_tokens,
            completion_tokens=response.completion_tokens,
            finish_reason="stop",
            raw=response.raw_response,
            metadata={
                "provider_type": response.provider_type,
                "provider_id": response.provider_id,
                "duration_ms": duration_ms,
                "cost_usd": cost_usd,
            },
        )

    async def chat_stream(self, req: ChatRequest) -> AsyncIterator[StreamChunk]:
        """Stream a cloud chat response.

        Current providers don't expose native streaming through the
        ``LlmProviderBase.generate`` API. Wrap as single chunk for now;
        Phase 3e+ can add provider-specific streaming.
        """
        resp = await self.chat(req)
        yield StreamChunk(
            delta=resp.content,
            done=True,
            finish_reason=resp.finish_reason,
        )

    # ── embed ─────────────────────────────────────────────────────

    async def embed(
        self,
        req: EmbedRequest,
        *,
        provider_id: Optional[str] = None,
    ) -> list[list[float]]:
        """Send an embedding request to a specific cloud provider.

        ``provider_id`` must be supplied by the chain walker. No silent default.
        """
        provider = self._resolve_provider_generic(pinned_provider_id=provider_id)
        if provider is None:
            raise RuntimeError(
                "cloud: no provider specified for embed "
                "(composite must pin a provider from the route chain)"
            )

        if not getattr(provider, "supports_embeddings", False):
            raise RuntimeError(
                f"cloud: provider {provider.name} ({provider.provider_type}) "
                "does not support embeddings — pin a provider whose "
                "supports_embeddings is True (e.g. OpenAI, Azure)"
            )

        gate = self._gate_for(provider)
        deadline = self._deadline_for(provider)
        vectors: list[list[float]] = []
        for text in req.texts:
            response = await gate.run(
                lambda t=text: provider.get_embedding(t, model=req.model),
                est_tokens=_estimate_tokens(text),
                deadline_s=deadline,
            )
            if not response.success or not response.embedding:
                raise RuntimeError(
                    f"cloud: embedding failed via {provider.name}: "
                    f"{response.error or 'no embedding returned'}"
                )
            vectors.append(list(response.embedding))
        return vectors

    # ── vision ────────────────────────────────────────────────────

    async def describe_image(
        self,
        req: VisionRequest,
        *,
        provider_id: Optional[str] = None,
    ) -> TransportResponse:
        """Send a vision request to a specific cloud provider.

        ``provider_id`` must be supplied by the chain walker. No silent default.
        """
        provider = self._resolve_provider_generic(pinned_provider_id=provider_id)
        if provider is None:
            return TransportResponse(
                content="", model=req.model, server_url="",
                error="cloud: no provider specified for vision (composite must pin a provider from the route chain)",
            )

        describe = getattr(provider, "describe_image", None)
        if describe is None:
            return TransportResponse(
                content="", model=req.model,
                server_url=provider.config.base_url or "",
                error=f"Provider {provider.name} does not support vision",
            )

        try:
            response = await self._gate_for(provider).run(
                lambda: describe(
                    image_source=req.image_source,
                    prompt=req.prompt,
                    model=req.model,
                    max_tokens=req.max_tokens,
                    system_prompt=req.system_prompt,
                ),
                est_tokens=_estimate_tokens(req.prompt, max_tokens=req.max_tokens),
                deadline_s=self._deadline_for(provider),
            )
            return TransportResponse(
                content=response.response if hasattr(response, "response") else str(response),
                model=req.model,
                server_url=provider.config.base_url or "",
                prompt_tokens=getattr(response, "prompt_tokens", 0),
                completion_tokens=getattr(response, "completion_tokens", 0),
            )
        except Exception as exc:
            return TransportResponse(
                content="", model=req.model,
                server_url=provider.config.base_url or "",
                error=str(exc),
            )

    # ── tools ─────────────────────────────────────────────────────

    async def generate_with_tools(
        self,
        req: ToolRequest,
        *,
        provider_id: Optional[str] = None,
    ) -> TransportResponse:
        """Run tool-calling via a specific cloud provider.

        Uses the native ``ToolCallingLoop`` which calls ``_chat_with_tools``
        per iteration. The provider is pinned on the tool request's metadata
        so every loop turn lands on the same provider.
        """
        # Pin the provider on the request metadata so ToolCallingLoop's
        # per-turn _chat_with_tools (which rebuilds a fresh ChatRequest
        # carrying this metadata) uses the same provider every iteration.
        if provider_id:
            req = _pin_cloud_provider(req, provider_id)

        from transport.tool_loop import ToolCallingLoop

        loop = ToolCallingLoop(transport=self, tool_executor=None)
        outcome = await loop.run(req)
        return TransportResponse(
            content=outcome.response_text,
            model=req.model,
            server_url="",
            prompt_tokens=outcome.total_prompt_tokens,
            completion_tokens=outcome.total_completion_tokens,
            finish_reason="stop" if outcome.success else "error",
            error=outcome.error,
        )

    async def _chat_with_tools(
        self, chat_req: ChatRequest, tools: list[dict[str, Any]]
    ) -> TransportResponse:
        """Single-turn chat with tools. Called by ``ToolCallingLoop``."""
        provider = self._resolve_provider(chat_req)
        if provider is None:
            return TransportResponse(
                content="", model=chat_req.model, server_url="",
                error="No cloud provider available",
            )

        generate_with_tools = getattr(provider, "generate_with_tools", None)
        if generate_with_tools is None:
            return TransportResponse(
                content="", model=chat_req.model,
                server_url=provider.config.base_url or "",
                error=f"Provider {provider.name} does not support tool calling",
            )

        system_prompt, user_prompt = _split_messages(chat_req.messages)
        model = self._resolve_model(chat_req, provider)

        try:
            # Gate EACH tool-loop turn (not the whole loop): every iteration is
            # a separate provider HTTP call consuming RPM/TPM, and any single
            # turn that 429s is retried in place.
            response = await self._gate_for(provider).run(
                lambda: generate_with_tools(
                    prompt=user_prompt,
                    system_prompt=system_prompt,
                    model=model,
                    tools=tools,
                ),
                est_tokens=_estimate_tokens(system_prompt, user_prompt),
                deadline_s=self._deadline_for(provider),
            )
            return TransportResponse(
                content=response.response if hasattr(response, "response") else str(response),
                model=model,
                server_url=provider.config.base_url or "",
                prompt_tokens=getattr(response, "prompt_tokens", 0),
                completion_tokens=getattr(response, "completion_tokens", 0),
                tool_calls=getattr(response, "tool_calls", None),
            )
        except Exception as exc:
            return TransportResponse(
                content="", model=model,
                server_url=provider.config.base_url or "",
                error=str(exc),
            )

    # ── utility ───────────────────────────────────────────────────

    async def list_models(self) -> list[dict[str, Any]]:
        """Return available cloud models from all providers."""
        if not self._provider_manager:
            return []
        models: list[dict[str, Any]] = []
        for provider in self._provider_manager.providers:
            for m in provider.config.models:
                models.append({
                    "id": m.get("modelId") or m.get("model_id", ""),
                    "provider": provider.name,
                    "provider_id": provider.config.id,
                    **m,
                })
        return models

    async def health_check(self, quick: bool = False) -> bool:
        """Check whether any cloud provider is configured."""
        return bool(self._provider_manager and self._provider_manager.providers)

    # ── private ───────────────────────────────────────────────────

    def _resolve_provider(
        self,
        req: ChatRequest,
        *,
        pinned_provider_id: Optional[str] = None,
    ) -> Optional[Any]:
        """Resolve which provider to use for a chat request.

        Priority:
        1. Explicit ``pinned_provider_id`` argument (chain walker).
        2. ``req.metadata["pinned_route"]["provider_id"]`` (Model Lab).

        Returns ``None`` when no explicit pin is supplied — the caller
        must treat that as an error. No silent default fallback.
        """
        if not self._provider_manager:
            return None

        if pinned_provider_id:
            provider = self._provider_manager.get_provider_by_id(pinned_provider_id)
            if provider:
                return provider
            logger.warning(
                "Pinned provider_id=%s not found in provider_manager",
                pinned_provider_id,
            )
            return None

        pinned = (req.metadata or {}).get("pinned_route") if hasattr(req, "metadata") and req.metadata else None
        if pinned and pinned.get("provider_id"):
            provider = self._provider_manager.get_provider_by_id(pinned["provider_id"])
            if provider:
                return provider
            logger.warning(
                "Model-Lab-pinned provider_id=%s not found in provider_manager",
                pinned["provider_id"],
            )
            return None

        # No explicit pin — caller must specify. No silent default.
        return None

    def _resolve_provider_generic(
        self,
        *,
        pinned_provider_id: Optional[str] = None,
    ) -> Optional[Any]:
        """Resolve provider for embed/vision/tools by explicit pin only.

        Returns ``None`` if ``pinned_provider_id`` is missing or the ID
        is not registered. No silent default.
        """
        if not self._provider_manager or not pinned_provider_id:
            return None
        provider = self._provider_manager.get_provider_by_id(pinned_provider_id)
        if provider is None:
            logger.warning(
                "Pinned provider_id=%s not found in provider_manager",
                pinned_provider_id,
            )
        return provider

    def _resolve_model(self, req: ChatRequest, provider: Any) -> str:
        """Determine the effective model for a request + provider."""
        pinned = (req.metadata or {}).get("pinned_route") if hasattr(req, "metadata") and req.metadata else None
        if pinned and pinned.get("model_id"):
            return pinned["model_id"]
        if req.model:
            return req.model
        return provider.get_model_for_operation(req.operation_type)

    @staticmethod
    def _compute_cost(provider: Any, response: CloudLlmResponse) -> float:
        """Compute estimated cost in USD from token counts + pricing."""
        input_cost = provider.config.default_input_cost_per_1k or 0.0
        output_cost = provider.config.default_output_cost_per_1k or 0.0
        return (
            (response.prompt_tokens / 1000.0) * input_cost
            + (response.completion_tokens / 1000.0) * output_cost
        )


# ── helpers ────────────────────────────────────────────────────────


def _estimate_tokens(*texts: Optional[str], max_tokens: int = 0) -> int:
    """Conservative token estimate for TPM admission (~4 chars/token for the
    prompt + the requested completion ceiling). Intentionally over-estimates
    so the rate limiter under-admits rather than over-admits."""
    chars = sum(len(t or "") for t in texts)
    return chars // 4 + int(max_tokens or 0)


def _split_messages(
    messages: list[dict[str, Any]],
) -> tuple[Optional[str], str]:
    """Split a message list into (system_prompt, user_prompt) for legacy providers."""
    system_prompt: Optional[str] = None
    user_parts: list[str] = []
    for msg in messages:
        role = msg.get("role", "user")
        content = msg.get("content", "")
        if not isinstance(content, str):
            content = str(content)
        if role == "system" and system_prompt is None:
            system_prompt = content
        elif role == "user":
            user_parts.append(content)
        else:
            user_parts.append(f"[{role}] {content}")
    return system_prompt, "\n\n".join(user_parts)


def _pin_cloud_provider(req: Any, provider_id: str) -> Any:
    """Return *req* with ``metadata["pinned_route"]`` pinned to *provider_id*.

    Handles frozen-dataclass requests: mutates an existing metadata dict if
    present, otherwise constructs a fresh copy via :func:`dataclasses.replace`.
    """
    pinned = {"target_type": "CloudProvider", "provider_id": provider_id}
    metadata = getattr(req, "metadata", None)
    if isinstance(metadata, dict):
        existing = metadata.get("pinned_route")
        if isinstance(existing, dict):
            existing.update(pinned)
        else:
            metadata["pinned_route"] = pinned
        return req
    try:
        return dataclasses.replace(req, metadata={"pinned_route": pinned})
    except (TypeError, ValueError):
        logger.debug(
            "Could not pin provider_id=%s onto request of type %s",
            provider_id, type(req).__name__,
        )
        return req


__all__ = ["CloudLlmTransport"]
