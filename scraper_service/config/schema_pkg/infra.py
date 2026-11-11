"""Infrastructure / runtime config schemas (resilience, polling, qdrant, scraping, system, proxy, enums)."""
from __future__ import annotations


from pydantic import Field, model_validator

from .helpers import StrictCamelModel


# ── Startup retry ──────────────────────────────────────────────


class StartupRetryConfigSchema(StrictCamelModel):
    """Retry configuration for service initialization (vector service, LLM transport)."""

    max_retries: int
    retry_delay_seconds: float


# ── Resilience ─────────────────────────────────────────────────


class ResilienceConfigSchema(StrictCamelModel):
    """Retry / circuit-breaker / bulkhead policies for outbound HTTP calls."""

    max_retries: int
    base_delay_seconds: int
    max_delay_seconds: int
    timeout_seconds: int
    circuit_breaker_failure_threshold: int
    circuit_breaker_duration_seconds: int
    enable_circuit_breaker: bool
    bulkhead_max_parallelization: int
    bulkhead_max_queuing_actions: int

    python_scraper_max_retries: int
    python_scraper_base_delay: int
    python_scraper_max_delay: int
    python_scraper_timeout: int
    python_scraper_cb_duration: int

    @model_validator(mode="after")
    def _validate_invariants(self) -> "ResilienceConfigSchema":
        if self.max_retries < 0:
            raise ValueError(f"max_retries must be >= 0, got {self.max_retries}")
        if self.timeout_seconds <= 0:
            raise ValueError(
                f"timeout_seconds must be > 0, got {self.timeout_seconds}"
            )
        if self.python_scraper_timeout <= 0:
            raise ValueError(
                f"python_scraper_timeout must be > 0, got {self.python_scraper_timeout}"
            )
        return self


# ── Config polling ─────────────────────────────────────────────


class ConfigPollingConfigSchema(StrictCamelModel):
    """Configuration polling service settings."""

    http_timeout_seconds: float


# ── Image processing ───────────────────────────────────────────


class ImageProcessingConfigSchema(StrictCamelModel):
    """Image download / processing / storage / validation settings."""

    storage_type: str
    local_image_path: str
    local_image_url: str
    processed_image_path: str
    processed_image_url: str

    max_concurrent_uploads: int
    max_image_size_bytes: int
    max_concurrent_processing: int
    image_quality: int
    output_format: str
    watermark_text: str

    enable_auto_processing: bool
    background_processing_interval: int
    background_batch_size: int

    max_concurrent_downloads: int
    image_download_timeout: int
    image_download_retry_attempts: int

    vision_analysis_model: str
    max_concurrent_vision_analysis: int
    vision_analysis_timeout: int

    auto_set_primary_image: bool
    auto_reorder_images: bool
    min_quality_score: int

    enable_url_validation: bool
    url_validation_timeout: int
    max_concurrent_validation: int
    allow_download_on_validation_timeout: bool


# ── Scraping behavior ──────────────────────────────────────────


class ScrapingBehaviorConfigSchema(StrictCamelModel):
    """Per-page timeouts, delays, rate limits, validation ranges, QA flags."""

    default_page_timeout_ms: int
    boat_data_page_timeout_ms: int
    discovery_page_timeout_ms: int
    listing_page_timeout_ms: int
    short_page_timeout_ms: int

    min_request_delay_ms: int
    max_request_delay_ms: int
    page_navigation_delay_ms: int
    short_delay_ms: int
    discovery_delay_ms: int

    template_max_pages: int
    template_min_delay_ms: int
    template_max_delay_ms: int

    session_rotation_interval: int
    default_requests_per_minute: int
    default_items_per_minute: int
    default_scrape_time_seconds: int

    min_valid_year: int
    max_valid_length: int
    quality_flag_missing_field_count: int
    quality_flag_min_score: int

    max_concurrent_image_downloads: int
    max_image_size_bytes: int


# ── Scraper service ────────────────────────────────────────────


class ScraperServiceConfigSchema(StrictCamelModel):
    """Scraper service-level configuration (ports, timeouts, crawl limits)."""

    python_service_url: str
    python_service_port: int

    delay_between_requests: int
    request_timeout: int
    retry_attempts: int

    max_pages_per_scraper: int
    max_depth: int
    max_listings_to_process: int

    score_threshold: float
    relevance_threshold: float

    simulate_user: bool
    headless: bool
    respect_robots_txt: bool
    enable_session_persistence: bool

    user_agent: str

    enable_proxies: bool
    proxy_provider: str
    proxy_endpoint: str

    # W4-19: gzip compression threshold for the Redis stream publisher.
    # Bootstrapped from the .NET-side ScraperServiceConfiguration so this
    # value is operator-tunable from the admin UI; defaults to 32 KiB.
    stream_compression_threshold_bytes: int


# ── Service URLs ───────────────────────────────────────────────


class ServiceUrlConfigSchema(StrictCamelModel):
    """URLs and enabled flags for external services (Qdrant, Redis, FlareSolverr)."""

    qdrant_url: str
    qdrant_enabled: bool

    flaresolverr_url: str
    flaresolverr_enabled: bool

    redis_url: str
    redis_enabled: bool

    backend_url: str

    connection_timeout_seconds: int
    read_timeout_seconds: int


# ── Qdrant ─────────────────────────────────────────────────────


class QdrantConfigSchema(StrictCamelModel):
    """Qdrant circuit breaker and operation timeout settings."""

    failure_threshold: int
    recovery_timeout: float
    operation_timeout: float


# ── Proxy provider ─────────────────────────────────────────────


class ProxyProviderConfigSchema(StrictCamelModel):
    """Per-row proxy provider configuration."""

    id: int
    provider_type: str
    name: str
    is_enabled: bool

    username: str = ""
    password: str = ""
    api_key: str = ""

    proxy_host: str
    proxy_port: int
    protocol: str
    country: str = ""

    session_type: str
    session_duration_minutes: int
    proxy_url: str = ""

    max_requests_per_minute: int
    max_concurrent_connections: int
    connection_timeout_seconds: int


# ── System settings ────────────────────────────────────────────


class SystemSettingsConfigSchema(StrictCamelModel):
    """Global system-level settings (app name, environment, load balancing)."""

    id: int
    application_name: str
    environment: str
    timezone: str
    max_concurrent_scrapers: int
    default_timeout: int
    retry_attempts: int
    enable_logging: bool
    log_level: str
    load_balancing_strategy: str
    min_delay_between_scrapers_seconds: int


# ── Enums ──────────────────────────────────────────────────────


class EnumConfigSchema(StrictCamelModel):
    """C# enum definitions surfaced to Python."""

    enums: dict[str, dict[str, int]] = Field(default_factory=dict)

    def get(self, enum_name: str, value_name: str, default: int = 0) -> int:
        """Look up an enum value by name. Returns `default` if not found."""
        return self.enums.get(enum_name, {}).get(value_name, default)
