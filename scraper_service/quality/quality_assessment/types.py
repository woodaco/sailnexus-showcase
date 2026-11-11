"""Dataclasses and enums for the quality-assessment pipeline."""

from dataclasses import dataclass, field
from enum import Enum
from typing import Any, Dict, List


class PipelineStage(Enum):
    """Quality assessment pipeline stages"""
    PREPROCESSING = "preprocessing"
    QUALITY_SCORING = "quality_scoring"
    CONTENT_VALIDATION = "content_validation"
    DUPLICATE_DETECTION = "duplicate_detection"
    DATA_ENRICHMENT = "data_enrichment"
    PATTERN_ANALYSIS = "pattern_analysis"
    REPORT_GENERATION = "report_generation"
    POSTPROCESSING = "postprocessing"


class PipelineMode(Enum):
    """Pipeline execution modes"""
    FAST = "fast"           # Basic quality checks only
    STANDARD = "standard"   # Comprehensive quality assessment
    THOROUGH = "thorough"   # Deep analysis with ML features
    REAL_TIME = "real_time" # Optimized for real-time processing


@dataclass
class PipelineConfig:
    """Configuration for quality assessment pipeline"""
    mode: PipelineMode = PipelineMode.STANDARD
    stages_enabled: Dict[PipelineStage, bool] = field(default_factory=lambda: {
        PipelineStage.PREPROCESSING: True,
        PipelineStage.QUALITY_SCORING: True,
        PipelineStage.CONTENT_VALIDATION: True,
        PipelineStage.DUPLICATE_DETECTION: True,
        PipelineStage.DATA_ENRICHMENT: False,  # Optional by default
        PipelineStage.PATTERN_ANALYSIS: True,
        PipelineStage.REPORT_GENERATION: True,
        PipelineStage.POSTPROCESSING: True
    })
    quality_thresholds: Dict[str, float] = field(default_factory=lambda: {
        'minimum_overall_score': 60.0,
        'acceptable_score': 75.0,
        'excellent_score': 90.0,
        'duplicate_similarity_threshold': 0.85,
        'validation_error_threshold': 3
    })
    batch_size: int = 100
    max_concurrent_workers: int = 5
    timeout_seconds: int = 300
    enable_ml_features: bool = True
    save_intermediate_results: bool = False
    parallel_processing: bool = True


@dataclass
class PipelineResult:
    """Results from quality assessment pipeline"""
    records_processed: int = 0
    processing_time_ms: float = 0.0
    stage_results: Dict[PipelineStage, Dict[str, Any]] = field(default_factory=dict)
    quality_summary: Dict[str, Any] = field(default_factory=dict)
    validation_summary: Dict[str, Any] = field(default_factory=dict)
    duplicate_summary: Dict[str, Any] = field(default_factory=dict)
    enrichment_summary: Dict[str, Any] = field(default_factory=dict)
    pattern_analysis: Dict[str, Any] = field(default_factory=dict)
    recommendations: List[Dict[str, Any]] = field(default_factory=list)
    errors: List[str] = field(default_factory=list)
    warnings: List[str] = field(default_factory=list)
    metadata: Dict[str, Any] = field(default_factory=dict)


@dataclass
class StageResult:
    """Result from individual pipeline stage"""
    stage: PipelineStage
    success: bool
    processing_time_ms: float
    records_processed: int
    data: Dict[str, Any] = field(default_factory=dict)
    errors: List[str] = field(default_factory=list)
    warnings: List[str] = field(default_factory=list)
