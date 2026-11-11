"""LlmConfigSchema — model + routing + timeouts + extraction behavior."""
from __future__ import annotations

from typing import Any, Dict, Optional

from pydantic import Field, model_validator

from .helpers import StrictCamelModel, _normalize_route_dict


class LlmConfigSchema(StrictCamelModel):
    """LLM model + routing + timeout + extraction behavior settings."""

    # ── Model identity ──────────────────────────────────────────
    model_name: str
    vision_model_name: str
    vision_enabled: bool
    embedding_model_name: str
    embedding_enabled: bool
    embedding_dimension: int
    embedding_timeout_seconds: int
    embedding_context_size: int = 8192

    # ── Sampling and budget ─────────────────────────────────────
    max_tokens: int
    temperature: float
    context_window_size: int
    num_predict: int
    max_content_tokens: Optional[int] = None
    top_k: int
    top_p: float

    # ── Timeouts (seconds) ──────────────────────────────────────
    timeout_seconds: int
    condition_analysis_timeout_seconds: int
    market_prediction_timeout_seconds: int
    market_context_timeout_seconds: int
    negotiation_strategy_timeout_seconds: int
    authenticity_check_timeout_seconds: int
    natural_language_search_timeout_seconds: int
    data_extraction_timeout_seconds: int
    sailboat_data_extraction_timeout_seconds: int
    enrichment_total_timeout_seconds: int
    boat_research_timeout_seconds: int
    text_generation_timeout_seconds: int
    semantic_recommendations_timeout_seconds: int
    semantic_search_timeout_seconds: int
    semantic_investment_analysis_timeout_seconds: int
    semantic_tracking_timeout_seconds: int

    # ── Feature flags ───────────────────────────────────────────
    is_enabled: bool
    auto_download_models: bool
    enable_cloud_fallback: bool
    enable_cost_tracking: bool

    # ── Server selection strategy ───────────────────────────────
    server_selection_strategy: str

    # ── URL ranking ─────────────────────────────────────────────
    enable_llm_url_ranking: bool
    max_llm_url_ranking_calls_per_run: int
    max_llm_url_ranking_calls_per_domain: int
    llm_url_ranking_batch_size: int

    # ── URL pattern cache thresholds ────────────────────────────
    url_pattern_cache_min_confidence: float
    url_pattern_cache_min_support: int
    url_pattern_staleness_days: int
    enable_url_embedding_fast_path: bool

    # ── Extraction behavior ─────────────────────────────────────
    extraction_max_retries: int
    extraction_retry_delay_seconds: int
    extraction_circuit_breaker_failure_threshold: int
    extraction_circuit_breaker_recovery_seconds: int
    extraction_circuit_breaker_success_threshold: int
    extraction_pattern_cache_ttl_seconds: int
    extraction_pattern_cache_max_entries: int
    extraction_pattern_min_similarity: float
    extraction_base_confidence: float
    sailboat_data_quality_threshold: float
    similarity_fallback_multiplier: float
    """Relaxed-retry multiplier applied to `min_similarity` when a vector
    query returns no results. Replaces the hardcoded `* 0.9` in
    vector_service.py. Must be in (0.0, 1.0]."""

    # ── Provider routing (nullable FKs) ─────────────────────────
    default_provider_id: Optional[int] = None
    text_provider_id: Optional[int] = None
    embedding_provider_id: Optional[int] = None
    vision_provider_id: Optional[int] = None

    embedding_dimensions: Dict[str, int] = Field(default_factory=dict)

    # ── Cached lists populated by the batch endpoint ────────────
    servers: list[dict[str, Any]] = Field(default_factory=list)
    providers: list[dict[str, Any]] = Field(default_factory=list)
    model_type_routes: list[dict[str, Any]] = Field(default_factory=list)

    # ── Derived at validation time ──────────────────────────────
    llm_url: str = ""

    @model_validator(mode="after")
    def _normalize_and_derive(self) -> "LlmConfigSchema":
        """Post-load normalization: fix route dict shape and derive llm_url."""
        normalized_routes: list[dict[str, Any]] = []
        for raw in self.model_type_routes:
            if not isinstance(raw, dict):
                continue
            route = _normalize_route_dict(raw)
            normalized_routes.append(route)
        if normalized_routes != self.model_type_routes:
            self.__dict__["model_type_routes"] = normalized_routes

        for server in self.servers:
            if not isinstance(server, dict):
                continue
            if "is_enabled" not in server and "isEnabled" in server:
                server["is_enabled"] = server["isEnabled"]
            if "server_type" not in server and "serverType" in server:
                server["server_type"] = server["serverType"]
            if "max_concurrent_requests" not in server and "maxConcurrentRequests" in server:
                server["max_concurrent_requests"] = server["maxConcurrentRequests"]
            for camel, snake in (
                ("timeoutSecondsOverride", "timeout_seconds_override"),
                ("detectedContextWindow", "detected_context_window"),
                ("contextWindowSource", "context_window_source"),
                ("apiKey", "api_key"),
                ("managedInstanceId", "managed_instance_id"),
            ):
                if snake not in server and camel in server:
                    server[snake] = server[camel]

            raw_model_configs = server.get("modelConfigs") or server.get("model_configs")
            if isinstance(raw_model_configs, list):
                for mc in raw_model_configs:
                    if not isinstance(mc, dict):
                        continue
                    for camel, snake in (
                        ("modelName", "model_name"),
                        ("modelType", "model_type"),
                        ("isEnabled", "is_enabled"),
                        ("contextWindowOverride", "context_window_override"),
                        ("numPredictOverride", "num_predict_override"),
                        ("maxTokensOverride", "max_tokens_override"),
                        ("temperatureOverride", "temperature_override"),
                        ("topKOverride", "top_k_override"),
                        ("topPOverride", "top_p_override"),
                    ):
                        if snake not in mc and camel in mc:
                            mc[snake] = mc[camel]
                if "model_configs" not in server:
                    server["model_configs"] = raw_model_configs

        if not self.llm_url:
            for server in self.servers:
                if not server.get("isEnabled", server.get("is_enabled", False)):
                    continue
                url = server.get("url", "")
                if url:
                    self.__dict__["llm_url"] = url
                    break

        return self

    def get_server_type_for_url(self, server_url: str) -> str:
        """Look up the serverType for a given server URL from the `servers` list."""
        normalized = server_url.rstrip("/")
        for server in self.servers:
            if server.get("url", "").rstrip("/") == normalized:
                return server.get("serverType", server.get("server_type", "OpenAICompatible"))
        return "OpenAICompatible"

    def replace_routes(self, new_routes: list[dict[str, Any]]) -> None:
        """Atomically replace model_type_routes in place."""
        normalized = [_normalize_route_dict(r) for r in new_routes if isinstance(r, dict)]
        if not normalized and self.model_type_routes:
            return
        self.__dict__["model_type_routes"] = normalized

    def get_route_chain(self, model_type: str) -> list[dict[str, Any]]:
        """Return the route chain for a given model_type name."""
        model_type_lower = model_type.lower()
        return [
            route
            for route in self.model_type_routes
            if str(route.get("model_type", "")).lower() == model_type_lower
            and route.get("is_enabled", True)
        ]

    def get_provider_by_id(self, provider_id: int) -> Optional[dict[str, Any]]:
        """Look up a provider dict by its numeric ID."""
        for provider in self.providers:
            if not isinstance(provider, dict):
                continue
            pid = provider.get("id") or provider.get("Id")
            if pid is not None and int(pid) == provider_id:
                return provider
        return None

    def get_server_urls(self) -> list[str]:
        """Return all enabled server URLs from the ``servers`` list."""
        urls: list[str] = []
        for server in self.servers:
            if not isinstance(server, dict):
                continue
            if not server.get("isEnabled", server.get("is_enabled", False)):
                continue
            url = server.get("url", "")
            if url:
                urls.append(url)
        return urls
