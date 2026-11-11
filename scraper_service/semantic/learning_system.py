"""
Learning System

Machine learning system that continuously improves scraping performance
through pattern recognition, strategy adaptation, and optimization.
The system learns from successes and failures to automatically enhance extraction
accuracy, efficiency, and business value over time.
"""

from datetime import datetime, timedelta, timezone
from typing import Any, Dict
from dataclasses import dataclass
from enum import Enum
from collections import defaultdict, deque
import statistics
import logging

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

# W4-23: SKLEARN_AVAILABLE was defined here but never read in this module.
# The canonical probe lives in `clustering/algorithms.py` (real
# ImportError-guarded). Removed.


class LearningObjective(Enum):
    EXTRACTION_ACCURACY = "extraction_accuracy"
    PROCESSING_SPEED = "processing_speed"
    BUSINESS_VALUE = "business_value"
    RESOURCE_EFFICIENCY = "resource_efficiency"
    QUALITY_SCORE = "quality_score"
    SUCCESS_RATE = "success_rate"


class AdaptationStrategy(Enum):
    GRADUAL = "gradual"           # Slow, stable improvements
    AGGRESSIVE = "aggressive"     # Fast adaptations, higher risk
    CONSERVATIVE = "conservative" # Minimal changes, maximum stability
    EXPERIMENTAL = "experimental" # Try new approaches regularly


class LearningMode(Enum):
    SUPERVISED = "supervised"       # Learn from labeled feedback
    UNSUPERVISED = "unsupervised"  # Pattern discovery
    REINFORCEMENT = "reinforcement" # Reward-based learning
    HYBRID = "hybrid"               # Combination of approaches


@dataclass
class LearningEvent:
    """Records a learning event for analysis"""
    event_id: str
    event_type: str
    context: Dict[str, Any]
    action_taken: Dict[str, Any]
    outcome: Dict[str, Any]
    performance_metrics: Dict[str, float]
    timestamp: datetime
    success: bool
    learning_value: float = 0.0


@dataclass
class AdaptationRule:
    """Defines how the system should adapt based on patterns"""
    rule_id: str
    condition: Dict[str, Any]
    adaptation: Dict[str, Any]
    confidence_threshold: float
    success_rate: float
    applications: int
    created_at: datetime
    last_used: datetime


@dataclass
class PerformanceModel:
    """ML model for predicting performance outcomes"""
    model_id: str
    objective: LearningObjective
    model_type: str
    accuracy: float
    feature_importance: Dict[str, float]
    training_samples: int
    last_trained: datetime
    predictions_made: int
    prediction_accuracy: float


from .learning import (
    FeatureExtractionMixin,
    SupervisedLearningMixin,
    UnsupervisedLearningMixin,
    ReinforcementLearningMixin,
    AdaptationRulesMixin,
    PatternDiscoveryMixin,
    StrategyPredictionMixin,
    AdaptationEngineMixin,
    LearningMetricsMixin,
    PersistenceMixin,
)


class LearningSystem(
    FeatureExtractionMixin,
    SupervisedLearningMixin,
    UnsupervisedLearningMixin,
    ReinforcementLearningMixin,
    AdaptationRulesMixin,
    PatternDiscoveryMixin,
    StrategyPredictionMixin,
    AdaptationEngineMixin,
    LearningMetricsMixin,
    PersistenceMixin,
):
    """
    Learning system that continuously improves scraping performance
    through pattern recognition and adaptation.

    Behavior is split across mixins in `scraper_service.semantic.learning`:
      - FeatureExtractionMixin (`learning/feature_extraction.py`)
      - SupervisedLearningMixin (`learning/supervised.py`)
      - UnsupervisedLearningMixin (`learning/unsupervised.py`)
      - ReinforcementLearningMixin (`learning/reinforcement.py`)
      - AdaptationRulesMixin (`learning/adaptation_rules.py`)
      - PatternDiscoveryMixin (`learning/pattern_discovery.py`)
      - StrategyPredictionMixin (`learning/strategy_prediction.py`)
      - AdaptationEngineMixin (`learning/adaptation_engine.py`)
      - LearningMetricsMixin (`learning/metrics.py`)
      - PersistenceMixin (`learning/persistence.py`)
    """

    def __init__(
        self,
        vector_service=None,
        clustering_engine=None,
        intelligence_coordinator=None,
        learning_mode: LearningMode = LearningMode.HYBRID
    ):
        self.vector_service = vector_service
        self.clustering_engine = clustering_engine
        self.intelligence_coordinator = intelligence_coordinator
        self.learning_mode = learning_mode
        
        # Learning data storage
        self.learning_events = deque(maxlen=100000)  # Large capacity for comprehensive learning
        self.adaptation_rules = {}
        self.performance_models = {}
        self.pattern_library = defaultdict(list)
        self.performance_history: Dict[str, deque] = {}

        # Learning configuration
        self.learning_objectives = [
            LearningObjective.EXTRACTION_ACCURACY,
            LearningObjective.BUSINESS_VALUE,
            LearningObjective.PROCESSING_SPEED,
            LearningObjective.QUALITY_SCORE
        ]
        self.adaptation_strategy = AdaptationStrategy.GRADUAL
        self.learning_rate = 0.1
        self.confidence_threshold = 0.7
        
        # Performance tracking
        self.baseline_metrics = {}
        self.current_metrics = {}
        self.improvement_history = defaultdict(list)
        self.adaptation_history = []
        
        # Learning algorithms
        self.feature_extractors = {
            'website_features': self._extract_website_features,
            'content_features': self._extract_content_features,
            'temporal_features': self._extract_temporal_features,
            'market_features': self._extract_market_features,
            'performance_features': self._extract_performance_features
        }
        
        # Model registry
        self.model_registry = {}
        self.model_performance = defaultdict(dict)
        
        # Learning metrics
        self.learning_metrics = {
            'total_learning_events': 0,
            'successful_adaptations': 0,
            'failed_adaptations': 0,
            'models_trained': 0,
            'patterns_discovered': 0,
            'rules_created': 0,
            'avg_improvement_rate': 0.0,
            'learning_efficiency': 0.0,
            'adaptation_success_rate': 0.0
        }
        
        # Background learning tasks
        self.learning_tasks = []
        self.is_learning_active = False
        self.continuous_learning_interval = 300  # 5 minutes
    
    async def initialize(self) -> bool:
        """Initialize the adaptive learning system"""
        try:
            logger.info("Initializing Adaptive Learning System")
            
            # Load historical learning data
            await self._load_historical_learning_data()
            
            # Initialize baseline performance metrics
            await self._initialize_baseline_metrics()
            
            # Load existing adaptation rules
            await self._load_adaptation_rules()
            
            # Initialize ML models
            await self._initialize_performance_models()
            
            # Start continuous learning if enabled
            await self._start_continuous_learning()
            
            self.is_learning_active = True
            logger.info(f"Adaptive Learning System initialized in {self.learning_mode.value} mode")
            
            return True
            
        except Exception as e:
            logger.error(f"Failed to initialize adaptive learning system: {e}")
            return False
    
    async def learn_from_recommendation_session(
        self,
        learning_data: Dict[str, Any],
    ) -> Dict[str, Any]:
        """Learn from a recommendation generation event.

        The recommendation engine calls this after each recommendation is
        produced so the learner can correlate request context (type,
        preferences) with result quality (count, confidence) and evolve
        future recommendation weights.

        Internally this is a lightweight wrapper over
        :meth:`learn_from_scraping_session` — a recommendation is just
        another "session" from the learner's perspective, with the
        request dict acting as ``session_data`` and the result dict as
        ``outcomes``. Keeping two public surfaces lets callers speak their
        own domain language without the learner duplicating state.
        """
        request = learning_data.get('request', {}) if isinstance(learning_data, dict) else {}
        result = learning_data.get('result', {}) if isinstance(learning_data, dict) else {}

        session_data = {
            'user_id': learning_data.get('user_id') if isinstance(learning_data, dict) else None,
            'type': 'recommendation',
            'context': request.get('context'),
            'preferences': request.get('preferences'),
            'urls': [],  # recommendation sessions don't scrape
        }
        outcomes = {
            'success': bool(result.get('success')),
            'recommendation_count': int(result.get('count', 0) or 0),
            'confidence': float(result.get('confidence', 0.0) or 0.0),
        }
        performance_metrics = {
            'confidence': outcomes['confidence'],
            'count': float(outcomes['recommendation_count']),
        }
        try:
            return await self.learn_from_scraping_session(
                session_data=session_data,
                outcomes=outcomes,
                performance_metrics=performance_metrics,
            )
        except Exception as exc:
            logger.debug(f"Recommendation learning deferred: {exc}")
            return {'learning_value': 0.0, 'deferred': True}

    async def learn_from_scraping_session(
        self,
        session_data: Dict[str, Any],
        outcomes: Dict[str, Any],
        performance_metrics: Dict[str, float]
    ) -> Dict[str, Any]:
        """
        Learn from a complete scraping session to improve future performance.
        This is the primary learning interface.
        """
        try:
            logger.debug(f"Learning from scraping session with {len(session_data.get('urls', []))} URLs")
            
            # Create learning event
            learning_event = await self._create_learning_event(
                session_data, outcomes, performance_metrics
            )
            
            # Store the event for analysis
            self.learning_events.append(learning_event)
            
            # Extract features for learning
            features = await self._extract_features(
                session_data, outcomes, performance_metrics
            )
            
            # Perform different types of learning
            learning_results = {}
            
            if self.learning_mode in [LearningMode.SUPERVISED, LearningMode.HYBRID]:
                learning_results['supervised'] = await self._perform_supervised_learning(
                    learning_event, features
                )
            
            if self.learning_mode in [LearningMode.UNSUPERVISED, LearningMode.HYBRID]:
                learning_results['unsupervised'] = await self._perform_unsupervised_learning(
                    learning_event, features
                )
            
            if self.learning_mode in [LearningMode.REINFORCEMENT, LearningMode.HYBRID]:
                learning_results['reinforcement'] = await self._perform_reinforcement_learning(
                    learning_event, features
                )
            
            # Update performance models
            await self._update_performance_models(learning_event, features)
            
            # Generate new adaptation rules
            new_rules = await self._generate_adaptation_rules(learning_event, features)
            
            # Apply immediate adaptations if confidence is high
            adaptations_applied = await self._apply_immediate_adaptations(
                learning_event, new_rules
            )
            
            # Update learning metrics
            await self._update_learning_metrics(learning_results, adaptations_applied)
            
            # Calculate learning value and improvement
            learning_value = await self._calculate_learning_value(
                learning_event, learning_results
            )
            
            learning_summary = {
                'learning_event_id': learning_event.event_id,
                'learning_value': learning_value,
                'learning_results': learning_results,
                'new_rules_created': len(new_rules),
                'adaptations_applied': len(adaptations_applied),
                'performance_improvement': await self._calculate_performance_improvement(
                    performance_metrics
                ),
                'patterns_discovered': await self._count_new_patterns(features),
                'model_updates': len([obj for obj in self.learning_objectives 
                                    if obj in learning_results.get('supervised', {})]),
                'recommendations': await self._generate_learning_recommendations(
                    learning_event, learning_results
                )
            }
            
            logger.info(f"Learning complete: value={learning_value:.3f}, "
                       f"rules={len(new_rules)}, adaptations={len(adaptations_applied)}")
            
            return learning_summary
            
        except Exception as e:
            logger.error(f"Learning from scraping session failed: {e}")
            return {
                'error': str(e),
                'learning_value': 0.0,
                'learning_results': {}
            }
    
    async def predict_optimal_strategy(
        self,
        context: Dict[str, Any]
    ) -> Dict[str, Any]:
        """
        Predict the optimal scraping strategy based on learned patterns.
        Uses ML models to recommend the best approach for given context.
        """
        try:
            logger.debug("Predicting optimal strategy based on learned patterns")
            
            # Extract features from context
            features = await self._extract_prediction_features(context)
            
            # Get predictions from all relevant models
            predictions = {}
            confidence_scores = {}
            
            for objective in self.learning_objectives:
                if objective in self.performance_models:
                    model_data = self.performance_models[objective]
                    
                    prediction, confidence = await self._predict_with_model(
                        model_data, features, objective
                    )
                    
                    predictions[objective.value] = prediction
                    confidence_scores[objective.value] = confidence
            
            # Find matching adaptation rules
            applicable_rules = await self._find_applicable_rules(context, features)
            
            # Generate strategy recommendations
            strategy_recommendations = await self._generate_strategy_recommendations(
                predictions, confidence_scores, applicable_rules, context
            )
            
            # Calculate overall confidence
            overall_confidence = statistics.mean(confidence_scores.values()) if confidence_scores else 0.5
            
            return {
                'recommended_strategy': strategy_recommendations,
                'predictions': predictions,
                'confidence_scores': confidence_scores,
                'overall_confidence': overall_confidence,
                'applicable_rules': [rule.rule_id for rule in applicable_rules],
                'reasoning': await self._explain_strategy_reasoning(
                    predictions, applicable_rules, strategy_recommendations
                ),
                'expected_performance': await self._estimate_expected_performance(
                    strategy_recommendations, predictions
                ),
                'risk_assessment': await self._assess_strategy_risk(
                    strategy_recommendations, confidence_scores
                )
            }
            
        except Exception as e:
            logger.error(f"Strategy prediction failed: {e}")
            return {
                'error': str(e),
                'recommended_strategy': {'fallback': True},
                'overall_confidence': 0.1
            }
    
    async def adapt_system_parameters(
        self,
        performance_feedback: Dict[str, Any],
        force_adaptation: bool = False
    ) -> Dict[str, Any]:
        """
        Adapt system parameters based on performance feedback.
        Automatically improves system configuration for better performance.
        """
        try:
            logger.debug("Adapting system parameters based on performance feedback")
            
            # Analyze current performance vs baseline
            performance_analysis = await self._analyze_performance_trends(performance_feedback)
            
            # Identify adaptation opportunities
            adaptation_opportunities = await self._identify_adaptation_opportunities(
                performance_analysis
            )
            
            # Filter by confidence and strategy
            viable_adaptations = await self._filter_viable_adaptations(
                adaptation_opportunities, force_adaptation
            )
            
            # Apply adaptations
            adaptations_applied = []
            adaptation_results = []
            
            for adaptation in viable_adaptations:
                try:
                    result = await self._apply_adaptation(adaptation)
                    if result.get('success'):
                        adaptations_applied.append(adaptation)
                        adaptation_results.append(result)
                        
                        # Record successful adaptation
                        await self._record_successful_adaptation(adaptation, result)
                        
                except Exception as e:
                    logger.warning(f"Adaptation failed: {adaptation['id']} - {e}")
                    await self._record_failed_adaptation(adaptation, str(e))
            
            # Update adaptation history
            self.adaptation_history.append({
                'timestamp': datetime.now(timezone.utc),
                'adaptations_applied': len(adaptations_applied),
                'total_opportunities': len(adaptation_opportunities),
                'success_rate': len(adaptations_applied) / len(adaptation_opportunities) if adaptation_opportunities else 0,
                'performance_improvement': await self._measure_adaptation_impact(adaptations_applied)
            })
            
            return {
                'adaptations_applied': len(adaptations_applied),
                'total_opportunities': len(adaptation_opportunities),
                'success_rate': len(adaptations_applied) / len(adaptation_opportunities) if adaptation_opportunities else 0,
                'adaptation_details': adaptation_results,
                'expected_improvements': await self._estimate_improvement_impact(adaptations_applied),
                'system_changes': await self._summarize_system_changes(adaptations_applied),
                'monitoring_recommendations': await self._generate_monitoring_recommendations(adaptations_applied)
            }
            
        except Exception as e:
            logger.error(f"System adaptation failed: {e}")
            return {
                'error': str(e),
                'adaptations_applied': 0,
                'success_rate': 0.0
            }
    
    async def discover_patterns(
        self,
        analysis_window_days: int = 30,
        min_pattern_strength: float = 0.6
    ) -> Dict[str, Any]:
        """
        Discover new patterns in scraping data that can improve performance.
        Uses unsupervised learning to find hidden insights.
        """
        try:
            logger.info(f"Discovering patterns from {analysis_window_days} days of data")
            
            # Get recent learning events
            cutoff_date = datetime.now(timezone.utc) - timedelta(days=analysis_window_days)
            recent_events = [
                event for event in self.learning_events 
                if event.timestamp >= cutoff_date
            ]
            
            if len(recent_events) < 10:
                return {
                    'patterns_discovered': 0,
                    'message': 'Insufficient data for pattern discovery'
                }
            
            # Extract features for pattern analysis
            feature_matrix = []
            event_metadata = []
            
            for event in recent_events:
                features = await self._extract_pattern_features(event)
                if features:
                    feature_matrix.append(features)
                    event_metadata.append(event)
            
            if not feature_matrix:
                return {
                    'patterns_discovered': 0,
                    'message': 'No valid features for pattern analysis'
                }
            
            # Perform pattern discovery
            patterns_discovered = []
            
            # Clustering-based pattern discovery
            clustering_patterns = await self._discover_clustering_patterns(
                feature_matrix, event_metadata, min_pattern_strength
            )
            patterns_discovered.extend(clustering_patterns)
            
            # Temporal pattern discovery
            temporal_patterns = await self._discover_temporal_patterns(
                recent_events, min_pattern_strength
            )
            patterns_discovered.extend(temporal_patterns)
            
            # Success factor analysis
            success_patterns = await self._discover_success_patterns(
                recent_events, min_pattern_strength
            )
            patterns_discovered.extend(success_patterns)
            
            # Market-based pattern discovery
            market_patterns = await self._discover_market_patterns(
                recent_events, min_pattern_strength
            )
            patterns_discovered.extend(market_patterns)
            
            # Store discovered patterns
            for pattern in patterns_discovered:
                await self._store_discovered_pattern(pattern)
            
            # Generate actionable insights
            actionable_insights = await self._generate_actionable_insights(patterns_discovered)
            
            # Update pattern library
            await self._update_pattern_library(patterns_discovered)
            
            return {
                'patterns_discovered': len(patterns_discovered),
                'analysis_window_days': analysis_window_days,
                'events_analyzed': len(recent_events),
                'pattern_categories': await self._categorize_patterns(patterns_discovered),
                'pattern_details': patterns_discovered,
                'actionable_insights': actionable_insights,
                'pattern_strength_distribution': await self._analyze_pattern_strengths(patterns_discovered),
                'business_impact_assessment': await self._assess_pattern_business_impact(patterns_discovered),
                'implementation_recommendations': await self._generate_pattern_implementation_recommendations(patterns_discovered)
            }
            
        except Exception as e:
            logger.error(f"Pattern discovery failed: {e}")
            return {
                'error': str(e),
                'patterns_discovered': 0
            }
    
    # Core learning algorithm implementations
    
    async def get_learning_system_status(self) -> Dict[str, Any]:
        """Get learning system status"""
        return {
            'learning_system_status': {
                'is_active': self.is_learning_active,
                'learning_mode': self.learning_mode.value,
                'adaptation_strategy': self.adaptation_strategy.value,
                'learning_rate': self.learning_rate
            },
            'data_status': {
                'learning_events': len(self.learning_events),
                'adaptation_rules': len(self.adaptation_rules),
                'performance_models': len(self.performance_models),
                'patterns_in_library': sum(len(patterns) for patterns in self.pattern_library.values() if isinstance(patterns, list))
            },
            'learning_metrics': self.learning_metrics,
            'model_performance': dict(self.model_performance),
            'recent_adaptations': len([
                adaptation for adaptation in self.adaptation_history[-10:]
                if isinstance(adaptation.get('timestamp'), datetime) and adaptation['timestamp'] >= datetime.now(timezone.utc) - timedelta(hours=24)
            ] if self.adaptation_history else []),
            'performance_trends': {
                objective.value: self.improvement_history[objective.value][-10:]
                for objective in self.learning_objectives
                if self.improvement_history[objective.value]
            }
        }

