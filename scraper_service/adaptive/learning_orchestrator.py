"""Learning Orchestrator — re-export shim.

The implementation lives in :mod:`adaptive.learning_orchestrator_pkg`,
split across focused mixin modules:

- ``base``           : init, initialize(), state loading, worker bootstrap,
                       shutdown, status reporting, dataclasses
- ``coordination``   : cross-component learning coordination, discovery
                       wiring, ASP.NET backend callback, seed-URL fetch
- ``task_processing``: worker loop, per-task-type processors (discovery,
                       extraction, enrichment, quality analysis), URL
                       prioritization, enrichment helpers
- ``scheduling``     : background schedulers, performance monitor,
                       quality-improvement loop, autoscaler
"""
from adaptive.learning_orchestrator_pkg import (
    AdaptiveLearningTask,
    GlobalDiscoveryMetrics,
    LearningOrchestrator,
    get_global_orchestrator,
    global_orchestrator,
    initialize_global_orchestrator,
)

__all__ = [
    "AdaptiveLearningTask",
    "GlobalDiscoveryMetrics",
    "LearningOrchestrator",
    "get_global_orchestrator",
    "global_orchestrator",
    "initialize_global_orchestrator",
]
