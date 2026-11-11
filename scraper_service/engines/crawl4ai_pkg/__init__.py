"""Crawl4AI engine split package.

Module-level scrape functions live in ``functions``; the ``Crawl4AIEngine``
class lives in ``engine``. Both are re-exported under
``scraper_service.engines.crawl4ai_engine`` for the original import path.
"""

from .functions import (
    get_orchestrator,
    cleanup_orchestrator,
    scrape_single_url,
    scrape_multiple_urls,
    adaptive_crawl_site,
    deep_crawl_site,
    sailboat_discovery,
    get_engine_status,
    analyze_website_architecture,
    crawl_website,
)
from .engine import Crawl4AIEngine, get_crawl4ai_engine

__all__ = [
    "get_orchestrator",
    "cleanup_orchestrator",
    "scrape_single_url",
    "scrape_multiple_urls",
    "adaptive_crawl_site",
    "deep_crawl_site",
    "sailboat_discovery",
    "get_engine_status",
    "analyze_website_architecture",
    "crawl_website",
    "Crawl4AIEngine",
    "get_crawl4ai_engine",
]
