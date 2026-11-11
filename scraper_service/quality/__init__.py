"""
Quality Assurance Layer
 content quality assessment, validation, and enhancement.
Ensures scraped data meets high quality standards through multiple validation stages.
"""

from .content_validator import ContentValidator, ValidationResult, ValidationRule
from .extraction_quality_scorer import ExtractionQualityScorer, QualityScore, QualityMetric
from .duplicate_detector import DuplicateDetector, DuplicateResult, SimilarityMethod
from .spec_normalization import DataEnrichmentPipeline, EnrichmentResult, EnrichmentStage

__all__ = [
    'ContentValidator',
    'ValidationResult',
    'ValidationRule',
    'ExtractionQualityScorer',
    'QualityScore',
    'QualityMetric',
    'DuplicateDetector',
    'DuplicateResult',
    'SimilarityMethod',
    'DataEnrichmentPipeline',
    'EnrichmentResult',
    'EnrichmentStage'
]