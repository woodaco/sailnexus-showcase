"""
Integration Manager

Manages integration between all adaptive learning components and existing services.
Ensures proper initialization order and component cross-references.
"""

import structlog

logger = structlog.get_logger(__name__)
class AdaptiveIntegrationManager:
    """
    Manages integration and initialization of all adaptive learning components
    """
    
    def __init__(self):
        self.components = {}
        self.initialized = False
        
    async def initialize_adaptive_system(self) -> bool:
        """
        Initialize the complete adaptive learning system with proper component integration
        """
        try:
            logger.info("🔧 Initializing adaptive learning system integration")
            
            # 1. Initialize core services first
            await self._initialize_core_services()
            
            # 2. Initialize adaptive components
            await self._initialize_adaptive_components()
            
            # 3. Initialize orchestrator with all components
            await self._initialize_orchestrator()
            
            # 4. Wire component cross-references
            await self._wire_component_references()
            
            self.initialized = True
            logger.info("✅ Adaptive learning system integration completed successfully")
            return True
            
        except Exception as e:
            logger.error(f"❌ Failed to initialize adaptive learning system: {e}")
            return False
    
    async def _initialize_core_services(self):
        """Initialize core services that other components depend on"""
        try:
            # Vector service
            from services.vector_service import get_vector_service
            self.components['vector_service'] = get_vector_service()
            
            # Quality scorer
            from quality.extraction_quality_scorer import ExtractionQualityScorer
            self.components['quality_scorer'] = ExtractionQualityScorer()
            
            logger.info("✅ Core services initialized")
            
        except Exception as e:
            logger.error(f"Failed to initialize core services: {e}")
            raise
    
    async def _initialize_adaptive_components(self):
        """Initialize adaptive learning components"""
        try:
            # Pattern Learning Service
            from vector.pattern_learning_service import PatternLearningService
            self.components['pattern_learning'] = PatternLearningService(
                self.components.get('vector_service')
            )
            await self.components['pattern_learning'].initialize()
            
            # Site Analyzer
            from adaptive.site_analyzer import SiteAnalyzer
            self.components['site_analyzer'] = SiteAnalyzer(
                vector_service=self.components.get('vector_service')
            )
            
            # Crawling Strategy Engine
            from adaptive.crawling_strategy_engine import CrawlingStrategyEngine
            self.components['crawling_strategy'] = CrawlingStrategyEngine(
                site_analyzer=self.components.get('site_analyzer'),
                pattern_learning=self.components.get('pattern_learning')
            )
            
            # URL Discovery Service
            from adaptive.url_discovery_service import URLDiscoveryService
            self.components['url_discovery'] = URLDiscoveryService(
                vector_service=self.components.get('vector_service'),
                pattern_learning=self.components.get('pattern_learning')
            )
            
            # Content Similarity Engine
            from vector.content_similarity_engine import ContentSimilarityEngine
            self.components['similarity_engine'] = ContentSimilarityEngine(
                self.components.get('vector_service')
            )
            await self.components['similarity_engine'].initialize()
            
            # Knowledge Graph Builder
            from vector.knowledge_graph_builder import KnowledgeGraphBuilder
            self.components['knowledge_graph'] = KnowledgeGraphBuilder(
                self.components.get('vector_service')
            )
            await self.components['knowledge_graph'].initialize()

            # Scraping Orchestrator (for extraction tasks)
            from engines.scraping_orchestrator import get_scraping_orchestrator
            self.components['scraping_orchestrator'] = get_scraping_orchestrator()

            logger.info("✅ Adaptive components initialized")
            
        except Exception as e:
            logger.error(f"Failed to initialize adaptive components: {e}")
            raise
    
    async def _initialize_orchestrator(self):
        """Initialize the learning orchestrator with all components"""
        try:
            from adaptive.learning_orchestrator import LearningOrchestrator

            orchestrator = LearningOrchestrator()
            
            # Initialize orchestrator with all components
            success = await orchestrator.initialize(
                pattern_learning=self.components.get('pattern_learning'),
                crawling_strategy=self.components.get('crawling_strategy'),
                site_analyzer=self.components.get('site_analyzer'),
                url_discovery=self.components.get('url_discovery'),
                vector_service=self.components.get('vector_service'),
                similarity_engine=self.components.get('similarity_engine'),
                knowledge_graph=self.components.get('knowledge_graph'),
                scraping_orchestrator=self.components.get('scraping_orchestrator')
            )
            
            if success:
                self.components['orchestrator'] = orchestrator
                
                # Set global reference for other components to use
                import sys
                sys.modules[__name__].global_orchestrator = orchestrator
                
                logger.info("✅ Adaptive learning orchestrator initialized")
            else:
                raise Exception("Orchestrator initialization failed")
            
        except Exception as e:
            logger.error(f"Failed to initialize orchestrator: {e}")
            raise
    
    async def _wire_component_references(self):
        """Wire cross-references between components"""
        try:
            # Update scraping orchestrator to use adaptive components
            try:
                from engines.scraping_orchestrator import get_scraping_orchestrator
                scraping_orchestrator = get_scraping_orchestrator()

                if scraping_orchestrator:
                    # Inject adaptive components into scraping orchestrator
                    scraping_orchestrator.pattern_learning = self.components.get('pattern_learning')
                    scraping_orchestrator.site_analyzer = self.components.get('site_analyzer')
                    scraping_orchestrator.similarity_engine = self.components.get('similarity_engine')
                    scraping_orchestrator.url_discovery = self.components.get('url_discovery')

                    logger.info("✅ Scraping orchestrator updated with adaptive components")

            except Exception as e:
                logger.warning(f"Could not update scraping orchestrator: {e}")
            
            # Update Crawl4AI API to use the crawl4ai engine (NOT the
            # LearningOrchestrator). The session APIs at
            # ``api/crawl4ai/session_*.py`` call methods like
            # ``create_session``, ``scrape_single``, ``destroy_session``,
            # and ``crawler.arun`` that only exist on ``Crawl4AIEngine`` —
            # not on ``LearningOrchestrator``. Previously this code passed
            # ``self.components['orchestrator']`` (a LearningOrchestrator)
            # to ``update_orchestrator_reference``, which then crashed
            # every scrape with
            #   AttributeError: 'LearningOrchestrator' object has no
            #   attribute 'create_session'
            # See engines/crawl4ai_pkg/engine.py: the Crawl4AIEngine
            # singleton exposes the full session-API surface.
            try:
                from api.crawl4ai_api import update_orchestrator_reference
                from engines.crawl4ai_pkg.engine import get_crawl4ai_engine
                crawl_engine = get_crawl4ai_engine()
                update_orchestrator_reference(crawl_engine)
                logger.info("✅ Crawl4AI API updated with Crawl4AIEngine reference")

            except Exception as e:
                logger.warning(f"Could not update Crawl4AI API: {e}")
            
            logger.info("✅ Component cross-references wired successfully")
            
        except Exception as e:
            logger.warning(f"Some component cross-references failed to wire: {e}")
    
    def get_component(self, component_name: str):
        """Get a specific component by name"""
        return self.components.get(component_name)
    
    def get_orchestrator(self):
        """Get the adaptive learning orchestrator"""
        return self.components.get('orchestrator')
    
    def is_initialized(self) -> bool:
        """Check if the system is fully initialized"""
        return self.initialized


# Global integration manager instance
integration_manager = AdaptiveIntegrationManager()


async def initialize_adaptive_integration() -> bool:
    """Initialize the complete adaptive learning integration"""
    return await integration_manager.initialize_adaptive_system()


def get_integration_manager() -> AdaptiveIntegrationManager:
    """Get the global integration manager"""
    return integration_manager


def get_adaptive_component(component_name: str):
    """Get a specific adaptive component"""
    return integration_manager.get_component(component_name)


def get_adaptive_orchestrator():
    """Get the adaptive learning orchestrator"""
    return integration_manager.get_orchestrator()