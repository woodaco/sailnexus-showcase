"""
Production Scale Optimization System

Advanced optimization framework for scaling the adaptive sailboat discovery
system to production levels with performance tuning, resource management,
and intelligent load balancing.
"""

from collections import deque
from typing import Any, Callable, Dict

# Side-effect import preserved from original module-top.
from transport.http_pool import HttpClientKind, get_client  # noqa: F401

from config import config  # noqa: F401
from models.enums import ServiceStatus  # noqa: F401

from ._shared import (
    OptimizationConfig,
    OptimizationStrategy,
    PerformanceMode,
    logger,
)
from .metrics_collection import MetricsCollectionMixin
from .optimization_rules import OptimizationRulesMixin
from .lifecycle import LifecycleMixin

# Re-export the runtime helpers from the existing sibling module
from ..runtime_components import LoadBalancer, ConnectionPool, CacheManager  # noqa: F401


class ProductionOptimizer(LifecycleMixin, OptimizationRulesMixin, MetricsCollectionMixin):
    """
    Production-scale optimization system for the adaptive platform
    """

    def __init__(self, orchestrator=None, scheduler=None, predictor=None, monitor=None):
        self.orchestrator = orchestrator
        self.scheduler = scheduler
        self.predictor = predictor
        self.monitor = monitor

        # Optimization state
        self.current_config = OptimizationConfig(
            strategy=OptimizationStrategy.BALANCED,
            performance_mode=PerformanceMode.PRODUCTION
        )

        # Resource tracking
        self.resource_history = deque(maxlen=1000)
        self.performance_baselines = {}
        self.optimization_actions = deque(maxlen=500)

        # Optimization rules
        self.optimization_rules = self._initialize_optimization_rules()

        # Performance tuning parameters
        self.tuning_parameters = self._initialize_tuning_parameters()

        # Metrics tracking
        self.optimization_metrics = {
            'total_optimizations': 0,
            'successful_optimizations': 0,
            'performance_improvements': 0,
            'resource_savings': 0.0,
            'average_improvement': 0.0,
            'optimization_effectiveness': 0.0
        }

        # Load balancing and optimization components
        self.load_balancer = LoadBalancer()
        self.connection_pool = ConnectionPool()
        self.cache_manager = CacheManager()

        # Control flags
        self._optimizing = False
        self._optimization_task = None

        # Initialize baselines
        self._initialize_performance_baselines()

    def _initialize_optimization_rules(self) -> Dict[str, Callable]:
        """Initialize optimization rules for different scenarios"""
        return {
            'cpu_optimization': self._optimize_cpu_usage,
            'memory_optimization': self._optimize_memory_usage,
            'throughput_optimization': self._optimize_throughput,
            'latency_optimization': self._optimize_latency,
            'concurrency_optimization': self._optimize_concurrency,
            'queue_optimization': self._optimize_queue_management,
            'cache_optimization': self._optimize_caching,
            'connection_optimization': self._optimize_connections
        }

    def _initialize_tuning_parameters(self) -> Dict[str, Dict[str, Any]]:
        """Initialize tunable parameters for optimization"""
        return {
            'orchestrator': {
                'max_concurrent_discoveries': {'current': 20, 'min': 5, 'max': 100, 'step': 5},
                'discovery_timeout': {'current': 30, 'min': 10, 'max': 120, 'step': 10},
                'batch_size': {'current': 10, 'min': 1, 'max': 50, 'step': 5},
                'retry_attempts': {'current': 3, 'min': 1, 'max': 10, 'step': 1}
            },
            'scheduler': {
                'max_concurrent_tasks': {'current': 50, 'min': 10, 'max': 200, 'step': 10},
                'task_timeout': {'current': 300, 'min': 60, 'max': 900, 'step': 60},
                'queue_size_limit': {'current': 1000, 'min': 100, 'max': 5000, 'step': 100},
                'priority_boost_factor': {'current': 1.5, 'min': 1.0, 'max': 3.0, 'step': 0.1}
            },
            'predictor': {
                'cache_size': {'current': 1000, 'min': 100, 'max': 10000, 'step': 100},
                'batch_prediction_size': {'current': 50, 'min': 10, 'max': 200, 'step': 10},
                'model_update_interval': {'current': 3600, 'min': 600, 'max': 14400, 'step': 600},
                'confidence_threshold': {'current': 0.7, 'min': 0.5, 'max': 0.9, 'step': 0.05}
            },
            'system': {
                'connection_pool_size': {'current': 100, 'min': 20, 'max': 500, 'step': 20},
                'request_timeout': {'current': 30, 'min': 5, 'max': 120, 'step': 5},
                'rate_limit_per_domain': {'current': 30, 'min': 10, 'max': 100, 'step': 10},
                'memory_cache_size_mb': {'current': 500, 'min': 100, 'max': 2000, 'step': 100}
            }
        }

    def _initialize_performance_baselines(self):
        """Initialize performance baselines for comparison"""
        self.performance_baselines = {
            'response_time': 2.0,
            'throughput': 10.0,
            'error_rate': 0.05,
            'cpu_usage': 60.0,
            'memory_usage': 70.0,
            'discovery_success_rate': 0.85,
            'quality_score': 0.75
        }


# Global optimizer instance
production_optimizer = ProductionOptimizer()


async def initialize_production_optimizer(orchestrator=None, scheduler=None, predictor=None, monitor=None) -> bool:
    """Initialize the production optimizer"""
    try:
        global production_optimizer
        production_optimizer = ProductionOptimizer(orchestrator, scheduler, predictor, monitor)
        success = await production_optimizer.start_optimization()
        if success:
            logger.info("✅ Production Optimizer initialized and started successfully")
        return success
    except Exception as e:
        logger.error(f"Failed to initialize production optimizer: {e}")
        return False


def get_production_optimizer() -> ProductionOptimizer:
    """Get the global production optimizer instance"""
    return production_optimizer
