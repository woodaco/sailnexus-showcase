"""
Semantic Coordinator

Central coordination system that orchestrates real-time semantic analysis across
the entire scraping pipeline. Makes decisions about content classification,
clustering, quality assessment, and resource allocation based on semantic understanding
and market intelligence.

This coordinator acts as the "brain" of the semantic system, making real-time decisions
to optimize performance, quality, and business value.
"""

import time
from collections import defaultdict, deque
from typing import Any, Dict

import structlog

logger = structlog.get_logger(__name__)
from .semantic_clustering_engine import SemanticClusteringEngine, ClusteringAlgorithm  # noqa: F401
from .coordinator import (
    DecisionType,
    IntelligenceLevel,
    DecisionContext,
    SemanticDecision,
    PerformanceFeedback,
    DecisionEnginesMixin,
    AnalysisLearningMixin,
)


class SemanticCoordinator(DecisionEnginesMixin, AnalysisLearningMixin):
    """
    Central coordinator for semantic analysis that makes real-time decisions
    to optimize the entire scraping pipeline based on semantic understanding.
    """

    def __init__(
        self,
        clustering_engine: SemanticClusteringEngine = None,
        vector_service = None,
        intelligence_level: IntelligenceLevel = IntelligenceLevel.ADVANCED
    ):
        self.clustering_engine = clustering_engine
        self.vector_service = vector_service
        self.intelligence_level = intelligence_level

        # Decision tracking and learning
        self.decision_history = deque(maxlen=10000)
        self.performance_feedback = deque(maxlen=5000)
        self.decision_patterns = defaultdict(list)
        self.success_patterns = defaultdict(dict)

        # Real-time state management
        self.current_workload = {}
        self.resource_utilization = {}
        self.quality_trends = deque(maxlen=1000)
        self.performance_trends = deque(maxlen=1000)

        # Decision engines for different types
        self.decision_engines = {
            DecisionType.CONTENT_CLASSIFICATION: self._decide_content_classification,
            DecisionType.CLUSTERING_STRATEGY: self._decide_clustering_strategy,
            DecisionType.QUALITY_THRESHOLD: self._decide_quality_threshold,
            DecisionType.RESOURCE_ALLOCATION: self._decide_resource_allocation,
            DecisionType.EXTRACTION_STRATEGY: self._decide_extraction_strategy,
            DecisionType.DEDUPLICATION_METHOD: self._decide_deduplication_method,
            DecisionType.ENRICHMENT_PRIORITY: self._decide_enrichment_priority
        }

        # Learning and adaptation
        self.learning_enabled = True
        self.adaptation_threshold = 0.1  # Minimum performance change to trigger adaptation
        self.confidence_threshold = 0.7  # Minimum confidence for decisions

        # Intelligence metrics
        self.intelligence_metrics = {
            'total_decisions': 0,
            'successful_decisions': 0,
            'failed_decisions': 0,
            'avg_confidence': 0.0,
            'avg_execution_time_ms': 0.0,
            'decision_accuracy': 0.0,
            'learning_iterations': 0,
            'pattern_recognitions': 0,
            'optimization_gains': 0.0
        }

        # Background tasks
        self.coordinator_tasks = []
        self.is_running = False

    async def initialize(self) -> bool:
        """Initialize the semantic intelligence coordinator"""
        try:
            logger.info("Initializing Semantic Intelligence Coordinator")

            if not self.clustering_engine:
                logger.warning("No clustering engine provided - some decisions will be limited")

            # Initialize decision patterns from historical data
            await self._load_historical_patterns()

            # Initialize success patterns
            await self._initialize_success_patterns()

            # Start background intelligence tasks
            await self._start_intelligence_tasks()

            self.is_running = True
            logger.info(f"Semantic Intelligence Coordinator initialized at {self.intelligence_level.value} level")

            return True

        except Exception as e:
            logger.error(f"Failed to initialize semantic intelligence coordinator: {e}")
            return False

    async def _load_historical_patterns(self) -> None:
        """Load decision patterns from historical data"""
        logger.info("Loading historical decision patterns")
    # Initialize from existing decision_patterns dict
    # Future: Could load from database/vector store

    async def _initialize_success_patterns(self) -> None:
        """Initialize pattern success tracking"""
        logger.info("Initializing success patterns")
        for decision_type in DecisionType:
            self.success_patterns[decision_type.value] = {
                'total_attempts': 0,
                'successes': 0,
                'success_rate': 0.0,
                'avg_confidence': 0.0
            }

    async def _start_intelligence_tasks(self) -> None:
        """Start background intelligence monitoring tasks"""
        logger.info("Starting intelligence background tasks")
    # Background tasks are optional - coordinator works without them
    # Future: Add periodic pattern analysis, metric collection

    async def make_decision(self, context: DecisionContext) -> SemanticDecision:
        """
        Make a decision based on context and learned patterns.
        This is the core intelligence function.
        """
        start_time = time.time()

        try:
            logger.debug(f"Making intelligent decision for {context.decision_type.value}")

            # Analyze current context
            context_analysis = await self._analyze_decision_context(context)

            # Get decision engine
            decision_engine = self.decision_engines.get(context.decision_type)
            if not decision_engine:
                logger.warning(f"No decision engine for {context.decision_type.value}")
                return self._create_fallback_decision(context)

            # Make the decision
            decision = await decision_engine(context, context_analysis)

            # Enhance decision with intelligence level considerations
            enhanced_decision = await self._enhance_decision_with_intelligence(decision, context)

            # Record decision for learning
            await self._record_decision(enhanced_decision, context, context_analysis)

            # Update metrics
            processing_time = (time.time() - start_time) * 1000
            await self._update_intelligence_metrics(enhanced_decision, processing_time)

            logger.debug(f"Decision made: {enhanced_decision.recommendation} "
                        f"(confidence: {enhanced_decision.confidence_score:.2f})")

            return enhanced_decision

        except Exception as e:
            logger.error(f"Intelligence decision failed: {e}")
            return self._create_error_decision(context, str(e))

    async def provide_performance_feedback(self, feedback: PerformanceFeedback):
        """Provide feedback on decision performance for learning"""
        try:
            self.performance_feedback.append(feedback)

            if self.learning_enabled:
                await self._learn_from_feedback(feedback)

                # Update success patterns
                await self._update_success_patterns(feedback)

                # Adapt strategies if needed
                await self._adapt_strategies_from_feedback(feedback)

            logger.debug(f"Performance feedback received for decision {feedback.decision_id}")

        except Exception as e:
            logger.error(f"Failed to process performance feedback: {e}")

    async def get_intelligence_insights(self) -> Dict[str, Any]:
        """Get insights about the intelligence system"""
        try:
            # Analyze decision patterns
            decision_analysis = await self._analyze_decision_patterns()

            # Analyze performance trends
            performance_analysis = await self._analyze_performance_trends()

            # Identify optimization opportunities
            optimization_opportunities = await self._identify_optimization_opportunities()

            # Generate recommendations
            strategic_recommendations = await self._generate_strategic_recommendations()

            return {
                'intelligence_overview': {
                    'level': self.intelligence_level.value,
                    'total_decisions': len(self.decision_history),
                    'active_patterns': len(self.decision_patterns),
                    'learning_enabled': self.learning_enabled,
                    'coordinator_running': self.is_running
                },
                'performance_metrics': self.intelligence_metrics,
                'decision_analysis': decision_analysis,
                'performance_trends': performance_analysis,
                'optimization_opportunities': optimization_opportunities,
                'strategic_recommendations': strategic_recommendations,
                'current_state': {
                    'workload': self.current_workload,
                    'resource_utilization': self.resource_utilization,
                    'recent_quality_trend': list(self.quality_trends)[-10:] if self.quality_trends else [],
                    'recent_performance_trend': list(self.performance_trends)[-10:] if self.performance_trends else []
                }
            }

        except Exception as e:
            logger.error(f"Failed to get intelligence insights: {e}")
            return {'error': str(e)}

    async def get_coordinator_status(self) -> Dict[str, Any]:
        """Get coordinator status"""
        return {
            'intelligence_level': self.intelligence_level.value,
            'is_running': self.is_running,
            'learning_enabled': self.learning_enabled,
            'decision_history_size': len(self.decision_history),
            'performance_feedback_size': len(self.performance_feedback),
            'active_patterns': len(self.decision_patterns),
            'metrics': self.intelligence_metrics,
            'current_workload': self.current_workload,
            'resource_utilization': self.resource_utilization
        }


__all__ = [
    "SemanticCoordinator",
    "DecisionType",
    "IntelligenceLevel",
    "DecisionContext",
    "SemanticDecision",
    "PerformanceFeedback",
]
