"""
Semantic Intelligence Integration Service

Central integration service that coordinates all semantic intelligence components
and ensures proper data flow between Python services and .NET backend.
"""

import logging
from datetime import datetime, timezone
from typing import Dict, Any
from dataclasses import dataclass

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from .semantic_clustering_engine import SemanticClusteringEngine
from .semantic_search_recommendation_engine import SemanticSearchRecommendationEngine
from .market_intelligence_analyzer import MarketIntelligenceAnalyzer
from .learning_system import LearningSystem
from .semantic_coordinator import SemanticCoordinator
from integrations._callback_proxy import LazyCallbackProxy
from integrations.callback_publisher import get_callback_publisher
from config import health_status
from constants.config_keys import ConfigKeys


@dataclass
class SemanticIntelligenceConfig:
    """Configuration for semantic intelligence services"""
    enable_clustering: bool = True
    enable_recommendations: bool = True
    enable_market_intelligence: bool = True
    enable_adaptive_learning: bool = True
    enable_coordination: bool = True
    aspnet_callback_url: str = ""  # NO DEFAULT - must be loaded from database config
    aspnet_api_key: str = ""
    vector_service_config: Dict[str, Any] = None
    qdrant_config: Dict[str, Any] = None


class SemanticIntegrationService:
    """
    Central service that integrates all semantic intelligence components
    and manages communication with the .NET backend.
    """
    
    def __init__(self, config: SemanticIntelligenceConfig):
        self.config = config
        
        # Initialize components
        self.clustering_engine = None
        self.search_recommendation_engine = None
        self.market_intelligence_analyzer = None
        self.adaptive_learning_system = None
        self.intelligence_coordinator = None
        self.aspnet_client = None
        
        # Service state
        self.is_initialized = False
        self.services_status = {}
        
        # Integration metrics
        self.integration_metrics = {
            'total_requests': 0,
            'successful_integrations': 0,
            'failed_integrations': 0,
            'aspnet_callbacks_sent': 0,
            'aspnet_callbacks_failed': 0,
            'last_health_check': None
        }
    
    async def initialize(self) -> bool:
        """Initialize all semantic intelligence services"""
        try:
            logger.info("Initializing Semantic Intelligence Integration Service")
            
            # Stream-based callback surface (resolves lazily against the
            # process-global CallbackPublisher wired up in lifespan startup).
            self.aspnet_client = LazyCallbackProxy()
            self.services_status['aspnet_client'] = get_callback_publisher() is not None
            logger.info("ASP.NET callback client initialized (stream-mode)")
            
            # Get the initialized vector service for semantic components
            from services.vector_service import get_vector_service
            vector_svc = get_vector_service()
            if not vector_svc:
                logger.warning("Vector service not available - semantic clustering will be limited")

            # Initialize clustering engine
            if self.config.enable_clustering:
                self.clustering_engine = SemanticClusteringEngine(
                    vector_service=vector_svc,
                    config=None  # Use default ClusteringConfig
                )
                success = await self.clustering_engine.initialize()
                self.services_status['clustering_engine'] = success
                if success:
                    logger.info("Semantic clustering engine initialized")
                else:
                    logger.error("Failed to initialize clustering engine")
            
            # Initialize search & recommendation engine
            if self.config.enable_recommendations:
                self.search_recommendation_engine = SemanticSearchRecommendationEngine(
                    vector_service=vector_svc,
                    clustering_engine=self.clustering_engine
                )
                success = await self.search_recommendation_engine.initialize()
                self.services_status['search_recommendation_engine'] = success

                # CRITICAL: Wire aspnet_client to the CF engine for persistence
                if success and self.aspnet_client and self.search_recommendation_engine.collaborative_filtering_engine:
                    self.search_recommendation_engine.collaborative_filtering_engine.set_aspnet_client(self.aspnet_client)
                    logger.info("ASP.NET client wired to collaborative filtering engine")

                if success:
                    logger.info("Search & recommendation engine initialized")
                else:
                    logger.error("Failed to initialize search & recommendation engine")
            
            # Initialize market intelligence analyzer
            if self.config.enable_market_intelligence:
                self.market_intelligence_analyzer = MarketIntelligenceAnalyzer(
                    vector_service=vector_svc,
                    clustering_engine=self.clustering_engine
                )
                success = await self.market_intelligence_analyzer.initialize()
                self.services_status['market_intelligence_analyzer'] = success
                if success:
                    logger.info("Market intelligence analyzer initialized")
                else:
                    logger.error("Failed to initialize market intelligence analyzer")
            
            # Initialize learning system
            if self.config.enable_adaptive_learning:
                self.adaptive_learning_system = LearningSystem(
                    vector_service=vector_svc,
                    clustering_engine=self.clustering_engine,
                    intelligence_coordinator=None  # Will be set after coordinator init
                )
                success = await self.adaptive_learning_system.initialize()
                self.services_status['adaptive_learning_system'] = success
                if success:
                    logger.info("Learning system initialized")
                else:
                    logger.error("Failed to initialize learning system")

            # Initialize coordinator
            if self.config.enable_coordination:
                self.intelligence_coordinator = SemanticCoordinator(
                    clustering_engine=self.clustering_engine,
                    vector_service=vector_svc
                )
                success = await self.intelligence_coordinator.initialize()
                self.services_status['intelligence_coordinator'] = success

                # Connect coordinator to learning system
                if self.adaptive_learning_system:
                    self.adaptive_learning_system.intelligence_coordinator = self.intelligence_coordinator
                
                if success:
                    logger.info("Intelligence coordinator initialized")
                else:
                    logger.error("Failed to initialize intelligence coordinator")
            
            # Check overall initialization status
            successful_services = sum(1 for status in self.services_status.values() if status)
            total_services = len(self.services_status)
            
            self.is_initialized = successful_services > 0
            
            logger.info(f"Semantic Intelligence Integration initialized: {successful_services}/{total_services} services active")
            
            return self.is_initialized
            
        except Exception as e:
            logger.error(f"Failed to initialize semantic intelligence integration: {e}")
            return False
    
    async def process_semantic_analysis_request(
        self, 
        request_data: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Process a semantic analysis request"""
        try:
            self.integration_metrics['total_requests'] += 1
            start_time = datetime.now(timezone.utc)
            
            logger.info(f"Processing semantic analysis request: {request_data.get('analysis_type', 'unknown')}")
            
            results = {
                'analysis_id': request_data.get('analysis_id', f'analysis_{int(datetime.now(timezone.utc).timestamp())}'),
                'request_timestamp': start_time.isoformat(),
                'analysis_type': request_data.get('analysis_type', 'comprehensive'),
                'components_processed': [],
                'results': {}
            }
            
            content_items = request_data.get('content_items', [])
            scraper_run_id = request_data.get('scraper_run_id')
            analysis_type = request_data.get('analysis_type', 'comprehensive')
            
            # 1. Clustering Analysis
            if self.clustering_engine and 'clustering' in analysis_type:
                try:
                    clustering_results = await self.clustering_engine.analyze_and_cluster_items(
                        content_items, algorithm='semantic_hybrid'
                    )
                    results['results']['clustering'] = clustering_results
                    results['components_processed'].append('clustering')
                    logger.debug("Clustering analysis completed")
                except Exception as e:
                    logger.error(f"Clustering analysis failed: {e}")
                    results['results']['clustering'] = {'error': str(e)}
            
            # 2. Market Intelligence Analysis
            if self.market_intelligence_analyzer and 'market' in analysis_type:
                try:
                    market_results = await self.market_intelligence_analyzer.analyze_market(
                        content_items, analysis_scope='full'
                    )
                    results['results']['market_intelligence'] = market_results
                    results['components_processed'].append('market_intelligence')
                    logger.debug("Market intelligence analysis completed")
                except Exception as e:
                    logger.error(f"Market intelligence analysis failed: {e}")
                    results['results']['market_intelligence'] = {'error': str(e)}
            
            # 3. Recommendations Generation
            if self.search_recommendation_engine and 'recommendations' in analysis_type:
                try:
                    user_preferences = request_data.get('user_preferences', {})
                    recommendations = await self.search_recommendation_engine.generate_personalized_recommendations(
                        user_preferences=user_preferences,
                        context='buyer',
                        max_recommendations=10
                    )
                    results['results']['recommendations'] = recommendations
                    results['components_processed'].append('recommendations')
                    logger.debug("Recommendations generation completed")
                except Exception as e:
                    logger.error(f"Recommendations generation failed: {e}")
                    results['results']['recommendations'] = {'error': str(e)}
            
            # 4. Adaptive Learning (if enabled)
            if self.adaptive_learning_system and request_data.get('enable_learning', True):
                try:
                    session_data = {
                        'scraper_run_id': scraper_run_id,
                        'content_items': content_items,
                        'analysis_type': analysis_type
                    }
                    outcomes = results['results']
                    performance_metrics = {
                        'processing_time_ms': (datetime.now(timezone.utc) - start_time).total_seconds() * 1000,
                        'success_rate': len([r for r in results['results'].values() if not r.get('error')]) / max(1, len(results['results'])),
                        'content_items_processed': len(content_items)
                    }
                    
                    learning_results = await self.adaptive_learning_system.learn_from_scraping_session(
                        session_data, outcomes, performance_metrics
                    )
                    results['results']['adaptive_learning'] = learning_results
                    results['components_processed'].append('adaptive_learning')
                    logger.debug("Adaptive learning completed")
                except Exception as e:
                    logger.error(f"Adaptive learning failed: {e}")
                    results['results']['adaptive_learning'] = {'error': str(e)}
            
            # 5. Intelligence Coordination
            if self.intelligence_coordinator:
                try:
                    insights = await self.intelligence_coordinator.get_intelligence_insights()
                    results['results']['intelligence_insights'] = insights
                    results['components_processed'].append('intelligence_coordination')
                    logger.debug("Intelligence coordination completed")
                except Exception as e:
                    logger.error(f"Intelligence coordination failed: {e}")
                    results['results']['intelligence_coordination'] = {'error': str(e)}
            
            # Calculate overall processing metrics
            end_time = datetime.now(timezone.utc)
            processing_time = (end_time - start_time).total_seconds() * 1000
            
            results.update({
                'completion_timestamp': end_time.isoformat(),
                'processing_time_ms': processing_time,
                'success': len(results['components_processed']) > 0,
                'components_succeeded': len(results['components_processed']),
                'components_total': len([c for c in ['clustering', 'market_intelligence', 'recommendations', 'adaptive_learning', 'intelligence_coordination'] if c in analysis_type])
            })
            
            # Send callback to ASP.NET backend
            if self.aspnet_client and scraper_run_id:
                await self._send_aspnet_callback(scraper_run_id, results)
            
            if results['success']:
                self.integration_metrics['successful_integrations'] += 1
            else:
                self.integration_metrics['failed_integrations'] += 1
            
            logger.info(f"Semantic analysis completed: {results['components_succeeded']}/{results['components_total']} components in {processing_time:.1f}ms")
            
            return results
            
        except Exception as e:
            logger.error(f"Semantic analysis request failed: {e}")
            self.integration_metrics['failed_integrations'] += 1
            return {
                'error': str(e),
                'success': False,
                'timestamp': datetime.now(timezone.utc).isoformat()
            }
    
    async def generate_semantic_recommendations(
        self, 
        request_data: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Generate semantic recommendations"""
        try:
            if not self.search_recommendation_engine:
                return {'error': 'Recommendation engine not available'}
            
            user_preferences = request_data.get('user_preferences', {})
            context = request_data.get('context', 'buyer')
            max_recommendations = request_data.get('max_recommendations', 10)
            
            recommendations = await self.search_recommendation_engine.generate_personalized_recommendations(
                user_preferences=user_preferences,
                context=context,
                max_recommendations=max_recommendations
            )
            
            # Send callback if scraper_run_id provided
            scraper_run_id = request_data.get('scraper_run_id')
            if self.aspnet_client and scraper_run_id:
                callback_data = {
                    'type': 'recommendations',
                    'scraper_run_id': scraper_run_id,
                    'recommendations': recommendations
                }
                await self._send_aspnet_callback(scraper_run_id, callback_data)
            
            return recommendations
            
        except Exception as e:
            logger.error(f"Recommendation generation failed: {e}")
            return {'error': str(e)}
    
    async def analyze_market_intelligence(
        self, 
        request_data: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Analyze market intelligence"""
        try:
            if not self.market_intelligence_analyzer:
                return {'error': 'Market intelligence analyzer not available'}
            
            market_data = request_data.get('market_data', [])
            analysis_scope = request_data.get('analysis_scope', 'full')
            
            analysis_results = await self.market_intelligence_analyzer.analyze_market(
                market_data, analysis_scope
            )
            
            # Send callback if scraper_run_id provided
            scraper_run_id = request_data.get('scraper_run_id')
            if self.aspnet_client and scraper_run_id:
                callback_data = {
                    'type': 'market_intelligence',
                    'scraper_run_id': scraper_run_id,
                    'analysis': analysis_results
                }
                await self._send_aspnet_callback(scraper_run_id, callback_data)
            
            return analysis_results
            
        except Exception as e:
            logger.error(f"Market intelligence analysis failed: {e}")
            return {'error': str(e)}
    
    async def perform_adaptive_learning(
        self, 
        request_data: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Perform adaptive learning"""
        try:
            if not self.adaptive_learning_system:
                return {'error': 'Adaptive learning system not available'}
            
            session_data = request_data.get('session_data', {})
            outcomes = request_data.get('outcomes', {})
            performance_metrics = request_data.get('performance_metrics', {})
            
            learning_results = await self.adaptive_learning_system.learn_from_scraping_session(
                session_data, outcomes, performance_metrics
            )
            
            return learning_results
            
        except Exception as e:
            logger.error(f"Adaptive learning failed: {e}")
            return {'error': str(e)}
    
    async def _send_aspnet_callback(self, scraper_run_id: int, data: Dict[str, Any]):
        """Send callback to ASP.NET backend"""
        try:
            if not self.aspnet_client:
                return
            
            callback_result = await self.aspnet_client.report_semantic_analysis_results(
                scraper_run_id,
                data.get('scraper_id') or data.get('scraperId') or 0,
                data,
            )

            if callback_result:
                self.integration_metrics['aspnet_callbacks_sent'] += 1
                logger.debug(f"ASP.NET callback sent successfully for scraper run {scraper_run_id}")
            else:
                self.integration_metrics['aspnet_callbacks_failed'] += 1
                logger.warning(f"ASP.NET callback failed for scraper run {scraper_run_id}")
            
        except Exception as e:
            self.integration_metrics['aspnet_callbacks_failed'] += 1
            logger.error(f"Failed to send ASP.NET callback: {e}")
    
    async def get_health_status(self) -> Dict[str, Any]:
        """Get health status of all semantic intelligence services"""
        try:
            self.integration_metrics['last_health_check'] = datetime.now(timezone.utc).isoformat()
            
            health_report = {
                'overall_status': health_status.Healthy if self.is_initialized else health_status.Unhealthy,
                'initialization_status': self.is_initialized,
                'services_status': self.services_status,
                'integration_metrics': self.integration_metrics,
                'individual_service_health': {}
            }

            # Check individual service health
            if self.clustering_engine:
                health_report['individual_service_health']['clustering_engine'] = await self.clustering_engine.get_clustering_system_status()

            if self.search_recommendation_engine:
                health_report['individual_service_health']['search_recommendation_engine'] = await self.search_recommendation_engine.get_recommendation_system_status()

            if self.market_intelligence_analyzer:
                health_report['individual_service_health']['market_intelligence_analyzer'] = await self.market_intelligence_analyzer.get_market_intelligence_summary()

            if self.adaptive_learning_system:
                health_report['individual_service_health']['adaptive_learning_system'] = await self.adaptive_learning_system.get_learning_system_status()

            if self.intelligence_coordinator:
                health_report['individual_service_health']['intelligence_coordinator'] = await self.intelligence_coordinator.get_coordinator_status()

            return health_report
            
        except Exception as e:
            logger.error(f"Health status check failed: {e}")
            return {
                'overall_status': 'error',
                'error': str(e),
                'timestamp': datetime.now(timezone.utc).isoformat()
            }
    
    async def shutdown(self):
        """Gracefully shutdown all semantic intelligence services"""
        try:
            logger.info("Shutting down Semantic Intelligence Integration Service")
            
            # The CallbackPublisher has no per-service lifecycle — the
            # underlying Redis client is closed by the main lifespan handler.
            
            # Note: Other services don't have explicit shutdown methods in their current implementation
            # In a production system, each service would have proper cleanup methods
            
            self.is_initialized = False
            logger.info("Semantic Intelligence Integration Service shutdown complete")
            
        except Exception as e:
            logger.error(f"Error during shutdown: {e}")


# Helper function to create integration service with config from database
def create_semantic_integration_service(
    aspnet_callback_url: str = "",  # NO DEFAULT - must come from database config
    aspnet_api_key: str = "",
    **kwargs
) -> SemanticIntegrationService:
    """Create semantic integration service with configuration from database"""
    import os
    from config import get_config

    # Get config from database if not explicitly provided
    if not aspnet_callback_url:
        _svc_cfg = get_config().service_urls
        aspnet_callback_url = _svc_cfg.backend_url  # NO FALLBACKS

    if not aspnet_api_key:
        aspnet_api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")

    config = SemanticIntelligenceConfig(
        aspnet_callback_url=aspnet_callback_url,
        aspnet_api_key=aspnet_api_key,
        **kwargs
    )

    return SemanticIntegrationService(config)