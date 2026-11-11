"""Pydantic config schemas, split by domain.

The original :mod:`config.schema` module re-exports every name from this
sub-package so ``from scraper_service.config.schema import X`` (or
``from config.schema import X``) keeps working unchanged.
"""
from .helpers import (
    LoadBalancingStrategy,
    StrictCamelModel,
    _ROUTE_KEY_MAP,
    _normalize_route_dict,
)
from .llm import LlmConfigSchema
from .anti_bot import AntiBotConfigSchema
from .infra import (
    ConfigPollingConfigSchema,
    EnumConfigSchema,
    ImageProcessingConfigSchema,
    ProxyProviderConfigSchema,
    QdrantConfigSchema,
    ResilienceConfigSchema,
    ScraperServiceConfigSchema,
    ScrapingBehaviorConfigSchema,
    ServiceUrlConfigSchema,
    StartupRetryConfigSchema,
    SystemSettingsConfigSchema,
)
from .quality_tools import (
    QualityThresholdsConfigSchema,
    ToolCallingConfigSchema,
)
from .extraction import (
    CleaningRuleSchema,
    ContentTypeSchema,
    EnumMappingGroupSchema,
    EnumMappingSchema,
    ExtractionSetSchema,
    ExtractionTemplateSchema,
    FieldSchemaSchema,
    PromptTemplateSchema,
    SiteProfileSchema,
    TruncationPolicySchema,
)
from .bootstrap import BootstrapPayload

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
