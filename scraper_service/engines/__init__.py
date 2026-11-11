"""
Scraping Engine Module
Provides access to the layered architecture scraping system.
"""

# Import the orchestrator and clean engine interface
from .scraping_orchestrator import (
    ScrapingOrchestrator,
    ScrapingRequest,
    ScrapingMode,
)

from .crawl4ai_engine import (
    crawl_website,
    scrape_single_url,
    scrape_multiple_urls,
    adaptive_crawl_site,
    deep_crawl_site,
    analyze_website_architecture,
    get_engine_status,
    cleanup_orchestrator
)

# Backward compatibility aliases
Crawl4AIEngine = ScrapingOrchestrator

__all__ = [
    # Orchestrator classes
    'ScrapingOrchestrator',
    'ScrapingRequest',
    'ScrapingMode',

    # Main interface functions
    'crawl_website',
    'scrape_single_url',
    'scrape_multiple_urls',
    'adaptive_crawl_site',
    'deep_crawl_site',
    'analyze_website_architecture',
    'get_engine_status',
    'cleanup_orchestrator',

    # Backward compatibility
    'Crawl4AIEngine'
]
