"""Config package — the single loader for every runtime configuration value.

Two things live in this package after Phase 1:

1. **Environment / settings helpers** (`settings.py`, `service_discovery.py`) —
 dotenv loading, Docker URL adjustment, service-discovery probes. These are
 the thin shims around `os.environ` and are NOT loaded from the .NET backend.

2. **ConfigLoader** (`loader.py`, `schema.py`) — the single authority that
 loads every DB-backed configuration type in one parallel batch from the
.NET backend's `/api/config/bootstrap/python` endpoint, validates it
 against strict Pydantic schemas, and exposes the result via `get_config()`.

**The old pattern is gone**: the 11 `integrations/*_config_provider.py` files,
the flat `Config` key-value store in `core.py`, and the `provider_registry.py`
cache-invalidation glue are all deleted. There is one import path for
DB-backed configuration: ``from config import get_config``.

Usage::

 from config import get_config

 cfg = get_config() # BootstrapPayload
 model = cfg.llm.model_name
 max_delay = cfg.anti_bot.rate_limit_max_delay_ms
 timeout = cfg.resilience.timeout_seconds
"""

from config.settings import (
    DEFAULT_CONFIG,
    TEST_MODE_CONFIG,
    ConfigurationError,
    adjust_url_for_docker,
    apply_redis_password_from_env,
    is_running_in_docker,
    safe_load_dotenv,
)

from config.service_discovery import ServiceAvailability

# The legacy flat-dict Config class and its singleton. Kept alive for the ~40
# call sites that use `config.get('LLM_URL')`-style env-var access. The legacy
# `Config` class now sources all DB-backed values from the new ConfigLoader
# via the thin adapter in `database_config.py` — it is NOT a parallel
# implementation, it is a cached flat projection of the typed snapshot.
from config.core import Config, config

from config.health_status import HealthStatusValues, health_status
from config.loader import (
    ConfigLoader,
    ConfigLoaderError,
    ConfigNotLoadedError,
    get_config,
    get_config_loader,
)
from config.schema import (
    AntiBotConfigSchema,
    BootstrapPayload,
    CleaningRuleSchema,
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
    PromptTemplateSchema,
    ProxyProviderConfigSchema,
    QualityThresholdsConfigSchema,
    ResilienceConfigSchema,
    ScraperServiceConfigSchema,
    ScrapingBehaviorConfigSchema,
    ServiceUrlConfigSchema,
    SiteProfileSchema,
    SystemSettingsConfigSchema,
    TruncationPolicySchema,
)

__all__ = [
    # Environment / helpers
    "DEFAULT_CONFIG",
    "TEST_MODE_CONFIG",
    "ConfigurationError",
    "adjust_url_for_docker",
    "apply_redis_password_from_env",
    "is_running_in_docker",
    "safe_load_dotenv",
    "ServiceAvailability",
    # Legacy Config singleton (flat-dict access, backed by the new ConfigLoader)
    "Config",
    "config",
    # The ConfigLoader — the new typed accessor
    "ConfigLoader",
    "ConfigLoaderError",
    "ConfigNotLoadedError",
    "get_config",
    "get_config_loader",
    # HealthStatus string constants (rebound from the bootstrap enums section)
    "HealthStatusValues",
    "health_status",
    # Schemas
    "BootstrapPayload",
    "LlmConfigSchema",
    "AntiBotConfigSchema",
    "ResilienceConfigSchema",
    "QualityThresholdsConfigSchema",
    "ImageProcessingConfigSchema",
    "ScrapingBehaviorConfigSchema",
    "ScraperServiceConfigSchema",
    "ServiceUrlConfigSchema",
    "ProxyProviderConfigSchema",
    "SystemSettingsConfigSchema",
    "EnumConfigSchema",
    "LoadBalancingStrategy",
    # Extraction pipeline schemas
    "ExtractionSetSchema",
    "ContentTypeSchema",
    "TruncationPolicySchema",
    "PromptTemplateSchema",
    "ExtractionTemplateSchema",
    "FieldSchemaSchema",
    "EnumMappingGroupSchema",
    "EnumMappingSchema",
    "CleaningRuleSchema",
    "SiteProfileSchema",
]
