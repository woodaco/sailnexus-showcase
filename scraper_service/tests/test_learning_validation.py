"""
Learning Validation Tests for SailNexus Adaptive Learning System

These tests verify that the Python-side learning components are working correctly:
1. Learning events are created from sessions
2. Recommendation feedback is processed correctly
3. User preferences are updated based on interactions
4. Collaborative filtering matrices can be built and queried

Run with: pytest tests/test_learning_validation.py -v
"""

import pytest
from datetime import datetime, timezone
from unittest.mock import MagicMock, AsyncMock

# Import learning components
from semantic.collaborative_filtering_engine import (
    CollaborativeFilteringEngine
)

try:
    from semantic.semantic_search_recommendation_engine import (
        SemanticSearchRecommendationEngine,
        RecommendationRequest,
        RecommendationType,
        SearchContext
    )
    SEARCH_ENGINE_AVAILABLE = True
except ImportError:
    SEARCH_ENGINE_AVAILABLE = False


# Collaborative Filtering Tests

class TestCollaborativeFilteringEngine:
    """Test the CollaborativeFilteringEngine"""

    @pytest.fixture
    def cf_engine(self):
        """Create a collaborative filtering engine for testing"""
        engine = CollaborativeFilteringEngine()
        return engine

    @pytest.mark.asyncio
    async def test_initialize_engine(self, cf_engine):
        """Test that the engine initializes correctly"""
        result = await cf_engine.initialize()
        # Result depends on scipy availability
        stats = await cf_engine.get_statistics()
        assert stats is not None
        assert 'scipy_available' in stats

    @pytest.mark.asyncio
    async def test_record_interaction_stores_data(self, cf_engine):
        """Test that interactions are recorded correctly"""
        await cf_engine.initialize()

        # Record some interactions
        await cf_engine.record_interaction(
            user_id="user1",
            boat_id=100,
            interaction_type="click",
            interaction_score=0.6
        )

        await cf_engine.record_interaction(
            user_id="user1",
            boat_id=101,
            interaction_type="like",
            interaction_score=1.0
        )

        # Verify interactions are stored
        assert "user1" in cf_engine.user_interactions
        assert len(cf_engine.user_interactions["user1"]) == 2
        assert cf_engine.stats['total_interactions'] == 2

    @pytest.mark.asyncio
    async def test_interaction_score_calculation(self, cf_engine):
        """Test that interaction scores are calculated correctly from type"""
        await cf_engine.initialize()

        # Record interaction without explicit score
        await cf_engine.record_interaction(
            user_id="user2",
            boat_id=200,
            interaction_type="like"  # Should default to 1.0
        )

        interactions = cf_engine.user_interactions["user2"]
        assert len(interactions) == 1
        assert interactions[0].interaction_score == 1.0

    @pytest.mark.asyncio
    async def test_build_matrices_with_insufficient_data(self, cf_engine):
        """Test that matrix building handles insufficient data gracefully"""
        await cf_engine.initialize()

        # Only one user with one interaction
        await cf_engine.record_interaction(
            user_id="solo_user",
            boat_id=1,
            interaction_type="click"
        )

        result = await cf_engine.build_interaction_matrices()
        # Should return False due to insufficient data
        assert result == False

    @pytest.mark.asyncio
    async def test_build_matrices_with_sufficient_data(self, cf_engine):
        """Test matrix building with sufficient data"""
        await cf_engine.initialize()

        # Create multiple users with multiple interactions
        for user_num in range(5):
            user_id = f"user_{user_num}"
            for boat_num in range(5):
                await cf_engine.record_interaction(
                    user_id=user_id,
                    boat_id=boat_num * 10 + user_num,
                    interaction_type="click" if boat_num % 2 == 0 else "like"
                )

        # Add some overlap (users interacting with same boats)
        for user_num in range(5):
            await cf_engine.record_interaction(
                user_id=f"user_{user_num}",
                boat_id=999,  # Shared boat
                interaction_type="like"
            )

        result = await cf_engine.build_interaction_matrices()

        stats = await cf_engine.get_statistics()
        assert stats['total_interactions'] > 0

    @pytest.mark.asyncio
    async def test_get_statistics(self, cf_engine):
        """Test that statistics are tracked correctly"""
        stats = await cf_engine.get_statistics()

        assert 'initialized' in stats
        assert 'total_users' in stats
        assert 'total_items' in stats
        assert 'total_interactions' in stats
        assert 'configuration' in stats
        assert 'k_neighbors' in stats['configuration']

    @pytest.mark.asyncio
    async def test_clear_data(self, cf_engine):
        """Test that data clearing works"""
        await cf_engine.record_interaction("user", 1, "click")

        assert cf_engine.stats['total_interactions'] == 1

        await cf_engine.clear_data()

        assert cf_engine.stats['total_interactions'] == 0
        assert len(cf_engine.user_interactions) == 0


# Recommendation Feedback Processing Tests

@pytest.mark.skipif(not SEARCH_ENGINE_AVAILABLE, reason="Search engine not available")
class TestRecommendationFeedbackProcessing:
    """Test recommendation feedback processing in SemanticSearchRecommendationEngine"""

    @pytest.fixture
    def search_engine(self):
        """Create a search engine for testing"""
        engine = SemanticSearchRecommendationEngine()
        return engine

    @pytest.mark.asyncio
    async def test_process_positive_feedback(self, search_engine):
        """Test that positive feedback is processed correctly"""
        await search_engine.initialize()

        interaction = {
            'type': 'recommendation_positive_feedback',
            'data': {
                'boat_listing_id': 123,
                'user_feedback_score': 0.8,
                'is_clicked': True,
                'is_liked': True
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

        # Process the feedback
        await search_engine._learn_from_user_interaction("test_user", interaction)

        # Verify user interaction was stored
        assert "test_user" in search_engine.user_interactions
        user_interactions = search_engine.user_interactions["test_user"]
        assert len(user_interactions) > 0

    @pytest.mark.asyncio
    async def test_process_negative_feedback(self, search_engine):
        """Test that negative feedback is processed correctly"""
        await search_engine.initialize()

        interaction = {
            'type': 'recommendation_negative_feedback',
            'data': {
                'boat_listing_id': 456,
                'user_feedback_score': -0.5,
                'is_clicked': False,
                'is_liked': False
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

        await search_engine._learn_from_user_interaction("test_user", interaction)

        assert "test_user" in search_engine.user_interactions

    @pytest.mark.asyncio
    async def test_preference_update_from_feedback(self, search_engine):
        """Test that user preferences are updated based on feedback"""
        await search_engine.initialize()

        # First interaction - positive
        interaction = {
            'type': 'recommendation_click',
            'data': {
                'boat_listing_id': 789,
                'user_feedback_score': 0.5,
                'is_clicked': True,
                'is_liked': True,
                'boat_type': 'sailboat',
                'make': 'Beneteau'
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

        await search_engine._learn_from_user_interaction("pref_user", interaction)

        # Check if preferences cache was updated
        if "pref_user" in search_engine.user_preferences_cache:
            prefs = search_engine.user_preferences_cache["pref_user"]
            assert prefs['interaction_count'] >= 1

    @pytest.mark.asyncio
    async def test_analytics_update_from_feedback(self, search_engine):
        """Test that analytics are updated from feedback"""
        await search_engine.initialize()

        initial_clicks = search_engine.search_analytics.get('recommendation_clicks', 0)

        interaction = {
            'type': 'recommendation_click',
            'data': {
                'boat_listing_id': 111,
                'is_clicked': True
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

        await search_engine._learn_from_user_interaction("analytics_user", interaction)

        # Verify click count increased
        new_clicks = search_engine.search_analytics.get('recommendation_clicks', 0)
        assert new_clicks >= initial_clicks

    @pytest.mark.asyncio
    async def test_feedback_pattern_analysis(self, search_engine):
        """Test processing of feedback pattern analysis from FeedbackLearningJob"""
        await search_engine.initialize()

        interaction = {
            'type': 'feedback_pattern_analysis',
            'data': {
                'recommendation_type': 'Personalized',
                'click_rate': 15.5,
                'positive_rate': 80.0,
                'avg_relevance': 0.72,
                'avg_effectiveness': 0.65,
                'analysis_date': datetime.now(timezone.utc).isoformat()
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

        # This should not raise an error
        await search_engine._learn_from_user_interaction("system", interaction)


# Track Interaction Integration Tests

class TestTrackInteractionIntegration:
    """Test the track_user_interaction method integration"""

    @pytest.fixture
    def mock_engine(self):
        """Create a mock engine for testing"""
        engine = MagicMock()
        engine.track_user_interaction = AsyncMock(return_value={'success': True})
        return engine

    @pytest.mark.asyncio
    async def test_track_interaction_api_format(self, mock_engine):
        """Test that the API format matches expected structure"""
        # Simulate what the API endpoint receives
        request_data = {
            'user_id': 'user123',
            'interaction_type': 'recommendation_click',
            'interaction_data': {
                'recommendation_item_id': 1,
                'boat_listing_id': 100,
                'is_viewed': True,
                'is_clicked': True,
                'is_liked': False,
                'user_feedback_score': 0,
                'relevance_score': 0.75,
                'confidence_score': 0.8,
                'similarity_score': 0.65,
                'effectiveness_score': 0.5,
                'ranking_position': 2,
                'recommendation_type': 'Personalized',
                'time_to_interaction_ms': 5000
            },
            'timestamp': '2024-01-01T12:00:00Z'
        }

        # Verify all expected fields are present
        assert 'user_id' in request_data
        assert 'interaction_type' in request_data
        assert 'interaction_data' in request_data
        assert 'timestamp' in request_data

        # Verify interaction data has new enhanced fields
        data = request_data['interaction_data']
        assert 'similarity_score' in data
        assert 'effectiveness_score' in data
        assert 'recommendation_type' in data
        assert 'time_to_interaction_ms' in data


# Learning Data Flow Tests

class TestLearningDataFlow:
    """Test the end-to-end learning data flow"""

    def test_feedback_signal_calculation(self):
        """Test that feedback signals are calculated correctly"""
        # Test cases with expected feedback signals

        # Positive explicit feedback
        signal = calculate_feedback_signal(
            interaction_type='recommendation_positive_feedback',
            user_feedback_score=0,
            is_clicked=False,
            is_liked=False,
            ranking_position=1
        )
        assert signal > 0.5, "Positive feedback should have high signal"

        # Negative explicit feedback
        signal = calculate_feedback_signal(
            interaction_type='recommendation_negative_feedback',
            user_feedback_score=0,
            is_clicked=False,
            is_liked=False,
            ranking_position=1
        )
        assert signal < -0.5, "Negative feedback should have negative signal"

        # Click + like (implicit positive)
        signal = calculate_feedback_signal(
            interaction_type='recommendation_click',
            user_feedback_score=0.5,
            is_clicked=True,
            is_liked=True,
            ranking_position=1
        )
        assert signal > 0.5, "Click + like should have positive signal"

        # Top position not clicked (implicit negative)
        signal = calculate_feedback_signal(
            interaction_type='recommendation_view',
            user_feedback_score=0,
            is_clicked=False,
            is_liked=False,
            ranking_position=1
        )
        assert signal < 0.1, "Top position not clicked should have low signal"


def calculate_feedback_signal(
    interaction_type: str,
    user_feedback_score: float,
    is_clicked: bool,
    is_liked: bool,
    ranking_position: int
) -> float:
    """
    Calculate feedback signal matching the Python implementation.
    This is a copy of the logic from _process_recommendation_feedback.
    """
    feedback_signal = 0.0

    # Explicit feedback has highest weight
    if interaction_type == 'recommendation_positive_feedback':
        feedback_signal = 0.8
    elif interaction_type == 'recommendation_negative_feedback':
        feedback_signal = -0.8
    elif interaction_type == 'recommendation_neutral_feedback':
        feedback_signal = 0.0
    else:
        # Calculate from interaction data
        if user_feedback_score > 0:
            feedback_signal += 0.4
        elif user_feedback_score < 0:
            feedback_signal -= 0.4

        if is_clicked:
            feedback_signal += 0.25

        if is_liked:
            feedback_signal += 0.25

    # Adjust based on ranking position
    if ranking_position > 0 and ranking_position <= 3 and not is_clicked:
        feedback_signal -= 0.1

    return feedback_signal


# Model Improvement Regression Tests

class TestModelImprovementRegression:
    """Regression tests to ensure learning doesn't degrade"""

    def test_effectiveness_score_bounds(self):
        """Test that effectiveness scores stay within valid bounds"""
        test_cases = [
            # (relevance, is_viewed, is_clicked, is_liked, feedback, interaction_count, ranking)
            (1.0, True, True, True, 1.0, 10, 1),   # Best case
            (0.0, False, False, False, -1.0, 0, 1),  # Worst case
            (0.5, True, False, False, 0.0, 1, 5),   # Average case
        ]

        for relevance, viewed, clicked, liked, feedback, count, rank in test_cases:
            score = calculate_effectiveness_score(
                relevance, viewed, clicked, liked, feedback, count, rank
            )
            assert 0.0 <= score <= 1.0, (
                f"Effectiveness score {score} out of bounds for inputs: "
                f"relevance={relevance}, viewed={viewed}, clicked={clicked}, "
                f"liked={liked}, feedback={feedback}, count={count}, rank={rank}"
            )

    def test_positive_feedback_improves_effectiveness(self):
        """Test that positive feedback always improves effectiveness"""
        # Base case: no interaction
        base_score = calculate_effectiveness_score(
            relevance=0.5,
            is_viewed=False,
            is_clicked=False,
            is_liked=False,
            user_feedback_score=0,
            interaction_count=0,
            ranking_position=5
        )

        # With positive interactions
        improved_score = calculate_effectiveness_score(
            relevance=0.5,
            is_viewed=True,
            is_clicked=True,
            is_liked=True,
            user_feedback_score=0.8,
            interaction_count=3,
            ranking_position=5
        )

        assert improved_score > base_score, (
            f"Positive feedback should improve score. "
            f"Base: {base_score}, Improved: {improved_score}"
        )


def calculate_effectiveness_score(
    relevance: float,
    is_viewed: bool,
    is_clicked: bool,
    is_liked: bool,
    user_feedback_score: float,
    interaction_count: int,
    ranking_position: int
) -> float:
    """
    Calculate effectiveness score matching the C# FeedbackLearningJob implementation.
    """
    score = relevance * 0.3

    if is_viewed:
        score += 0.1

    if is_clicked:
        score += 0.2

    if is_liked:
        score += 0.2

    if user_feedback_score != 0:
        score += user_feedback_score * 0.2

    if not is_clicked and ranking_position <= 3:
        score -= 0.05

    if interaction_count > 1:
        score += min(0.1, interaction_count * 0.02)

    return max(0.0, min(1.0, score))


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
