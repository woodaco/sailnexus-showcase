"""
Tests for the Extraction Quality Scorer module.

These tests verify quality scoring functionality including
dimension scoring, metric calculations, and quality grade assignment.
"""

import pytest
import sys
import os
from datetime import datetime

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from quality.extraction_quality_scorer import (
    ExtractionQualityScorer,
    QualityDimension,
    QualityMetric,
    QualityScore,
    OverallQualityAssessment
)


class TestQualityDimension:
    """Tests for QualityDimension enum."""

    def test_all_dimensions_exist(self):
        """Test that all expected dimensions exist."""
        expected = [
            "COMPLETENESS", "ACCURACY", "CONSISTENCY",
            "RICHNESS", "FRESHNESS", "TRUSTWORTHINESS"
        ]
        for dim in expected:
            assert hasattr(QualityDimension, dim)

    def test_dimension_values(self):
        """Test dimension string values."""
        assert QualityDimension.COMPLETENESS.value == "completeness"
        assert QualityDimension.ACCURACY.value == "accuracy"
        assert QualityDimension.CONSISTENCY.value == "consistency"
        assert QualityDimension.RICHNESS.value == "richness"
        assert QualityDimension.FRESHNESS.value == "freshness"
        assert QualityDimension.TRUSTWORTHINESS.value == "trustworthiness"


class TestQualityMetric:
    """Tests for QualityMetric enum."""

    def test_all_metrics_exist(self):
        """Test that all expected metrics exist."""
        expected = [
            "FIELD_COVERAGE", "FIELD_QUALITY", "DATA_COHERENCE",
            "INFORMATION_DENSITY", "CONTENT_UNIQUENESS",
            "TEMPORAL_RELEVANCE", "SOURCE_RELIABILITY"
        ]
        for metric in expected:
            assert hasattr(QualityMetric, metric)

    def test_metric_values(self):
        """Test metric string values."""
        assert QualityMetric.FIELD_COVERAGE.value == "field_coverage"
        assert QualityMetric.FIELD_QUALITY.value == "field_quality"
        assert QualityMetric.DATA_COHERENCE.value == "data_coherence"


class TestQualityScore:
    """Tests for QualityScore dataclass."""

    def test_score_creation(self):
        """Test creating quality score."""
        score = QualityScore(
            dimension=QualityDimension.COMPLETENESS,
            score=0.85,
            confidence=0.9,
            contributing_metrics={
                QualityMetric.FIELD_COVERAGE: 0.9,
                QualityMetric.FIELD_QUALITY: 0.8
            },
            issues=["Missing beam field"],
            suggestions=["Add beam measurement"]
        )

        assert score.dimension == QualityDimension.COMPLETENESS
        assert score.score == 0.85
        assert score.confidence == 0.9
        assert len(score.contributing_metrics) == 2
        assert len(score.issues) == 1
        assert len(score.suggestions) == 1

    def test_score_with_metadata(self):
        """Test score with metadata."""
        score = QualityScore(
            dimension=QualityDimension.ACCURACY,
            score=0.75,
            confidence=0.85,
            contributing_metrics={},
            issues=[],
            suggestions=[],
            metadata={"validation_method": "cross_reference"}
        )

        assert score.metadata["validation_method"] == "cross_reference"


class TestOverallQualityAssessment:
    """Tests for OverallQualityAssessment dataclass."""

    def test_assessment_creation(self):
        """Test creating quality assessment."""
        dimension_scores = {
            QualityDimension.COMPLETENESS: QualityScore(
                dimension=QualityDimension.COMPLETENESS,
                score=0.9,
                confidence=0.95,
                contributing_metrics={},
                issues=[],
                suggestions=[]
            )
        }

        assessment = OverallQualityAssessment(
            overall_score=85.0,
            confidence=0.9,
            dimension_scores=dimension_scores,
            quality_grade="B",
            is_acceptable=True,
            critical_issues=[],
            improvement_recommendations=["Add more images"],
            processing_time_ms=100.0
        )

        assert assessment.overall_score == 85.0
        assert assessment.quality_grade == "B"
        assert assessment.is_acceptable is True
        assert len(assessment.improvement_recommendations) == 1

    def test_assessment_with_critical_issues(self):
        """Test assessment with critical issues."""
        assessment = OverallQualityAssessment(
            overall_score=30.0,
            confidence=0.8,
            dimension_scores={},
            quality_grade="F",
            is_acceptable=False,
            critical_issues=["Missing title", "Invalid price"],
            improvement_recommendations=[],
            processing_time_ms=50.0
        )

        assert assessment.is_acceptable is False
        assert assessment.quality_grade == "F"
        assert len(assessment.critical_issues) == 2


class TestExtractionQualityScorer:
    """Tests for ExtractionQualityScorer class."""

    @pytest.fixture
    def scorer(self):
        """Create ExtractionQualityScorer instance."""
        return ExtractionQualityScorer()

    def test_initialization(self, scorer):
        """Test scorer initializes correctly."""
        assert scorer.quality_history is not None
        assert scorer.quality_benchmarks is not None
        assert scorer.scoring_weights is not None
        assert scorer.field_importance is not None
        assert scorer.ml_features is not None

    def test_benchmarks_initialization(self, scorer):
        """Test quality benchmarks are initialized."""
        benchmarks = scorer.quality_benchmarks

        assert 'excellent_threshold' in benchmarks
        assert 'good_threshold' in benchmarks
        assert 'acceptable_threshold' in benchmarks
        assert 'poor_threshold' in benchmarks
        assert 'minimum_fields' in benchmarks
        assert 'field_quality_thresholds' in benchmarks
        assert 'data_coherence_rules' in benchmarks

    def test_benchmark_values(self, scorer):
        """Test benchmark threshold values."""
        benchmarks = scorer.quality_benchmarks

        assert benchmarks['excellent_threshold'] == 90.0
        assert benchmarks['good_threshold'] == 75.0
        assert benchmarks['acceptable_threshold'] == 50.0
        assert benchmarks['poor_threshold'] == 40.0

    def test_scoring_weights(self, scorer):
        """Test scoring weights are initialized."""
        weights = scorer.scoring_weights

        # All dimensions should have weights
        for dimension in QualityDimension:
            assert dimension in weights

        # Weights should sum to approximately 1.0
        total = sum(weights.values())
        assert 0.99 <= total <= 1.01

    def test_scoring_weight_values(self, scorer):
        """Test specific scoring weight values."""
        weights = scorer.scoring_weights

        # Completeness is most important for boat data
        assert weights[QualityDimension.COMPLETENESS] == 0.30
        assert weights[QualityDimension.ACCURACY] == 0.20
        assert weights[QualityDimension.RICHNESS] == 0.20
        assert weights[QualityDimension.TRUSTWORTHINESS] == 0.15

    def test_field_importance(self, scorer):
        """Test field importance weights are initialized."""
        importance = scorer.field_importance

        # Critical fields should have high importance
        assert importance['title'] == 1.0
        assert importance['price'] == 1.0
        assert importance['year'] == 1.0
        assert importance['length'] == 1.0

        # Optional fields should have lower importance
        assert importance['contact'] < importance['title']
        assert importance['listing_date'] < importance['price']

    def test_ml_features(self, scorer):
        """Test ML features are initialized."""
        features = scorer.ml_features

        assert 'text_features' in features
        assert 'numerical_features' in features
        assert 'structural_features' in features
        assert 'domain_features' in features


class TestMinimumFieldsCategories:
    """Tests for minimum fields categories."""

    @pytest.fixture
    def scorer(self):
        """Create ExtractionQualityScorer instance."""
        return ExtractionQualityScorer()

    def test_critical_fields(self, scorer):
        """Test critical fields list."""
        critical = scorer.quality_benchmarks['minimum_fields']['critical']

        assert 'title' in critical
        assert 'price' in critical
        assert 'year' in critical
        assert 'length' in critical
        assert 'location' in critical
        assert 'url' in critical

    def test_important_fields(self, scorer):
        """Test important fields list."""
        important = scorer.quality_benchmarks['minimum_fields']['important']

        assert 'make' in important
        assert 'model' in important
        assert 'description' in important
        assert 'images' in important

    def test_nice_to_have_fields(self, scorer):
        """Test nice-to-have fields list."""
        nice_to_have = scorer.quality_benchmarks['minimum_fields']['nice_to_have']

        assert 'beam' in nice_to_have
        assert 'draft' in nice_to_have
        assert 'engine' in nice_to_have
        assert 'features' in nice_to_have
        assert 'contact' in nice_to_have


class TestFieldQualityThresholds:
    """Tests for field quality thresholds."""

    @pytest.fixture
    def scorer(self):
        """Create ExtractionQualityScorer instance."""
        return ExtractionQualityScorer()

    def test_title_thresholds(self, scorer):
        """Test title field quality thresholds."""
        title_thresholds = scorer.quality_benchmarks['field_quality_thresholds']['title']

        assert title_thresholds['min_length'] == 10
        assert title_thresholds['max_length'] == 200
        assert 'must_contain' in title_thresholds

    def test_price_thresholds(self, scorer):
        """Test price field quality thresholds."""
        price_thresholds = scorer.quality_benchmarks['field_quality_thresholds']['price']

        assert price_thresholds['min_value'] == 1000
        assert price_thresholds['max_value'] == 10000000
        assert 'format_indicators' in price_thresholds

    def test_description_thresholds(self, scorer):
        """Test description field quality thresholds."""
        desc_thresholds = scorer.quality_benchmarks['field_quality_thresholds']['description']

        assert desc_thresholds['min_length'] == 50
        assert desc_thresholds['max_length'] == 5000
        assert 'richness_indicators' in desc_thresholds

    def test_year_thresholds(self, scorer):
        """Test year field quality thresholds."""
        year_thresholds = scorer.quality_benchmarks['field_quality_thresholds']['year']

        assert year_thresholds['min_value'] == 1900
        # Max year should be current year + 2
        assert year_thresholds['max_value'] >= datetime.now().year

    def test_length_thresholds(self, scorer):
        """Test length field quality thresholds."""
        length_thresholds = scorer.quality_benchmarks['field_quality_thresholds']['length']

        assert length_thresholds['min_value'] == 15
        assert length_thresholds['max_value'] == 300
        assert length_thresholds['units_required'] is True


class TestDataCoherenceRules:
    """Tests for data coherence rules."""

    @pytest.fixture
    def scorer(self):
        """Create ExtractionQualityScorer instance."""
        return ExtractionQualityScorer()

    def test_price_length_ratio(self, scorer):
        """Test price per length ratio rules."""
        coherence = scorer.quality_benchmarks['data_coherence_rules']

        assert 'price_length_ratio' in coherence
        assert coherence['price_length_ratio']['min'] == 500
        assert coherence['price_length_ratio']['max'] == 20000

    def test_coherence_flags(self, scorer):
        """Test coherence rule flags."""
        coherence = scorer.quality_benchmarks['data_coherence_rules']

        assert coherence['year_condition_alignment'] is True
        assert coherence['location_consistency'] is True
        assert coherence['dimension_proportions'] is True


class TestPerformanceMetrics:
    """Tests for performance metrics tracking."""

    @pytest.fixture
    def scorer(self):
        """Create ExtractionQualityScorer instance."""
        return ExtractionQualityScorer()

    def test_metrics_structure(self, scorer):
        """Test performance metrics have correct structure."""
        metrics = scorer.performance_metrics

        assert 'total_scores_calculated' in metrics
        assert 'avg_processing_time_ms' in metrics
        assert 'avg_overall_score' in metrics
        assert 'quality_distribution' in metrics
        assert 'dimension_averages' in metrics
        assert 'ml_predictions_accuracy' in metrics
        assert 'outlier_detection_rate' in metrics
        assert 'automated_corrections' in metrics

    def test_quality_distribution_grades(self, scorer):
        """Test quality distribution has all grades."""
        distribution = scorer.performance_metrics['quality_distribution']

        assert 'A' in distribution
        assert 'B' in distribution
        assert 'C' in distribution
        assert 'D' in distribution
        assert 'F' in distribution

    def test_dimension_averages_initialized(self, scorer):
        """Test dimension averages are initialized."""
        averages = scorer.performance_metrics['dimension_averages']

        for dimension in QualityDimension:
            assert dimension.value in averages
            assert averages[dimension.value] == 0.0


class TestMLFeatures:
    """Tests for ML feature configurations."""

    @pytest.fixture
    def scorer(self):
        """Create ExtractionQualityScorer instance."""
        return ExtractionQualityScorer()

    def test_text_features(self, scorer):
        """Test text feature configurations."""
        text_features = scorer.ml_features['text_features']

        assert text_features['readability_metrics'] is True
        assert text_features['sentiment_analysis'] is True
        assert text_features['information_density'] is True
        assert text_features['language_quality'] is True

    def test_numerical_features(self, scorer):
        """Test numerical feature configurations."""
        num_features = scorer.ml_features['numerical_features']

        assert num_features['outlier_detection'] is True
        assert num_features['distribution_analysis'] is True
        assert num_features['correlation_analysis'] is True
        assert num_features['trend_analysis'] is True

    def test_structural_features(self, scorer):
        """Test structural feature configurations."""
        struct_features = scorer.ml_features['structural_features']

        assert struct_features['schema_compliance'] is True
        assert struct_features['data_type_consistency'] is True
        assert struct_features['relationship_integrity'] is True
        assert struct_features['format_standardization'] is True

    def test_domain_features(self, scorer):
        """Test domain-specific feature configurations."""
        domain_features = scorer.ml_features['domain_features']

        assert domain_features['market_reasonableness'] is True
        assert domain_features['boat_specification_validity'] is True
        assert domain_features['price_prediction_confidence'] is True
        assert domain_features['condition_alignment'] is True


class TestBoatSpecificFieldImportance:
    """Tests for boat-specific field importance weights."""

    @pytest.fixture
    def scorer(self):
        """Create ExtractionQualityScorer instance."""
        return ExtractionQualityScorer()

    def test_boat_specific_fields(self, scorer):
        """Test boat-specific field importance weights."""
        importance = scorer.field_importance

        # Boat-specific fields should have appropriate weights
        assert 'beam' in importance
        assert 'draft' in importance
        assert 'displacement' in importance
        assert 'hull_material' in importance
        assert 'boat_type' in importance

        # These should have higher importance for boats
        assert importance['beam'] >= 0.5
        assert importance['draft'] >= 0.5
        assert importance['hull_material'] >= 0.5

    def test_sailboat_specific_fields(self, scorer):
        """Test sailboat-specific field importance."""
        importance = scorer.field_importance

        # Check for sailboat-specific fields if present
        if 'keel_type' in importance:
            assert importance['keel_type'] > 0
        if 'rigging_type' in importance:
            assert importance['rigging_type'] > 0
        if 'sail_area' in importance:
            assert importance['sail_area'] > 0


class TestQualityGradeAssignment:
    """Tests for quality grade assignment logic."""

    @pytest.fixture
    def scorer(self):
        """Create ExtractionQualityScorer instance."""
        return ExtractionQualityScorer()

    def test_grade_thresholds(self, scorer):
        """Test grade threshold consistency."""
        benchmarks = scorer.quality_benchmarks

        # Grades should be in descending order
        assert benchmarks['excellent_threshold'] > benchmarks['good_threshold']
        assert benchmarks['good_threshold'] > benchmarks['acceptable_threshold']
        assert benchmarks['acceptable_threshold'] > benchmarks['poor_threshold']


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
