"""
Scraping Orchestrator
Clean orchestrator that coordinates all the layered architecture components.
Replaces the monolithic crawl4ai_engine.py with a proper layered design.

This module is a thin coordination layer that delegates to:
- SessionManager: Run lifecycle, cancellation, cleanup
- RobotsService: robots.txt checking and crawl delay
- PageNavigator: URL loading, browser interaction
- ContentExtractor: LLM extraction orchestration
- ListingProcessor: Dedup, quality scoring, validation
"""

import asyncio
from typing import Dict, List, Optional, Any, Union
from datetime import datetime
from dataclasses import dataclass, field
from enum import Enum

import structlog

logger = structlog.get_logger(__name__)
from config import config

# Re-exposed at module scope so the orchestrator-mixin __getattr__ shim
# can forward `engines.scraping_orchestrator.get_component` lookups
# (and any mock.patch on the same path) without an additional layer.
from dependency_injection import get_component  # noqa: F401

from engines.session_manager import SessionManager, ScrapingCancelledException  # noqa: F401
from engines.robots_service import RobotsService as RobotsServiceModule


class ScrapingMode(Enum):
    SINGLE_URL = "single_url"
    BATCH_URLS = "batch_urls"
    ADAPTIVE_DISCOVERY = "adaptive_discovery"
    DEEP_CRAWL = "deep_crawl"
    SAILBOAT_DISCOVERY = "sailboat_discovery"


@dataclass
class ScrapingRequest:
    """Internal orchestrator scraping request.

    This is the domain-model shape for an in-process scrape run. It's
    distinct from the wire-format `models.ScrapingRequest` Pydantic model
    that the HTTP API accepts — the API handler translates wire-format
    into this dataclass.

    `anti_bot_strategy` is the single source of truth for how the
    AntiBotFetcher routes each fetch. Accepted values:
    "auto" — adaptive learner (default)
    "force_flaresolverr" — skip direct HTTP, always use FlareSolverr
    "direct_only" — never touch FlareSolverr
    """
    urls: Union[str, List[str]]
    mode: ScrapingMode = ScrapingMode.SINGLE_URL
    strategy: str = "comprehensive"
    max_pages: int = None
    max_depth: int = None
    quality_threshold: float = None
    enable_deduplication: bool = True
    enable_enrichment: bool = True
    enable_semantic_analysis: bool = True
    extraction_config: Dict[str, Any] = field(default_factory=dict)
    anti_bot_strategy: str = "auto"
    content_filter: Optional[str] = None
    custom_config: Dict[str, Any] = field(default_factory=dict)
    run_id: Union[int, str] = None
    scraper_id: int = None
    force_rescrape: bool = False

    def __post_init__(self):
        if self.max_pages is None:
            self.max_pages = config.get_int('MAX_PAGES_PER_SCRAPER', 50)
        if self.max_depth is None:
            self.max_depth = config.get_int('MAX_DEPTH', 3)
        if self.quality_threshold is None:
            self.quality_threshold = config.get_general_threshold()


@dataclass
class ScrapingResult:
    """Complete scraping result"""
    success: bool
    extracted_data: List[Dict[str, Any]]
    metadata: Dict[str, Any]
    quality_scores: Dict[str, float]
    performance_metrics: Dict[str, Any]
    errors: List[str]
    warnings: List[str]
    processing_time_ms: float
    timestamp: datetime = field(default_factory=datetime.utcnow)

from engines.orchestrator import (
    LazyComponentsMixin,
    LifecycleMixin,
    ScrapeModesMixin,
    BackendCommMixin,
    HelpersMixin,
)


class ScrapingOrchestrator(
    LazyComponentsMixin,
    LifecycleMixin,
    ScrapeModesMixin,
    BackendCommMixin,
    HelpersMixin,
):
    """
    Main orchestrator that coordinates all scraping layers for sailboat data extraction.

    This is a thin coordination layer. All heavy logic lives in:
    - SessionManager: run lifecycle and cancellation
    - RobotsService: robots.txt compliance
    - PageNavigator: page fetching and content extraction (includes inline image extraction)
    - ContentExtractor: LLM result parsing
    - ListingProcessor: validation, dedup, quality
    """

    def __init__(self, config: Optional[Dict[str, Any]] = None):
        self.config = config or {}

        # Initialize DI-loaded components (lazy properties)
        self._initialize_components()

        # Orchestrator state
        self.is_initialized = False
        self.active_sessions = {}
        self.performance_metrics = {
            "total_requests": 0,
            "successful_requests": 0,
            "failed_requests": 0,
            "avg_processing_time_ms": 0,
            "total_pages_scraped": 0,
            "avg_quality_score": 0,
            "layer_performance": {},
            # Dropped DOM captures: pipeline capture POST failed (even after
            # retries) so the scrape's HTML was never linked to an extraction
            # capture row. These scrapes cannot be promoted to the fixture
            # library. Target: <1% of total_pages_scraped.
            "dom_captures_dropped": 0,
        }

        # Create extracted module instances
        self.session = SessionManager()
        self.robots = RobotsServiceModule()

        # PageNavigator/ContentExtractor/ListingProcessor are lazy via DI
        self._navigator = None
        self._extractor = None
        self._processor = None

# Global singleton instance with thread-safe creation
_orchestrator_instance = None
_orchestrator_lock = asyncio.Lock()


def get_scraping_orchestrator() -> ScrapingOrchestrator:
    """Get the global scraping orchestrator instance."""
    global _orchestrator_instance
    if _orchestrator_instance is None:
        _orchestrator_instance = ScrapingOrchestrator()
    return _orchestrator_instance


async def get_scraping_orchestrator_async() -> ScrapingOrchestrator:
    """Get the global scraping orchestrator instance with async-safe creation."""
    global _orchestrator_instance
    if _orchestrator_instance is not None:
        return _orchestrator_instance
    async with _orchestrator_lock:
        if _orchestrator_instance is None:
            _orchestrator_instance = ScrapingOrchestrator()
        return _orchestrator_instance
