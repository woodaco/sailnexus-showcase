"""
Vector Optimization Service

 Qdrant collection management and optimization service.
Handles collection lifecycle, performance optimization, and intelligent resource management.
"""

from .discovery import DiscoveryMixin
from .scheduling import SchedulingMixin
from .optimization_ops import OptimizationOpsMixin


# NOTE on MRO: SchedulingMixin is listed BEFORE OptimizationOpsMixin so its
# bool-returning ``_optimize_collection_index`` / ``_cleanup_old_vectors`` /
# ``_rebuild_collection_index`` win method resolution. This matches the
# original module, where these were the second of two consecutive
# definitions inside the same class body.
class VectorOptimizationService(SchedulingMixin, OptimizationOpsMixin, DiscoveryMixin):
    """Advanced Qdrant collection optimization and management"""

    def __init__(self, vector_service=None):
        self.vector_service = vector_service
        self.optimization_config = {
            'auto_optimize_threshold': 10000,  # Points before auto-optimization
            'index_rebuild_threshold': 50000,  # Points before index rebuild
            'memory_threshold_mb': 1024,  # Memory usage threshold
            'cleanup_older_than_days': 30,  # Cleanup old vectors
            'batch_size': 1000,  # Batch size for operations
            'max_concurrent_operations': 5  # Max concurrent operations
        }
        self.optimization_metrics = {
            'optimizations_performed': 0,
            'collections_cleaned': 0,
            'memory_optimized_mb': 0,
            'index_rebuilds': 0,
            'total_points_processed': 0
        }
        self.collection_stats = {}
