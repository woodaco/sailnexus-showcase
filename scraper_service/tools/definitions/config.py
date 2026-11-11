"""
Tool calling configuration loader.

Configuration (can be set via environment or database):
- TOOL_CALLING_ENABLED: Enable/disable tool calling (default: true)
- TOOL_CALLING_MAX_ITERATIONS: Max tool calling iterations (default: 5)
- TOOL_CALLING_TIMEOUT: Per-tool timeout in seconds (default: 30)
- TOOL_CALLING_WEB_SEARCH_ENABLED: Enable web search tool (default: true)
- TOOL_CALLING_FORUMS_ENABLED: Enable forums search tool (default: true)
- TOOL_CALLING_REVIEWS_ENABLED: Enable reviews search tool (default: true)
- TOOL_CALLING_MANUFACTURER_ENABLED: Enable manufacturer search tool (default: true)
- TOOL_CALLING_HISTORY_ENABLED: Enable history search tool (default: true)
- TOOL_CALLING_MARKET_ENABLED: Enable market data search tool (default: true)
"""

import logging
import os
import time
from typing import Any, Dict, List, Optional

import httpx

from transport.http_pool import HttpClientKind, get_client

from .tools import BOAT_RESEARCH_TOOLS

logger = logging.getLogger(__name__)


class ToolCallingConfig:
    """
    Configuration for tool calling features.

    Loads configuration from the ASP.NET backend database with fallback to environment variables.
    Configuration is cached and refreshed periodically (default: 5 minutes).
    """

    # Cache refresh interval in seconds
    CACHE_REFRESH_INTERVAL = 300  # 5 minutes

    def __init__(self):
        self._config_loaded = False
        self._config_cache = {}
        self._last_load_time = 0
        self._backend_url = None
        self._api_key = None

    def _get_backend_url(self) -> str:
        """Get the backend URL from environment or config"""
        if self._backend_url:
            return self._backend_url

        # Try ASPNET_BASE_URL first (standard env var), then BACKEND_URL for backwards compatibility
        try:
            from config import config
            self._backend_url = config.get('ASPNET_BASE_URL') or config.get('BACKEND_URL')
            if not self._backend_url:
                self._backend_url = os.environ.get('ASPNET_BASE_URL') or os.environ.get('BACKEND_URL')
        except ImportError:
            self._backend_url = os.environ.get('ASPNET_BASE_URL') or os.environ.get('BACKEND_URL')

        if not self._backend_url:
            raise RuntimeError("Backend URL not configured. Set ASPNET_BASE_URL environment variable.")

        return self._backend_url

    def _get_api_key(self) -> str:
        """Get the API key for authentication"""
        if self._api_key:
            return self._api_key

        try:
            from config import config
            self._api_key = config.get('PYTHON_SCRAPER_API_KEY', '')
        except ImportError:
            self._api_key = os.environ.get('PYTHON_SCRAPER_API_KEY', '')

        return self._api_key

    def _get_env_bool(self, key: str, default: bool = True) -> bool:
        """Get boolean from environment variable"""
        value = os.environ.get(key, str(default)).lower()
        return value in ('true', '1', 'yes', 'on')

    def _get_env_int(self, key: str, default: int) -> int:
        """Get integer from environment variable"""
        try:
            return int(os.environ.get(key, default))
        except (ValueError, TypeError):
            return default

    def _get_env_float(self, key: str, default: float) -> float:
        """Get float from environment variable"""
        try:
            return float(os.environ.get(key, default))
        except (ValueError, TypeError):
            return default

    def _should_refresh(self) -> bool:
        """Check if configuration should be refreshed"""
        if not self._config_loaded:
            return True
        return (time.time() - self._last_load_time) > self.CACHE_REFRESH_INTERVAL

    async def _load_from_database_async(self) -> bool:
        """Load configuration from ASP.NET backend database (async version)"""
        try:
            backend_url = self._get_backend_url()
            api_key = self._get_api_key()

            headers = {}
            if api_key:
                headers['X-API-Key'] = api_key

            client = get_client(HttpClientKind.Tool)
            response = await client.get(
                f"{backend_url}/api/toolcallingconfiguration/python",
                headers=headers, timeout=10.0)

            if response.status_code == 200:
                from utils.safe_json import safe_parse_response
                data = safe_parse_response(response, context="tool_calling_config")
                if data is None:
                    # Empty body or malformed — fall through to env defaults.
                    logger.debug(
                        "Tool calling config endpoint returned no usable "
                        "JSON; using env-variable defaults"
                    )
                    return False
                self._apply_database_config(data)
                logger.info("Tool calling configuration loaded from database")
                return True
            else:
                logger.warning(
                    f"Failed to load tool calling config from database: {response.status_code}"
                )
                return False

        except Exception as e:
            logger.warning(f"Error loading tool calling config from database: {e}")
            return False

    def _load_from_database_sync(self) -> bool:
        """Load configuration from ASP.NET backend database (sync version)"""
        try:
            backend_url = self._get_backend_url()
            api_key = self._get_api_key()

            headers = {}
            if api_key:
                headers['X-API-Key'] = api_key

            with httpx.Client(
                timeout=httpx.Timeout(connect=5.0, read=10.0, write=5.0, pool=5.0),
            ) as client:
                response = client.get(
                    f"{backend_url}/api/toolcallingconfiguration/python",
                    headers=headers
                )

                if response.status_code == 200:
                    from utils.safe_json import safe_parse_response
                    data = safe_parse_response(response, context="tool_calling_config")
                    if data is None:
                        logger.debug(
                            "Tool calling config endpoint returned no usable "
                            "JSON; using env-variable defaults"
                        )
                        return False
                    self._apply_database_config(data)
                    logger.info("Tool calling configuration loaded from database")
                    return True
                else:
                    logger.warning(
                        f"Failed to load tool calling config from database: {response.status_code}"
                    )
                    return False

        except Exception as e:
            logger.warning(f"Error loading tool calling config from database: {e}")
            return False

    def _apply_database_config(self, data: Dict[str, Any]):
        """Apply configuration data from database response"""
        self._config_cache = {
            'enabled': data.get('isEnabled', True),
            'max_iterations': data.get('maxIterations', 5),
            'timeout': data.get('toolTimeoutSeconds', 30),
            'rate_limit_delay_ms': data.get('rateLimitDelayMs', 1000),
            'max_results_per_tool': data.get('maxResultsPerTool', 5),
            'searxng_base_url': data.get('searxngBaseUrl', ''),
            'web_search_enabled': data.get('webSearchEnabled', True),
            'forums_enabled': data.get('forumsSearchEnabled', True),
            'reviews_enabled': data.get('reviewsSearchEnabled', True),
            'manufacturer_enabled': data.get('manufacturerSearchEnabled', True),
            'history_enabled': data.get('historySearchEnabled', True),
            'market_enabled': data.get('marketDataSearchEnabled', True),
            'forum_domains': data.get('forumDomains', []),
            'forum_sources': data.get('forumSources', []),
            'publication_domains': data.get('publicationDomains', []),
            'publication_sources': data.get('publicationSources', []),
            'market_domains': data.get('marketDomains', []),
            'user_agent': data.get('userAgent', ''),
            'fetch_page_content': data.get('fetchPageContent', False),
            'max_page_content_length': data.get('maxPageContentLength', 5000),
            'supported_models': data.get('supportedModels', []),
            'require_compatible_model': data.get('requireCompatibleModel', False),
            'detailed_logging': data.get('detailedLoggingEnabled', True),
            'log_tool_arguments': data.get('logToolArguments', True),
            'log_tool_results': data.get('logToolResults', False),
        }
        self._config_loaded = True
        self._last_load_time = time.time()

    def _load_from_env_fallback(self):
        """Load configuration from environment variables as fallback"""
        self._config_cache = {
            'enabled': self._get_env_bool('TOOL_CALLING_ENABLED', True),
            'max_iterations': self._get_env_int('TOOL_CALLING_MAX_ITERATIONS', 5),
            'timeout': self._get_env_float('TOOL_CALLING_TIMEOUT', 30.0),
            'rate_limit_delay_ms': self._get_env_int('TOOL_CALLING_RATE_LIMIT_DELAY_MS', 1000),
            'max_results_per_tool': self._get_env_int('TOOL_CALLING_MAX_RESULTS_PER_TOOL', 5),
            'searxng_base_url': os.environ.get('SEARXNG_BASE_URL', 'http://searxng.example.internal:8568'),
            'web_search_enabled': self._get_env_bool('TOOL_CALLING_WEB_SEARCH_ENABLED', True),
            'forums_enabled': self._get_env_bool('TOOL_CALLING_FORUMS_ENABLED', True),
            'reviews_enabled': self._get_env_bool('TOOL_CALLING_REVIEWS_ENABLED', True),
            'manufacturer_enabled': self._get_env_bool('TOOL_CALLING_MANUFACTURER_ENABLED', True),
            'history_enabled': self._get_env_bool('TOOL_CALLING_HISTORY_ENABLED', True),
            'market_enabled': self._get_env_bool('TOOL_CALLING_MARKET_ENABLED', True),
            'forum_domains': os.environ.get('TOOL_CALLING_FORUM_DOMAINS', 'cruisersforum.com,sailnet.com,sailinganarchy.com').split(','),
            'forum_sources': [],
            'publication_domains': os.environ.get('TOOL_CALLING_PUBLICATION_DOMAINS', 'practical-sailor.com,sailmagazine.com,cruisingworld.com').split(','),
            'publication_sources': [],
            'market_domains': os.environ.get('TOOL_CALLING_MARKET_DOMAINS', 'yachtworld.com,boats.com,sailboatlistings.com').split(','),
            'user_agent': os.environ.get('TOOL_CALLING_USER_AGENT', 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36'),
            'fetch_page_content': self._get_env_bool('TOOL_CALLING_FETCH_PAGE_CONTENT', False),
            'max_page_content_length': self._get_env_int('TOOL_CALLING_MAX_PAGE_CONTENT_LENGTH', 5000),
            'supported_models': os.environ.get('TOOL_CALLING_SUPPORTED_MODELS', 'llama3.1,llama3.2,mistral,mixtral').split(','),
            'require_compatible_model': self._get_env_bool('TOOL_CALLING_REQUIRE_COMPATIBLE_MODEL', False),
            'detailed_logging': self._get_env_bool('TOOL_CALLING_DETAILED_LOGGING', True),
            'log_tool_arguments': self._get_env_bool('TOOL_CALLING_LOG_ARGUMENTS', True),
            'log_tool_results': self._get_env_bool('TOOL_CALLING_LOG_RESULTS', False),
        }
        self._config_loaded = True
        self._last_load_time = time.time()

    def _load_from_config(self):
        """Load configuration from cache or env vars. NEVER makes HTTP calls.

        Sync property access must never block on network I/O.
        Database config is loaded at startup via init_tool_config_async()
        and refreshed via refresh_async(). This method only uses the
        in-memory cache or falls back to environment variables.
        """
        if self._config_loaded:
            return  # Use cached config, even if stale

        # First time only — load from env as a baseline
        logger.info("Using environment variable fallback for tool calling configuration")
        self._load_from_env_fallback()

    async def load_async(self):
        """Load configuration asynchronously - tries database first, falls back to env"""
        if not self._should_refresh():
            return

        # Try to load from database first
        if await self._load_from_database_async():
            return

        # Fallback to environment variables
        logger.info("Using environment variable fallback for tool calling configuration")
        self._load_from_env_fallback()

    def refresh(self):
        """Force refresh configuration from database"""
        self._config_loaded = False
        self._last_load_time = 0
        self._load_from_config()

    async def refresh_async(self):
        """Force refresh configuration from database (async)"""
        self._config_loaded = False
        self._last_load_time = 0
        await self.load_async()

    @property
    def enabled(self) -> bool:
        """Is tool calling enabled globally?"""
        self._load_from_config()
        return self._config_cache.get('enabled', True)

    @property
    def max_iterations(self) -> int:
        """Maximum tool calling iterations"""
        self._load_from_config()
        return self._config_cache.get('max_iterations', 5)

    @property
    def timeout(self) -> float:
        """Per-tool timeout in seconds"""
        self._load_from_config()
        return self._config_cache.get('timeout', 30.0)

    @property
    def rate_limit_delay_ms(self) -> int:
        """Delay between tool calls in milliseconds"""
        self._load_from_config()
        return self._config_cache.get('rate_limit_delay_ms', 1000)

    @property
    def max_results_per_tool(self) -> int:
        """Maximum results per tool"""
        self._load_from_config()
        return self._config_cache.get('max_results_per_tool', 5)

    @property
    def searxng_base_url(self) -> str:
        """SearXNG instance base URL for web searches"""
        self._load_from_config()
        return self._config_cache.get('searxng_base_url', '')

    @property
    def forum_domains(self) -> List[str]:
        """List of forum domains to search"""
        self._load_from_config()
        return self._config_cache.get('forum_domains', [])

    @property
    def forum_sources(self) -> List[Dict[str, str]]:
        """Detailed forum source configurations"""
        self._load_from_config()
        return self._config_cache.get('forum_sources', [])

    @property
    def publication_domains(self) -> List[str]:
        """List of publication domains to search"""
        self._load_from_config()
        return self._config_cache.get('publication_domains', [])

    @property
    def publication_sources(self) -> List[Dict[str, str]]:
        """Detailed publication source configurations"""
        self._load_from_config()
        return self._config_cache.get('publication_sources', [])

    @property
    def market_domains(self) -> List[str]:
        """List of market data domains to search"""
        self._load_from_config()
        return self._config_cache.get('market_domains', [])

    @property
    def user_agent(self) -> str:
        """User agent string for web requests"""
        self._load_from_config()
        return self._config_cache.get('user_agent', '')

    @property
    def fetch_page_content(self) -> bool:
        """Whether to fetch full page content"""
        self._load_from_config()
        return self._config_cache.get('fetch_page_content', False)

    @property
    def max_page_content_length(self) -> int:
        """Maximum page content length to fetch"""
        self._load_from_config()
        return self._config_cache.get('max_page_content_length', 5000)

    @property
    def supported_models(self) -> List[str]:
        """List of models that support tool calling"""
        self._load_from_config()
        return self._config_cache.get('supported_models', [])

    @property
    def require_compatible_model(self) -> bool:
        """Whether to require a compatible model for tool calling"""
        self._load_from_config()
        return self._config_cache.get('require_compatible_model', False)

    @property
    def detailed_logging(self) -> bool:
        """Whether detailed logging is enabled"""
        self._load_from_config()
        return self._config_cache.get('detailed_logging', True)

    @property
    def log_tool_arguments(self) -> bool:
        """Whether to log tool arguments"""
        self._load_from_config()
        return self._config_cache.get('log_tool_arguments', True)

    @property
    def log_tool_results(self) -> bool:
        """Whether to log tool results"""
        self._load_from_config()
        return self._config_cache.get('log_tool_results', False)

    def is_tool_enabled(self, tool_name: str) -> bool:
        """Check if a specific tool is enabled"""
        self._load_from_config()

        tool_config_map = {
            'web_search': 'web_search_enabled',
            'search_sailing_forums': 'forums_enabled',
            'search_boat_reviews': 'reviews_enabled',
            'search_manufacturer_info': 'manufacturer_enabled',
            'search_boat_history': 'history_enabled',
            'search_market_data': 'market_enabled',
        }

        config_key = tool_config_map.get(tool_name)
        if config_key:
            return self._config_cache.get(config_key, True)
        return True  # Unknown tools are enabled by default

    def is_model_supported(self, model_name: str) -> bool:
        """Check if a model supports tool calling"""
        self._load_from_config()

        if not self.require_compatible_model:
            return True

        supported = self.supported_models
        if not supported:
            return True

        # Check if model name matches any supported model (partial match)
        model_lower = model_name.lower()
        for supported_model in supported:
            if supported_model.lower() in model_lower or model_lower in supported_model.lower():
                return True

        return False

    def get_config_summary(self) -> Dict[str, Any]:
        """Get a summary of current configuration"""
        self._load_from_config()
        return {
            'tool_calling_enabled': self.enabled,
            'max_iterations': self.max_iterations,
            'timeout_seconds': self.timeout,
            'rate_limit_delay_ms': self.rate_limit_delay_ms,
            'max_results_per_tool': self.max_results_per_tool,
            'searxng_base_url': self.searxng_base_url,
            'tools': {
                'web_search': self._config_cache.get('web_search_enabled', True),
                'search_sailing_forums': self._config_cache.get('forums_enabled', True),
                'search_boat_reviews': self._config_cache.get('reviews_enabled', True),
                'search_manufacturer_info': self._config_cache.get('manufacturer_enabled', True),
                'search_boat_history': self._config_cache.get('history_enabled', True),
                'search_market_data': self._config_cache.get('market_enabled', True),
            },
            'sources': {
                'forum_domains': self.forum_domains,
                'publication_domains': self.publication_domains,
                'market_domains': self.market_domains,
            },
            'model_settings': {
                'supported_models': self.supported_models,
                'require_compatible_model': self.require_compatible_model,
            },
            'logging': {
                'detailed_logging': self.detailed_logging,
                'log_tool_arguments': self.log_tool_arguments,
                'log_tool_results': self.log_tool_results,
            }
        }


# Global configuration instance
_tool_config: Optional[ToolCallingConfig] = None


def get_tool_config() -> ToolCallingConfig:
    """Get the global tool calling configuration"""
    global _tool_config
    if _tool_config is None:
        _tool_config = ToolCallingConfig()
    return _tool_config


async def init_tool_config_async() -> bool:
    """
    Initialize tool calling configuration asynchronously.

    Call this at startup to preload config from database without blocking.
    After this, property access will use the cached config.

    Returns:
    True if config loaded successfully, False if using fallback
    """
    config = get_tool_config()
    try:
        await config.load_async()
        logger.info(f"Tool calling config initialized: enabled={config._config_cache.get('enabled', True)}")
        return True
    except Exception as e:
        logger.warning(f"Tool calling config async init failed, using sync fallback: {e}")
        # Sync fallback will happen on first property access
        return False


def get_enabled_tool_definitions() -> List[Dict[str, Any]]:
    """
    Get tool definitions with configuration-based enabling/disabling.

    This checks the configuration for each tool and only returns enabled tools.
    """
    config = get_tool_config()

    if not config.enabled:
        return []

    tools = []
    for tool in BOAT_RESEARCH_TOOLS:
        if tool.enabled and config.is_tool_enabled(tool.name):
            tools.append(tool.to_llm_format())

    return tools
