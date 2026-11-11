"""Sparse matrix construction, similarity model fitting, and auto-rebuild loop."""

import asyncio
from collections import defaultdict
from datetime import datetime, timedelta, timezone
from typing import Set

import numpy as np

from .models import SCIPY_AVAILABLE, NearestNeighbors, lil_matrix, logger


class MatrixMixin:
    """Mixin: build interaction matrices, similarity models, and rebuild scheduling."""

    async def build_interaction_matrices(self) -> bool:
        """
        Build user-item and item-user interaction matrices from recorded interactions.

        This should be called periodically (e.g., hourly or nightly) to rebuild
        the matrices with the latest interaction data.
        """
        if not SCIPY_AVAILABLE:
            logger.warning("Cannot build matrices: scipy not available")
            return False

        try:
            logger.info("Building collaborative filtering matrices...")

            # Collect all unique users and boats
            all_users: Set[str] = set()
            all_boats: Set[int] = set()

            for user_id, interactions in self.user_interactions.items():
                if len(interactions) >= self.min_interactions_user:
                    all_users.add(user_id)
                    for interaction in interactions:
                        all_boats.add(interaction.boat_id)

            # Filter boats with minimum interactions
            boat_interaction_counts = defaultdict(int)
            for interactions in self.user_interactions.values():
                for interaction in interactions:
                    boat_interaction_counts[interaction.boat_id] += 1

            all_boats = {
                boat_id for boat_id in all_boats
                if boat_interaction_counts[boat_id] >= self.min_interactions_item
            }

            if not all_users or not all_boats:
                logger.warning("Insufficient data for collaborative filtering")
                return False

            # Create ID mappings
            self.user_id_to_idx = {uid: idx for idx, uid in enumerate(sorted(all_users))}
            self.idx_to_user_id = {idx: uid for uid, idx in self.user_id_to_idx.items()}
            self.boat_id_to_idx = {bid: idx for idx, bid in enumerate(sorted(all_boats))}
            self.idx_to_boat_id = {idx: bid for bid, idx in self.boat_id_to_idx.items()}

            n_users = len(self.user_id_to_idx)
            n_boats = len(self.boat_id_to_idx)

            logger.info(f"Building matrices: {n_users} users x {n_boats} boats")

            # Build sparse matrix using lil_matrix (efficient for construction)
            user_item_lil = lil_matrix((n_users, n_boats), dtype=np.float32)

            for user_id, interactions in self.user_interactions.items():
                if user_id not in self.user_id_to_idx:
                    continue

                user_idx = self.user_id_to_idx[user_id]

                # Aggregate interactions per boat (use max score)
                boat_scores = {}
                for interaction in interactions:
                    if interaction.boat_id in self.boat_id_to_idx:
                        boat_idx = self.boat_id_to_idx[interaction.boat_id]
                        current_score = boat_scores.get(boat_idx, 0.0)
                        boat_scores[boat_idx] = max(current_score, interaction.interaction_score)

                for boat_idx, score in boat_scores.items():
                    user_item_lil[user_idx, boat_idx] = score

            # Convert to CSR format for efficient operations
            self.user_item_matrix = user_item_lil.tocsr()
            self.item_user_matrix = self.user_item_matrix.T.tocsr()

            # Build similarity models
            await self._build_similarity_models()

            # Update stats
            self.stats['total_users'] = n_users
            self.stats['total_items'] = n_boats
            self.stats['matrix_last_built'] = datetime.now(timezone.utc).isoformat()

            logger.info(
                f"Collaborative filtering matrices built: "
                f"{n_users} users, {n_boats} boats, "
                f"{self.user_item_matrix.nnz} non-zero entries"
            )

            return True

        except Exception as e:
            logger.error(f"Failed to build interaction matrices: {e}", exc_info=True)
            return False

    async def _build_similarity_models(self):
        """Build K-Nearest Neighbors models for similarity computation"""
        try:
            if self.user_item_matrix is None or self.user_item_matrix.shape[0] < 2:
                return

            # User similarity model (based on user-item matrix)
            if self.user_item_matrix.shape[0] >= self.k_neighbors:
                self.user_similarity_model = NearestNeighbors(
                    n_neighbors=min(self.k_neighbors, self.user_item_matrix.shape[0]),
                    metric='cosine',
                    algorithm='brute'  # Better for sparse matrices
                )
                self.user_similarity_model.fit(self.user_item_matrix)
                logger.debug("User similarity model built")

            # Item similarity model (based on item-user matrix)
            if self.item_user_matrix is not None and self.item_user_matrix.shape[0] >= 2:
                self.item_similarity_model = NearestNeighbors(
                    n_neighbors=min(self.k_neighbors, self.item_user_matrix.shape[0]),
                    metric='cosine',
                    algorithm='brute'
                )
                self.item_similarity_model.fit(self.item_user_matrix)
                logger.debug("Item similarity model built")

        except Exception as e:
            logger.error(f"Failed to build similarity models: {e}")

    async def rebuild_matrices(self) -> bool:
        """
        Rebuild CF matrices with current interaction data.

        Wraps build_interaction_matrices with rebuild tracking state
        so callers can monitor rebuild status.
        """
        if self._is_rebuilding:
            logger.warning("CF matrix rebuild already in progress, skipping")
            return False

        self._is_rebuilding = True
        try:
            success = await self.build_interaction_matrices()
            if success:
                self._last_rebuild = datetime.now(timezone.utc)
            return success
        finally:
            self._is_rebuilding = False

    def matrices_are_stale(self) -> bool:
        """
        Check whether the CF matrices are stale and need a rebuild.

        Matrices are considered stale if:
        - They have never been built
        - They were last built more than _stale_threshold_hours ago
        - New interactions have been recorded since the last build
        """
        if self.user_item_matrix is None:
            return True

        if self._last_rebuild is None:
            return True

        age = datetime.now(timezone.utc) - self._last_rebuild
        if age > timedelta(hours=self._stale_threshold_hours):
            return True

        # Check if interactions have arrived since last build
        matrix_built_str = self.stats.get('matrix_last_built')
        if matrix_built_str:
            try:
                matrix_built = datetime.fromisoformat(matrix_built_str)
                for interactions in self.user_interactions.values():
                    for interaction in interactions:
                        if interaction.timestamp > matrix_built:
                            return True
            except (ValueError, TypeError):
                return True

        return False

    async def start_auto_rebuild(self, interval_hours: int = 6):
        """
        Start a background task to periodically rebuild CF matrices.

        Args:
        interval_hours: How often to rebuild matrices (in hours)
        """
        self._stale_threshold_hours = interval_hours

        if self._rebuild_task is not None and not self._rebuild_task.done():
            logger.warning("Auto-rebuild task already running")
            return

        self._rebuild_task = asyncio.create_task(self._auto_rebuild_loop(interval_hours))
        logger.info(f"CF auto-rebuild started with {interval_hours}h interval")

    async def _auto_rebuild_loop(self, interval_hours: int):
        """Background loop that periodically rebuilds CF matrices"""
        while True:
            try:
                await asyncio.sleep(interval_hours * 3600)

                if not self.matrices_are_stale():
                    logger.debug("CF matrices are fresh, skipping auto-rebuild")
                    continue

                logger.info("Auto-rebuilding CF matrices...")
                success = await self.rebuild_matrices()
                if success:
                    logger.info("CF matrix auto-rebuild complete")
                else:
                    logger.warning("CF matrix auto-rebuild returned no success (insufficient data or already rebuilding)")

            except asyncio.CancelledError:
                logger.info("CF auto-rebuild loop cancelled")
                break
            except Exception as e:
                logger.error(f"CF auto-rebuild failed: {e}", exc_info=True)
                # Wait a short period before retrying after an error
                try:
                    await asyncio.sleep(300)
                except asyncio.CancelledError:
                    break

    async def stop_auto_rebuild(self):
        """Stop the background auto-rebuild task"""
        if self._rebuild_task is not None and not self._rebuild_task.done():
            self._rebuild_task.cancel()
            try:
                await self._rebuild_task
            except asyncio.CancelledError:
                pass
            self._rebuild_task = None
            logger.info("CF auto-rebuild stopped")
