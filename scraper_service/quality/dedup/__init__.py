"""
Duplicate detection mixins.

The `DuplicateDetector` class (in `quality/duplicate_detector.py`) is composed
from focused mixins defined in this package. All mixins assume the same
shared instance state established by `DuplicateDetector.__init__`
(`self.vector_service`, `self.similarity_thresholds`, `self.field_weights`,
`self.detection_history`, `self.known_duplicates_cache`,
`self.performance_metrics`, `self.enable_phonetic_matching`,
`self.enable_cross_source_detection`, `self.enable_price_trend_analysis`,
`self.max_cache_age_hours`, `self.boat_make_synonyms`,
`self.common_model_variations`, `self.price_anomaly_threshold`).
"""

from .string_similarity import StringSimilarityMixin
from .similarity_methods import SimilarityMethodsMixin
from .cross_source import CrossSourceMixin
from .pattern_analysis import PatternAnalysisMixin

__all__ = [
    "StringSimilarityMixin",
    "SimilarityMethodsMixin",
    "CrossSourceMixin",
    "PatternAnalysisMixin",
]
