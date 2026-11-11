"""Per-operation handler methods for the semantic orchestrator.

Mixin consumed by ``SemanticIntelligenceOrchestrator`` (in ``core``) so the
orchestrator class itself stays focused on lifecycle + dispatch + metrics.
"""

import asyncio
import logging
from datetime import datetime, timezone
from typing import Any, Dict, List

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

# Import semantic components (best-effort — guarded the same way the
# legacy module did so import-time failures don't break the package).
try:
    from ..semantic_clustering_engine import ClusteringConfig
    from ..semantic_coordinator import DecisionContext
    from ..semantic_search_recommendation_engine import (
        RecommendationRequest,
        RecommendationType,
        SearchContext,
    )
except ImportError:
    pass

from .models import OrchestrationMode, OrchestrationRequest


class SemanticOrchestratorHandlersMixin:
    """Per-OperationType handler methods for SemanticIntelligenceOrchestrator."""

    async def _handle_clustering_operation(self, request: OrchestrationRequest) -> Dict[str, Any]:
        """Handle semantic clustering operations"""

        if not self.clustering_engine:
            return {
                'success': False,
                'error_message': 'Clustering engine not available',
                'results': {},
                'components_used': []
            }

        try:
            content_items = request.data.get('content_items', [])
            config = ClusteringConfig()

            # Apply configuration if provided
            if request.config:
                config.min_cluster_size = request.config.get('min_cluster_size', config.min_cluster_size)
                config.max_clusters = request.config.get('max_clusters', config.max_clusters)
                config.similarity_threshold = request.config.get('similarity_threshold', config.similarity_threshold)

            # Perform clustering
            clustering_result = await self.clustering_engine.cluster_content_semantically(
                content_items, config
            )

            return {
                'success': clustering_result.success,
                'results': {
                    'clusters_found': len(clustering_result.clusters),
                    'algorithm_used': clustering_result.algorithm_used,
                    'silhouette_score': clustering_result.silhouette_score,
                    'clusters': [cluster.__dict__ for cluster in clustering_result.clusters],
                    'insights': clustering_result.insights,
                    'confidence_score': clustering_result.confidence_score
                },
                'components_used': ['semantic_clustering_engine'],
                'error_message': None if clustering_result.success else 'Clustering operation failed'
            }

        except Exception as e:
            logger.error(f"Clustering operation handler failed: {e}")
            return {
                'success': False,
                'error_message': str(e),
                'results': {},
                'components_used': ['semantic_clustering_engine']
            }

    async def _handle_market_analysis_operation(self, request: OrchestrationRequest) -> Dict[str, Any]:
        """Handle market intelligence analysis operations"""

        if not self.market_intelligence:
            return {
                'success': False,
                'error_message': 'Market intelligence analyzer not available',
                'results': {},
                'components_used': []
            }

        try:
            market_data = request.data.get('market_data', [])
            analysis_scope = request.config.get('analysis_scope', 'comprehensive')

            # Perform market analysis
            market_analysis = await self.market_intelligence.analyze_market(
                market_data, analysis_scope
            )

            return {
                'success': True,
                'results': market_analysis,
                'components_used': ['market_intelligence_analyzer'],
                'error_message': None
            }

        except Exception as e:
            logger.error(f"Market analysis operation handler failed: {e}")
            return {
                'success': False,
                'error_message': str(e),
                'results': {},
                'components_used': ['market_intelligence_analyzer']
            }

    async def _handle_recommendations_operation(self, request: OrchestrationRequest) -> Dict[str, Any]:
        """Handle recommendations operations"""

        if not self.search_engine:
            return {
                'success': False,
                'error_message': 'Semantic search engine not available',
                'results': {},
                'components_used': []
            }

        try:
            user_preferences = request.data.get('user_preferences', {})
            recommendation_type = request.config.get('recommendation_type', 'personalized')
            context = request.config.get('context', 'buyer')
            max_recommendations = request.config.get('max_recommendations', 10)

            # Create recommendation request
            rec_request = RecommendationRequest(
                user_preferences=user_preferences,
                recommendation_type=RecommendationType(recommendation_type),
                context=SearchContext(context),
                max_recommendations=max_recommendations
            )

            # Generate recommendations
            recommendations = await self.search_engine.get_recommendations(rec_request)

            return {
                'success': True,
                'results': {
                    'recommendation_type': recommendations.recommendation_type.value,
                    'confidence_score': recommendations.confidence_score,
                    'total_recommendations': len(recommendations.recommendations),
                    'recommendations': [rec.__dict__ for rec in recommendations.recommendations],
                    'market_context': recommendations.market_context,
                    'personalization_factors': recommendations.personalization_factors,
                    'explanation': recommendations.explanation,
                    'related_searches': recommendations.related_searches
                },
                'components_used': ['semantic_search_recommendation_engine'],
                'error_message': None
            }

        except Exception as e:
            logger.error(f"Recommendations operation handler failed: {e}")
            return {
                'success': False,
                'error_message': str(e),
                'results': {},
                'components_used': ['semantic_search_recommendation_engine']
            }

    async def _handle_adaptive_learning_operation(self, request: OrchestrationRequest) -> Dict[str, Any]:
        """Handle adaptive learning operations"""

        if not self.learning_system:
            return {
                'success': False,
                'error_message': 'Adaptive learning system not available',
                'results': {},
                'components_used': []
            }

        try:
            session_data = request.data.get('session_data', {})
            outcomes = request.data.get('outcomes', {})
            performance_metrics = request.data.get('performance_metrics', {})

            # Perform learning from session
            learning_results = await self.learning_system.learn_from_scraping_session(
                session_data, outcomes, performance_metrics
            )

            return {
                'success': True,
                'results': learning_results,
                'components_used': ['learning_system'],
                'error_message': None
            }

        except Exception as e:
            logger.error(f"Adaptive learning operation handler failed: {e}")
            return {
                'success': False,
                'error_message': str(e),
                'results': {},
                'components_used': ['learning_system']
            }

    async def _handle_decision_operation(self, request: OrchestrationRequest) -> Dict[str, Any]:
        """Handle intelligent decision operations"""

        if not self.intelligence_coordinator:
            return {
                'success': False,
                'error_message': 'Semantic intelligence coordinator not available',
                'results': {},
                'components_used': []
            }

        try:
            context_data = request.data.get('context', {})
            decision_type = request.config.get('decision_type', 'extraction_strategy')

            # Create decision context
            decision_context = DecisionContext(
                context_data=context_data,
                decision_type=decision_type,
                timestamp=datetime.now(timezone.utc)
            )

            # Make decision
            decision = await self.intelligence_coordinator.make_decision(decision_context)

            return {
                'success': True,
                'results': {
                    'decision_type': decision.decision_type,
                    'recommended_action': decision.recommended_action,
                    'confidence_score': decision.confidence_score,
                    'reasoning': decision.reasoning,
                    'alternative_actions': decision.alternative_actions,
                    'expected_outcome': decision.expected_outcome,
                    'risk_assessment': decision.risk_assessment,
                    'implementation_details': decision.implementation_details
                },
                'components_used': ['semantic_coordinator'],
                'error_message': None
            }

        except Exception as e:
            logger.error(f"Intelligent decision operation handler failed: {e}")
            return {
                'success': False,
                'error_message': str(e),
                'results': {},
                'components_used': ['semantic_coordinator']
            }

    async def _handle_full_analysis_operation(self, request: OrchestrationRequest) -> Dict[str, Any]:
        """Handle analysis operations combining multiple components"""

        try:
            content_items = request.data.get('content_items', [])

            if not content_items:
                return {
                    'success': False,
                    'error_message': 'No content items provided for comprehensive analysis',
                    'results': {},
                    'components_used': []
                }

            # Determine processing mode
            if request.orchestration_mode == OrchestrationMode.PARALLEL:
                return await self._handle_parallel_full_analysis(content_items, request)
            else:
                return await self._handle_sequential_full_analysis(content_items, request)

        except Exception as e:
            logger.error(f"Full analysis operation handler failed: {e}")
            return {
                'success': False,
                'error_message': str(e),
                'results': {},
                'components_used': []
            }

    async def _handle_sequential_full_analysis(
        self,
        content_items: List[Dict[str, Any]],
        request: OrchestrationRequest
    ) -> Dict[str, Any]:
        """Handle analysis sequentially"""

        results = {}
        components_used = []

        try:
            # Step 1: Semantic Clustering
            if self.clustering_engine:
                logger.info("Step 1: Performing semantic clustering")
                clustering_result = await self.clustering_engine.cluster_content_semantically(
                    content_items, ClusteringConfig()
                )
                results['clustering'] = clustering_result.__dict__
                components_used.append('semantic_clustering_engine')

            # Step 2: Market Intelligence Analysis
            if self.market_intelligence and content_items:
                logger.info("Step 2: Performing market intelligence analysis")
                market_analysis = await self.market_intelligence.analyze_market(
                    content_items, 'comprehensive'
                )
                results['market_intelligence'] = market_analysis
                components_used.append('market_intelligence_analyzer')

            # Step 3: Generate Intelligent Insights
            if self.intelligence_coordinator:
                logger.info("Step 3: Generating intelligent insights")
                context_data = {
                    'clustering_results': results.get('clustering'),
                    'market_analysis': results.get('market_intelligence'),
                    'content_items_count': len(content_items)
                }

                decision_context = DecisionContext(
                    context_data=context_data,
                    decision_type='comprehensive_analysis',
                    timestamp=datetime.now(timezone.utc)
                )

                decision = await self.intelligence_coordinator.make_decision(decision_context)
                results['intelligent_insights'] = decision.__dict__
                components_used.append('semantic_coordinator')

            # Step 4: Adaptive Learning (if session data available)
            if self.learning_system and request.data.get('session_data'):
                logger.info("Step 4: Performing adaptive learning")
                learning_results = await self.learning_system.learn_from_scraping_session(
                    request.data.get('session_data', {}),
                    results,
                    {'comprehensive_analysis_score': 0.8}
                )
                results['adaptive_learning'] = learning_results
                components_used.append('learning_system')

            return {
                'success': True,
                'results': results,
                'components_used': components_used,
                'error_message': None
            }

        except Exception as e:
            logger.error(f"Sequential comprehensive analysis failed: {e}")
            return {
                'success': False,
                'error_message': str(e),
                'results': results,
                'components_used': components_used
            }

    async def _handle_parallel_full_analysis(
        self,
        content_items: List[Dict[str, Any]],
        request: OrchestrationRequest
    ) -> Dict[str, Any]:
        """Handle analysis in parallel where possible"""

        tasks = []
        components_used = []

        try:
            # Create parallel tasks for independent operations
            if self.clustering_engine:
                tasks.append(('clustering', self.clustering_engine.cluster_content_semantically(
                    content_items, ClusteringConfig()
                )))
                components_used.append('semantic_clustering_engine')

            if self.market_intelligence:
                tasks.append(('market_intelligence', self.market_intelligence.analyze_market(
                    content_items, 'comprehensive'
                )))
                components_used.append('market_intelligence_analyzer')

            # Execute parallel tasks
            if tasks:
                logger.info(f"Executing {len(tasks)} parallel analysis tasks")
                results = {}

                # Use asyncio.gather for parallel execution
                task_results = await asyncio.gather(*[task[1] for task in tasks], return_exceptions=True)

                # Process results
                for i, (task_name, _) in enumerate(tasks):
                    task_result = task_results[i]
                    if isinstance(task_result, Exception):
                        logger.error(f"Parallel task {task_name} failed: {task_result}")
                        results[task_name] = {'error': str(task_result)}
                    else:
                        if hasattr(task_result, '__dict__'):
                            results[task_name] = task_result.__dict__
                        else:
                            results[task_name] = task_result

                # Sequential dependent operations
                if self.intelligence_coordinator:
                    logger.info("Performing intelligent decision making based on parallel results")
                    context_data = {
                        'clustering_results': results.get('clustering'),
                        'market_analysis': results.get('market_intelligence'),
                        'content_items_count': len(content_items)
                    }

                    decision_context = DecisionContext(
                        context_data=context_data,
                        decision_type='comprehensive_analysis',
                        timestamp=datetime.now(timezone.utc)
                    )

                    decision = await self.intelligence_coordinator.make_decision(decision_context)
                    results['intelligent_insights'] = decision.__dict__
                    components_used.append('semantic_coordinator')

                return {
                    'success': True,
                    'results': results,
                    'components_used': components_used,
                    'error_message': None
                }

        except Exception as e:
            logger.error(f"Parallel comprehensive analysis failed: {e}")
            return {
                'success': False,
                'error_message': str(e),
                'results': {},
                'components_used': components_used
            }
