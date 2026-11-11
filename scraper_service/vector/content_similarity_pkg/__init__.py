"""Sub-package for :mod:`vector.content_similarity_engine`.

The original 1154-line module was split into focused mixins. The public
import path ``from vector.content_similarity_engine import
ContentSimilarityEngine`` continues to work unchanged via re-export.
"""
from .base import _Base
from .search import _SearchMixin
from .clustering import _ClusteringMixin
from .analysis import _AnalysisMixin
from .pipelines import _PipelinesMixin


class ContentSimilarityEngine(
    _SearchMixin,
    _ClusteringMixin,
    _AnalysisMixin,
    _PipelinesMixin,
    _Base,
):
    """Advanced content similarity analysis with vector intelligence."""


__all__ = ["ContentSimilarityEngine"]
