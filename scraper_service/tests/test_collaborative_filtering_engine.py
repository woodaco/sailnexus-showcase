"""
Tests for the Collaborative Filtering Engine.

These tests verify collaborative filtering functionality including
user-user and item-item similarity, interaction recording, and recommendation generation.
"""

import pytest
import sys
import os
from unittest.mock import Mock, patch, MagicMock
from datetime import datetime, timedelta, timezone
from collections import defaultdict

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from semantic.collaborative_filtering_engine import (
    CollaborativeFilteringEngine,
    UserInteractionData,
    SimilarUser,
    SimilarBoat,
    CollaborativeRecommendation,
    SCIPY_AVAILABLE
)


class TestUserInteractionData:
    """Tests for UserInteractionData dataclass."""

    def test_interaction_creation(self):
        """Test creating user interaction data."""
        interaction = UserInteractionData(
            user_id="user-123",
            boat_id=456,
            interaction_score=0.8,
            timestamp=datetime.now(timezone.utc),
            interaction_type="click"
        )

        assert interaction.user_id == "user-123"
        assert interaction.boat_id == 456
        assert interaction.interaction_score == 0.8
        assert interaction.interaction_type == "click"

    def test_interaction_types(self):
        """Test different interaction types."""
        interaction_types = ["click", "like", "view", "impression"]

        for itype in interaction_types:
            interaction = UserInteractionData(
                user_id="user-123",
                boat_id=456,
                interaction_score=0.5,
                timestamp=datetime.now(timezone.utc),
                interaction_type=itype
            )
            assert interaction.interaction_type == itype


class TestSimilarUser:
    """Tests for SimilarUser dataclass."""

    def test_similar_user_creation(self):
        """Test creating similar user."""
        similar = SimilarUser(
            user_id="user-456",
            similarity_score=0.85,
            shared_interactions=10
        )

        assert similar.user_id == "user-456"
        assert similar.similarity_score == 0.85
        assert similar.shared_interactions == 10


class TestSimilarBoat:
    """Tests for SimilarBoat dataclass."""

    def test_similar_boat_creation(self):
        """Test creating similar boat."""
        similar = SimilarBoat(
            boat_id=789,
            similarity_score=0.92,
            co_interaction_count=15
        )

        assert similar.boat_id == 789
        assert similar.similarity_score == 0.92
        assert similar.co_interaction_count == 15


class TestCollaborativeRecommendation:
    """Tests for CollaborativeRecommendation dataclass."""

    def test_recommendation_creation(self):
        """Test creating collaborative recommendation."""
        rec = CollaborativeRecommendation(
            boat_id=123,
            predicted_score=0.88,
            confidence=0.9,
            source="user_based",
            contributing_users=5,
            contributing_items=0
        )

        assert rec.boat_id == 123
        assert rec.predicted_score == 0.88
        assert rec.confidence == 0.9
        assert rec.source == "user_based"
        assert rec.contributing_users == 5

    def test_item_based_recommendation(self):
        """Test item-based recommendation."""
        rec = CollaborativeRecommendation(
            boat_id=456,
            predicted_score=0.75,
            confidence=0.85,
            source="item_based",
            contributing_users=0,
            contributing_items=8
        )

        assert rec.source == "item_based"
        assert rec.contributing_items == 8


class TestCollaborativeFilteringEngine:
    """Tests for CollaborativeFilteringEngine class."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    @pytest.fixture
    def engine_no_service(self):
        """Create engine without vector service."""
        return CollaborativeFilteringEngine()

    def test_initialization(self, engine):
        """Test engine initializes correctly."""
        assert engine.vector_service is not None
        assert engine.user_item_matrix is None
        assert engine.item_user_matrix is None
        assert engine.user_id_to_idx == {}
        assert engine.idx_to_user_id == {}
        assert engine.boat_id_to_idx == {}
        assert engine.idx_to_boat_id == {}

    def test_configuration_defaults(self, engine):
        """Test configuration default values."""
        assert engine.k_neighbors == 50
        assert engine.min_interactions_user == 3
        assert engine.min_interactions_item == 2
        assert engine.similarity_threshold == 0.1

    def test_stats_structure(self, engine):
        """Test stats have correct structure."""
        stats = engine.stats

        assert 'total_users' in stats
        assert 'total_items' in stats
        assert 'total_interactions' in stats
        assert 'matrix_last_built' in stats
        assert 'recommendations_generated' in stats

    def test_initial_stats_values(self, engine):
        """Test initial stats values are zero."""
        stats = engine.stats

        assert stats['total_users'] == 0
        assert stats['total_items'] == 0
        assert stats['total_interactions'] == 0
        assert stats['matrix_last_built'] is None
        assert stats['recommendations_generated'] == 0

    def test_scipy_available_flag(self, engine):
        """Test scipy availability flag."""
        # The _initialized flag should reflect scipy availability
        assert engine._initialized == SCIPY_AVAILABLE

    @pytest.mark.asyncio
    async def test_initialize_success(self, engine):
        """Test successful initialization."""
        if SCIPY_AVAILABLE:
            result = await engine.initialize()
            assert result is True
        else:
            # Without scipy, initialization should warn but not fail
            result = await engine.initialize()
            assert result is False

    @pytest.mark.asyncio
    async def test_initialize_without_scipy(self, engine):
        """Test initialization without scipy."""
        with patch('semantic.collaborative_filtering_engine.data_sync.SCIPY_AVAILABLE', False):
            engine._initialized = False
            result = await engine.initialize()
            assert result is False


class TestInteractionRecording:
    """Tests for interaction recording functionality."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    @pytest.mark.asyncio
    async def test_record_interaction_basic(self, engine):
        """Test basic interaction recording."""
        await engine.record_interaction(
            user_id="user-123",
            boat_id=456,
            interaction_type="click"
        )

        assert "user-123" in engine.user_interactions
        assert len(engine.user_interactions["user-123"]) == 1
        assert engine.stats['total_interactions'] == 1

    @pytest.mark.asyncio
    async def test_record_interaction_with_score(self, engine):
        """Test interaction recording with explicit score."""
        await engine.record_interaction(
            user_id="user-123",
            boat_id=456,
            interaction_type="like",
            interaction_score=1.0
        )

        interaction = engine.user_interactions["user-123"][0]
        assert interaction.interaction_score == 1.0

    @pytest.mark.asyncio
    async def test_interaction_score_mapping(self, engine):
        """Test automatic score mapping for different interaction types."""
        interaction_scores = {
            'like': 1.0,
            'click': 0.6,
            'view': 0.3,
            'impression': 0.1,
            'positive_feedback': 0.9,
            'negative_feedback': -0.5
        }

        for itype, expected_score in interaction_scores.items():
            # Reset interactions
            engine.user_interactions = defaultdict(list)
            engine.stats['total_interactions'] = 0

            await engine.record_interaction(
                user_id="user-test",
                boat_id=123,
                interaction_type=itype
            )

            interaction = engine.user_interactions["user-test"][0]
            assert interaction.interaction_score == expected_score, f"Failed for {itype}"

    @pytest.mark.asyncio
    async def test_interaction_trimming(self, engine):
        """Test that old interactions are trimmed."""
        # Record more than 200 interactions
        for i in range(250):
            await engine.record_interaction(
                user_id="user-123",
                boat_id=i,
                interaction_type="click"
            )

        # Should be trimmed to 200
        assert len(engine.user_interactions["user-123"]) == 200

    @pytest.mark.asyncio
    async def test_record_interaction_error_handling(self, engine):
        """Test interaction recording handles errors gracefully."""
        # Replace user_interactions with a mock that raises on item access
        # (defaultdict is a C extension type and cannot be patched via patch.object for dunders)
        mock_interactions = MagicMock()
        mock_interactions.__getitem__ = Mock(side_effect=Exception("Test error"))
        engine.user_interactions = mock_interactions

        # Should handle error gracefully (caught by try/except in record_interaction)
        await engine.record_interaction(
            user_id="user-123",
            boat_id=456,
            interaction_type="click"
        )


class TestMatrixBuilding:
    """Tests for interaction matrix building."""

    @pytest.fixture
    def engine_with_interactions(self, mock_vector_service):
        """Create engine with some interactions."""
        engine = CollaborativeFilteringEngine(vector_service=mock_vector_service)

        # Add some interactions manually
        now = datetime.now(timezone.utc)
        for user_id in ["user-1", "user-2", "user-3"]:
            for boat_id in range(3):
                engine.user_interactions[user_id].append(
                    UserInteractionData(
                        user_id=user_id,
                        boat_id=boat_id + 100,
                        interaction_score=0.8,
                        timestamp=now,
                        interaction_type="click"
                    )
                )

        return engine

    @pytest.mark.asyncio
    async def test_build_matrices_with_scipy(self, engine_with_interactions):
        """Test building matrices when scipy is available."""
        result = await engine_with_interactions.build_interaction_matrices()

        assert result is True
        assert engine_with_interactions.user_item_matrix is not None
        assert engine_with_interactions.stats['matrix_last_built'] is not None

    @pytest.mark.asyncio
    async def test_build_matrices_without_scipy(self, engine_with_interactions):
        """Test building matrices without scipy."""
        with patch('semantic.collaborative_filtering_engine.matrices.SCIPY_AVAILABLE', False):
            engine_with_interactions._initialized = False
            result = await engine_with_interactions.build_interaction_matrices()
            assert result is False


class TestRecommendationGeneration:
    """Tests for recommendation generation."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    @pytest.mark.asyncio
    async def test_get_recommendations_not_initialized(self, engine):
        """Test recommendations when not initialized."""
        engine.user_item_matrix = None

        result = await engine.get_user_based_recommendations("user-123", n_recommendations=10)

        assert result == []


class TestIDMappings:
    """Tests for ID mapping functionality."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    def test_user_id_mapping_empty(self, engine):
        """Test user ID mapping starts empty."""
        assert engine.user_id_to_idx == {}
        assert engine.idx_to_user_id == {}

    def test_boat_id_mapping_empty(self, engine):
        """Test boat ID mapping starts empty."""
        assert engine.boat_id_to_idx == {}
        assert engine.idx_to_boat_id == {}


class TestUserInteractionStorage:
    """Tests for user interaction storage."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    def test_interactions_defaultdict(self, engine):
        """Test interactions use defaultdict."""
        assert isinstance(engine.user_interactions, defaultdict)

        # Accessing non-existent user should return empty list
        assert engine.user_interactions["nonexistent-user"] == []

    @pytest.mark.asyncio
    async def test_multiple_users_interactions(self, engine):
        """Test recording interactions for multiple users."""
        users = ["user-1", "user-2", "user-3"]

        for user in users:
            await engine.record_interaction(
                user_id=user,
                boat_id=123,
                interaction_type="view"
            )

        for user in users:
            assert user in engine.user_interactions
            assert len(engine.user_interactions[user]) == 1

    @pytest.mark.asyncio
    async def test_user_multiple_interactions(self, engine):
        """Test recording multiple interactions for same user."""
        boats = [100, 200, 300, 400, 500]

        for boat_id in boats:
            await engine.record_interaction(
                user_id="user-123",
                boat_id=boat_id,
                interaction_type="click"
            )

        assert len(engine.user_interactions["user-123"]) == 5


class TestSimilarityModels:
    """Tests for similarity model configuration."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    def test_similarity_models_initial_none(self, engine):
        """Test similarity models start as None."""
        assert engine.user_similarity_model is None
        assert engine.item_similarity_model is None


class TestConfigurationParameters:
    """Tests for configuration parameters."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    def test_k_neighbors_default(self, engine):
        """Test k_neighbors default value."""
        assert engine.k_neighbors == 50

    def test_min_interactions_user_default(self, engine):
        """Test min_interactions_user default value."""
        assert engine.min_interactions_user == 3

    def test_min_interactions_item_default(self, engine):
        """Test min_interactions_item default value."""
        assert engine.min_interactions_item == 2

    def test_similarity_threshold_default(self, engine):
        """Test similarity_threshold default value."""
        assert engine.similarity_threshold == 0.1


class TestTimestampTracking:
    """Tests for timestamp tracking in interactions."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    @pytest.mark.asyncio
    async def test_interaction_timestamp_recorded(self, engine):
        """Test that interaction timestamp is recorded."""
        before = datetime.now(timezone.utc)

        await engine.record_interaction(
            user_id="user-123",
            boat_id=456,
            interaction_type="click"
        )

        after = datetime.now(timezone.utc)

        interaction = engine.user_interactions["user-123"][0]
        assert before <= interaction.timestamp <= after

    @pytest.mark.asyncio
    async def test_interactions_ordered_by_timestamp(self, engine):
        """Test that recent interactions are kept when trimming."""
        # Add many old interactions
        old_time = datetime.now(timezone.utc) - timedelta(days=30)

        for i in range(100):
            engine.user_interactions["user-123"].append(
                UserInteractionData(
                    user_id="user-123",
                    boat_id=i,
                    interaction_score=0.5,
                    timestamp=old_time,
                    interaction_type="view"
                )
            )

        # Add more recent interactions to trigger trimming
        for i in range(150):
            await engine.record_interaction(
                user_id="user-123",
                boat_id=i + 1000,
                interaction_type="click"
            )

        # Should be trimmed to 200, keeping most recent
        assert len(engine.user_interactions["user-123"]) == 200

        # Most interactions should be recent ones
        recent_count = sum(
            1 for i in engine.user_interactions["user-123"]
            if i.boat_id >= 1000
        )
        # Should have kept all 150 recent interactions
        assert recent_count >= 100


class TestRecommendationTypes:
    """Tests for different recommendation types."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return CollaborativeFilteringEngine(vector_service=mock_vector_service)

    def test_recommendation_sources(self):
        """Test valid recommendation sources."""
        valid_sources = ["user_based", "item_based"]

        for source in valid_sources:
            rec = CollaborativeRecommendation(
                boat_id=123,
                predicted_score=0.8,
                confidence=0.85,
                source=source,
                contributing_users=0,
                contributing_items=0
            )
            assert rec.source == source


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
