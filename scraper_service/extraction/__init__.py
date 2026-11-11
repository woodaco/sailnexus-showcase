"""
Extraction Intelligence Layer

Hosts the remaining content-analysis helpers (content analyzer,
semantic classifier, strategy factory, JSON repair, image extractor,
etc.).

The heavy-weight ``LLMProcessor`` / ``prompt_builder`` /
``field_normalizer`` modules were removed in Phase 2e and replaced by
the DB-driven :mod:`extraction_pipeline` package. Callers that used to
import those names should import :class:`extraction_pipeline.ExtractionPipeline`
directly.
"""

from .content_analyzer import ContentAnalyzer
from .semantic_classifier import SemanticClassifier

__all__ = [
    'ContentAnalyzer',
    'SemanticClassifier',
]
