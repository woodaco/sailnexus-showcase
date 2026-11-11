"""Flat-dict adapter over the ConfigLoader.

**Phase 1 refactor note:** this module used to call 11 different
``integrations/*_config_provider.py`` files to populate the legacy
``Config._db_config`` flat dictionary. Those 11 providers have been replaced
by a single :class:`config.loader.ConfigLoader` that fetches the entire
configuration in one batch call from ``/api/config/bootstrap/python`` and
validates it against strict Pydantic schemas (:class:`BootstrapPayload`).

This module remains as a thin adapter: it calls the new loader, then copies
the validated fields from the typed snapshot into the flat ``db_config`` dict
so the ~40 callers that use ``config.get('LLM_URL')`` style access continue to
work unchanged. Those callers will be migrated to ``get_config().llm.llm_url``
style in a later phase.

This is NOT a parallel implementation — there is exactly one source of config
data (``ConfigLoader``). The flat dict is a cached projection of the typed
snapshot, not a second source of truth.
"""

from __future__ import annotations

import logging
from typing import Any, Dict

from config.loader import get_config_loader
from config.settings import (
    adjust_url_for_docker,
    apply_redis_password_from_env,
    is_running_in_docker,
)

logger = logging.getLogger(__name__)


async def load_all_from_database(db_config: Dict[str, Any], max_retries: int = 60) -> None:
    """Load ALL configuration from the database via the single ``ConfigLoader``.

    Populates *db_config* in-place with the same flat uppercase keys the legacy
    Config class and its ~40 callers expect.

    Args:
    db_config: The mutable dictionary to populate.
    max_retries: How many times the loader retries before giving up.

    Raises:
    ConfigLoaderError: If the bootstrap fetch or Pydantic validation fails.
    """
    if is_running_in_docker():
        logger.info(
            "Detected Docker environment - will adjust localhost URLs to Docker network names"
        )

    loader = get_config_loader()
    snapshot = await loader.startup_load(max_retries=max_retries)

    # Flatten the typed snapshot into the dict shape the legacy Config class
    # expects. This is mechanical — every assignment below has a 1:1 mapping
    # to a field on the corresponding BootstrapPayload section.
    _populate_llm(db_config, snapshot.llm)
    _populate_service_urls(db_config, snapshot.service_urls)
    _populate_scraper_service(db_config, snapshot.scraper_service)
    _populate_resilience(db_config, snapshot.resilience)
    _populate_quality_thresholds(db_config, snapshot.quality_thresholds)
    _populate_image_processing(db_config, snapshot.image_processing)
    _populate_scraping_behavior(db_config, snapshot.scraping_behavior)
    _populate_system_settings(db_config, snapshot.system_settings)

    logger.info(
        "Configuration loaded from bootstrap: "
        "LLM=%s, qdrant=%s, max_concurrent_scrapers=%s, anti_bot_strategy=%s",
        snapshot.llm.model_name,
        snapshot.service_urls.qdrant_url,
        snapshot.system_settings.max_concurrent_scrapers,
        snapshot.anti_bot.default_fetch_strategy,
    )


# Per-section flatteners


def _populate_llm(db_config: Dict[str, Any], llm: Any) -> None:
    """Copy every LLM field from the typed schema into the flat dict."""
    llm_url = adjust_url_for_docker(llm.llm_url, "llm")
    db_config["LLM_URL"] = llm_url
    db_config["LLM_MODEL"] = llm.model_name
    db_config["LLM_MAX_TOKENS"] = str(llm.max_tokens)
    db_config["LLM_TEMPERATURE"] = str(llm.temperature)
    db_config["LLM_CONTEXT_WINDOW"] = str(llm.context_window_size)
    db_config["LLM_NUM_CTX"] = str(llm.context_window_size)
    db_config["LLM_NUM_PREDICT"] = str(llm.num_predict)
    db_config["LLM_TIMEOUT"] = str(llm.timeout_seconds)
    db_config["LLM_ENABLED"] = str(llm.is_enabled).lower()
    db_config["LLM_TOP_K"] = str(llm.top_k)
    db_config["LLM_TOP_P"] = str(llm.top_p)
    db_config["LLM_AUTO_DOWNLOAD_MODELS"] = str(llm.auto_download_models).lower()
    # max_content_tokens is nullable now — emit empty string when derived.
    db_config["LLM_MAX_CONTENT_TOKENS"] = (
        str(llm.max_content_tokens) if llm.max_content_tokens is not None else ""
    )
    db_config["LLM_ENABLE_URL_RANKING"] = str(llm.enable_llm_url_ranking).lower()
    db_config["LLM_MAX_URL_RANKING_CALLS_PER_RUN"] = str(llm.max_llm_url_ranking_calls_per_run)
    db_config["LLM_MAX_URL_RANKING_CALLS_PER_DOMAIN"] = str(
        llm.max_llm_url_ranking_calls_per_domain
    )
    db_config["LLM_URL_RANKING_BATCH_SIZE"] = str(llm.llm_url_ranking_batch_size)
    db_config["URL_PATTERN_CACHE_MIN_CONFIDENCE"] = str(llm.url_pattern_cache_min_confidence)
    db_config["URL_PATTERN_CACHE_MIN_SUPPORT"] = str(llm.url_pattern_cache_min_support)
    db_config["URL_PATTERN_STALENESS_DAYS"] = str(llm.url_pattern_staleness_days)
    db_config["ENABLE_URL_EMBEDDING_FAST_PATH"] = str(llm.enable_url_embedding_fast_path).lower()
    db_config["LLM_CONDITION_ANALYSIS_TIMEOUT"] = str(llm.condition_analysis_timeout_seconds)
    db_config["LLM_MARKET_PREDICTION_TIMEOUT"] = str(llm.market_prediction_timeout_seconds)
    db_config["LLM_MARKET_CONTEXT_TIMEOUT"] = str(llm.market_context_timeout_seconds)
    db_config["LLM_NEGOTIATION_STRATEGY_TIMEOUT"] = str(llm.negotiation_strategy_timeout_seconds)
    db_config["LLM_AUTHENTICITY_CHECK_TIMEOUT"] = str(llm.authenticity_check_timeout_seconds)
    db_config["LLM_NATURAL_LANGUAGE_SEARCH_TIMEOUT"] = str(
        llm.natural_language_search_timeout_seconds
    )
    db_config["LLM_DATA_EXTRACTION_TIMEOUT"] = str(llm.data_extraction_timeout_seconds)
    db_config["LLM_SAILBOATDATA_EXTRACTION_TIMEOUT"] = str(
        llm.sailboat_data_extraction_timeout_seconds
    )
    db_config["LLM_ENRICHMENT_TOTAL_TIMEOUT"] = str(llm.enrichment_total_timeout_seconds)
    db_config["LLM_BOAT_RESEARCH_TIMEOUT"] = str(llm.boat_research_timeout_seconds)
    db_config["LLM_TEXT_GENERATION_TIMEOUT"] = str(llm.text_generation_timeout_seconds)
    db_config["LLM_SEMANTIC_RECOMMENDATIONS_TIMEOUT"] = str(
        llm.semantic_recommendations_timeout_seconds
    )
    db_config["LLM_SEMANTIC_SEARCH_TIMEOUT"] = str(llm.semantic_search_timeout_seconds)
    db_config["LLM_SEMANTIC_INVESTMENT_ANALYSIS_TIMEOUT"] = str(
        llm.semantic_investment_analysis_timeout_seconds
    )
    db_config["LLM_SEMANTIC_TRACKING_TIMEOUT"] = str(llm.semantic_tracking_timeout_seconds)
    db_config["LOAD_BALANCING_STRATEGY"] = llm.server_selection_strategy or "PriorityFailover"


def _populate_service_urls(db_config: Dict[str, Any], urls: Any) -> None:
    """Copy service URLs into the flat dict, applying Docker + Redis password adjustments."""
    qdrant_url = adjust_url_for_docker(urls.qdrant_url, "qdrant")
    flaresolverr_url = adjust_url_for_docker(urls.flaresolverr_url, "flaresolverr")
    redis_url = adjust_url_for_docker(urls.redis_url, "redis")
    redis_url = apply_redis_password_from_env(redis_url)

    db_config["QDRANT_URL"] = qdrant_url
    db_config["FLARESOLVERR_URL"] = flaresolverr_url
    db_config["REDIS_URL"] = redis_url
    db_config["QDRANT_ENABLED"] = str(urls.qdrant_enabled).lower()
    db_config["FLARESOLVERR_ENABLED"] = str(urls.flaresolverr_enabled).lower()
    db_config["REDIS_ENABLED"] = str(urls.redis_enabled).lower()


def _populate_scraper_service(db_config: Dict[str, Any], s: Any) -> None:
    db_config["DELAY_BETWEEN_REQUESTS"] = str(s.delay_between_requests)
    db_config["REQUEST_TIMEOUT"] = str(s.request_timeout)
    db_config["RETRY_ATTEMPTS"] = str(s.retry_attempts)
    db_config["MAX_PAGES_PER_SCRAPER"] = str(s.max_pages_per_scraper)
    db_config["MAX_DEPTH"] = str(s.max_depth)
    db_config["MAX_LISTINGS_TO_PROCESS"] = str(s.max_listings_to_process)
    db_config["SCORE_THRESHOLD"] = str(s.score_threshold)
    db_config["RELEVANCE_THRESHOLD"] = str(s.relevance_threshold)
    db_config["SIMULATE_USER"] = str(s.simulate_user).lower()
    db_config["HEADLESS"] = str(s.headless).lower()
    db_config["RESPECT_ROBOTS_TXT"] = str(s.respect_robots_txt).lower()
    db_config["ENABLE_SESSION_PERSISTENCE"] = str(s.enable_session_persistence).lower()
    db_config["USER_AGENT"] = s.user_agent
    db_config["ENABLE_PROXIES"] = str(s.enable_proxies).lower()
    db_config["PROXY_PROVIDER"] = s.proxy_provider
    db_config["PROXY_ENDPOINT"] = s.proxy_endpoint
    db_config["PORT"] = str(s.python_service_port)
    db_config["python_service_port"] = str(s.python_service_port)
    db_config["STREAM_COMPRESSION_THRESHOLD_BYTES"] = str(s.stream_compression_threshold_bytes)


def _populate_resilience(db_config: Dict[str, Any], r: Any) -> None:
    db_config["MAX_RETRIES"] = str(r.max_retries)
    db_config["BASE_DELAY_SECONDS"] = str(r.base_delay_seconds)
    db_config["MAX_DELAY_SECONDS"] = str(r.max_delay_seconds)
    db_config["TIMEOUT_SECONDS"] = str(r.timeout_seconds)
    db_config["CIRCUIT_BREAKER_FAILURE_THRESHOLD"] = str(r.circuit_breaker_failure_threshold)
    db_config["CIRCUIT_BREAKER_DURATION_SECONDS"] = str(r.circuit_breaker_duration_seconds)
    db_config["ENABLE_CIRCUIT_BREAKER"] = str(r.enable_circuit_breaker).lower()
    db_config["BULKHEAD_MAX_PARALLELIZATION"] = str(r.bulkhead_max_parallelization)
    db_config["BULKHEAD_MAX_QUEUING_ACTIONS"] = str(r.bulkhead_max_queuing_actions)
    db_config["PYTHON_SCRAPER_MAX_RETRIES"] = str(r.python_scraper_max_retries)
    db_config["PYTHON_SCRAPER_BASE_DELAY"] = str(r.python_scraper_base_delay)
    db_config["PYTHON_SCRAPER_MAX_DELAY"] = str(r.python_scraper_max_delay)
    db_config["PYTHON_SCRAPER_TIMEOUT"] = str(r.python_scraper_timeout)
    db_config["PYTHON_SCRAPER_CB_DURATION"] = str(r.python_scraper_cb_duration)


def _populate_quality_thresholds(db_config: Dict[str, Any], q: Any) -> None:
    db_config["SAILBOAT_QUALITY_THRESHOLD"] = str(q.sailboat_quality_threshold)
    db_config["GENERAL_QUALITY_THRESHOLD"] = str(q.general_quality_threshold)
    db_config["BOAT_LISTING_THRESHOLD"] = str(q.boat_listing_threshold)
    db_config["YACHT_LISTING_THRESHOLD"] = str(q.yacht_listing_threshold)
    db_config["MIN_CONFIDENCE_SCORE"] = str(q.min_confidence_score)
    db_config["CONFIDENCE_VALIDITY_THRESHOLD"] = str(q.confidence_validity_threshold)
    db_config["SUCCESS_RATE_THRESHOLD"] = str(q.success_rate_threshold)
    db_config["FIELD_SUCCESS_RATE_THRESHOLD"] = str(q.field_success_rate_threshold)
    db_config["EXTRACTION_AUTO_APPROVAL_THRESHOLD"] = str(q.extraction_auto_approval_threshold)
    db_config["EXTRACTION_REVIEW_THRESHOLD"] = str(q.extraction_review_threshold)
    db_config["EXTRACTION_REJECTION_THRESHOLD"] = str(q.extraction_rejection_threshold)
    db_config["MINIMUM_YEAR"] = str(q.minimum_year)
    db_config["MAXIMUM_YEAR"] = str(q.maximum_year)
    db_config["MIN_PRICE"] = str(q.min_price)
    db_config["MAX_PRICE"] = str(q.max_price)
    db_config["MIN_LENGTH"] = str(q.min_length)
    db_config["MAX_LENGTH"] = str(q.max_length)
    db_config["REQUIRED_FIELDS"] = q.required_fields


def _populate_image_processing(db_config: Dict[str, Any], i: Any) -> None:
    db_config["IMAGE_STORAGE_TYPE"] = i.storage_type
    db_config["LOCAL_IMAGE_PATH"] = i.local_image_path
    db_config["LOCAL_IMAGE_URL"] = i.local_image_url
    db_config["PROCESSED_IMAGE_PATH"] = i.processed_image_path
    db_config["PROCESSED_IMAGE_URL"] = i.processed_image_url
    db_config["MAX_CONCURRENT_UPLOADS"] = str(i.max_concurrent_uploads)
    db_config["MAX_IMAGE_SIZE_BYTES"] = str(i.max_image_size_bytes)
    db_config["MAX_CONCURRENT_PROCESSING"] = str(i.max_concurrent_processing)
    db_config["IMAGE_QUALITY"] = str(i.image_quality)
    db_config["OUTPUT_FORMAT"] = i.output_format
    db_config["WATERMARK_TEXT"] = i.watermark_text
    db_config["ENABLE_AUTO_PROCESSING"] = str(i.enable_auto_processing).lower()
    db_config["BACKGROUND_PROCESSING_INTERVAL"] = str(i.background_processing_interval)
    db_config["BACKGROUND_BATCH_SIZE"] = str(i.background_batch_size)
    db_config["MAX_CONCURRENT_DOWNLOADS"] = str(i.max_concurrent_downloads)
    db_config["IMAGE_DOWNLOAD_TIMEOUT"] = str(i.image_download_timeout)
    db_config["IMAGE_DOWNLOAD_RETRY_ATTEMPTS"] = str(i.image_download_retry_attempts)
    db_config["VISION_ANALYSIS_MODEL"] = i.vision_analysis_model
    db_config["MAX_CONCURRENT_VISION_ANALYSIS"] = str(i.max_concurrent_vision_analysis)
    db_config["VISION_ANALYSIS_TIMEOUT"] = str(i.vision_analysis_timeout)
    db_config["AUTO_SET_PRIMARY_IMAGE"] = str(i.auto_set_primary_image).lower()
    db_config["AUTO_REORDER_IMAGES"] = str(i.auto_reorder_images).lower()
    db_config["MIN_QUALITY_SCORE"] = str(i.min_quality_score)


def _populate_scraping_behavior(db_config: Dict[str, Any], b: Any) -> None:
    db_config["DEFAULT_PAGE_TIMEOUT_MS"] = str(b.default_page_timeout_ms)
    db_config["BOAT_DATA_PAGE_TIMEOUT_MS"] = str(b.boat_data_page_timeout_ms)
    db_config["DISCOVERY_PAGE_TIMEOUT_MS"] = str(b.discovery_page_timeout_ms)
    db_config["LISTING_PAGE_TIMEOUT_MS"] = str(b.listing_page_timeout_ms)
    db_config["SHORT_PAGE_TIMEOUT_MS"] = str(b.short_page_timeout_ms)
    db_config["MIN_REQUEST_DELAY_MS"] = str(b.min_request_delay_ms)
    db_config["MAX_REQUEST_DELAY_MS"] = str(b.max_request_delay_ms)
    db_config["PAGE_NAVIGATION_DELAY_MS"] = str(b.page_navigation_delay_ms)
    db_config["SHORT_DELAY_MS"] = str(b.short_delay_ms)
    db_config["DISCOVERY_DELAY_MS"] = str(b.discovery_delay_ms)
    db_config["TEMPLATE_MAX_PAGES"] = str(b.template_max_pages)
    db_config["TEMPLATE_MIN_DELAY_MS"] = str(b.template_min_delay_ms)
    db_config["TEMPLATE_MAX_DELAY_MS"] = str(b.template_max_delay_ms)
    db_config["SESSION_ROTATION_INTERVAL"] = str(b.session_rotation_interval)
    db_config["DEFAULT_REQUESTS_PER_MINUTE"] = str(b.default_requests_per_minute)
    db_config["DEFAULT_ITEMS_PER_MINUTE"] = str(b.default_items_per_minute)
    db_config["DEFAULT_SCRAPE_TIME_SECONDS"] = str(b.default_scrape_time_seconds)
    db_config["MIN_VALID_YEAR"] = str(b.min_valid_year)
    db_config["MAX_VALID_LENGTH"] = str(b.max_valid_length)
    db_config["QUALITY_FLAG_MISSING_FIELD_COUNT"] = str(b.quality_flag_missing_field_count)
    db_config["QUALITY_FLAG_MIN_SCORE"] = str(b.quality_flag_min_score)
    db_config["SCRAPING_MAX_CONCURRENT_IMAGE_DOWNLOADS"] = str(b.max_concurrent_image_downloads)
    db_config["SCRAPING_MAX_IMAGE_SIZE_BYTES"] = str(b.max_image_size_bytes)


def _populate_system_settings(db_config: Dict[str, Any], s: Any) -> None:
    db_config["MAX_CONCURRENT_SCRAPERS"] = str(s.max_concurrent_scrapers)
    db_config["APPLICATION_NAME"] = s.application_name
    db_config["ENVIRONMENT"] = s.environment
    db_config["TIMEZONE"] = s.timezone
    db_config["LOG_LEVEL"] = s.log_level
