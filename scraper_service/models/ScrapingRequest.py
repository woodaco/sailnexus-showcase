"""
ScrapingRequest — wire-format ingress model for the /scrape API.

Matches the ASP.NET `Crawl4AiRequest` DTO. The internal orchestrator
dataclass at `engines.scraping_orchestrator.ScrapingRequest` is a
different shape (it's the domain model for an in-process scrape run)
— this class is ONLY the HTTP payload shape.
"""
from typing import Union, Optional
from pydantic import field_validator
from .BaseScraperModel import BaseScraperModel
from .CrawlerRunConfig import CrawlerRunConfig
from .BrowserConfig import BrowserConfig
from .DiscoveryConfig import DiscoveryConfig


class ScrapingRequest(BaseScraperModel):
    """Single URL scraping request - matches ASP.NET Crawl4AiRequest exactly"""
    url: str
    config: CrawlerRunConfig
    run_id: Union[int, str]  # Accept both int and string (UUID) from backend
    scraper_id: int  # Scraper configuration ID
    data_type: str = "generic"
    browser_config: Optional[BrowserConfig] = None
    use_intelligent_discovery: bool = False
    discovery_config: Optional[DiscoveryConfig] = None
    force_rescrape: bool = False  # Bypass visited URL tracking to allow re-scraping
    enrichment_job_id: Optional[int] = None  # Enrichment job ID for callback matching
    make: Optional[str] = None  # Boat manufacturer for enrichment context
    model: Optional[str] = None  # Boat model for enrichment context

    # Anti-bot fetch strategy — honored end-to-end by AntiBotFetcher.
    # One of: "auto", "force_flaresolverr", "direct_only".
    # None = "auto".
    anti_bot_strategy: Optional[str] = None
    content_filter: Optional[str] = None

    @field_validator('run_id', mode='before')
    @classmethod
    def validate_run_id(cls, v):
        """Convert run_id to consistent format for internal processing"""
        if isinstance(v, int):
            return v
        elif isinstance(v, str):
            # Try to convert to int if it's numeric
            if v.isdigit():
                return int(v)
            # For UUIDs or other strings, convert to a stable integer hash
            return abs(hash(v)) % (10**8)
        else:
            raise ValueError(f"run_id must be int or string, got {type(v)}")