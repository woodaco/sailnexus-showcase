"""Interaction recording and .NET sync mixin for collaborative filtering."""

from datetime import datetime, timedelta, timezone
from typing import Optional, Set

from .models import SCIPY_AVAILABLE, UserInteractionData, logger


class DataSyncMixin:
    """Mixin: initialize, sync from .NET, record interactions and rejections."""

    async def initialize(self) -> bool:
        """Initialize the collaborative filtering engine"""
        if not SCIPY_AVAILABLE:
            logger.warning(
                "Collaborative filtering unavailable: scipy/sklearn not installed"
            )
            return False

        # Sync interactions from .NET on startup
        if self.aspnet_client:
            await self.sync_from_dotnet()

        logger.info("Collaborative filtering engine initialized")
        return True

    async def sync_from_dotnet(self, days_back: int = 7) -> bool:
        """
        Sync interaction data from .NET database to populate in-memory cache.

        This should be called on startup and periodically to ensure
        the CF engine has the latest interaction data.

        Args:
        days_back: How many days of history to sync

        Returns:
        True if sync was successful
        """
        if not self.aspnet_client:
            logger.warning("No ASP.NET client configured for CF sync")
            return False

        try:
            since = datetime.now(timezone.utc) - timedelta(days=days_back)
            interactions = await self.aspnet_client.sync_interactions(since=since)

            if interactions is None:
                logger.error("Failed to sync interactions from .NET")
                return False

            # Clear existing in-memory data
            self.user_interactions.clear()

            # Populate from synced data
            for interaction_data in interactions:
                user_id = interaction_data.get('aspNetUserId') or str(interaction_data.get('userId', ''))
                boat_id = interaction_data.get('boatListingId')
                interaction_type = interaction_data.get('interactionType', 'unknown')
                score = float(interaction_data.get('interactionScore', 0.5))
                timestamp_str = interaction_data.get('timestamp')

                if not user_id or not boat_id:
                    continue

                try:
                    timestamp = datetime.fromisoformat(timestamp_str.replace('Z', '+00:00')) if timestamp_str else datetime.now(timezone.utc)
                except (ValueError, TypeError):
                    timestamp = datetime.now(timezone.utc)

                interaction = UserInteractionData(
                    user_id=user_id,
                    boat_id=boat_id,
                    interaction_score=score,
                    timestamp=timestamp,
                    interaction_type=interaction_type
                )

                self.user_interactions[user_id].append(interaction)

            self.stats['total_interactions'] = sum(
                len(interactions) for interactions in self.user_interactions.values()
            )
            self.stats['last_sync'] = datetime.now(timezone.utc).isoformat()
            self.stats['sync_count'] += 1

            logger.info(
                f"Synced {self.stats['total_interactions']} interactions "
                f"for {len(self.user_interactions)} users from .NET"
            )

            # Rebuild matrices with new data
            await self.build_interaction_matrices()

            return True

        except Exception as e:
            logger.error(f"Error syncing from .NET: {e}", exc_info=True)
            return False

    async def get_user_rejected_boat_ids(self, user_id: str) -> Set[int]:
        """
        Get boat IDs that a user has rejected.

        Uses cached data if available, otherwise fetches from .NET.

        Args:
        user_id: User identifier

        Returns:
        Set of rejected boat IDs
        """
        # Check cache first
        if user_id in self.user_rejected_boats:
            return self.user_rejected_boats[user_id]

        # Fetch from .NET if we have a client
        if self.aspnet_client:
            try:
                rejected_ids = await self.aspnet_client.get_user_rejected_boats(user_id)
                if rejected_ids is not None:
                    self.user_rejected_boats[user_id] = set(rejected_ids)
                    return self.user_rejected_boats[user_id]
            except Exception as e:
                logger.warning(f"Failed to fetch user rejections: {e}")

        return set()

    async def record_interaction(
        self,
        user_id: str,
        boat_id: int,
        interaction_type: str,
        interaction_score: Optional[float] = None,
        recommendation_item_id: Optional[int] = None,
        source: Optional[str] = None,
        persist_to_dotnet: bool = True
    ):
        """
        Record a user-boat interaction for collaborative filtering.

        Args:
        user_id: User identifier
        boat_id: Boat listing ID
        interaction_type: Type of interaction (click, like, view, etc.)
        interaction_score: Optional explicit score, computed from type if not provided
        recommendation_item_id: Optional recommendation item ID
        source: Optional source of interaction
        persist_to_dotnet: Whether to persist to .NET database (default True)
        """
        try:
            # Calculate interaction score if not provided
            if interaction_score is None:
                score_map = {
                    'like': 1.0,
                    'recommendation_like': 1.0,
                    'click': 0.6,
                    'recommendation_click': 0.6,
                    'view': 0.3,
                    'recommendation_view': 0.3,
                    'impression': 0.1,
                    'recommendation_impression': 0.1,
                    'positive_feedback': 0.9,
                    'recommendation_positive_feedback': 0.9,
                    'negative_feedback': -0.5,
                    'recommendation_negative_feedback': -0.5,
                    'dislike': -0.5,
                }
                interaction_score = score_map.get(interaction_type, 0.5)

            interaction = UserInteractionData(
                user_id=user_id,
                boat_id=boat_id,
                interaction_score=interaction_score,
                timestamp=datetime.now(timezone.utc),
                interaction_type=interaction_type
            )

            self.user_interactions[user_id].append(interaction)

            # Handle negative interactions - add to rejection cache
            if interaction_score < 0:
                self.user_rejected_boats[user_id].add(boat_id)

            # Trim old interactions per user (keep last 200)
            if len(self.user_interactions[user_id]) > 200:
                self.user_interactions[user_id] = sorted(
                    self.user_interactions[user_id],
                    key=lambda x: x.timestamp,
                    reverse=True
                )[:200]

            self.stats['total_interactions'] += 1

            # Persist to .NET database for durability
            if persist_to_dotnet and self.aspnet_client:
                try:
                    await self.aspnet_client.record_cf_interaction(
                        user_id=user_id,
                        boat_listing_id=boat_id,
                        interaction_type=interaction_type,
                        interaction_score=interaction_score,
                        recommendation_item_id=recommendation_item_id,
                        source=source
                    )
                except Exception as persist_error:
                    logger.warning(
                        f"Failed to persist interaction to .NET: {persist_error}"
                    )

            logger.debug(
                f"Recorded interaction: user={user_id}, boat={boat_id}, "
                f"type={interaction_type}, score={interaction_score:.2f}"
            )

        except Exception as e:
            logger.error(f"Failed to record interaction: {e}")

    async def record_rejection(
        self,
        user_id: str,
        boat_id: int,
        recommendation_item_id: Optional[int] = None,
        reason: Optional[str] = None,
        rejection_category: Optional[str] = None,
        source: Optional[str] = None,
        persist_to_dotnet: bool = True
    ):
        """
        Record a user rejection of a recommendation.

        This is separate from record_interaction because rejections have
        special meaning - they should be excluded from future recommendations.

        Args:
        user_id: User identifier
        boat_id: Boat listing ID
        recommendation_item_id: Optional recommendation item ID
        reason: Optional reason text
        rejection_category: Category (price, location, style, size, other)
        source: Source of rejection
        persist_to_dotnet: Whether to persist to .NET database
        """
        try:
            # Add to in-memory rejection cache
            self.user_rejected_boats[user_id].add(boat_id)

            # Also record as negative interaction
            await self.record_interaction(
                user_id=user_id,
                boat_id=boat_id,
                interaction_type='dislike',
                interaction_score=-0.5,
                recommendation_item_id=recommendation_item_id,
                source=source,
                persist_to_dotnet=False  # Don't double-persist
            )

            # Persist rejection to .NET
            if persist_to_dotnet and self.aspnet_client:
                try:
                    await self.aspnet_client.record_rejection(
                        user_id=user_id,
                        boat_listing_id=boat_id,
                        recommendation_item_id=recommendation_item_id,
                        reason=reason,
                        rejection_category=rejection_category,
                        source=source
                    )
                except Exception as persist_error:
                    logger.warning(
                        f"Failed to persist rejection to .NET: {persist_error}"
                    )

            logger.info(
                f"Recorded rejection: user={user_id}, boat={boat_id}, "
                f"category={rejection_category}"
            )

        except Exception as e:
            logger.error(f"Failed to record rejection: {e}")
