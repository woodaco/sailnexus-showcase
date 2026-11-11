"""
Single source of truth for default URLs, ports, and test-mode configuration.

Every hardcoded localhost URL in the scraper service MUST reference constants
from this file. To change a service port, change it HERE and nowhere else.

At runtime the database (via .NET backend API) is the real source of truth.
These defaults are used ONLY in test mode (PYTHON_TEST_MODE=true).
In normal mode, if the backend is unreachable the service fails fast.
"""
import os

# Canonical service URL defaults
# Environment variable overrides are supported where the service might run
# on a non-default host (e.g. LLM server on a GPU machine).

DEFAULT_LLM_URL = os.environ.get("LLM_SERVER_URL", "http://localhost:1234")
DEFAULT_QDRANT_URL = os.environ.get("QDRANT_URL", "http://localhost:6333")
DEFAULT_FLARESOLVERR_URL = os.environ.get("FLARESOLVERR_URL", "http://localhost:8191")
DEFAULT_REDIS_URL = os.environ.get("REDIS_URL", "redis://localhost:6379")
DEFAULT_BACKEND_URL = os.environ.get("ASPNET_BASE_URL", "http://localhost:5000")
DEFAULT_PYTHON_SERVICE_PORT = 8001
DEFAULT_PYTHON_SERVICE_URL = f"http://localhost:{DEFAULT_PYTHON_SERVICE_PORT}"


def build_test_mode_config() -> dict[str, str]:
    """Build the test-mode config dict using canonical URL constants.

    This is the ONLY place these values are defined. Used by config.py when
    PYTHON_TEST_MODE=true to allow the service to start without the backend.
    """
    return {
        # LLM Configuration (disabled in test mode)
        'LLM_URL': DEFAULT_LLM_URL,
        'LLM_MODEL': 'test-model',
        'LLM_MAX_TOKENS': '32768',
        'LLM_TEMPERATURE': '0.0',
        'LLM_CONTEXT_WINDOW': '32768',
        'LLM_NUM_CTX': '32768',
        'LLM_NUM_PREDICT': '32768',
        'LLM_TIMEOUT': '1800',
        'LLM_ENABLED': 'false',
        'LLM_TOP_K': '10',
        'LLM_TOP_P': '0.9',
        'LLM_AUTO_DOWNLOAD_MODELS': 'false',
        'LLM_MAX_CONTENT_TOKENS': '104857',
        'LLM_ENABLE_URL_RANKING': 'true',
        'LLM_MAX_URL_RANKING_CALLS_PER_RUN': '20',
        'LLM_MAX_URL_RANKING_CALLS_PER_DOMAIN': '10',
        'LLM_URL_RANKING_BATCH_SIZE': '25',
        'URL_PATTERN_CACHE_MIN_CONFIDENCE': '0.8',
        'URL_PATTERN_CACHE_MIN_SUPPORT': '5',
        'URL_PATTERN_STALENESS_DAYS': '30',
        'ENABLE_URL_EMBEDDING_FAST_PATH': 'false',
        # Operation-specific timeouts
        'LLM_CONDITION_ANALYSIS_TIMEOUT': '300',
        'LLM_MARKET_PREDICTION_TIMEOUT': '300',
        'LLM_NEGOTIATION_STRATEGY_TIMEOUT': '300',
        'LLM_AUTHENTICITY_CHECK_TIMEOUT': '300',
        'LLM_NATURAL_LANGUAGE_SEARCH_TIMEOUT': '300',
        'LLM_DATA_EXTRACTION_TIMEOUT': '2700',
        'LLM_SAILBOATDATA_EXTRACTION_TIMEOUT': '2700',
        'LLM_ENRICHMENT_TOTAL_TIMEOUT': '2700',
        'LLM_BOAT_RESEARCH_TIMEOUT': '1800',
        'LLM_TEXT_GENERATION_TIMEOUT': '300',
        'LLM_SEMANTIC_RECOMMENDATIONS_TIMEOUT': '300',
        'LLM_SEMANTIC_SEARCH_TIMEOUT': '300',
        'LLM_SEMANTIC_INVESTMENT_ANALYSIS_TIMEOUT': '300',
        'LLM_SEMANTIC_TRACKING_TIMEOUT': '30',

        # Service URLs (disabled in test mode)
        'QDRANT_URL': DEFAULT_QDRANT_URL,
        'FLARESOLVERR_URL': DEFAULT_FLARESOLVERR_URL,
        'REDIS_URL': DEFAULT_REDIS_URL,
        'QDRANT_ENABLED': 'false',
        'FLARESOLVERR_ENABLED': 'false',
        'REDIS_ENABLED': 'false',

        # Scraper Configuration
        'DELAY_BETWEEN_REQUESTS': '1.0',
        'REQUEST_TIMEOUT': '30',
        'RETRY_ATTEMPTS': '3',
        'MAX_PAGES_PER_SCRAPER': '10',
        'MAX_DEPTH': '3',
        'MAX_LISTINGS_TO_PROCESS': '50',
        'SCORE_THRESHOLD': '0.3',
        'RELEVANCE_THRESHOLD': '0.4',
        'SIMULATE_USER': 'true',
        'HEADLESS': 'true',
        'RESPECT_ROBOTS_TXT': 'true',
        'ENABLE_SESSION_PERSISTENCE': 'false',
        'USER_AGENT': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) SailNexus-Test/1.0',
        'ENABLE_PROXIES': 'false',
        'PROXY_PROVIDER': '',
        'PROXY_ENDPOINT': '',
        'PORT': str(DEFAULT_PYTHON_SERVICE_PORT),
        'python_service_port': str(DEFAULT_PYTHON_SERVICE_PORT),

        # Resilience Configuration
        'MAX_RETRIES': '3',
        'BASE_DELAY_SECONDS': '1.0',
        'MAX_DELAY_SECONDS': '30.0',
        'TIMEOUT_SECONDS': '60',
        'CIRCUIT_BREAKER_FAILURE_THRESHOLD': '5',
        'CIRCUIT_BREAKER_DURATION_SECONDS': '60',
        'ENABLE_CIRCUIT_BREAKER': 'true',
        'BULKHEAD_MAX_PARALLELIZATION': '3',
        'BULKHEAD_MAX_QUEUING_ACTIONS': '5',
        'PYTHON_SCRAPER_MAX_RETRIES': '3',
        'PYTHON_SCRAPER_BASE_DELAY': '1.0',
        'PYTHON_SCRAPER_MAX_DELAY': '30.0',
        'PYTHON_SCRAPER_TIMEOUT': '120',
        'PYTHON_SCRAPER_CB_DURATION': '60',

        # Quality Thresholds
        'SAILBOAT_QUALITY_THRESHOLD': '25.0',
        'GENERAL_QUALITY_THRESHOLD': '35.0',
        'BOAT_LISTING_THRESHOLD': '25.0',
        'YACHT_LISTING_THRESHOLD': '25.0',
        'MIN_CONFIDENCE_SCORE': '0.5',
        'CONFIDENCE_VALIDITY_THRESHOLD': '0.2',
        'SUCCESS_RATE_THRESHOLD': '0.7',
        'FIELD_SUCCESS_RATE_THRESHOLD': '0.6',
        'EXTRACTION_AUTO_APPROVAL_THRESHOLD': '0.9',
        'EXTRACTION_REVIEW_THRESHOLD': '0.7',
        'EXTRACTION_REJECTION_THRESHOLD': '0.3',
        'MINIMUM_YEAR': '1900',
        'MAXIMUM_YEAR': '2030',
        'MIN_PRICE': '0',
        'MAX_PRICE': '100000000',
        'MIN_LENGTH': '0',
        'MAX_LENGTH': '500',
        'REQUIRED_FIELDS': 'title,price',

        # Image Processing
        'IMAGE_STORAGE_TYPE': 'local',
        'LOCAL_IMAGE_PATH': '/app/data/images',
        'LOCAL_IMAGE_URL': '/images',
        'PROCESSED_IMAGE_PATH': '/app/data/processed',
        'PROCESSED_IMAGE_URL': '/processed',
        'MAX_CONCURRENT_UPLOADS': '5',
        'MAX_IMAGE_SIZE_BYTES': '10485760',
        'MAX_CONCURRENT_PROCESSING': '3',
        'IMAGE_QUALITY': '85',
        'OUTPUT_FORMAT': 'webp',
        'WATERMARK_TEXT': '',
        'ENABLE_AUTO_PROCESSING': 'false',
        'BACKGROUND_PROCESSING_INTERVAL': '300',
        'BACKGROUND_BATCH_SIZE': '10',
        'MAX_CONCURRENT_DOWNLOADS': '5',
        'IMAGE_DOWNLOAD_TIMEOUT': '30',
        'IMAGE_DOWNLOAD_RETRY_ATTEMPTS': '3',
        'VISION_ANALYSIS_MODEL': 'qwen3.5:9b',
        'MAX_CONCURRENT_VISION_ANALYSIS': '2',
        'VISION_ANALYSIS_TIMEOUT': '60',
        'AUTO_SET_PRIMARY_IMAGE': 'true',
        'AUTO_REORDER_IMAGES': 'true',
        'MIN_QUALITY_SCORE': '0.3',

        # System Settings
        'LOAD_BALANCING_STRATEGY': 'round_robin',
        'MAX_CONCURRENT_SCRAPERS': '3',

        # Scraping Behavior
        'DEFAULT_PAGE_TIMEOUT_MS': '60000',
        'BOAT_DATA_PAGE_TIMEOUT_MS': '90000',
        'DISCOVERY_PAGE_TIMEOUT_MS': '60000',
        'LISTING_PAGE_TIMEOUT_MS': '45000',
        'SHORT_PAGE_TIMEOUT_MS': '30000',
        'MIN_REQUEST_DELAY_MS': '1000',
        'MAX_REQUEST_DELAY_MS': '3000',
        'PAGE_NAVIGATION_DELAY_MS': '2000',
        'SHORT_DELAY_MS': '500',
        'DISCOVERY_DELAY_MS': '1500',
        'TEMPLATE_MAX_PAGES': '50',
        'TEMPLATE_MIN_DELAY_MS': '3000',
        'TEMPLATE_MAX_DELAY_MS': '6000',
        'SESSION_ROTATION_INTERVAL': '25',
        'DEFAULT_REQUESTS_PER_MINUTE': '30',
        'DEFAULT_ITEMS_PER_MINUTE': '30',
        'DEFAULT_SCRAPE_TIME_SECONDS': '30',
        'MIN_VALID_YEAR': '1950',
        'MAX_VALID_LENGTH': '200',
        'QUALITY_FLAG_MISSING_FIELD_COUNT': '5',
        'QUALITY_FLAG_MIN_SCORE': '70',
        'SCRAPING_MAX_CONCURRENT_IMAGE_DOWNLOADS': '5',
        'SCRAPING_MAX_IMAGE_SIZE_BYTES': '10485760',
    }
