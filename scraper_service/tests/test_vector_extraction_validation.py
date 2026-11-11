"""
Tests for Vector-Based Extraction Validation Middleware.

These tests verify the validate_extraction_against_similar() method in ContentSimilarityEngine,
which validates extracted boat specifications against similar boats in the vector DB
and flags statistical outliers (>2 std devs from mean).

Tests cover:
- Normal values passing validation
- Anomaly detection with known outlier values
- Handling when no similar boats exist in vector DB
- Graceful degradation when Qdrant/vector service unavailable
- Empty/None extracted specs
- Partial spec data (only some fields present)
- Anomaly threshold (2 std deviation boundary)
- Multiple anomalous fields flagged individually
- Validation result structure
- Edge cases with uniform data, insufficient data points, non-numeric values
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock, MagicMock

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Set test mode before importing modules that check it
os.environ['PYTHON_TEST_MODE'] = 'true'

from vector.content_similarity_engine import ContentSimilarityEngine


class TestVectorExtractionValidation:
    """Test vector-based extraction validation against similar boats in vector DB"""

    def _create_engine_with_mock_vector_service(self, similar_boats=None):
        """Create engine with a mocked vector service that returns specified similar boats"""
        mock_vs = MagicMock()
        mock_vs.qdrant_client = MagicMock()
        mock_vs.collections = {'sailboat_listings': 'sailboat_listings_embeddings'}
        mock_vs._get_embedding = AsyncMock(return_value=[0.1] * 384)

        # Mock query_points to return similar boats
        mock_results = MagicMock()
        if similar_boats:
            points = []
            for boat in similar_boats:
                point = MagicMock()
                point.payload = {'listing_data': boat}
                point.score = 0.85
                points.append(point)
            mock_results.points = points
        else:
            mock_results.points = []

        mock_vs.qdrant_client.query_points = AsyncMock(return_value=mock_results)

        engine = ContentSimilarityEngine(vector_service=mock_vs)
        engine._initialized = True
        return engine

    def _make_catalina_34_fleet(self):
        """Create a typical fleet of Catalina 34 boats for testing"""
        return [
            {'make': 'Catalina', 'model': '34', 'length_overall': 34.5, 'beam': 11.5, 'displacement': 11950, 'draft': 5.5},
            {'make': 'Catalina', 'model': '34', 'length_overall': 34.5, 'beam': 11.5, 'displacement': 12000, 'draft': 5.6},
            {'make': 'Catalina', 'model': '34', 'length_overall': 34.0, 'beam': 11.4, 'displacement': 11900, 'draft': 5.4},
            {'make': 'Catalina', 'model': '34', 'length_overall': 34.5, 'beam': 11.6, 'displacement': 12050, 'draft': 5.5},
            {'make': 'Catalina', 'model': '34', 'length_overall': 34.2, 'beam': 11.5, 'displacement': 11975, 'draft': 5.5},
        ]

    # Test 1: Normal values pass validation
    @pytest.mark.asyncio
    async def test_normal_values_pass_validation(self):
        """Normal extracted specs close to the fleet mean should pass validation"""
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5, 'beam': 11.5, 'displacement': 11950, 'draft': 5.5},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0
        assert result['similar_boats_count'] == 5
        assert 'length_overall' in result['checked_fields']
        assert 'beam' in result['checked_fields']

    # Test 2: Anomaly detection with known outlier values
    @pytest.mark.asyncio
    async def test_anomaly_detection_with_outlier_beam(self):
        """A 25ft boat with 500ft beam should be flagged as an anomaly"""
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5, 'beam': 500, 'displacement': 11950, 'draft': 5.5},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is False
        assert 'beam' in result['anomaly_flags']
        beam_flag = result['anomaly_flags']['beam']
        assert beam_flag['value'] == 500
        assert beam_flag['z_score'] > 2.0
        assert 'message' in beam_flag
        # The other normal fields should not be flagged
        assert 'length_overall' not in result['anomaly_flags']
        assert 'draft' not in result['anomaly_flags']

    # Test 3: Handling when no similar boats exist in vector DB
    @pytest.mark.asyncio
    async def test_no_similar_boats_returns_clean_result(self):
        """When vector DB returns no similar boats, validation should return clean result"""
        engine = self._create_engine_with_mock_vector_service(similar_boats=None)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5, 'beam': 11.5},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0
        assert result['similar_boats_count'] == 0

    # Test 4: Graceful degradation when Qdrant/vector service unavailable
    @pytest.mark.asyncio
    async def test_graceful_degradation_no_vector_service(self):
        """When vector service is None, should return clean result without crashing"""
        engine = ContentSimilarityEngine(vector_service=None)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5, 'beam': 11.5},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0

    @pytest.mark.asyncio
    async def test_graceful_degradation_qdrant_exception(self):
        """When Qdrant throws an exception, should return clean result"""
        mock_vs = MagicMock()
        mock_vs.qdrant_client = MagicMock()
        mock_vs.collections = {'sailboat_listings': 'sailboat_listings_embeddings'}
        mock_vs._get_embedding = AsyncMock(return_value=[0.1] * 384)
        mock_vs.qdrant_client.query_points = AsyncMock(side_effect=Exception("Qdrant connection refused"))

        engine = ContentSimilarityEngine(vector_service=mock_vs)
        engine._initialized = True

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5, 'beam': 11.5},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0

    # Test 5: Empty/None extracted specs
    @pytest.mark.asyncio
    async def test_empty_extracted_specs(self):
        """Empty specs should return clean validation immediately"""
        engine = self._create_engine_with_mock_vector_service(self._make_catalina_34_fleet())

        result = await engine.validate_extraction_against_similar(
            extracted_specs={},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0
        assert len(result['checked_fields']) == 0

    @pytest.mark.asyncio
    async def test_none_extracted_specs(self):
        """None specs should return clean validation immediately"""
        engine = self._create_engine_with_mock_vector_service(self._make_catalina_34_fleet())

        result = await engine.validate_extraction_against_similar(
            extracted_specs=None,
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0

    # Test 6: Partial spec data (only LOA, no beam/displacement)
    @pytest.mark.asyncio
    async def test_partial_spec_data_only_loa(self):
        """Only LOA provided should validate just that field"""
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert 'length_overall' in result['checked_fields']
        # Fields not provided should not be checked
        assert 'beam' not in result['checked_fields']
        assert 'displacement' not in result['checked_fields']

    # Test 7: Anomaly threshold - values within 2 std devs pass, beyond 2 flagged
    @pytest.mark.asyncio
    async def test_value_within_two_std_devs_passes(self):
        """A value within 2 standard deviations should pass validation"""
        # Build boats with known distribution
        # LOA values: 34.0, 34.2, 34.5, 34.5, 34.5 -> mean ~34.34, std ~0.2
        # A value of 34.7 is about 1.8 std devs away -> should pass
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.7},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert 'length_overall' not in result['anomaly_flags']

    @pytest.mark.asyncio
    async def test_value_beyond_two_std_devs_flagged(self):
        """A value beyond 2 standard deviations should be flagged"""
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        # LOA mean ~34.34, std ~0.2 -> a value of 40 is way beyond 2 std devs
        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 40.0},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is False
        assert 'length_overall' in result['anomaly_flags']
        assert result['anomaly_flags']['length_overall']['z_score'] > 2.0

    # Test 8: Multiple anomalous fields get individually flagged
    @pytest.mark.asyncio
    async def test_multiple_anomalous_fields_flagged(self):
        """Multiple outlier fields should each be individually flagged"""
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={
                'length_overall': 100.0,  # Way off
                'beam': 500.0,            # Way off
                'displacement': 11950,    # Normal
                'draft': 50.0             # Way off
            },
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is False
        assert 'length_overall' in result['anomaly_flags']
        assert 'beam' in result['anomaly_flags']
        assert 'draft' in result['anomaly_flags']
        # displacement is normal
        assert 'displacement' not in result['anomaly_flags']
        # Each flag should have the expected structure
        for field_name in ['length_overall', 'beam', 'draft']:
            flag = result['anomaly_flags'][field_name]
            assert 'value' in flag
            assert 'mean' in flag
            assert 'std' in flag
            assert 'z_score' in flag
            assert 'message' in flag

    # Test 9: Validation result structure has expected keys
    @pytest.mark.asyncio
    async def test_validation_result_structure(self):
        """Result must have is_valid, anomaly_flags, checked_fields, similar_boats_count"""
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5, 'beam': 11.5},
            make='Catalina',
            model='34'
        )

        assert 'is_valid' in result
        assert 'anomaly_flags' in result
        assert 'checked_fields' in result
        assert 'similar_boats_count' in result
        assert isinstance(result['is_valid'], bool)
        assert isinstance(result['anomaly_flags'], dict)
        assert isinstance(result['checked_fields'], list)
        assert isinstance(result['similar_boats_count'], int)

    # Test 10: Non-numeric values in extracted specs are skipped gracefully
    @pytest.mark.asyncio
    async def test_non_numeric_specs_skipped(self):
        """Non-numeric spec values should be skipped without error"""
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={
                'length_overall': 'thirty-four',  # Not numeric
                'beam': None,                      # None
                'displacement': 11950,             # Valid numeric
            },
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        # Only displacement should be checked (length_overall is non-numeric, beam is None)
        assert 'displacement' in result['checked_fields']
        assert 'length_overall' not in result['checked_fields']
        assert 'beam' not in result['checked_fields']

    # Test 11: Insufficient data points (fewer than 3) skips statistical check
    @pytest.mark.asyncio
    async def test_insufficient_data_points_skips_check(self):
        """With fewer than 3 similar boats, statistical check should be skipped"""
        # Only 2 similar boats - not enough for reliable statistics
        similar_boats = [
            {'make': 'Catalina', 'model': '34', 'length_overall': 34.5, 'beam': 11.5},
            {'make': 'Catalina', 'model': '34', 'length_overall': 34.0, 'beam': 11.4},
        ]
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        # Even an extreme value should not be flagged with < 3 data points
        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 100.0, 'beam': 500.0},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0
        assert result['similar_boats_count'] == 2

    # Test 12: Uniform data (zero std dev) flags any different value
    @pytest.mark.asyncio
    async def test_uniform_data_flags_different_value(self):
        """When all similar boats have identical specs, any different value is flagged"""
        similar_boats = [
            {'make': 'Hunter', 'model': '27', 'length_overall': 27.0, 'beam': 9.0},
            {'make': 'Hunter', 'model': '27', 'length_overall': 27.0, 'beam': 9.0},
            {'make': 'Hunter', 'model': '27', 'length_overall': 27.0, 'beam': 9.0},
            {'make': 'Hunter', 'model': '27', 'length_overall': 27.0, 'beam': 9.0},
        ]
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 28.0, 'beam': 9.0},
            make='Hunter',
            model='27'
        )

        assert result['is_valid'] is False
        assert 'length_overall' in result['anomaly_flags']
        # Beam is identical to all others, should not be flagged
        assert 'beam' not in result['anomaly_flags']

    # Test 13: Embedding generation failure returns clean result
    @pytest.mark.asyncio
    async def test_embedding_failure_returns_clean_result(self):
        """If embedding generation fails (returns None), return clean result"""
        mock_vs = MagicMock()
        mock_vs.qdrant_client = MagicMock()
        mock_vs.collections = {'sailboat_listings': 'sailboat_listings_embeddings'}
        mock_vs._get_embedding = AsyncMock(return_value=None)  # Embedding fails

        engine = ContentSimilarityEngine(vector_service=mock_vs)
        engine._initialized = True

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5, 'beam': 11.5},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0

    # Test 14: Anomaly flag message contains field name and z_score info
    @pytest.mark.asyncio
    async def test_anomaly_flag_message_content(self):
        """Anomaly flag message should contain field name and deviation info"""
        similar_boats = self._make_catalina_34_fleet()
        engine = self._create_engine_with_mock_vector_service(similar_boats)

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'beam': 500.0},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is False
        flag = result['anomaly_flags']['beam']
        assert 'beam' in flag['message']
        assert '500' in flag['message']
        assert 'std dev' in flag['message'] or 'std_dev' in flag['message'] or 'std' in flag['message'].lower()

    # Test 15: No qdrant_client on vector service returns clean result
    @pytest.mark.asyncio
    async def test_no_qdrant_client_returns_clean_result(self):
        """If vector service has no qdrant_client, should return clean result"""
        mock_vs = MagicMock()
        mock_vs.qdrant_client = None
        mock_vs.collections = {}

        engine = ContentSimilarityEngine(vector_service=mock_vs)
        engine._initialized = True

        result = await engine.validate_extraction_against_similar(
            extracted_specs={'length_overall': 34.5},
            make='Catalina',
            model='34'
        )

        assert result['is_valid'] is True
        assert len(result['anomaly_flags']) == 0
