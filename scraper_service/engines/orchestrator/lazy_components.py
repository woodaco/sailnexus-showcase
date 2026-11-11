"""Lazy DI component accessors and slot initialization for ScrapingOrchestrator.

Auto-extracted from scraping_orchestrator.py during the orchestrator split.
Behavior unchanged. State (self.* attributes) lives on ScrapingOrchestrator.
"""

import structlog

logger = structlog.get_logger(__name__)

from integrations._callback_proxy import LazyCallbackProxy
from dependency_injection import get_component
from config import config

from engines.page_navigator import PageNavigator
from engines.content_extractor import ContentExtractor
from engines.listing_processor import ListingProcessor

# SimilarityMethod is re-exported here for downstream callers that import
# it via ``engines.orchestrator.lazy_components``; the try/except gives a
# usable fallback if quality.duplicate_detector is unimportable in a
# stripped environment.
try:
    from quality.duplicate_detector import SimilarityMethod  # noqa: F401
except ImportError:
    from enum import Enum
    class SimilarityMethod(Enum):  # noqa: F811
        COSINE = "cosine"
        JACCARD = "jaccard"
        COMPOSITE = "composite"


def __getattr__(name):
    # Forward attribute lookup to engines.scraping_orchestrator so
    # mock.patch('engines.scraping_orchestrator.NAME', ...) reaches
    # mixin call sites (config, get_component, ...). Falls back to
    # ImportError-equivalent AttributeError for unknown names.
    if name in ('config', 'get_component'):
        from engines import scraping_orchestrator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class LazyComponentsMixin:
    def _initialize_components(self):
        """Initialize all DI component slots (lazy-loaded)."""
        self._vector_service = None
        self._qdrant_integration = None
        self._llm_processor = None
        self._content_analyzer = None
        self._extraction_factory = None
        self._pattern_learning = None
        self._similarity_engine = None
        self._knowledge_graph = None
        self._vector_optimizer = None
        self._site_analyzer = None
        self._crawling_strategy = None
        self._content_handler = None
        self._url_discovery = None
        self._anti_bot_fetcher = None
        self._resource_optimizer = None
        self._content_validator = None
        self._quality_scorer = None
        self._duplicate_detector = None
        self._enrichment_pipeline = None
        self._semantic_clustering = None
        self._intelligence_coordinator = None
        self._market_intelligence = None
        self._visited_url_service = None
        self._aspnet_client = None
        self._learned_rules_service = None
        # Frontier / URL scoring services — lazy-loaded so tests can inject
        # alternatives and so import cost is deferred until first use.
        self._url_scoring_service = None
        self._frontier_service = None


    # Lazy DI Properties

    @property
    def vector_service(self):
        if self._vector_service is None:
            self._vector_service = get_component('vector_service')
        return self._vector_service

    @property
    def visited_url_service(self):
        if self._visited_url_service is None:
            self._visited_url_service = get_component('visited_url_service')
        return self._visited_url_service

    @property
    def aspnet_client(self):
        # Stream-eligible callbacks go through a lazy proxy around the
        # process-global CallbackPublisher. Non-callback HTTP methods
        # (acknowledge_cancellation, retry queue purge, ...) live on
        # AspNetHttpClient and are resolved at each call site.
        if self._aspnet_client is None:
            self._aspnet_client = LazyCallbackProxy()
        return self._aspnet_client

    @property
    def learned_rules_service(self):
        if self._learned_rules_service is None:
            from extraction.learned_rules_service import get_learned_rules_service
            self._learned_rules_service = get_learned_rules_service()
        return self._learned_rules_service

    @property
    def url_scoring_service(self):
        """Two-tier URL scorer — pattern cache + keyword fallback → LLM.

        Replaces the legacy LlmLinkSelector. Owned by the orchestrator so
        the LLM budget resets per scraping run (via reset_run_state()).
        """
        if self._url_scoring_service is None:
            from adaptive.keyword_scorer import KeywordRelevanceScorer
            from adaptive.url_scoring_service import UrlScoringService
            from transport import get_transport
            from config import get_config
            from services.url_exclusion_service import get_url_exclusion_service
            from services.url_pattern_service import get_url_pattern_service

            config = get_config().llm
            self._url_scoring_service = UrlScoringService(
                transport=get_transport(),
                pattern_service=get_url_pattern_service(),
                exclusion_service=get_url_exclusion_service(),
                keyword_scorer=KeywordRelevanceScorer(
                    keywords=[], include_default_boat_keywords=True,
                ),
                max_llm_calls_per_run=getattr(config, 'max_llm_url_ranking_calls_per_run', 20),
                max_llm_calls_per_domain=getattr(config, 'max_llm_url_ranking_calls_per_domain', 10),
                llm_batch_size=getattr(config, 'llm_url_ranking_batch_size', 25),
                pattern_cache_min_confidence=getattr(config, 'url_pattern_cache_min_confidence', 0.8),
                pattern_cache_min_support=getattr(config, 'url_pattern_cache_min_support', 5),
            )
        return self._url_scoring_service

    @property
    def frontier_service(self):
        """Best-first crawl frontier driven by url_scoring_service."""
        if self._frontier_service is None:
            from adaptive.frontier_service import FrontierService
            from config import get_config

            config = get_config().llm
            self._frontier_service = FrontierService(
                scoring_service=self.url_scoring_service,
                rerank_batch_size=getattr(config, 'llm_url_ranking_batch_size', 25),
            )
        return self._frontier_service

    @property
    def qdrant_integration(self):
        if self._qdrant_integration is None:
            self._qdrant_integration = get_component('qdrant_integration_service')
        return self._qdrant_integration

    @property
    def llm_processor(self):
        """Return the shared :class:`ExtractionPipeline` instance.

        The old ``LLMProcessor`` class was deleted in Phase 2e; the
        DB-driven ``ExtractionPipeline`` is its replacement. Callers that
        still reference ``orchestrator.llm_processor`` get the pipeline
        transparently, and the :class:`PageNavigator` knows how to
        dispatch against either shape.
        """
        if self._llm_processor is None:
            from dependency_injection import get_extraction_pipeline
            self._llm_processor = get_extraction_pipeline()
        return self._llm_processor

    @property
    def content_analyzer(self):
        if self._content_analyzer is None:
            self._content_analyzer = get_component('content_analyzer')
        return self._content_analyzer

    @property
    def pattern_learning(self):
        if self._pattern_learning is None:
            self._pattern_learning = get_component('pattern_learning_service')
        return self._pattern_learning

    @pattern_learning.setter
    def pattern_learning(self, value):
        self._pattern_learning = value

    @property
    def similarity_engine(self):
        if self._similarity_engine is None:
            self._similarity_engine = get_component('content_similarity_engine')
        return self._similarity_engine

    @similarity_engine.setter
    def similarity_engine(self, value):
        self._similarity_engine = value

    @property
    def knowledge_graph(self):
        if self._knowledge_graph is None:
            self._knowledge_graph = get_component('knowledge_graph_builder')
        return self._knowledge_graph

    @property
    def site_analyzer(self):
        if self._site_analyzer is None:
            self._site_analyzer = get_component('site_analyzer')
        return self._site_analyzer

    @site_analyzer.setter
    def site_analyzer(self, value):
        self._site_analyzer = value

    @property
    def url_discovery(self):
        if self._url_discovery is None:
            self._url_discovery = get_component('url_discovery_service')
        return self._url_discovery

    @url_discovery.setter
    def url_discovery(self, value):
        self._url_discovery = value

    @property
    def anti_bot_fetcher(self):
        """The AntiBotFetcher instance. Lazily built on first access via
        build_anti_bot_fetcher() — bypasses the DI container because it
        has 8 dependencies with async setup (SessionPool.start,
        StrategyLearner.preload_from_backend). Callers access via
        await orchestrator.get_anti_bot_fetcher() for async build, or
        this sync property if it has already been built."""
        return self._anti_bot_fetcher

    async def get_anti_bot_fetcher(self):
        """Async accessor — builds the fetcher on first use."""
        if self._anti_bot_fetcher is None:
            from integrations.anti_bot.builder import build_anti_bot_fetcher
            max_concurrent = config.get_int('MAX_CONCURRENT_SCRAPERS', 10)
            self._anti_bot_fetcher = await build_anti_bot_fetcher(
                max_concurrent_scrapers=max_concurrent
            )
        return self._anti_bot_fetcher

    @property
    def resource_optimizer(self):
        if self._resource_optimizer is None:
            self._resource_optimizer = get_component('resource_optimizer')
        return self._resource_optimizer

    @property
    def content_validator(self):
        if self._content_validator is None:
            self._content_validator = get_component('content_validator')
        return self._content_validator

    @property
    def quality_scorer(self):
        if self._quality_scorer is None:
            self._quality_scorer = get_component('extraction_quality_scorer')
        return self._quality_scorer

    @property
    def duplicate_detector(self):
        if self._duplicate_detector is None:
            self._duplicate_detector = get_component('duplicate_detector')
        return self._duplicate_detector

    @property
    def enrichment_pipeline(self):
        if self._enrichment_pipeline is None:
            self._enrichment_pipeline = get_component('spec_normalization')
        return self._enrichment_pipeline

    @property
    def navigator(self) -> PageNavigator:
        if self._navigator is None:
            self._navigator = PageNavigator(
                anti_bot_fetcher=self.anti_bot_fetcher,
                llm_processor=self.llm_processor,
                session_manager=self.session,
            )
        return self._navigator

    @property
    def extractor(self) -> ContentExtractor:
        if self._extractor is None:
            self._extractor = ContentExtractor(pattern_learning=self.pattern_learning)
        return self._extractor

    @property
    def processor(self) -> ListingProcessor:
        if self._processor is None:
            self._processor = ListingProcessor(
                content_validator=self.content_validator,
                quality_scorer=self.quality_scorer,
                duplicate_detector=self.duplicate_detector,
                enrichment_pipeline=self.enrichment_pipeline,
            )
        return self._processor
