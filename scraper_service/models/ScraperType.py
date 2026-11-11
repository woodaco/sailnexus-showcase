"""
ScraperType enum for the Python scraper service
"""
from enum import Enum


class ScraperType(Enum):
    """Scraper types - still used by worker system"""
    AUTO = "Auto"
    PLAYWRIGHT = "Playwright"
    NODRIVER = "NoDriver"
    FLARESOLVERR = "FlareSolverr"
    STEALTH = "Stealth"
    CRAWL4AI = "Crawl4AI"  # New type