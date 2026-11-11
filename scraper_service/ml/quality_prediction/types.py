"""Enums and dataclasses for the quality prediction system."""

from datetime import datetime
from typing import Dict, List
from dataclasses import dataclass, field
from enum import Enum


class PredictionModel(Enum):
    """Types of quality prediction models"""
    DOMAIN_SPECIFIC = "domain_specific"
    CONTENT_BASED = "content_based"
    HYBRID = "hybrid"
    ENSEMBLE = "ensemble"


class QualityMetric(Enum):
    """Quality metrics for prediction"""
    EXTRACTION_SUCCESS = "extraction_success"
    DATA_COMPLETENESS = "data_completeness"
    STRUCTURE_VALIDITY = "structure_validity"
    CONTENT_RELEVANCE = "content_relevance"
    DUPLICATE_LIKELIHOOD = "duplicate_likelihood"


@dataclass
class QualityFeatures:
    """Feature set for quality prediction"""
    # URL and domain features
    domain: str
    url_depth: int
    url_parameters: int
    has_pagination: bool
    is_detail_page: bool

    # Content features
    content_length: int
    html_structure_score: float
    text_density: float
    image_count: int

    # Historical features
    domain_success_rate: float
    recent_extraction_quality: float
    time_since_last_success: float

    # Technical features
    response_time: float
    status_code: int
    content_encoding: str

    # Sailboat-specific features
    has_boat_keywords: bool
    has_price_indicators: bool
    has_specification_sections: bool
    has_contact_info: bool

    # Metadata
    timestamp: datetime = field(default_factory=datetime.utcnow)
    feature_version: str = "1.0"


@dataclass
class QualityPrediction:
    """Quality prediction result"""
    predicted_quality: float
    confidence_score: float
    quality_breakdown: Dict[QualityMetric, float]
    recommended_threshold: float
    processing_priority: int

    # Model information
    model_used: PredictionModel
    features_used: List[str]
    prediction_time: datetime = field(default_factory=datetime.utcnow)

    # Action recommendations
    should_process: bool = True
    recommended_strategy: str = "standard"
    fallback_strategies: List[str] = field(default_factory=list)
