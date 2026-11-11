"""Shared imports, logger, and dataclasses for collaborative filtering."""

import logging
from dataclasses import dataclass
from datetime import datetime

try:
    from scipy.sparse import csr_matrix, lil_matrix
    from sklearn.metrics.pairwise import cosine_similarity
    from sklearn.neighbors import NearestNeighbors
    SCIPY_AVAILABLE = True
except ImportError:
    SCIPY_AVAILABLE = False
    csr_matrix = None
    lil_matrix = None
    cosine_similarity = None
    NearestNeighbors = None

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)


@dataclass
class UserInteractionData:
    """User interaction data for collaborative filtering"""
    user_id: str
    boat_id: int
    interaction_score: float  # Combined score from clicks, likes, views
    timestamp: datetime
    interaction_type: str  # click, like, view, etc.


@dataclass
class SimilarUser:
    """Represents a similar user found through collaborative filtering"""
    user_id: str
    similarity_score: float
    shared_interactions: int


@dataclass
class SimilarBoat:
    """Represents a similar boat found through collaborative filtering"""
    boat_id: int
    similarity_score: float
    co_interaction_count: int


@dataclass
class CollaborativeRecommendation:
    """A recommendation generated through collaborative filtering"""
    boat_id: int
    predicted_score: float
    confidence: float
    source: str  # 'user_based' or 'item_based'
    contributing_users: int  # How many similar users contributed
    contributing_items: int  # How many similar items contributed
