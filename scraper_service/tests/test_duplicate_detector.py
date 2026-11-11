"""
Tests for the Duplicate Detector module.

These tests verify duplicate detection functionality including
similarity methods, threshold handling, and cross-source detection.
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from quality.duplicate_detector import (
    DuplicateDetector,
    SimilarityMethod,
    DuplicateType,
    SimilarityScore,
    DuplicateResult,
    DeduplicationResult
)


class TestSimilarityMethod:
    """Tests for SimilarityMethod enum."""

    def test_all_methods_exist(self):
        """Test that all expected similarity methods exist."""
        expected = ["EXACT", "FUZZY", "SEMANTIC", "COMPOSITE"]
        for method in expected:
            assert hasattr(SimilarityMethod, method)

    def test_method_values(self):
        """Test similarity method string values."""
        assert SimilarityMethod.EXACT.value == "exact"
        assert SimilarityMethod.FUZZY.value == "fuzzy"
        assert SimilarityMethod.SEMANTIC.value == "semantic"
        assert SimilarityMethod.COMPOSITE.value == "composite"


class TestDuplicateType:
    """Tests for DuplicateType enum."""

    def test_all_types_exist(self):
        """Test that all expected duplicate types exist."""
        expected = ["EXACT_DUPLICATE", "NEAR_DUPLICATE", "POSSIBLE_DUPLICATE", "VARIANT"]
        for dtype in expected:
            assert hasattr(DuplicateType, dtype)

    def test_type_values(self):
        """Test duplicate type string values."""
        assert DuplicateType.EXACT_DUPLICATE.value == "exact_duplicate"
        assert DuplicateType.NEAR_DUPLICATE.value == "near_duplicate"
        assert DuplicateType.POSSIBLE_DUPLICATE.value == "possible_duplicate"
        assert DuplicateType.VARIANT.value == "variant"


class TestSimilarityScore:
    """Tests for SimilarityScore dataclass."""

    def test_score_creation(self):
        """Test creating similarity score."""
        score = SimilarityScore(
            method=SimilarityMethod.FUZZY,
            field="title",
            score=0.92,
            confidence=0.95
        )

        assert score.method == SimilarityMethod.FUZZY
        assert score.field == "title"
        assert score.score == 0.92
        assert score.confidence == 0.95

    def test_score_with_metadata(self):
        """Test score with metadata."""
        score = SimilarityScore(
            method=SimilarityMethod.SEMANTIC,
            field="description",
            score=0.85,
            confidence=0.9,
            metadata={"embedding_model": "sentence-transformers"}
        )

        assert score.metadata["embedding_model"] == "sentence-transformers"


class TestDuplicateResult:
    """Tests for DuplicateResult dataclass."""

    def test_result_creation(self):
        """Test creating duplicate result."""
        similarity_scores = [
            SimilarityScore(
                method=SimilarityMethod.EXACT,
                field="title",
                score=1.0,
                confidence=1.0
            )
        ]

        result = DuplicateResult(
            record1_id="boat-1",
            record2_id="boat-2",
            duplicate_type=DuplicateType.EXACT_DUPLICATE,
            overall_similarity=0.98,
            confidence=0.95,
            similarity_scores=similarity_scores,
            matching_fields=["title", "price", "year"],
            differing_fields=["url"],
            evidence={"title_match": True}
        )

        assert result.record1_id == "boat-1"
        assert result.record2_id == "boat-2"
        assert result.duplicate_type == DuplicateType.EXACT_DUPLICATE
        assert result.overall_similarity == 0.98
        assert len(result.matching_fields) == 3

    def test_result_with_variant_type(self):
        """Test result with variant type."""
        result = DuplicateResult(
            record1_id="boat-1",
            record2_id="boat-3",
            duplicate_type=DuplicateType.VARIANT,
            overall_similarity=0.65,
            confidence=0.7,
            similarity_scores=[],
            matching_fields=["make", "model"],
            differing_fields=["year", "price", "location"],
            evidence={}
        )

        assert result.duplicate_type == DuplicateType.VARIANT
        assert result.overall_similarity == 0.65


class TestDeduplicationResult:
    """Tests for DeduplicationResult dataclass."""

    def test_result_creation(self):
        """Test creating deduplication result."""
        result = DeduplicationResult(
            total_records=100,
            unique_records=85,
            duplicates_found=15,
            duplicate_groups=[["boat-1", "boat-2"], ["boat-3", "boat-4", "boat-5"]],
            duplicate_details=[],
            processing_time_ms=500.0
        )

        assert result.total_records == 100
        assert result.unique_records == 85
        assert result.duplicates_found == 15
        assert len(result.duplicate_groups) == 2
        assert result.timestamp is not None


class TestDuplicateDetector:
    """Tests for DuplicateDetector class."""

    @pytest.fixture
    def detector(self):
        """Create DuplicateDetector instance."""
        return DuplicateDetector()

    @pytest.fixture
    def detector_with_vector_service(self, mock_vector_service):
        """Create DuplicateDetector with vector service."""
        return DuplicateDetector(vector_service=mock_vector_service)

    def test_initialization(self, detector):
        """Test detector initializes correctly."""
        assert detector.similarity_thresholds is not None
        assert detector.field_weights is not None
        assert detector.detection_history is not None
        assert detector.known_duplicates_cache is not None
        assert detector.performance_metrics is not None

    def test_similarity_thresholds(self, detector):
        """Test similarity thresholds are initialized."""
        thresholds = detector.similarity_thresholds

        assert 'exact_duplicate' in thresholds
        assert 'near_duplicate' in thresholds
        assert 'possible_duplicate' in thresholds
        assert 'variant' in thresholds
        assert 'fuzzy_text_threshold' in thresholds
        assert 'price_tolerance' in thresholds
        assert 'year_tolerance' in thresholds

    def test_threshold_values(self, detector):
        """Test threshold values are correct."""
        thresholds = detector.similarity_thresholds

        assert thresholds['exact_duplicate'] == 0.95
        assert thresholds['near_duplicate'] == 0.85
        assert thresholds['possible_duplicate'] == 0.70
        assert thresholds['variant'] == 0.60
        assert thresholds['price_tolerance'] == 0.10
        assert thresholds['year_tolerance'] == 1

    def test_field_weights(self, detector):
        """Test field weights are initialized."""
        weights = detector.field_weights

        assert 'title' in weights
        assert 'price' in weights
        assert 'year' in weights
        assert 'make' in weights
        assert 'model' in weights
        assert 'length' in weights
        assert 'hin' in weights

    def test_hin_highest_weight(self, detector):
        """Test HIN has highest weight."""
        weights = detector.field_weights

        # HIN should be the strongest identifier
        assert weights['hin'] == 0.25
        # HIN weight should be higher than individual field weights
        assert weights['hin'] > weights['make']
        assert weights['hin'] > weights['model']

    def test_performance_metrics_structure(self, detector):
        """Test performance metrics have correct structure."""
        metrics = detector.performance_metrics

        assert 'total_comparisons' in metrics
        assert 'duplicates_detected' in metrics
        assert 'avg_processing_time_ms' in metrics
        assert 'false_positives' in metrics
        assert 'false_negatives' in metrics
        assert 'method_usage' in metrics
        assert 'cross_source_duplicates' in metrics
        assert 'same_source_duplicates' in metrics

    def test_method_usage_tracking(self, detector):
        """Test method usage tracking is initialized."""
        method_usage = detector.performance_metrics['method_usage']

        for method in SimilarityMethod:
            assert method.value in method_usage
            assert method_usage[method.value] == 0


class TestFieldWeights:
    """Tests for field weight configurations."""

    @pytest.fixture
    def detector(self):
        """Create DuplicateDetector instance."""
        return DuplicateDetector()

    def test_critical_field_weights(self, detector):
        """Test weights for critical fields."""
        weights = detector.field_weights

        # Critical identifier fields should have higher weights
        assert weights['hin'] >= 0.20
        assert weights['title'] >= 0.15
        assert weights['price'] >= 0.10

    def test_dimension_field_weights(self, detector):
        """Test weights for dimension fields."""
        weights = detector.field_weights

        assert 'length' in weights
        assert 'beam' in weights
        assert 'draft' in weights

        # Dimension fields should have moderate weights
        assert 0.04 <= weights['beam'] <= 0.15
        assert 0.04 <= weights['draft'] <= 0.15

    def test_url_low_weight(self, detector):
        """Test URL has low weight (differs across sources)."""
        weights = detector.field_weights

        # URLs often differ for same boat across sources
        assert weights['url'] <= 0.05

    def test_cross_source_fields(self, detector):
        """Test cross-source detection fields exist."""
        weights = detector.field_weights

        assert 'source_domain' in weights
        assert 'external_id' in weights or 'listing_id' in weights
        assert 'registration_number' in weights


class TestBoatMakeSynonyms:
    """Tests for boat make synonym handling."""

    @pytest.fixture
    def detector(self):
        """Create DuplicateDetector instance."""
        return DuplicateDetector()

    def test_synonyms_initialized(self, detector):
        """Test boat make synonyms are initialized."""
        assert hasattr(detector, 'boat_make_synonyms')
        assert detector.boat_make_synonyms is not None


class TestModelVariations:
    """Tests for model variation handling."""

    @pytest.fixture
    def detector(self):
        """Create DuplicateDetector instance."""
        return DuplicateDetector()

    def test_variations_initialized(self, detector):
        """Test model variations are initialized."""
        assert hasattr(detector, 'common_model_variations')
        assert detector.common_model_variations is not None


class TestConfigurationFlags:
    """Tests for configuration flags."""

    @pytest.fixture
    def detector(self):
        """Create DuplicateDetector instance."""
        return DuplicateDetector()

    def test_phonetic_matching_flag(self, detector):
        """Test phonetic matching flag."""
        assert hasattr(detector, 'enable_phonetic_matching')
        # Should be True if phonetics library available
        assert isinstance(detector.enable_phonetic_matching, bool)

    def test_cross_source_detection_flag(self, detector):
        """Test cross-source detection flag."""
        assert hasattr(detector, 'enable_cross_source_detection')
        assert detector.enable_cross_source_detection is True

    def test_price_trend_analysis_flag(self, detector):
        """Test price trend analysis flag."""
        assert hasattr(detector, 'enable_price_trend_analysis')
        assert detector.enable_price_trend_analysis is True

    def test_cache_age_config(self, detector):
        """Test cache age configuration."""
        assert hasattr(detector, 'max_cache_age_hours')
        assert detector.max_cache_age_hours == 24

    def test_price_anomaly_threshold(self, detector):
        """Test price anomaly threshold."""
        assert hasattr(detector, 'price_anomaly_threshold')
        assert detector.price_anomaly_threshold == 0.5


class TestDuplicateTypeClassification:
    """Tests for duplicate type classification logic."""

    @pytest.fixture
    def detector(self):
        """Create DuplicateDetector instance."""
        return DuplicateDetector()

    def test_exact_duplicate_threshold(self, detector):
        """Test exact duplicate threshold."""
        thresholds = detector.similarity_thresholds

        # Score >= 0.95 should be exact duplicate
        assert thresholds['exact_duplicate'] == 0.95

    def test_near_duplicate_threshold(self, detector):
        """Test near duplicate threshold."""
        thresholds = detector.similarity_thresholds

        # Score >= 0.85 (but < 0.95) should be near duplicate
        assert thresholds['near_duplicate'] == 0.85
        assert thresholds['near_duplicate'] < thresholds['exact_duplicate']

    def test_possible_duplicate_threshold(self, detector):
        """Test possible duplicate threshold."""
        thresholds = detector.similarity_thresholds

        # Score >= 0.70 (but < 0.85) should be possible duplicate
        assert thresholds['possible_duplicate'] == 0.70
        assert thresholds['possible_duplicate'] < thresholds['near_duplicate']

    def test_variant_threshold(self, detector):
        """Test variant threshold."""
        thresholds = detector.similarity_thresholds

        # Score >= 0.60 (but < 0.70) should be variant
        assert thresholds['variant'] == 0.60
        assert thresholds['variant'] < thresholds['possible_duplicate']


class TestToleranceSettings:
    """Tests for tolerance settings."""

    @pytest.fixture
    def detector(self):
        """Create DuplicateDetector instance."""
        return DuplicateDetector()

    def test_price_tolerance(self, detector):
        """Test price tolerance setting."""
        thresholds = detector.similarity_thresholds

        # 10% price tolerance
        assert thresholds['price_tolerance'] == 0.10

    def test_year_tolerance(self, detector):
        """Test year tolerance setting."""
        thresholds = detector.similarity_thresholds

        # 1 year tolerance
        assert thresholds['year_tolerance'] == 1

    def test_dimension_tolerance(self, detector):
        """Test dimension tolerance setting."""
        thresholds = detector.similarity_thresholds

        # 5% dimension tolerance
        assert thresholds['dimension_tolerance'] == 0.05

    def test_semantic_threshold(self, detector):
        """Test semantic similarity threshold."""
        thresholds = detector.similarity_thresholds

        assert thresholds['semantic_threshold'] == 0.75

    def test_fuzzy_text_threshold(self, detector):
        """Test fuzzy text matching threshold."""
        thresholds = detector.similarity_thresholds

        assert thresholds['fuzzy_text_threshold'] == 0.85


class TestVectorServiceIntegration:
    """Tests for vector service integration."""

    @pytest.fixture
    def detector_with_service(self, mock_vector_service):
        """Create detector with mock vector service."""
        return DuplicateDetector(vector_service=mock_vector_service)

    def test_vector_service_stored(self, detector_with_service, mock_vector_service):
        """Test vector service is stored."""
        assert detector_with_service.vector_service is mock_vector_service

    def test_detector_without_service(self):
        """Test detector works without vector service."""
        detector = DuplicateDetector()
        assert detector.vector_service is None


class TestDetectionHistory:
    """Tests for detection history tracking."""

    @pytest.fixture
    def detector(self):
        """Create DuplicateDetector instance."""
        return DuplicateDetector()

    def test_history_initialized(self, detector):
        """Test detection history is initialized."""
        assert detector.detection_history is not None
        assert isinstance(detector.detection_history, list)
        assert len(detector.detection_history) == 0

    def test_cache_initialized(self, detector):
        """Test known duplicates cache is initialized."""
        assert detector.known_duplicates_cache is not None
        assert isinstance(detector.known_duplicates_cache, dict)
        assert len(detector.known_duplicates_cache) == 0


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
