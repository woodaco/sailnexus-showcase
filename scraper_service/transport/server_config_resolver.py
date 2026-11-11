"""Per-server parameter resolver — single authority for "what values should
this request use" at the transport layer.

Every LLM parameter that can vary by server or operation flows through here:

 route override → per-server override → operation-type default → global default

Callers pass the selected server config dict (from ``LlmConfigSchema.servers``)
plus the global ``LlmConfigSchema`` and an optional operation type. They get
back a frozen ``PerServerParams`` dataclass with resolved values.

This replaces scattered ``cfg = get_config().llm; cfg.X`` reads in
``local_transport.py`` and ``vision_endpoints.py`` that were applying global
settings uniformly even when a specific server had an override.
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Any, Optional


_OP_TIMEOUT_FIELDS: dict[str, str] = {
    "data_extraction": "data_extraction_timeout_seconds",
    "sailboatdata_extraction": "sailboat_data_extraction_timeout_seconds",
    "condition_analysis": "condition_analysis_timeout_seconds",
    "market_prediction": "market_prediction_timeout_seconds",
    "market_context": "market_context_timeout_seconds",
    "analysis_market_context": "market_context_timeout_seconds",
    "negotiation_strategy": "negotiation_strategy_timeout_seconds",
    "analysis_negotiation": "negotiation_strategy_timeout_seconds",
    "authenticity_check": "authenticity_check_timeout_seconds",
    "analysis_authenticity": "authenticity_check_timeout_seconds",
    "market_value": "market_prediction_timeout_seconds",
    "analysis_market_value": "market_prediction_timeout_seconds",
    "natural_language_search": "natural_language_search_timeout_seconds",
    "enrichment_total": "enrichment_total_timeout_seconds",
    "boat_research": "boat_research_timeout_seconds",
    "text_generation": "text_generation_timeout_seconds",
    "semantic_recommendations": "semantic_recommendations_timeout_seconds",
    "semantic_search": "semantic_search_timeout_seconds",
    "semantic_investment_analysis": "semantic_investment_analysis_timeout_seconds",
    "semantic_tracking": "semantic_tracking_timeout_seconds",
    "embedding": "embedding_timeout_seconds",
}


@dataclass(frozen=True)
class PerServerParams:
    """Resolved parameters for a single request against a specific server.

    Every field has a concrete value — no Optional here. The resolver
    walks the override chain (server → operation → global) and falls back
    to the global default when nothing is set.
    """

    model: str
    context_window: int
    num_predict: int
    max_tokens: int
    temperature: float
    top_k: int
    top_p: float
    timeout_seconds: float


def _get(
    server_config: Optional[dict[str, Any]],
    key: str,
) -> Any:
    """Read a key from the server dict, preferring snake_case."""
    if not isinstance(server_config, dict):
        return None
    return server_config.get(key)


def find_model_config(
    server_config: Optional[dict[str, Any]],
    model_name: Optional[str],
) -> Optional[dict[str, Any]]:
    """Locate the ``LlmServerModelConfig`` row for ``model_name`` on this server.

    The bootstrap payload carries every server's ``model_configs`` list —
    each entry is the full ``LlmServerModelConfig`` serialised via
    ``ModelConfigForPythonDto``. This helper picks the row for a specific
    model name so the resolver can read per-model overrides from it.

    If no name is provided we pick the first enabled TextGeneration-capable
    row — same convention the routing chain uses when no ``model_id`` is
    pinned. Returns ``None`` if nothing matches; the resolver then falls
    back to the global default for every tuning field.
    """
    if not isinstance(server_config, dict):
        return None
    configs = server_config.get("model_configs") or server_config.get("modelConfigs") or []
    if not configs:
        return None

    if model_name:
        lowered = model_name.lower()
        for cfg in configs:
            if not isinstance(cfg, dict):
                continue
            cfg_name = (cfg.get("model_name") or cfg.get("modelName") or "").lower()
            if cfg_name == lowered and cfg.get("is_enabled", cfg.get("isEnabled", True)):
                return cfg
        # Fall through: model name was supplied but no matching row. Don't
        # blindly return the first row — the caller asked for a specific model.
        return None

    # No model name supplied — return the first enabled TextGeneration model
    # by priority (lower priority value = higher preference).
    def _sort_key(c: dict) -> int:
        return int(c.get("priority", 10) or 10)

    for cfg in sorted(configs, key=_sort_key):
        if not isinstance(cfg, dict):
            continue
        if not cfg.get("is_enabled", cfg.get("isEnabled", True)):
            continue
        mt = cfg.get("model_type") or cfg.get("modelType") or ""
        if isinstance(mt, str) and "TextGeneration" in mt:
            return cfg
        if isinstance(mt, int) and (mt & 1):  # TextGeneration flag
            return cfg
    return None


def resolve_context_window(
    model_config: Optional[dict[str, Any]],
    server_config: Optional[dict[str, Any]],
    llm_cfg: Any,
) -> int:
    """Resolve the effective context window for the selected model+server pair.

    Precedence:
    1. Per-model override (``LlmServerModelConfig.ContextWindowOverride``)
    — authoritative, admin intent.
    2. Server-type-aware fallback:
    * **Ollama**: skip detection (it reports whatever was first loaded,
    often 2048). Go to global config so Ollama reloads the model at
    the desired size.
    * **Fixed-context** (llama-server / vLLM / LM Studio): trust the
    server's ``DetectedContextWindow`` because that reflects the
    launch-time ``--ctx-size``.
    3. Global ``LlmConfiguration.ContextWindowSize``.

    Args:
    model_config: Per-model config dict (from server's ``model_configs``).
    ``None`` = no specific model row; skip step 1.
    server_config: Server dict for detection + server-type inspection.
    llm_cfg: Global ``LlmConfigSchema`` instance.

    Returns:
    Context window in tokens.
    """
    # 1. Per-model override (highest precedence)
    model_override = _get(model_config, "context_window_override")
    if model_override:
        return int(model_override)

    server_type_raw = (_get(server_config, "server_type") or "").strip().lower()
    is_ollama = server_type_raw == "ollama"
    detected = _get(server_config, "detected_context_window")
    global_ctx = int(getattr(llm_cfg, "context_window_size", 0) or 0)

    if is_ollama:
        # Ollama: ignore detection — the daemon reports current runtime,
        # not capability. Go to global so Ollama reloads to our size.
        return global_ctx

    # Fixed-context: trust detected when we have one.
    if detected:
        return int(detected)

    return global_ctx


def _resolve_override(
    model_config: Optional[dict[str, Any]],
    override_key: str,
    global_getter: callable,
    numeric_type: type = int,
):
    """Pull ``override_key`` from the model config; fall back to global.

    Common pattern for every tuning field: read ``model_config[override_key]``;
    if absent (or None / zero for counts), use the global default.
    """
    val = _get(model_config, override_key)
    if val is not None:
        try:
            return numeric_type(val)
        except (ValueError, TypeError):
            pass
    try:
        return numeric_type(global_getter() or 0)
    except (ValueError, TypeError):
        return numeric_type(0)


def resolve(
    model_config: Optional[dict[str, Any]],
    server_config: Optional[dict[str, Any]],
    llm_cfg: Any,
    *,
    operation_type: Optional[str] = None,
    model_override: Optional[str] = None,
) -> PerServerParams:
    """Resolve per-request parameters for the selected model+server.

    Tuning fields (context window, num_predict, max_tokens, temperature,
    top_k, top_p) read from the model config row. Server-level fields
    (timeout) read from the server config. Everything falls back to
    the global ``LlmConfigSchema`` when neither is set.

    Args:
    model_config: The ``LlmServerModelConfig`` dict for the specific
    model being used (from the server's ``model_configs`` list).
    Pass ``None`` for cloud providers or when no specific model
    row is matched.
    server_config: The server dict (from ``LlmConfigSchema.servers``
    or the balancer slot's ``server_config``). Used for the
    detected context window, server type (Ollama check), and
    the server-scoped timeout override.
    llm_cfg: Global ``LlmConfigSchema`` (typically ``get_config().llm``).
    operation_type: Optional op key (e.g. ``"data_extraction"``).
    Selects the per-op timeout default when nothing overrides it.
    model_override: Per-route ``model_id``. If set, it becomes the
    resolved model name regardless of what's in the configs.

    Returns:
    ``PerServerParams`` with every field concrete.
    """
    # Model name: route override > first-enabled model > global ModelName
    model = (
        model_override
        or _get(model_config, "model_name")
        or getattr(llm_cfg, "model_name", "")
        or ""
    )

    # Context window — single source of truth.
    context_window = resolve_context_window(model_config, server_config, llm_cfg)

    # Output tokens (model-scoped)
    num_predict = _resolve_override(
        model_config, "num_predict_override",
        lambda: getattr(llm_cfg, "num_predict", 0), int,
    )
    max_tokens = _resolve_override(
        model_config, "max_tokens_override",
        lambda: getattr(llm_cfg, "max_tokens", 0), int,
    )

    # Sampling (model-scoped)
    temperature = _resolve_override(
        model_config, "temperature_override",
        lambda: getattr(llm_cfg, "temperature", 0.0), float,
    )
    top_k = _resolve_override(
        model_config, "top_k_override",
        lambda: getattr(llm_cfg, "top_k", 0), int,
    )
    top_p = _resolve_override(
        model_config, "top_p_override",
        lambda: getattr(llm_cfg, "top_p", 0.0), float,
    )

    # Timeout (server-scoped): server override > operation-type default > global
    timeout_override = _get(server_config, "timeout_seconds_override")
    if timeout_override:
        timeout_seconds = float(timeout_override)
    else:
        op_field = _OP_TIMEOUT_FIELDS.get((operation_type or "").lower())
        op_value = getattr(llm_cfg, op_field, None) if op_field else None
        if op_value:
            timeout_seconds = float(op_value)
        else:
            timeout_seconds = float(getattr(llm_cfg, "timeout_seconds", 300) or 300)

    return PerServerParams(
        model=model,
        context_window=context_window,
        num_predict=num_predict,
        max_tokens=max_tokens,
        temperature=temperature,
        top_k=top_k,
        top_p=top_p,
        timeout_seconds=timeout_seconds,
    )


__all__ = [
    "PerServerParams",
    "resolve",
    "resolve_context_window",
    "find_model_config",
]
