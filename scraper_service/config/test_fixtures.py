"""Single source of truth for PYTHON_TEST_MODE configuration fixtures.

Before Phase 1, every config provider had its own ``_apply_test_mode_defaults``
or ``_get_test_mode_config`` function, and the 11 sets of test-mode values
drifted from each other and from the .NET ``LlmDefaults.cs`` constants. This
module consolidates all 11 sets into one factory function that returns a
complete :class:`BootstrapPayload` — the same shape the backend would return
if it were running.

The values here are chosen to be:

1. **Internally consistent** — every schema's invariants (e.g., the token
 budget equation, rate-limit delay ordering) pass validation.
2. **Close to the .NET defaults** — they mirror ``LlmDefaults.cs`` and the
 other constants files where possible so integration tests that cross the
 Python/.NET boundary see matching values.
3. **Safe to run offline** — no external dependencies. Vision/embedding/cloud
 features are disabled where appropriate to avoid test mode accidentally
 hitting the internet.

If you add a new field to a schema, update this file in the same commit.
The schema's ``frozen=True`` and strict validation will fail loud if you
miss a field.
"""

from __future__ import annotations

from decimal import Decimal
from datetime import datetime, timezone

from config.schema import (
    AntiBotConfigSchema,
    BootstrapPayload,
    ConfigPollingConfigSchema,
    EnumConfigSchema,
    ImageProcessingConfigSchema,
    LlmConfigSchema,
    LoadBalancingStrategy,
    ProxyProviderConfigSchema,
    QdrantConfigSchema,
    QualityThresholdsConfigSchema,
    ResilienceConfigSchema,
    ScraperServiceConfigSchema,
    ScrapingBehaviorConfigSchema,
    ServiceUrlConfigSchema,
    StartupRetryConfigSchema,
    SystemSettingsConfigSchema,
    ToolCallingConfigSchema,
)


# Individual section fixtures


def _llm_fixture() -> LlmConfigSchema:
    """Test-mode LLM config.

    Mirrors Constants/LlmDefaults.cs post-Phase-0: NumPredict=8192,
    MaxContentTokens=None (derived at runtime by TokenBudget).
    """
    return LlmConfigSchema(
        # Model identity
        model_name="gpt-oss-20b-Q4_K_M",
        vision_model_name="gpt-oss-20b-Q4_K_M",
        vision_enabled=False,  # test mode doesn't hit external services
        embedding_model_name="nomic-embed-text",
        embedding_enabled=False,  # test mode doesn't hit external services
        embedding_dimension=768,
        embedding_timeout_seconds=120,
        # Sampling and budget
        max_tokens=32768,
        temperature=0.0,
        context_window_size=65536,
        num_predict=8192,
        max_content_tokens=None,  # derived
        top_k=10,
        top_p=0.9,
        # Timeouts
        timeout_seconds=600,
        condition_analysis_timeout_seconds=300,
        market_prediction_timeout_seconds=300,
        market_context_timeout_seconds=45,
        negotiation_strategy_timeout_seconds=300,
        authenticity_check_timeout_seconds=300,
        natural_language_search_timeout_seconds=300,
        data_extraction_timeout_seconds=900,
        sailboat_data_extraction_timeout_seconds=900,
        enrichment_total_timeout_seconds=900,
        boat_research_timeout_seconds=600,
        text_generation_timeout_seconds=300,
        semantic_recommendations_timeout_seconds=300,
        semantic_search_timeout_seconds=300,
        semantic_investment_analysis_timeout_seconds=300,
        semantic_tracking_timeout_seconds=30,
        # Feature flags
        is_enabled=False,  # test mode: LLM calls return mocked values
        auto_download_models=False,
        enable_cloud_fallback=False,
        enable_cost_tracking=False,
        # Server selection
        server_selection_strategy="PriorityFailover",
        # URL ranking
        enable_llm_url_ranking=False,  # test mode: deterministic discovery
        max_llm_url_ranking_calls_per_run=20,
        max_llm_url_ranking_calls_per_domain=10,
        llm_url_ranking_batch_size=25,
        # URL pattern cache
        url_pattern_cache_min_confidence=0.8,
        url_pattern_cache_min_support=5,
        url_pattern_staleness_days=30,
        enable_url_embedding_fast_path=False,
        # Extraction behavior
        extraction_max_retries=2,
        extraction_retry_delay_seconds=1,
        extraction_circuit_breaker_failure_threshold=10,
        extraction_circuit_breaker_recovery_seconds=30,
        extraction_circuit_breaker_success_threshold=2,
        extraction_pattern_cache_ttl_seconds=3600,
        extraction_pattern_cache_max_entries=500,
        extraction_pattern_min_similarity=0.75,
        extraction_base_confidence=0.7,
        sailboat_data_quality_threshold=0.5,
        similarity_fallback_multiplier=0.9,
        # Provider FKs
        default_provider_id=None,
        text_provider_id=None,
        embedding_provider_id=None,
        vision_provider_id=None,
        # Cached lists
        servers=[],
        providers=[],
        model_type_routes=[],
        llm_url="",
    )


def _anti_bot_fixture() -> AntiBotConfigSchema:
    """Test-mode anti-bot config.

    Rate limits are kept near production defaults so tests exercise the same
    code paths, but session pool caps are lowered to avoid resource exhaustion
    in parallel test runs.
    """
    return AntiBotConfigSchema(
        default_fetch_strategy="Auto",
        enable_session_warmup=True,
        warmup_timeout_ms=10000,
        session_ttl_seconds=1500,
        max_sessions_per_domain=3,
        rate_limit_min_delay_ms=1500,
        rate_limit_max_delay_ms=4000,
        rate_limit_max_concurrent_per_domain=2,
        circuit_breaker_open_seconds=60,
        circuit_breaker_bot_detection_open_seconds=300,
        circuit_breaker_geo_block_open_seconds=0,
        circuit_breaker_cloudflare_open_seconds=120,
        circuit_breaker_rate_limit_open_seconds=180,
        strategy_learner_ttl_seconds=3600,
        fetch_timeout_base_ms=60000,
        fetch_timeout_cap_ms=120000,
        fetch_http_buffer_ms=30000,
        direct_http_connect_timeout_ms=15000,
        flare_solverr_create_session_timeout_ms=30000,
        flare_solverr_destroy_session_timeout_ms=15000,
        flare_solverr_list_sessions_timeout_ms=10000,
        flare_solverr_health_check_timeout_ms=5000,
        session_cleanup_interval_seconds=60,
        circuit_breaker_generic_failure_threshold=5,
        circuit_breaker_cloudflare_failure_threshold=5,
        circuit_breaker_bot_detection_failure_threshold=3,
        circuit_breaker_geo_block_failure_threshold=2,
        circuit_breaker_rate_limit_failure_threshold=2,
        domain_timeout_multipliers={},
        protected_domains={},
        domain_proxy_requirements={},
        current_chrome_ua_windows=(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/131.0.0.0 Safari/537.36"
        ),
        current_chrome_ua_mac=(
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/131.0.0.0 Safari/537.36"
        ),
        current_firefox_ua_windows=(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:133.0) "
            "Gecko/20100101 Firefox/133.0"
        ),
    )


def _resilience_fixture() -> ResilienceConfigSchema:
    """Test-mode resilience config. Retry counts and timeouts are tight so
    tests fail fast if a mocked dependency isn't wired correctly."""
    return ResilienceConfigSchema(
        max_retries=3,
        base_delay_seconds=1,
        max_delay_seconds=30,
        timeout_seconds=60,
        circuit_breaker_failure_threshold=5,
        circuit_breaker_duration_seconds=30,
        enable_circuit_breaker=True,
        bulkhead_max_parallelization=10,
        bulkhead_max_queuing_actions=50,
        python_scraper_max_retries=3,
        python_scraper_base_delay=1,
        python_scraper_max_delay=30,
        python_scraper_timeout=120,
        python_scraper_cb_duration=30,
    )


def _quality_thresholds_fixture() -> QualityThresholdsConfigSchema:
    """Test-mode quality thresholds. Non-zero floors so the quality gate
    actually gates — the old silent-default bug set everything to 0.0
    which accepted anything."""
    return QualityThresholdsConfigSchema(
        sailboat_quality_threshold=50.0,
        general_quality_threshold=70.0,
        boat_listing_threshold=60.0,
        yacht_listing_threshold=65.0,
        min_confidence_score=0.5,
        confidence_validity_threshold=0.7,
        success_rate_threshold=0.8,
        field_success_rate_threshold=0.7,
        extraction_auto_approval_threshold=0.9,
        extraction_review_threshold=0.7,
        extraction_rejection_threshold=0.3,
        minimum_year=1950,
        maximum_year=2030,
        min_price=Decimal("1000.00"),
        max_price=Decimal("10000000.00"),
        min_length=Decimal("10.0"),
        max_length=Decimal("500.0"),
        required_fields="title,price,year",
    )


def _image_processing_fixture() -> ImageProcessingConfigSchema:
    """Test-mode image processing config. Storage is local, concurrency is
    low, URL validation is disabled so tests don't hit the network."""
    return ImageProcessingConfigSchema(
        storage_type="Local",
        local_image_path="/tmp/sailnexus-test-images",
        local_image_url="http://localhost:8001/images",
        processed_image_path="/tmp/sailnexus-test-images/processed",
        processed_image_url="http://localhost:8001/images/processed",
        max_concurrent_uploads=2,
        max_image_size_bytes=10_485_760,
        max_concurrent_processing=2,
        image_quality=85,
        output_format="webp",
        watermark_text="",
        enable_auto_processing=False,
        background_processing_interval=60,
        background_batch_size=10,
        max_concurrent_downloads=2,
        image_download_timeout=30,
        image_download_retry_attempts=2,
        vision_analysis_model="gpt-oss-20b-Q4_K_M",
        max_concurrent_vision_analysis=1,
        vision_analysis_timeout=120,
        auto_set_primary_image=True,
        auto_reorder_images=True,
        min_quality_score=50,
        enable_url_validation=False,
        url_validation_timeout=4,
        max_concurrent_validation=5,
        allow_download_on_validation_timeout=True,
    )


def _scraping_behavior_fixture() -> ScrapingBehaviorConfigSchema:
    """Test-mode scraping behavior. Short timeouts so tests don't block."""
    return ScrapingBehaviorConfigSchema(
        default_page_timeout_ms=30000,
        boat_data_page_timeout_ms=45000,
        discovery_page_timeout_ms=30000,
        listing_page_timeout_ms=30000,
        short_page_timeout_ms=15000,
        min_request_delay_ms=100,
        max_request_delay_ms=300,
        page_navigation_delay_ms=500,
        short_delay_ms=100,
        discovery_delay_ms=200,
        template_max_pages=10,
        template_min_delay_ms=500,
        template_max_delay_ms=1500,
        session_rotation_interval=25,
        default_requests_per_minute=60,
        default_items_per_minute=60,
        default_scrape_time_seconds=30,
        min_valid_year=1950,
        max_valid_length=200,
        quality_flag_missing_field_count=5,
        quality_flag_min_score=70,
        max_concurrent_image_downloads=2,
        max_image_size_bytes=10_485_760,
    )


def _scraper_service_fixture() -> ScraperServiceConfigSchema:
    """Test-mode scraper service config."""
    return ScraperServiceConfigSchema(
        python_service_url="http://localhost:8001",
        python_service_port=8001,
        delay_between_requests=100,
        request_timeout=30,
        retry_attempts=2,
        max_pages_per_scraper=10,
        max_depth=2,
        max_listings_to_process=100,
        score_threshold=0.5,
        relevance_threshold=0.5,
        simulate_user=True,
        headless=True,
        respect_robots_txt=True,
        enable_session_persistence=False,
        user_agent="SailNexus-Test/1.0",
        enable_proxies=False,
        proxy_provider="",
        proxy_endpoint="",
        stream_compression_threshold_bytes=32_768,
    )


def _service_url_fixture() -> ServiceUrlConfigSchema:
    """Test-mode service URLs. All external services point to localhost
    but are marked disabled so no connection attempts are made."""
    return ServiceUrlConfigSchema(
        qdrant_url="http://localhost:6333",
        qdrant_enabled=False,
        flaresolverr_url="http://localhost:8191",
        flaresolverr_enabled=False,
        redis_url="redis://localhost:6379",
        redis_enabled=False,
        backend_url="http://localhost:7107",
        connection_timeout_seconds=5,
        read_timeout_seconds=10,
    )


def _proxy_providers_fixture() -> list[ProxyProviderConfigSchema]:
    """Test-mode proxy providers: empty list. No external proxies in tests."""
    return []


def _system_settings_fixture() -> SystemSettingsConfigSchema:
    """Test-mode system settings."""
    return SystemSettingsConfigSchema(
        id=1,
        application_name="SailNexus-Test",
        environment="Test",
        timezone="UTC",
        max_concurrent_scrapers=2,
        default_timeout=30,
        retry_attempts=2,
        enable_logging=True,
        log_level="Information",
        load_balancing_strategy=LoadBalancingStrategy.ROUND_ROBIN,
        min_delay_between_scrapers_seconds=1,
    )


def _enums_fixture() -> EnumConfigSchema:
    """Test-mode enum metadata.

    The enum values must match the C# enum definitions in the .NET backend
    or integration tests that cross the boundary will misread values. These
    values mirror the enums exposed by `/api/enummetadata/python`.
    """
    return EnumConfigSchema(
        enums={
            "HealthStatus": {
                "Unknown": 0,
                "Healthy": 1,
                "Degraded": 2,
                "Unhealthy": 3,
                "Disabled": 4,
            },
            "ExtractionStatus": {
                "Pending": 0,
                "InProgress": 1,
                "Completed": 2,
                "Failed": 3,
                "PartiallyCompleted": 4,
            },
            "ProxyStatus": {
                "Unknown": 0,
                "Healthy": 1,
                "Degraded": 2,
                "Unhealthy": 3,
            },
            "LoadBalancingStrategy": {
                "RoundRobin": 0,
                "WeightedRoundRobin": 1,
                "LeastConnections": 2,
                "ResourceBased": 3,
                "Performance": 4,
            },
            "ContentType": {
                "Unknown": 0,
                "SailboatListing": 1,
                "BoatListing": 2,
                "YachtListing": 3,
                "General": 4,
            },
            "LlmServerSelectionStrategy": {
                "PriorityFailover": 0,
                "RoundRobin": 1,
                "LeastBusy": 2,
                "Random": 3,
            },
        }
    )


# Full payload factory


def _startup_retry_fixture() -> StartupRetryConfigSchema:
    """Test-mode boot-retry policy. Matches the .NET defaults seeded by
    `ConfigurationManager.GetStartupRetryConfigurationAsync`."""
    return StartupRetryConfigSchema(
        max_retries=3,
        retry_delay_seconds=2.0,
    )


def _qdrant_fixture() -> QdrantConfigSchema:
    """Test-mode Qdrant circuit-breaker + operation-timeout. Matches the
    .NET defaults seeded by `ConfigurationManager.GetQdrantConfigurationAsync`."""
    return QdrantConfigSchema(
        failure_threshold=5,
        recovery_timeout=60.0,
        operation_timeout=30.0,
    )


def _config_polling_fixture() -> ConfigPollingConfigSchema:
    """Test-mode config-polling HTTP timeout. Matches the .NET default
    seeded by `ConfigurationManager.GetConfigPollingConfigurationAsync`."""
    return ConfigPollingConfigSchema(
        http_timeout_seconds=5.0,
    )


def _tool_calling_fixture() -> ToolCallingConfigSchema:
    """Test-mode tool calling config — matches Constants/LlmDefaults.cs seed values."""
    return ToolCallingConfigSchema(
        is_enabled=True,
        max_iterations=5,
        max_tool_calls_per_iteration=5,
        max_tool_result_length=8000,
        vision_max_tokens=1024,
        tool_timeout_seconds=30,
        rate_limit_delay_ms=1000,
        max_results_per_tool=5,
    )


def build_test_mode_payload() -> BootstrapPayload:
    """Build a complete, internally consistent test-mode :class:`BootstrapPayload`.

    Every field on every schema is populated. Pydantic validation runs at
    construction time, so if this function is ever out of sync with the
    schemas (e.g. a field was added) the test suite dies immediately with
    a clear ``ValidationError`` pointing at the missing field.
    """
    now_iso = datetime.now(timezone.utc).isoformat()
    return BootstrapPayload(
        schema_version="1",
        generated_at=now_iso,
        llm=_llm_fixture(),
        anti_bot=_anti_bot_fixture(),
        startup_retry=_startup_retry_fixture(),
        resilience=_resilience_fixture(),
        quality_thresholds=_quality_thresholds_fixture(),
        image_processing=_image_processing_fixture(),
        scraping_behavior=_scraping_behavior_fixture(),
        scraper_service=_scraper_service_fixture(),
        service_urls=_service_url_fixture(),
        qdrant=_qdrant_fixture(),
        config_polling=_config_polling_fixture(),
        system_settings=_system_settings_fixture(),
        enums=_enums_fixture(),
        proxy_providers=_proxy_providers_fixture(),
        tool_calling=_tool_calling_fixture(),
    )
