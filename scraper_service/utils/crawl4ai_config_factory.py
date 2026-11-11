"""
Universal Crawl4AI Configuration Factory

SINGLE SOURCE OF TRUTH for creating CrawlerRunConfig with anti-hallucination protections.
ALL Crawl4AI usage in the codebase should use this factory to ensure consistent behavior.

This factory automatically applies:
1. Enhanced HTML exclusions (footer/related divs removed before markdown generation)
2. Cleaned markdown scraping strategy (removes footer/related content from markdown)
3. Universal LLM instructions (tells LLM to focus on primary listing)
4. Result validation (rejects external domain extractions)
"""
import logging
from typing import Optional, Callable, Dict, Any
from crawl4ai import CrawlerRunConfig, LLMExtractionStrategy
from crawl4ai.content_scraping_strategy import LXMLWebScrapingStrategy

from config import get_config

logger = logging.getLogger(__name__)


# UNIVERSAL EXCLUDED SELECTOR - applies to ALL boat listing sites
UNIVERSAL_EXCLUDED_SELECTOR = """
 div[class*='related'], div[id*='related'],
 div[class*='similar'], div[id*='similar'],
 div[class*='recommend'], div[id*='recommend'],
 div[class*='you-may-also'], div[class*='you_may_also'],
 div[class*='other-listing'], div[id*='other-listing'],
 div[class*='more-boats'], div[id*='more-boats'],
 div[class*='browse-more'], div[id*='browse-more'],
 section[class*='related'], section[id*='related'],
 section[class*='similar'], section[id*='similar'],
 div[class*='footer'], div[id*='footer'],
 div[class*='site-footer'], div[id*='site-footer'],
 div[class*='navigation'], div[id*='navigation']
"""

# UNIVERSAL EXCLUDED TAGS - applies to ALL websites
UNIVERSAL_EXCLUDED_TAGS = ["nav", "footer", "aside", "script", "style", "noscript"]


class CleanedMarkdownScrapingStrategy(LXMLWebScrapingStrategy):
    """
    Extends LXMLWebScrapingStrategy to clean markdown after HTML→markdown conversion.
    Removes footer/related boats content before LLM sees it.
    """

    def __init__(self, cleaning_func: Callable[[str, str], str], source_url: str, *args, **kwargs):
        super().__init__(*args, **kwargs)
        self.cleaning_func = cleaning_func
        self.source_url = source_url

    async def ascrap(self, url, html, *args, **kwargs):
        """Override to clean markdown after parent generates it"""
        result = await super().ascrap(url, html, *args, **kwargs)

        if result and hasattr(result, 'fit_markdown') and result.fit_markdown:
            original_len = len(result.fit_markdown)
            result.fit_markdown = self.cleaning_func(result.fit_markdown, self.source_url)
            cleaned_len = len(result.fit_markdown)
            logger.info(f"🧹 Markdown cleaned: {original_len} → {cleaned_len} chars (removed {original_len - cleaned_len})")

        return result


def create_crawl4ai_config(
    url: str,
    extraction_strategy: Optional[LLMExtractionStrategy] = None,
    markdown_cleaning_func: Optional[Callable[[str, str], str]] = None,
    page_timeout: int = 45000,
    wait_until: str = "networkidle",
    simulate_user: bool = True,
    magic: bool = True,
    override_navigator: bool = True,
    exclude_external_links: bool = True,
    remove_overlay_elements: bool = True,
    screenshot: bool = False,
    **extra_kwargs
) -> CrawlerRunConfig:
    """
    UNIVERSAL factory for creating CrawlerRunConfig with anti-hallucination protections.

    This is the SINGLE SOURCE OF TRUTH for Crawl4AI configuration. All code should call
    this function instead of creating CrawlerRunConfig directly.

    Args:
    url: URL being scraped (used for domain validation in markdown cleaning)
    extraction_strategy: Optional LLM extraction strategy
    markdown_cleaning_func: Function(markdown, url) -> cleaned_markdown
    page_timeout: Page load timeout in milliseconds
    wait_until: When to consider page loaded ('networkidle', 'domcontentloaded', etc.)
    simulate_user: Simulate human-like behavior
    magic: Enable Crawl4AI's anti-detection magic
    override_navigator: Override navigator properties
    exclude_external_links: Remove external links from content
    remove_overlay_elements: Remove popups/overlays
    screenshot: Capture screenshot (disabled by default for performance)
    **extra_kwargs: Additional kwargs passed to CrawlerRunConfig.
    Commonly used extra kwargs:
    - js_code (str): JavaScript to execute after page load. Use
    get_content_expansion_js() from utils.js_expansion_scripts to
    expand hidden content (Show More buttons, accordions, CSS truncation).
    - delay_before_return_html (float): Seconds to wait after JS execution
    before capturing HTML. Allows async content to settle. Typical: 3.0-5.0.
    - scan_full_page (bool): Scroll the full page to trigger lazy loading
    before capture. Useful for sites that defer image/content loading.

    Returns:
    CrawlerRunConfig configured with universal anti-hallucination protections
    """

    # Choose scraping strategy based on whether markdown cleaning is provided
    if markdown_cleaning_func:
        scraping_strategy = CleanedMarkdownScrapingStrategy(
            cleaning_func=markdown_cleaning_func,
            source_url=url
        )
        logger.debug(f"Using CleanedMarkdownScrapingStrategy for {url}")
    else:
        scraping_strategy = LXMLWebScrapingStrategy()
        logger.debug(f"Using standard LXMLWebScrapingStrategy for {url}")

    # Create config with universal protections
    config = CrawlerRunConfig(
        scraping_strategy=scraping_strategy,
        extraction_strategy=extraction_strategy,
        wait_until=wait_until,
        page_timeout=page_timeout,
        simulate_user=simulate_user,
        magic=magic,
        override_navigator=override_navigator,
        exclude_external_links=exclude_external_links,
        excluded_tags=UNIVERSAL_EXCLUDED_TAGS,
        excluded_selector=UNIVERSAL_EXCLUDED_SELECTOR,
        remove_overlay_elements=remove_overlay_elements,
        screenshot=screenshot,
        **extra_kwargs
    )

    logger.debug(f"✅ Universal Crawl4AI config created for {url}")
    return config


def get_dynamic_llm_config(
    request_config: Optional[Dict[str, Any]] = None,
    data_type: str = "generic",
    schema: Optional[Dict[str, Any]] = None,
    instruction: Optional[str] = None
) -> Dict[str, Any]:
    """
    Build a dynamic LLM configuration from multiple sources with fallback hierarchy.

    Priority order:
    1. ASP.NET request config (passed via request)
    2. Database configuration (via LLM config provider)
    3. Environment variables (fallback)

    Args:
    request_config: Optional LLM config passed from ASP.NET request
    data_type: Type of data being extracted (for instruction selection)
    schema: Optional JSON schema for structured extraction
    instruction: Optional custom instruction to override defaults

    Returns:
    Dictionary with LLM configuration ready for LLMExtractionStrategy
    """
    # Get configuration from database - will raise ConfigNotLoadedError if not loaded
    db_config = get_config().llm

    # Build config from database values - NO FALLBACKS
    llm_config = {
        "provider": "openai",  # crawl4ai provider name for OpenAI-compatible APIs
        "api_token": "local-llm",  # crawl4ai token placeholder - local LLM servers typically don't require auth
        "model": db_config.model_name,
        "base_url": db_config.llm_url,
        "extra": {
            "temperature": db_config.temperature,
            "max_tokens": db_config.max_tokens,
            "num_ctx": db_config.context_window_size,
            "num_predict": db_config.num_predict,
            "timeout": db_config.timeout_seconds
        }
    }

    # Override with ASP.NET request config if provided
    if request_config:
        # Map ASP.NET config fields to our config structure
        if 'provider' in request_config:
            llm_config['provider'] = request_config['provider']

        if 'model' in request_config:
            llm_config['model'] = request_config['model']

        if 'base_url' in request_config:
            llm_config['base_url'] = request_config['base_url']
        elif 'baseUrl' in request_config:  # Handle camelCase from ASP.NET
            llm_config['base_url'] = request_config['baseUrl']

        if 'api_token' in request_config:
            llm_config['api_token'] = request_config['api_token']
        elif 'apiToken' in request_config:
            llm_config['api_token'] = request_config['apiToken']

        if 'temperature' in request_config:
            llm_config['extra']['temperature'] = float(request_config['temperature'])

        if 'max_tokens' in request_config:
            llm_config['extra']['max_tokens'] = int(request_config['max_tokens'])
        elif 'maxTokens' in request_config:
            llm_config['extra']['max_tokens'] = int(request_config['maxTokens'])

        # Handle nested extra config from ASP.NET
        if 'extra' in request_config and isinstance(request_config['extra'], dict):
            for key, value in request_config['extra'].items():
                llm_config['extra'][key] = value

        logger.info(f"LLM config overridden from ASP.NET request: model={llm_config['model']}, base_url={llm_config['base_url']}")

    # Add schema if provided
    if schema:
        llm_config['schema'] = schema
        llm_config['extraction_type'] = 'schema'

    # Add instruction (use provided, or generate based on data_type)
    if instruction:
        llm_config['instruction'] = instruction
    else:
        llm_config['instruction'] = _get_default_instruction(data_type)

    logger.debug(f"Dynamic LLM config built: provider={llm_config['provider']}, model={llm_config['model']}")
    return llm_config


def create_llm_extraction_strategy(
    request_config: Optional[Dict[str, Any]] = None,
    data_type: str = "generic",
    schema: Optional[Dict[str, Any]] = None,
    instruction: Optional[str] = None
) -> LLMExtractionStrategy:
    """
    Create an LLMExtractionStrategy with dynamic configuration.

    This is the recommended way to create LLM extraction strategies as it
    ensures configuration comes from the proper sources (env vars, ASP.NET config).

    Args:
    request_config: Optional LLM config passed from ASP.NET request
    data_type: Type of data being extracted
    schema: Optional JSON schema for structured extraction
    instruction: Optional custom instruction

    Returns:
    Configured LLMExtractionStrategy instance
    """
    llm_config = get_dynamic_llm_config(
        request_config=request_config,
        data_type=data_type,
        schema=schema,
        instruction=instruction
    )

    # Build the extraction strategy
    strategy = LLMExtractionStrategy(
        provider=f"{llm_config['provider']}/{llm_config['model']}",
        api_token=llm_config['api_token'],
        base_url=llm_config['base_url'],
        schema=llm_config.get('schema'),
        extraction_type=llm_config.get('extraction_type', 'block'),
        instruction=llm_config['instruction'],
        extra_args=llm_config['extra']
    )

    logger.info(f"Created LLM extraction strategy: {llm_config['provider']}/{llm_config['model']}")
    return strategy


def _get_default_instruction(data_type: str) -> str:
    """Get default extraction instruction based on data type."""
    instructions = {
 "boat_discovery": """
 Extract boat model information from this page. Focus on:
 - Boat manufacturer/brand names
 - Model names and numbers
 - URLs to detailed specification pages
 - Basic info like category, year, length if visible
 Return as structured JSON with 'boats' array.
 """,
 "boat_specifications": """
 Extract boat specifications from this page. Include:
 - Make, model, and year information
 - Physical dimensions (length, beam, draft, displacement)
 - Sail specifications and rigging type
 - Engine and systems information
 - Accommodation details
 Return as structured JSON matching the provided schema.
 """,
 "boat_listing": """
 Extract boat listing information including price, location,
 seller details, condition, and key specifications.
 Focus on the PRIMARY listing on this page only.
 Ignore related boats, similar listings, or navigation elements.
 """,
 "generic": """
 Extract the main content from this page in a structured format.
 Focus on primary content and ignore navigation, footer, and sidebar elements.
 """
    }

    return instructions.get(data_type.lower(), instructions["generic"]).strip()
