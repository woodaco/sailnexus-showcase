"""Clean Crawl4AI Engine - Replacement for the monolithic engine
Uses the scraping orchestrator with full layered architecture.
Maintains backward compatibility while providing intelligence.
"""

from .crawl4ai_pkg import (
    Crawl4AIEngine,
    adaptive_crawl_site,
    analyze_website_architecture,
    cleanup_orchestrator,
    crawl_website,
    deep_crawl_site,
    get_crawl4ai_engine,
    get_engine_status,
    get_orchestrator,
    sailboat_discovery,
    scrape_multiple_urls,
    scrape_single_url,
)
from .crawl4ai_pkg import functions as _functions
from .crawl4ai_pkg import engine as _engine


def __getattr__(name):
    """Forward module-level attribute access to the underlying split modules.

    This preserves call sites and tests that patch attributes such as
    ``crawl4ai_engine._orchestrator_instance`` or ``_engine_instance``.
    """
    if hasattr(_functions, name):
        return getattr(_functions, name)
    if hasattr(_engine, name):
        return getattr(_engine, name)
    raise AttributeError(f"module 'crawl4ai_engine' has no attribute {name!r}")


# Export the main functions for backward compatibility
__all__ = [
    'Crawl4AIEngine',  # Add the class to exports
    'get_crawl4ai_engine',  # Add the getter function
    'crawl_website',
    'scrape_single_url',
    'scrape_multiple_urls',
    'adaptive_crawl_site',
    'deep_crawl_site',
    'sailboat_discovery',
    'analyze_website_architecture',
    'get_engine_status',
    'cleanup_orchestrator',
    'get_orchestrator',
]
