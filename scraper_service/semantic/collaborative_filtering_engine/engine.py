"""
Collaborative Filtering Engine for SailNexus

Implements user-user and item-item collaborative filtering for boat recommendations.
Uses interaction data from users to find similar users and similar boats,
enabling recommendations based on collective user behavior patterns.

Key Features:
- User-based collaborative filtering (users who liked X also liked Y)
- Item-based collaborative filtering (boats similar to X based on interactions)
- Sparse matrix representation for efficient computation
- K-Nearest Neighbors for similarity computation
- Support for both explicit (likes) and implicit (clicks, views) feedback
"""

import asyncio
from collections import defaultdict
from datetime import datetime
from typing import Any, Dict, Optional, Set

from .models import (
    SCIPY_AVAILABLE,
    NearestNeighbors,
    csr_matrix,
    logger,
)
from .data_sync import DataSyncMixin
from .matrices import MatrixMixin
from .recommendations import RecommendationsMixin


class CollaborativeFilteringEngine(DataSyncMixin, MatrixMixin, RecommendationsMixin):
    """
    Collaborative Filtering Engine for boat recommendations.

    Implements both user-based and item-based collaborative filtering
    using sparse matrices and cosine similarity for efficiency.

    Now with .NET API sync for persistence - data survives service restarts.
    """

    def __init__(self, vector_service=None, aspnet_client=None):
        self.vector_service = vector_service
        self.aspnet_client = aspnet_client  # For syncing with .NET

        # User-item interaction matrix (sparse)
        self.user_item_matrix: Optional["csr_matrix"] = None
        self.item_user_matrix: Optional["csr_matrix"] = None

        # Similarity models
        self.user_similarity_model: Optional["NearestNeighbors"] = None
        self.item_similarity_model: Optional["NearestNeighbors"] = None

        # ID mappings (string/int to matrix index)
        self.user_id_to_idx: Dict[str, int] = {}
        self.idx_to_user_id: Dict[int, str] = {}
        self.boat_id_to_idx: Dict[int, int] = {}
        self.idx_to_boat_id: Dict[int, int] = {}

        # Raw interaction storage (in-memory cache, backed by .NET DB)
        self.user_interactions: Dict[str, list] = defaultdict(list)

        # User rejection cache (for filtering recommendations)
        self.user_rejected_boats: Dict[str, Set[int]] = defaultdict(set)

        # Configuration
        self.k_neighbors = 50  # Number of similar users/items to consider
        self.min_interactions_user = 3  # Minimum interactions to include user
        self.min_interactions_item = 2  # Minimum interactions to include item
        self.similarity_threshold = 0.1  # Minimum similarity to consider

        # Statistics
        self.stats = {
            'total_users': 0,
            'total_items': 0,
            'total_interactions': 0,
            'matrix_last_built': None,
            'recommendations_generated': 0,
            'last_sync': None,
            'sync_count': 0
        }

        self._initialized = SCIPY_AVAILABLE
        self._last_rebuild: Optional[datetime] = None
        self._is_rebuilding: bool = False
        self._rebuild_task: Optional[asyncio.Task] = None
        self._stale_threshold_hours: int = 6

    def set_aspnet_client(self, client):
        """Set the ASP.NET client for persistence"""
        self.aspnet_client = client

    async def get_statistics(self) -> Dict[str, Any]:
        """Get collaborative filtering statistics"""
        return {
            'initialized': self._initialized,
            'scipy_available': SCIPY_AVAILABLE,
            'total_users': self.stats['total_users'],
            'total_items': self.stats['total_items'],
            'total_interactions': self.stats['total_interactions'],
            'matrix_last_built': self.stats['matrix_last_built'],
            'recommendations_generated': self.stats['recommendations_generated'],
            'matrix_density': (
                self.user_item_matrix.nnz / (self.stats['total_users'] * self.stats['total_items'])
                if self.user_item_matrix is not None and self.stats['total_users'] > 0 and self.stats['total_items'] > 0
                else 0.0
            ),
            'last_rebuild': self._last_rebuild.isoformat() if self._last_rebuild else None,
            'is_rebuilding': self._is_rebuilding,
            'matrices_stale': self.matrices_are_stale(),
            'auto_rebuild_active': self._rebuild_task is not None and not self._rebuild_task.done(),
            'configuration': {
                'k_neighbors': self.k_neighbors,
                'min_interactions_user': self.min_interactions_user,
                'min_interactions_item': self.min_interactions_item,
                'similarity_threshold': self.similarity_threshold,
                'stale_threshold_hours': self._stale_threshold_hours
            }
        }

    async def clear_data(self):
        """Clear all interaction data and matrices"""
        await self.stop_auto_rebuild()
        self.user_interactions.clear()
        self.user_rejected_boats.clear()
        self.user_item_matrix = None
        self.item_user_matrix = None
        self.user_similarity_model = None
        self.item_similarity_model = None
        self.user_id_to_idx.clear()
        self.idx_to_user_id.clear()
        self.boat_id_to_idx.clear()
        self.idx_to_boat_id.clear()
        self._last_rebuild = None
        self._is_rebuilding = False
        self.stats = {
            'total_users': 0,
            'total_items': 0,
            'total_interactions': 0,
            'matrix_last_built': None,
            'recommendations_generated': 0,
            'last_sync': None,
            'sync_count': 0
        }
        logger.info("Collaborative filtering data cleared")
