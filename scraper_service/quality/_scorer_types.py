"""Shared dataclasses + enums for the ExtractionQualityScorer subsystem.

Extracted from extraction_quality_scorer.py to break the orchestrator ↔
mixin circular import. The orchestrator and the scoring mixins both
import from this module; nothing here imports either of them.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime
from enum import Enum
from typing import Any, Dict, List


class QualityDimension(Enum):
    COMPLETENESS = "completeness"
    ACCURACY = "accuracy"
    CONSISTENCY = "consistency"
    RICHNESS = "richness"
    FRESHNESS = "freshness"
    TRUSTWORTHINESS = "trustworthiness"


class QualityMetric(Enum):
    FIELD_COVERAGE = "field_coverage"
    FIELD_QUALITY = "field_quality"
    DATA_COHERENCE = "data_coherence"
    INFORMATION_DENSITY = "information_density"
    CONTENT_UNIQUENESS = "content_uniqueness"
    TEMPORAL_RELEVANCE = "temporal_relevance"
    SOURCE_RELIABILITY = "source_reliability"


@dataclass
class QualityScore:
    """Individual quality score for a dimension"""
    dimension: QualityDimension
    score: float
    confidence: float
    contributing_metrics: Dict[QualityMetric, float]
    issues: List[str]
    suggestions: List[str]
    metadata: Dict[str, Any] = field(default_factory=dict)


@dataclass
class OverallQualityAssessment:
    """Complete quality assessment"""
    overall_score: float
    confidence: float
    dimension_scores: Dict[QualityDimension, QualityScore]
    quality_grade: str
    is_acceptable: bool
    critical_issues: List[str]
    improvement_recommendations: List[str]
    processing_time_ms: float
    timestamp: datetime = field(default_factory=datetime.utcnow)
