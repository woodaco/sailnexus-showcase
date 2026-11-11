"""Enums and dataclasses for the semantic coordinator."""

from dataclasses import dataclass, field
from datetime import datetime
from enum import Enum
from typing import Any, Dict, List


class DecisionType(Enum):
    CONTENT_CLASSIFICATION = "content_classification"
    CLUSTERING_STRATEGY = "clustering_strategy"
    QUALITY_THRESHOLD = "quality_threshold"
    RESOURCE_ALLOCATION = "resource_allocation"
    EXTRACTION_STRATEGY = "extraction_strategy"
    DEDUPLICATION_METHOD = "deduplication_method"
    ENRICHMENT_PRIORITY = "enrichment_priority"


class IntelligenceLevel(Enum):
    BASIC = "basic"              # Simple rule-based decisions
    INTERMEDIATE = "intermediate" # Pattern-based decisions
    ADVANCED = "advanced"        # ML-based decisions
    EXPERT = "expert"            # Multi-factor optimization


@dataclass
class DecisionContext:
    """Context information for making intelligent decisions"""
    decision_type: DecisionType
    input_data: Dict[str, Any]
    current_state: Dict[str, Any]
    historical_patterns: Dict[str, Any]
    performance_metrics: Dict[str, Any]
    resource_constraints: Dict[str, Any]
    business_priorities: Dict[str, Any] = field(default_factory=dict)


@dataclass
class SemanticDecision:
    """Result of an intelligent decision"""
    decision_type: DecisionType
    recommendation: Dict[str, Any]
    confidence_score: float
    reasoning: List[str]
    expected_impact: Dict[str, Any]
    fallback_options: List[Dict[str, Any]]
    execution_priority: int
    resource_requirements: Dict[str, Any]
    created_at: datetime = field(default_factory=datetime.utcnow)


@dataclass
class PerformanceFeedback:
    """Feedback on decision performance for learning"""
    decision_id: str
    actual_outcome: Dict[str, Any]
    expected_outcome: Dict[str, Any]
    performance_delta: float
    execution_time_ms: float
    resource_usage: Dict[str, Any]
    success_indicators: List[str]
    failure_indicators: List[str]
