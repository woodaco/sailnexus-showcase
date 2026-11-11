"""Vector optimization service sub-package: focused mixins composed by VectorOptimizationService."""

from .engine import VectorOptimizationService
from .discovery import DiscoveryMixin
from .optimization_ops import OptimizationOpsMixin
from .scheduling import SchedulingMixin

__all__ = [
    "VectorOptimizationService",
    "DiscoveryMixin",
    "OptimizationOpsMixin",
    "SchedulingMixin",
]
