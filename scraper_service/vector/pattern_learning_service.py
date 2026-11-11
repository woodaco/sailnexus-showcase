"""
Pattern Learning Service

Advanced pattern learning and caching system using vector similarity.
Learns from successful extractions and reuses patterns for optimization.
"""

import structlog

logger = structlog.get_logger(__name__)
from .pattern_learning import (
    SignatureMixin,
    CacheMetricsMixin,
    CoreMixin,
    AdaptiveLearningMixin,
)
from .pattern_learning.cache import (
    _LOCAL_CACHE_TTL_SECONDS,
    _LOCAL_CACHE_MAX_ENTRIES,
    _LOCAL_CACHE_EVICT_BATCH,
)


class PatternLearningService(
    CoreMixin,
    SignatureMixin,
    CacheMetricsMixin,
    AdaptiveLearningMixin,
):
    """Advanced pattern learning with vector-based similarity matching"""

    def __init__(self, vector_service=None):
        self.vector_service = vector_service
        self.pattern_cache = {}
        self.learning_metrics = {
            'patterns_stored': 0,
            'patterns_reused': 0,
            'cache_hits': 0,
            'cache_misses': 0,
            'total_time_saved': 0.0
        }
        self._initialized = False


# Global instance
_pattern_learning_service = None


def get_pattern_learning_service():
    """Get the global pattern learning service instance"""
    global _pattern_learning_service
    if _pattern_learning_service is None:
        from services.vector_service import get_vector_service
        _pattern_learning_service = PatternLearningService(get_vector_service())
    return _pattern_learning_service


__all__ = [
    "PatternLearningService",
    "get_pattern_learning_service",
    "_LOCAL_CACHE_TTL_SECONDS",
    "_LOCAL_CACHE_MAX_ENTRIES",
    "_LOCAL_CACHE_EVICT_BATCH",
]
