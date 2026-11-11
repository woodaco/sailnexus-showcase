"""Collaborative filtering sub-package: focused mixins composed by CollaborativeFilteringEngine."""

from .models import (
    SCIPY_AVAILABLE,
    UserInteractionData,
    SimilarUser,
    SimilarBoat,
    CollaborativeRecommendation,
)
from .engine import CollaborativeFilteringEngine
from .data_sync import DataSyncMixin
from .matrices import MatrixMixin
from .recommendations import RecommendationsMixin

__all__ = [
    "SCIPY_AVAILABLE",
    "UserInteractionData",
    "SimilarUser",
    "SimilarBoat",
    "CollaborativeRecommendation",
    "CollaborativeFilteringEngine",
    "DataSyncMixin",
    "MatrixMixin",
    "RecommendationsMixin",
]
