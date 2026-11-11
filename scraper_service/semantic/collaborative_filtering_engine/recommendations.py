"""User-based, item-based, hybrid recommendations and similarity lookups."""

from typing import Dict, List, Optional, Set, Tuple

from .models import CollaborativeRecommendation, SimilarBoat, SimilarUser, logger


class RecommendationsMixin:
    """Mixin: KNN-driven recommendations and similar-entity lookups."""

    async def get_user_based_recommendations(
        self,
        user_id: str,
        n_recommendations: int = 10,
        exclude_interacted: bool = True,
        exclude_rejected: bool = True
    ) -> List[CollaborativeRecommendation]:
        """
        Get recommendations based on similar users.

        Finds users similar to the target user and recommends boats
        that those similar users liked but the target user hasn't seen.

        Args:
        user_id: User identifier
        n_recommendations: Number of recommendations to return
        exclude_interacted: Whether to exclude already-interacted boats
        exclude_rejected: Whether to exclude explicitly rejected boats
        """
        if not self._initialized or self.user_item_matrix is None:
            return []

        try:
            if user_id not in self.user_id_to_idx:
                logger.debug(f"User {user_id} not in collaborative filtering index")
                return []

            user_idx = self.user_id_to_idx[user_id]
            user_vector = self.user_item_matrix[user_idx]

            if user_vector.nnz == 0:
                return []

            # Find similar users
            if self.user_similarity_model is None:
                return []

            distances, indices = self.user_similarity_model.kneighbors(
                user_vector,
                n_neighbors=min(self.k_neighbors + 1, self.user_item_matrix.shape[0])
            )

            # Convert distances to similarities (cosine distance to similarity)
            similarities = 1 - distances[0]

            # Get items the user has already interacted with
            interacted_items = set(user_vector.indices) if exclude_interacted else set()

            # Get rejected boats for this user
            rejected_boats: Set[int] = set()
            if exclude_rejected:
                rejected_boats = await self.get_user_rejected_boat_ids(user_id)
                # Convert boat IDs to indices
                rejected_items = {
                    self.boat_id_to_idx[bid]
                    for bid in rejected_boats
                    if bid in self.boat_id_to_idx
                }
            else:
                rejected_items = set()

            # Combine exclusion sets
            excluded_items = interacted_items | rejected_items

            # Aggregate scores from similar users
            item_scores: Dict[int, Tuple[float, float, int]] = {}  # boat_idx -> (score, sim_sum, count)

            for i, neighbor_idx in enumerate(indices[0]):
                if neighbor_idx == user_idx:
                    continue

                sim = similarities[i]
                if sim < self.similarity_threshold:
                    continue

                neighbor_vector = self.user_item_matrix[neighbor_idx]

                for item_idx in neighbor_vector.indices:
                    if item_idx in excluded_items:
                        continue

                    item_score = neighbor_vector[0, item_idx]
                    if item_idx not in item_scores:
                        item_scores[item_idx] = (0.0, 0.0, 0)

                    current_score, sim_sum, count = item_scores[item_idx]
                    item_scores[item_idx] = (
                        current_score + sim * item_score,
                        sim_sum + sim,
                        count + 1
                    )

            # Compute final predictions
            recommendations = []
            for item_idx, (weighted_score, sim_sum, count) in item_scores.items():
                if sim_sum > 0:
                    predicted_score = weighted_score / sim_sum
                    confidence = min(1.0, count / 5.0)  # Confidence based on contributing users

                    boat_id = self.idx_to_boat_id.get(item_idx, -1)
                    if boat_id >= 0:
                        recommendations.append(CollaborativeRecommendation(
                            boat_id=boat_id,
                            predicted_score=predicted_score,
                            confidence=confidence,
                            source='user_based',
                            contributing_users=count,
                            contributing_items=0
                        ))

            # Sort by predicted score and return top N
            recommendations.sort(key=lambda x: x.predicted_score, reverse=True)
            self.stats['recommendations_generated'] += len(recommendations[:n_recommendations])

            return recommendations[:n_recommendations]

        except Exception as e:
            logger.error(f"User-based recommendation failed: {e}", exc_info=True)
            return []

    async def get_item_based_recommendations(
        self,
        liked_boat_ids: List[int],
        n_recommendations: int = 10
    ) -> List[CollaborativeRecommendation]:
        """
        Get recommendations based on item similarity.

        Finds boats similar to the ones the user has liked based on
        co-interaction patterns from all users.
        """
        if not self._initialized or self.item_user_matrix is None:
            return []

        try:
            if not liked_boat_ids:
                return []

            # Map boat IDs to indices
            liked_indices = [
                self.boat_id_to_idx[bid]
                for bid in liked_boat_ids
                if bid in self.boat_id_to_idx
            ]

            if not liked_indices:
                return []

            # Find similar items for each liked item
            item_scores: Dict[int, Tuple[float, int]] = {}  # boat_idx -> (score, count)

            for liked_idx in liked_indices:
                if self.item_similarity_model is None:
                    continue

                item_vector = self.item_user_matrix[liked_idx]
                if item_vector.nnz == 0:
                    continue

                distances, indices = self.item_similarity_model.kneighbors(
                    item_vector,
                    n_neighbors=min(self.k_neighbors + 1, self.item_user_matrix.shape[0])
                )

                similarities = 1 - distances[0]

                for i, neighbor_idx in enumerate(indices[0]):
                    if neighbor_idx == liked_idx:
                        continue
                    if neighbor_idx in liked_indices:
                        continue

                    sim = similarities[i]
                    if sim < self.similarity_threshold:
                        continue

                    if neighbor_idx not in item_scores:
                        item_scores[neighbor_idx] = (0.0, 0)

                    current_score, count = item_scores[neighbor_idx]
                    item_scores[neighbor_idx] = (current_score + sim, count + 1)

            # Build recommendations
            recommendations = []
            for item_idx, (score, count) in item_scores.items():
                avg_score = score / count if count > 0 else 0
                confidence = min(1.0, count / len(liked_indices))

                boat_id = self.idx_to_boat_id.get(item_idx, -1)
                if boat_id >= 0:
                    recommendations.append(CollaborativeRecommendation(
                        boat_id=boat_id,
                        predicted_score=avg_score,
                        confidence=confidence,
                        source='item_based',
                        contributing_users=0,
                        contributing_items=count
                    ))

            recommendations.sort(key=lambda x: x.predicted_score, reverse=True)
            self.stats['recommendations_generated'] += len(recommendations[:n_recommendations])

            return recommendations[:n_recommendations]

        except Exception as e:
            logger.error(f"Item-based recommendation failed: {e}", exc_info=True)
            return []

    async def get_hybrid_collaborative_recommendations(
        self,
        user_id: str,
        liked_boat_ids: Optional[List[int]] = None,
        n_recommendations: int = 10
    ) -> List[CollaborativeRecommendation]:
        """
        Get hybrid recommendations combining user-based and item-based approaches.

        Combines both methods with weighted blending for more recommendations.
        """
        try:
            # Get user-based recommendations
            user_based_recs = await self.get_user_based_recommendations(
                user_id, n_recommendations * 2
            )

            # Get item-based recommendations if we have liked boats
            item_based_recs = []
            if liked_boat_ids:
                item_based_recs = await self.get_item_based_recommendations(
                    liked_boat_ids, n_recommendations * 2
                )

            # Merge recommendations
            combined_scores: Dict[int, Tuple[float, float, str, int, int]] = {}

            # Process user-based recommendations (weight: 0.6)
            for rec in user_based_recs:
                combined_scores[rec.boat_id] = (
                    rec.predicted_score * 0.6,
                    rec.confidence,
                    'hybrid',
                    rec.contributing_users,
                    0
                )

            # Process item-based recommendations (weight: 0.4)
            for rec in item_based_recs:
                if rec.boat_id in combined_scores:
                    existing = combined_scores[rec.boat_id]
                    combined_scores[rec.boat_id] = (
                        existing[0] + rec.predicted_score * 0.4,
                        max(existing[1], rec.confidence),
                        'hybrid',
                        existing[3],
                        rec.contributing_items
                    )
                else:
                    combined_scores[rec.boat_id] = (
                        rec.predicted_score * 0.4,
                        rec.confidence,
                        'hybrid',
                        0,
                        rec.contributing_items
                    )

            # Build final recommendations
            recommendations = [
                CollaborativeRecommendation(
                    boat_id=boat_id,
                    predicted_score=score,
                    confidence=conf,
                    source=source,
                    contributing_users=users,
                    contributing_items=items
                )
                for boat_id, (score, conf, source, users, items) in combined_scores.items()
            ]

            recommendations.sort(key=lambda x: x.predicted_score, reverse=True)

            return recommendations[:n_recommendations]

        except Exception as e:
            logger.error(f"Hybrid collaborative recommendation failed: {e}")
            return []

    async def find_similar_users(
        self,
        user_id: str,
        n_similar: int = 10
    ) -> List[SimilarUser]:
        """Find users similar to the given user based on interaction patterns"""
        if not self._initialized or self.user_item_matrix is None:
            return []

        try:
            if user_id not in self.user_id_to_idx:
                return []

            user_idx = self.user_id_to_idx[user_id]
            user_vector = self.user_item_matrix[user_idx]

            if user_vector.nnz == 0:
                return []

            if self.user_similarity_model is None:
                return []

            distances, indices = self.user_similarity_model.kneighbors(
                user_vector,
                n_neighbors=min(n_similar + 1, self.user_item_matrix.shape[0])
            )

            similar_users = []
            similarities = 1 - distances[0]

            for i, neighbor_idx in enumerate(indices[0]):
                if neighbor_idx == user_idx:
                    continue

                neighbor_user_id = self.idx_to_user_id.get(neighbor_idx)
                if neighbor_user_id is None:
                    continue

                sim = similarities[i]
                if sim < self.similarity_threshold:
                    continue

                # Count shared interactions
                neighbor_vector = self.user_item_matrix[neighbor_idx]
                shared = len(set(user_vector.indices) & set(neighbor_vector.indices))

                similar_users.append(SimilarUser(
                    user_id=neighbor_user_id,
                    similarity_score=sim,
                    shared_interactions=shared
                ))

            return similar_users[:n_similar]

        except Exception as e:
            logger.error(f"Failed to find similar users: {e}")
            return []

    async def find_similar_boats(
        self,
        boat_id: int,
        n_similar: int = 10
    ) -> List[SimilarBoat]:
        """Find boats similar to the given boat based on co-interaction patterns"""
        if not self._initialized or self.item_user_matrix is None:
            return []

        try:
            if boat_id not in self.boat_id_to_idx:
                return []

            item_idx = self.boat_id_to_idx[boat_id]
            item_vector = self.item_user_matrix[item_idx]

            if item_vector.nnz == 0:
                return []

            if self.item_similarity_model is None:
                return []

            distances, indices = self.item_similarity_model.kneighbors(
                item_vector,
                n_neighbors=min(n_similar + 1, self.item_user_matrix.shape[0])
            )

            similar_boats = []
            similarities = 1 - distances[0]

            for i, neighbor_idx in enumerate(indices[0]):
                if neighbor_idx == item_idx:
                    continue

                neighbor_boat_id = self.idx_to_boat_id.get(neighbor_idx)
                if neighbor_boat_id is None:
                    continue

                sim = similarities[i]
                if sim < self.similarity_threshold:
                    continue

                # Count co-interactions
                neighbor_vector = self.item_user_matrix[neighbor_idx]
                co_interactions = len(set(item_vector.indices) & set(neighbor_vector.indices))

                similar_boats.append(SimilarBoat(
                    boat_id=neighbor_boat_id,
                    similarity_score=sim,
                    co_interaction_count=co_interactions
                ))

            return similar_boats[:n_similar]

        except Exception as e:
            logger.error(f"Failed to find similar boats: {e}")
            return []
