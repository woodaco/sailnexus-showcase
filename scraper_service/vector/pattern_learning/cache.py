"""Local cache + metrics mixin for PatternLearningService."""

import time
from typing import Dict, Optional, Any

import structlog

logger = structlog.get_logger(__name__)
# Local pattern cache: 1 hour TTL, capped at 1000 entries with a 20%
# eviction batch when the cap is hit. Tuned for a per-domain pattern
# library; larger caches push real Redis lookups out the back.
_LOCAL_CACHE_TTL_SECONDS = 3600
_LOCAL_CACHE_MAX_ENTRIES = 1000
_LOCAL_CACHE_EVICT_BATCH = 200


class CacheMetricsMixin:
    def _check_local_cache(self, cache_key: str) -> Optional[Dict[str, Any]]:
        """Check local pattern cache"""
        if cache_key in self.pattern_cache:
            cached_item = self.pattern_cache[cache_key]
            # Check if cache is still valid (1 hour TTL)
            if time.time() - cached_item['timestamp'] < _LOCAL_CACHE_TTL_SECONDS:
                return cached_item['data']
            else:
                # Remove expired cache
                del self.pattern_cache[cache_key]

        return None

    def _cache_locally(self, cache_key: str, data: Dict[str, Any]):
        """Cache pattern locally for quick access"""
        self.pattern_cache[cache_key] = {
            'data': data,
            'timestamp': time.time()
        }

        # Limit cache size
        if len(self.pattern_cache) > _LOCAL_CACHE_MAX_ENTRIES:
            # Remove oldest 20% of entries
            oldest_keys = sorted(
                self.pattern_cache.items(),
                key=lambda x: x[1]['timestamp']
            )[:_LOCAL_CACHE_EVICT_BATCH]

            for key, _ in oldest_keys:
                del self.pattern_cache[key]

    def get_learning_metrics(self) -> Dict[str, Any]:
        """Get pattern learning performance metrics"""
        metrics = self.learning_metrics.copy()

        # Calculate derived metrics
        total_requests = metrics['cache_hits'] + metrics['cache_misses']
        if total_requests > 0:
            metrics['cache_hit_rate'] = metrics['cache_hits'] / total_requests
            metrics['pattern_reuse_rate'] = metrics['patterns_reused'] / total_requests
        else:
            metrics['cache_hit_rate'] = 0.0
            metrics['pattern_reuse_rate'] = 0.0

        metrics['avg_time_saved_per_reuse'] = (
            metrics['total_time_saved'] / max(1, metrics['patterns_reused'])
        )

        return metrics

    def reset_metrics(self):
        """Reset learning metrics"""
        self.learning_metrics = {
            'patterns_stored': 0,
            'patterns_reused': 0,
            'cache_hits': 0,
            'cache_misses': 0,
            'total_time_saved': 0.0
        }
