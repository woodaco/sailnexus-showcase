"""Top-level BootstrapPayload — every config section in one immutable snapshot."""
from __future__ import annotations

from pydantic import Field

from .anti_bot import AntiBotConfigSchema
from .extraction import ExtractionSetSchema
from .helpers import StrictCamelModel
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
from .llm import LlmConfigSchema
from .quality_tools import QualityThresholdsConfigSchema, ToolCallingConfigSchema


class BootstrapPayload(StrictCamelModel):
    """The full configuration snapshot returned by /api/config/bootstrap/python.

    Every field is required. The .NET ``PythonBootstrapController`` populates
    each section from its respective manager in parallel and returns the
    aggregate as JSON. Python validates the whole thing in one Pydantic pass
    and stores the frozen result in ``ConfigLoader._snapshot``.

    Call sites read fields through the ``get_config()`` accessor.
    """

    # Non-data metadata fields.
    schema_version: str
    generated_at: str

    # Config sections.
    llm: LlmConfigSchema
    anti_bot: AntiBotConfigSchema
    startup_retry: StartupRetryConfigSchema
    resilience: ResilienceConfigSchema
    quality_thresholds: QualityThresholdsConfigSchema
    image_processing: ImageProcessingConfigSchema
    scraping_behavior: ScrapingBehaviorConfigSchema
    scraper_service: ScraperServiceConfigSchema
    service_urls: ServiceUrlConfigSchema
    qdrant: QdrantConfigSchema
    config_polling: ConfigPollingConfigSchema
    system_settings: SystemSettingsConfigSchema
    enums: EnumConfigSchema
    proxy_providers: list[ProxyProviderConfigSchema] = Field(default_factory=list)

    # Extraction pipeline (Phase 2).
    extraction: ExtractionSetSchema = Field(default_factory=ExtractionSetSchema)

    # Tool calling limits (Phase 3b).
    tool_calling: ToolCallingConfigSchema
