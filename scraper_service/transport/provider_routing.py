"""Route-chain resolution for the composite transport.

The router owns local-server ordering now — this module just returns
the admin-configured chain (or a dynamic fallback built from the
router's worker list) in priority order. No strategy-based reordering
here.
"""

from __future__ import annotations

import logging
from typing import Any, Dict, List, Optional

from config import get_config

logger = logging.getLogger(__name__)

_OPERATION_TO_MODEL_TYPE = {
    "embedding": "Embedding",
    "embed": "Embedding",
    "semantic_search": "Embedding",
    "semantic_recommendations": "Embedding",
    "semantic_tracking": "Embedding",
    "vision": "Vision",
    "image_analysis": "Vision",
    "vision_analysis": "Vision",
}


def model_type_for_operation(operation_type: str) -> str:
    """Map an operation_type string to a ModelType DTO name.

    Returns ``"TextGeneration"`` for anything not explicitly mapped to
    ``"Embedding"`` or ``"Vision"``.
    """
    return _OPERATION_TO_MODEL_TYPE.get(operation_type, "TextGeneration")


def get_route_chain(
    operation_type: str,
    *,
    router: Optional[Any] = None,
    provider_manager: Optional[Any] = None,
) -> List[Dict[str, Any]]:
    """Return the ordered route chain for *operation_type*.

    1. Reads the DB-configured chain from ``get_config().llm``.
    2. Falls back to a dynamic chain built from the router's current
    workers + the cloud provider manager when no explicit chain is
    configured.
    3. Returns entries in priority order — no strategy reordering.
    Strategy-based reordering happens inside ``LlmRouter`` on the
    LocalServer subset only.
    """
    llm_config = get_config().llm
    model_type = model_type_for_operation(operation_type)
    chain = llm_config.get_route_chain(model_type)

    if not chain:
        chain = _build_dynamic_chain(router, provider_manager)

    return chain or []


def _build_dynamic_chain(
    router: Optional[Any],
    provider_manager: Optional[Any],
) -> List[Dict[str, Any]]:
    """Build a fallback chain from available workers + providers."""
    chain: List[Dict[str, Any]] = []
    priority = 1

    if router is not None:
        for worker in _iter_router_workers(router):
            cfg = worker.server_config or {}
            if not cfg.get("is_enabled", True):
                continue
            chain.append({
                "target_type": "LocalServer",
                "server_id": worker.server_id,
                "server_url": worker.url,
                "priority": priority,
                "is_enabled": True,
                "model_id": None,
            })
            priority += 1

    if provider_manager:
        for provider in getattr(provider_manager, "providers", []):
            cfg = getattr(provider, "config", None)
            if cfg is None:
                continue
            # Skip disabled providers entirely.
            if not getattr(cfg, "is_enabled", True):
                continue
            # Skip providers without credentials — if admin hasn't
            # explicitly configured a chain and a seeded cloud provider
            # lacks an API key, never auto-include it. This prevents
            # silent "try OpenAI anyway" behavior when OpenAI is seeded
            # but has no usable key from the Python side.
            api_key = getattr(cfg, "api_key", None)
            if not api_key or not str(api_key).strip():
                logger.debug(
                    "Dynamic chain: skipping provider %s (id=%s) — no api_key",
                    getattr(provider, "name", "?"), getattr(cfg, "id", "?"),
                )
                continue
            chain.append({
                "target_type": "CloudProvider",
                "provider_id": cfg.id,
                "priority": priority,
                "is_enabled": True,
                "model_id": None,
            })
            priority += 1

    return chain


def _iter_router_workers(router: Any):
    """Yield the router's current workers in priority order."""
    try:
        workers = list(router._workers.values())  # internal view — acceptable for chain build
    except AttributeError:
        return []
    workers.sort(key=lambda w: (w.priority, w.server_id))
    return workers


__all__ = [
    "model_type_for_operation",
    "get_route_chain",
]
