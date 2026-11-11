"""Sub-package for :mod:`adaptive.learning_orchestrator`.

The original 1122-line module was split into focused mixin modules.
The public import path
``from adaptive.learning_orchestrator import LearningOrchestrator,
GlobalDiscoveryMetrics, AdaptiveLearningTask, global_orchestrator,
get_global_orchestrator, initialize_global_orchestrator``
continues to work unchanged via re-export.
"""
from .base import (
    AdaptiveLearningTask,
    GlobalDiscoveryMetrics,
    _OrchestratorBase,
)
from .coordination import _CoordinationMixin
from .task_processing import _TaskProcessingMixin
from .scheduling import _SchedulingMixin


class LearningOrchestrator(
    _CoordinationMixin,
    _TaskProcessingMixin,
    _SchedulingMixin,
    _OrchestratorBase,
):
    """Central orchestrator for learning in global sailboat discovery."""


# Module-level singleton (preserved).
global_orchestrator = LearningOrchestrator()


async def initialize_global_orchestrator() -> bool:
    """Initialize the global learning orchestrator."""
    return await global_orchestrator.initialize()


def get_global_orchestrator() -> LearningOrchestrator:
    """Get the global orchestrator instance."""
    return global_orchestrator


__all__ = [
    "AdaptiveLearningTask",
    "GlobalDiscoveryMetrics",
    "LearningOrchestrator",
    "global_orchestrator",
    "get_global_orchestrator",
    "initialize_global_orchestrator",
]
