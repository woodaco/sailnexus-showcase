"""Compatibility shim — the original :mod:`quality_assessment_pipeline` was
split into the :mod:`quality.quality_assessment` sub-package. Re-exports the
public symbols at this module path.
"""

from .quality_assessment import (
    PipelineConfig,
    PipelineMode,
    PipelineResult,
    PipelineStage,
    QualityAssessmentPipeline,
    StageResult,
)

__all__ = [
    "PipelineStage",
    "PipelineMode",
    "PipelineConfig",
    "PipelineResult",
    "StageResult",
    "QualityAssessmentPipeline",
]
