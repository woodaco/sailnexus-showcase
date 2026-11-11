"""Pydantic schemas for every LLM / scraper configuration type — re-export shim.

The implementation lives in :mod:`config.schema_pkg`, split by domain:

- ``helpers``   : ``StrictCamelModel`` base, ``LoadBalancingStrategy``,
                  route-dict normalization helpers
- ``llm``       : ``LlmConfigSchema`` (the big one)
- ``anti_bot``  : ``AntiBotConfigSchema``
- ``infra``     : startup retry, resilience, polling, image processing,
                  scraping behavior, scraper service, service URLs, Qdrant,
                  proxy providers, system settings, enums
- ``quality_tools`` : ``QualityThresholdsConfigSchema``, ``ToolCallingConfigSchema``
- ``extraction``: DB-driven extraction pipeline schemas
- ``bootstrap`` : ``BootstrapPayload`` — the single top-level payload

Every field is strictly typed. There are no silent defaults — a field
without a default raises ``ValidationError`` if it's missing or has the
wrong type in the backend payload. Fields that are genuinely optional on
the .NET side use ``Optional[T]`` and MUST be nullable in the corresponding
.NET DTO.
"""
from __future__ import annotations

from config.schema_pkg import (
    AntiBotConfigSchema,
    BootstrapPayload,
    CleaningRuleSchema,
    ConfigPollingConfigSchema,
    ContentTypeSchema,
    EnumConfigSchema,
    EnumMappingGroupSchema,
    EnumMappingSchema,
    ExtractionSetSchema,
    ExtractionTemplateSchema,
    FieldSchemaSchema,
    ImageProcessingConfigSchema,
    LlmConfigSchema,
    LoadBalancingStrategy,
    ProxyProviderConfigSchema,
    PromptTemplateSchema,
    QdrantConfigSchema,
    QualityThresholdsConfigSchema,
    ResilienceConfigSchema,
    ScraperServiceConfigSchema,
    ScrapingBehaviorConfigSchema,
    ServiceUrlConfigSchema,
    SiteProfileSchema,
    StartupRetryConfigSchema,
    StrictCamelModel,
    SystemSettingsConfigSchema,
    ToolCallingConfigSchema,
    TruncationPolicySchema,
    _ROUTE_KEY_MAP,
    _normalize_route_dict,
)

__all__ = [
    "AntiBotConfigSchema",
    "BootstrapPayload",
    "CleaningRuleSchema",
    "ConfigPollingConfigSchema",
    "ContentTypeSchema",
    "EnumConfigSchema",
    "EnumMappingGroupSchema",
    "EnumMappingSchema",
    "ExtractionSetSchema",
    "ExtractionTemplateSchema",
    "FieldSchemaSchema",
    "ImageProcessingConfigSchema",
    "LlmConfigSchema",
    "LoadBalancingStrategy",
    "ProxyProviderConfigSchema",
    "PromptTemplateSchema",
    "QdrantConfigSchema",
    "QualityThresholdsConfigSchema",
    "ResilienceConfigSchema",
    "ScraperServiceConfigSchema",
    "ScrapingBehaviorConfigSchema",
    "ServiceUrlConfigSchema",
    "SiteProfileSchema",
    "StartupRetryConfigSchema",
    "StrictCamelModel",
    "SystemSettingsConfigSchema",
    "ToolCallingConfigSchema",
    "TruncationPolicySchema",
    "_ROUTE_KEY_MAP",
    "_normalize_route_dict",
]
