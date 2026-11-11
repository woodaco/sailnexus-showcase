"""
AdaptiveLearningResultData class from models.py
"""
from typing import List, Optional
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class LearningAdaptationData(BaseScraperModel):
    """Matches LearningAdaptation entity"""
    adaptation_type: str = ""
    adaptation_description: str = ""
    applied_at: str = ""
    effectiveness_score: float = 0.0


class LearningOutcomeData(BaseScraperModel):
    """Matches LearningOutcome entity"""
    outcome_type: str = ""
    outcome_description: str = ""
    success_rate: float = 0.0
    impact_score: float = 0.0


class LearningPerformanceMetricsData(BaseScraperModel):
    """Matches LearningPerformanceMetrics entity"""
    response_time_ms: int = 0
    processing_time_ms: int = 0
    memory_usage_mb: Optional[float] = None
    cpu_usage_percent: Optional[float] = None
    accuracy_score: float = 0.0
    error_rate: float = 0.0


class LearningRecommendationData(BaseScraperModel):
    """Matches LearningRecommendation entity"""
    recommendation_type: str = ""
    recommendation: str = ""
    priority: str = ""
    expected_benefit: Optional[str] = None


class AdaptiveLearningResultData(BaseScraperModel):
    """Matches AdaptiveLearningResult entity exactly"""
    learning_event_id: str
    learning_value: float = 0.0
    new_rules_created: int = 0
    adaptations_applied: int = 0
    performance_improvement: float = 0.0
    patterns_discovered: int = 0
    model_updates: int = 0
    confidence_score: float = 0.0
    
    # Navigation properties
    adaptations: List[LearningAdaptationData] = Field(default_factory=list)
    outcomes: List[LearningOutcomeData] = Field(default_factory=list)
    performance_metrics: Optional[LearningPerformanceMetricsData] = None
    recommendations: List[LearningRecommendationData] = Field(default_factory=list)