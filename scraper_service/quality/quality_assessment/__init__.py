"""Quality assessment pipeline split into types, stage processors,
recommendation generators, and the orchestrator class.

Re-exports the public surface at the original module path.
"""

from .types import (
    PipelineConfig,
    PipelineMode,
    PipelineResult,
    PipelineStage,
    StageResult,
)
from .pipeline import QualityAssessmentPipeline

__all__ = [
    "PipelineStage",
    "PipelineMode",
    "PipelineConfig",
    "PipelineResult",
    "StageResult",
    "QualityAssessmentPipeline",
]
