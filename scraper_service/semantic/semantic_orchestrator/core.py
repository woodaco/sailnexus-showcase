"""
Semantic Intelligence Orchestrator

Central coordinator for all semantic intelligence operations. Manages the interaction
between clustering, market analysis, recommendations, and adaptive learning systems.
Provides a single interface for complex semantic intelligence workflows.
"""

import logging
import time
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

# Import semantic components
try:
    from ..semantic_clustering_engine import SemanticClusteringEngine
    from ..semantic_coordinator import SemanticCoordinator
    from ..market_intelligence_analyzer import MarketIntelligenceAnalyzer
    from ..learning_system import LearningSystem, LearningMode
    from ..semantic_search_recommendation_engine import (
        SemanticSearchRecommendationEngine,
    )
    SEMANTIC_COMPONENTS_AVAILABLE = True
except ImportError as e:
    logger.error(f"Semantic components not available: {e}")
    SEMANTIC_COMPONENTS_AVAILABLE = False

try:
    from services.vector_service import VectorService
    SERVICES_AVAILABLE = True
except ImportError as e:
    logger.warning(f"Some services not available for semantic orchestrator: {e}")
    SERVICES_AVAILABLE = False

# Synchronous in-process enrichment has been removed. The orchestrator keeps
# an ``enrichment_service`` parameter for API stability but no longer uses it.
EnrichmentService = object  # type: ignore[assignment,misc]

from .handlers import SemanticOrchestratorHandlersMixin
from .models import (
    OperationType,
    OrchestrationMode,
    OrchestrationRequest,
    OrchestrationResult,
)


class SemanticIntelligenceOrchestrator(SemanticOrchestratorHandlersMixin):
    """
    Central orchestrator for all semantic intelligence operations.
    Coordinates clustering, market analysis, recommendations, and adaptive learning.
    """

    def __init__(
        self,
        vector_service: Optional[VectorService] = None,
        enrichment_service: Optional[EnrichmentService] = None
    ):
        self.vector_service = vector_service
        self.enrichment_service = enrichment_service

        # Initialize semantic intelligence components
        self.clustering_engine = None
        self.intelligence_coordinator = None
        self.market_intelligence = None
        self.learning_system = None
        self.search_engine = None

        # Orchestration state
        self.active_operations = {}
        self.operation_history = []
        self.performance_metrics = {
            'total_operations': 0,
            'successful_operations': 0,
            'failed_operations': 0,
            'avg_processing_time_ms': 0.0,
            'operations_by_type': {},
            'components_usage': {}
        }

        # Configuration
        self.max_concurrent_operations = 5
        self.operation_timeout_seconds = 300  # 5 minutes
        self.enable_performance_monitoring = True

    async def initialize(self) -> bool:
        """Initialize the semantic intelligence orchestrator"""
        try:
            logger.info("Initializing Semantic Intelligence Orchestrator")

            if not SEMANTIC_COMPONENTS_AVAILABLE:
                logger.error("Semantic intelligence components not available")
                return False

            # Initialize all semantic components
            self.clustering_engine = SemanticClusteringEngine(vector_service=self.vector_service)
            await self.clustering_engine.initialize()

            self.intelligence_coordinator = SemanticCoordinator()
            await self.intelligence_coordinator.initialize()

            self.market_intelligence = MarketIntelligenceAnalyzer(
                vector_service=self.vector_service,
                clustering_engine=self.clustering_engine
            )
            await self.market_intelligence.initialize()

            self.learning_system = LearningSystem(learning_mode=LearningMode.HYBRID)
            await self.learning_system.initialize()

            self.search_engine = SemanticSearchRecommendationEngine(
                vector_service=self.vector_service,
                clustering_engine=self.clustering_engine,
                market_intelligence=self.market_intelligence,
                learning_system=self.learning_system
            )
            await self.search_engine.initialize()

            # Cross-link components for better coordination
            await self._setup_component_integration()

            logger.info("Semantic Orchestrator initialized successfully")
            return True

        except Exception as e:
            logger.error(f"Failed to initialize semantic intelligence orchestrator: {e}")
            return False

    async def process_request(self, request: OrchestrationRequest) -> OrchestrationResult:
        """
        Process a semantic intelligence orchestration request.
        Main entry point for all semantic intelligence operations.
        """
        start_time = time.time()
        operation_id = f"{request.operation_type.value}_{request.run_id}_{int(start_time)}"

        try:
            logger.info(f"Starting orchestration operation: {operation_id}")

            # Validate request
            if not self._validate_request(request):
                return OrchestrationResult(
                    success=False,
                    operation_type=request.operation_type,
                    results={},
                    processing_time_ms=0.0,
                    components_used=[],
                    error_message="Invalid orchestration request"
                )

            # Track active operation
            self.active_operations[operation_id] = {
                'request': request,
                'start_time': start_time,
                'status': 'processing'
            }

            # Route to appropriate handler
            handler_results = await self._route_to_handler(request)

            # Calculate processing time
            processing_time = (time.time() - start_time) * 1000

            # Create result
            result = OrchestrationResult(
                success=handler_results.get('success', False),
                operation_type=request.operation_type,
                results=handler_results.get('results', {}),
                processing_time_ms=processing_time,
                components_used=handler_results.get('components_used', []),
                error_message=handler_results.get('error_message'),
                metadata={
                    'operation_id': operation_id,
                    'orchestration_mode': request.orchestration_mode.value,
                    'timestamp': datetime.now(timezone.utc).isoformat()
                }
            )

            # Update performance metrics
            await self._update_performance_metrics(result)

            # Store operation history
            self.operation_history.append({
                'operation_id': operation_id,
                'request': request.__dict__,
                'result': result.__dict__,
                'timestamp': datetime.now(timezone.utc)
            })

            # Clean up active operation
            self.active_operations.pop(operation_id, None)

            logger.info(f"Orchestration operation completed: {operation_id} in {processing_time:.1f}ms")

            return result

        except Exception as e:
            processing_time = (time.time() - start_time) * 1000
            logger.error(f"Orchestration operation failed: {operation_id} - {e}")

            # Clean up
            self.active_operations.pop(operation_id, None)

            return OrchestrationResult(
                success=False,
                operation_type=request.operation_type,
                results={},
                processing_time_ms=processing_time,
                components_used=[],
                error_message=str(e),
                metadata={'operation_id': operation_id}
            )

    async def process_full_analysis(
        self,
        data: List[Dict[str, Any]],
        run_id: int,
        scraper_id: int
    ) -> OrchestrationResult:
        """
        Perform semantic intelligence analysis.
        Combines clustering, market analysis, recommendations, and learning.
        """

        comprehensive_request = OrchestrationRequest(
            operation_type=OperationType.COMPREHENSIVE_ANALYSIS,
            data={'content_items': data},
            run_id=run_id,
            scraper_id=scraper_id,
            orchestration_mode=OrchestrationMode.PIPELINE
        )

        return await self.process_request(comprehensive_request)

    async def _route_to_handler(self, request: OrchestrationRequest) -> Dict[str, Any]:
        """Route request to appropriate handler based on operation type"""

        handler_map = {
            OperationType.CLUSTERING: self._handle_clustering_operation,
            OperationType.MARKET_ANALYSIS: self._handle_market_analysis_operation,
            OperationType.RECOMMENDATIONS: self._handle_recommendations_operation,
            OperationType.ADAPTIVE_LEARNING: self._handle_adaptive_learning_operation,
            OperationType.INTELLIGENT_DECISION: self._handle_decision_operation,
            OperationType.COMPREHENSIVE_ANALYSIS: self._handle_full_analysis_operation
        }

        handler = handler_map.get(request.operation_type)
        if not handler:
            raise ValueError(f"Unknown operation type: {request.operation_type}")

        return await handler(request)

    async def _setup_component_integration(self):
        """Setup integration between semantic intelligence components"""

        try:
            # Set up vector service integration
            if self.vector_service:
                if self.clustering_engine:
                    self.clustering_engine.vector_service = self.vector_service
                if self.search_engine:
                    self.search_engine.vector_service = self.vector_service
                if self.intelligence_coordinator:
                    self.intelligence_coordinator.vector_service = self.vector_service

            # Cross-link components for better coordination
            if self.clustering_engine and self.learning_system:
                self.learning_system.clustering_engine = self.clustering_engine

            if self.market_intelligence and self.search_engine:
                self.search_engine.market_intelligence = self.market_intelligence

            if self.intelligence_coordinator:
                self.intelligence_coordinator.clustering_engine = self.clustering_engine
                self.intelligence_coordinator.market_intelligence = self.market_intelligence
                self.intelligence_coordinator.learning_system = self.learning_system

            logger.info("Component integration setup completed")

        except Exception as e:
            logger.error(f"Failed to setup component integration: {e}")

    def _validate_request(self, request: OrchestrationRequest) -> bool:
        """Validate orchestration request"""

        if not isinstance(request.operation_type, OperationType):
            logger.error("Invalid operation type")
            return False

        if not request.data:
            logger.error("No data provided in request")
            return False

        return True

    async def _update_performance_metrics(self, result: OrchestrationResult):
        """Update orchestration performance metrics"""

        if not self.enable_performance_monitoring:
            return

        self.performance_metrics['total_operations'] += 1

        if result.success:
            self.performance_metrics['successful_operations'] += 1
        else:
            self.performance_metrics['failed_operations'] += 1

        # Update operation type counts
        op_type = result.operation_type.value
        self.performance_metrics['operations_by_type'][op_type] = \
            self.performance_metrics['operations_by_type'].get(op_type, 0) + 1

        # Update component usage
        for component in result.components_used:
            self.performance_metrics['components_usage'][component] = \
                self.performance_metrics['components_usage'].get(component, 0) + 1

        # Update average processing time
        total_ops = self.performance_metrics['total_operations']
        current_avg = self.performance_metrics['avg_processing_time_ms']
        new_avg = ((current_avg * (total_ops - 1)) + result.processing_time_ms) / total_ops
        self.performance_metrics['avg_processing_time_ms'] = new_avg

    async def get_orchestrator_status(self) -> Dict[str, Any]:
        """Get orchestrator status"""

        return {
            'orchestrator_status': {
                'components_available': SEMANTIC_COMPONENTS_AVAILABLE,
                'services_available': SERVICES_AVAILABLE,
                'active_operations': len(self.active_operations),
                'max_concurrent_operations': self.max_concurrent_operations,
                'operation_timeout_seconds': self.operation_timeout_seconds
            },
            'component_status': {
                'clustering_engine': self.clustering_engine is not None,
                'intelligence_coordinator': self.intelligence_coordinator is not None,
                'market_intelligence': self.market_intelligence is not None,
                'learning_system': self.learning_system is not None,
                'search_engine': self.search_engine is not None
            },
            'performance_metrics': self.performance_metrics,
            'operation_history_count': len(self.operation_history),
            'timestamp': datetime.now(timezone.utc).isoformat()
        }
