"""
tests for the QualityPredictor ML system and sub-models.

Covers: QualityPredictor initialization, feature extraction, prediction,
ensemble combination, domain adjustments, learning, cache management,
DomainSpecificPredictor, ContentBasedPredictor, HybridPredictor, EnsemblePredictor,
and global initialization functions.
"""

import pytest
from datetime import datetime
from unittest.mock import Mock, AsyncMock

import sys
import os

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from ml.quality_predictor import (
    PredictionModel,
    QualityMetric,
    QualityFeatures,
    QualityPrediction,
    QualityPredictor,
    DomainSpecificPredictor,
    ContentBasedPredictor,
    HybridPredictor,
    EnsemblePredictor,
    initialize_quality_predictor,
    get_quality_predictor,
)


# Helpers

def make_features(**overrides) -> QualityFeatures:
    """Build a QualityFeatures with sensible defaults and optional overrides."""
    defaults = dict(
        domain="yachtworld.com",
        url_depth=3,
        url_parameters=0,
        has_pagination=False,
        is_detail_page=True,
        content_length=5000,
        html_structure_score=0.7,
        text_density=0.5,
        image_count=5,
        domain_success_rate=0.8,
        recent_extraction_quality=0.75,
        time_since_last_success=100.0,
        response_time=1.0,
        status_code=200,
        content_encoding="utf-8",
        has_boat_keywords=True,
        has_price_indicators=True,
        has_specification_sections=True,
        has_contact_info=True,
    )
    defaults.update(overrides)
    return QualityFeatures(**defaults)


SAMPLE_BOAT_HTML = """
<html><head><title>2020 Catalina 385</title></head>
<body>
<div class="listing">
  <section class="details">
    <article>
      <header>2020 Catalina 385</header>
      <div>Price: $195,000</div>
      <div>Specifications: Length 38.5ft, Beam 12.6ft, Draft 4.9ft</div>
      <div>Displacement: 18,800 lbs</div>
      <div>Sail Area: 686 sqft</div>
      <div>Engine: Yanmar 30hp Diesel</div>
      <div>Fuel Capacity: 30 gal</div>
      <img src="boat1.jpg"/><img src="boat2.jpg"/><img src="boat3.jpg"/>
      <footer>Contact broker at email: info@yachts.com, phone: 555-1234</footer>
    </article>
  </section>
</div>
</body></html>
"""


# Enum Tests

class TestPredictionModel:
    """Tests for the PredictionModel enum."""

    def test_all_models_defined(self):
        """Verify all prediction model types exist."""
        expected = {'DOMAIN_SPECIFIC', 'CONTENT_BASED', 'HYBRID', 'ENSEMBLE'}
        assert set(m.name for m in PredictionModel) == expected

    def test_model_values(self):
        """Verify model string values."""
        assert PredictionModel.ENSEMBLE.value == "ensemble"
        assert PredictionModel.HYBRID.value == "hybrid"


class TestQualityMetric:
    """Tests for the QualityMetric enum."""

    def test_all_metrics_defined(self):
        """Verify all quality metrics exist."""
        expected = {
            'EXTRACTION_SUCCESS', 'DATA_COMPLETENESS',
            'STRUCTURE_VALIDITY', 'CONTENT_RELEVANCE',
            'DUPLICATE_LIKELIHOOD'
        }
        assert set(m.name for m in QualityMetric) == expected


# QualityFeatures Tests

class TestQualityFeatures:
    """Tests for the QualityFeatures dataclass."""

    def test_creation_with_all_fields(self):
        """Verify QualityFeatures stores all fields correctly."""
        f = make_features()
        assert f.domain == "yachtworld.com"
        assert f.is_detail_page is True
        assert f.has_boat_keywords is True
        assert isinstance(f.timestamp, datetime)

    def test_feature_version_default(self):
        """Verify feature_version defaults to 1.0."""
        f = make_features()
        assert f.feature_version == "1.0"


# QualityPrediction Tests

class TestQualityPrediction:
    """Tests for the QualityPrediction dataclass."""

    def test_creation(self):
        """Verify QualityPrediction can be constructed with required fields."""
        pred = QualityPrediction(
            predicted_quality=0.85,
            confidence_score=0.9,
            quality_breakdown={QualityMetric.EXTRACTION_SUCCESS: 0.85},
            recommended_threshold=0.7,
            processing_priority=2,
            model_used=PredictionModel.ENSEMBLE,
            features_used=['url_features', 'content_features']
        )
        assert pred.predicted_quality == 0.85
        assert pred.should_process is True
        assert pred.recommended_strategy == "standard"
        assert pred.fallback_strategies == []


# DomainSpecificPredictor Tests

class TestDomainSpecificPredictor:
    """Tests for the DomainSpecificPredictor model."""

    @pytest.mark.asyncio
    async def test_known_domain_yachtworld(self):
        """Verify known domain yachtworld.com gets high score."""
        predictor = DomainSpecificPredictor()
        features = make_features(domain="yachtworld.com", domain_success_rate=0.9)
        score = await predictor.predict(features)
        assert 0.7 < score <= 1.0

    @pytest.mark.asyncio
    async def test_known_domain_boattrader(self):
        """Verify known domain boattrader.com gets expected score."""
        predictor = DomainSpecificPredictor()
        features = make_features(domain="boattrader.com", domain_success_rate=0.7)
        score = await predictor.predict(features)
        assert 0.5 < score <= 1.0

    @pytest.mark.asyncio
    async def test_unknown_domain_gets_lower_score(self):
        """Verify unknown domains get baseline score of 0.6."""
        predictor = DomainSpecificPredictor()
        features = make_features(domain="random-site.com", domain_success_rate=0.5)
        score = await predictor.predict(features)
        # base_score=0.6, adjusted = 0.6*0.7 + 0.5*0.3 = 0.42 + 0.15 = 0.57
        assert 0.4 < score < 0.7

    @pytest.mark.asyncio
    async def test_score_clamped_to_zero_one(self):
        """Verify prediction score is clamped between 0 and 1."""
        predictor = DomainSpecificPredictor()
        features = make_features(domain_success_rate=2.0)  # Impossibly high
        score = await predictor.predict(features)
        assert 0.0 <= score <= 1.0

    @pytest.mark.asyncio
    async def test_retrain_is_noop(self):
        """Verify retrain method exists and doesn't error."""
        predictor = DomainSpecificPredictor()
        await predictor.retrain([], [])


# ContentBasedPredictor Tests

class TestContentBasedPredictor:
    """Tests for the ContentBasedPredictor model."""

    @pytest.mark.asyncio
    async def test_rich_sailboat_content_scores_high(self):
        """Verify rich sailboat content gets high quality score."""
        predictor = ContentBasedPredictor()
        features = make_features(
            html_structure_score=0.8,
            text_density=0.6,
            content_length=5000,
            has_boat_keywords=True,
            has_specification_sections=True
        )
        score = await predictor.predict(features)
        assert score > 0.6

    @pytest.mark.asyncio
    async def test_minimal_content_scores_low(self):
        """Verify minimal content without boat keywords scores low."""
        predictor = ContentBasedPredictor()
        features = make_features(
            html_structure_score=0.1,
            text_density=0.1,
            content_length=100,
            has_boat_keywords=False,
            has_specification_sections=False
        )
        score = await predictor.predict(features)
        assert score < 0.3

    @pytest.mark.asyncio
    async def test_content_length_thresholds(self):
        """Verify content length contributes appropriately to score."""
        predictor = ContentBasedPredictor()
        short = make_features(content_length=500, has_boat_keywords=False, has_specification_sections=False)
        medium = make_features(content_length=2000, has_boat_keywords=False, has_specification_sections=False)
        long_ = make_features(content_length=5000, has_boat_keywords=False, has_specification_sections=False)

        score_short = await predictor.predict(short)
        score_medium = await predictor.predict(medium)
        score_long = await predictor.predict(long_)

        assert score_medium >= score_short
        assert score_long >= score_medium

    @pytest.mark.asyncio
    async def test_score_clamped(self):
        """Verify score is always between 0 and 1."""
        predictor = ContentBasedPredictor()
        features = make_features()
        score = await predictor.predict(features)
        assert 0.0 <= score <= 1.0


# HybridPredictor Tests

class TestHybridPredictor:
    """Tests for the HybridPredictor model."""

    @pytest.mark.asyncio
    async def test_hybrid_combines_domain_content_technical(self):
        """Verify hybrid score combines all three components."""
        predictor = HybridPredictor()
        features = make_features(
            domain_success_rate=0.9,
            html_structure_score=0.8,
            text_density=0.5,
            has_boat_keywords=True,
            status_code=200,
            response_time=1.0
        )
        score = await predictor.predict(features)
        assert 0.5 < score <= 1.0

    @pytest.mark.asyncio
    async def test_non_200_status_lowers_score(self):
        """Verify non-200 status code lowers technical component."""
        predictor = HybridPredictor()
        features_200 = make_features(status_code=200, response_time=1.0)
        features_500 = make_features(status_code=500, response_time=1.0)

        score_200 = await predictor.predict(features_200)
        score_500 = await predictor.predict(features_500)
        assert score_200 > score_500

    @pytest.mark.asyncio
    async def test_fast_response_boosts_score(self):
        """Verify fast response time boosts technical score."""
        predictor = HybridPredictor()
        fast = make_features(response_time=0.5, status_code=200)
        slow = make_features(response_time=5.0, status_code=200)

        score_fast = await predictor.predict(fast)
        score_slow = await predictor.predict(slow)
        assert score_fast > score_slow


# EnsemblePredictor Tests

class TestEnsemblePredictor:
    """Tests for the EnsemblePredictor meta-model."""

    @pytest.mark.asyncio
    async def test_baseline_score(self):
        """Verify ensemble starts with reliability baseline of 0.6."""
        predictor = EnsemblePredictor()
        features = make_features(
            is_detail_page=False,
            domain_success_rate=0.5,
            has_specification_sections=False,
            content_length=500
        )
        score = await predictor.predict(features)
        assert score == pytest.approx(0.6, abs=0.01)

    @pytest.mark.asyncio
    async def test_high_reliability_features(self):
        """Verify all reliability indicators boost score to maximum."""
        predictor = EnsemblePredictor()
        features = make_features(
            is_detail_page=True,
            domain_success_rate=0.9,
            has_specification_sections=True,
            content_length=5000
        )
        score = await predictor.predict(features)
        assert score == pytest.approx(1.0, abs=0.01)

    @pytest.mark.asyncio
    async def test_score_clamped(self):
        """Verify ensemble score is clamped to [0, 1]."""
        predictor = EnsemblePredictor()
        features = make_features()
        score = await predictor.predict(features)
        assert 0.0 <= score <= 1.0


# QualityPredictor Core Tests

class TestQualityPredictorInit:
    """Tests for QualityPredictor initialization."""

    def test_models_initialized(self):
        """Verify all four prediction models are created."""
        qp = QualityPredictor()
        assert PredictionModel.DOMAIN_SPECIFIC in qp.models
        assert PredictionModel.CONTENT_BASED in qp.models
        assert PredictionModel.HYBRID in qp.models
        assert PredictionModel.ENSEMBLE in qp.models

    def test_feature_extractors_initialized(self):
        """Verify all feature extractors are registered."""
        qp = QualityPredictor()
        expected = {
            'url_features', 'content_features', 'domain_features',
            'historical_features', 'technical_features', 'sailboat_features'
        }
        assert set(qp.feature_extractors.keys()) == expected

    def test_prediction_metrics_initialized(self):
        """Verify prediction metrics start at zero."""
        qp = QualityPredictor()
        assert qp.prediction_metrics['total_predictions'] == 0
        assert qp.prediction_metrics['accurate_predictions'] == 0
        assert qp.prediction_metrics['false_positives'] == 0

    def test_adaptive_thresholds(self):
        """Verify default adaptive thresholds are set."""
        qp = QualityPredictor()
        assert qp.adaptive_thresholds['base_quality'] == 0.7
        assert qp.adaptive_thresholds['confidence_minimum'] == 0.6

    def test_training_data_bounded(self):
        """Verify training data deques have correct maxlen."""
        qp = QualityPredictor()
        assert qp.training_data.maxlen == 10000

    def test_model_config_defaults(self):
        """Verify model configuration has expected defaults."""
        qp = QualityPredictor()
        assert qp.model_config['min_training_samples'] == 50
        assert qp.model_config['ensemble_model_count'] == 3


# Feature Extraction Tests

class TestFeatureExtraction:
    """Tests for feature extraction methods."""

    @pytest.mark.asyncio
    async def test_extract_url_features_pagination(self):
        """Verify pagination detection in URL features."""
        qp = QualityPredictor()
        result = await qp._extract_url_features(
            "https://boats.com/search?page=2", "", {}
        )
        assert result['has_pagination'] is True

    @pytest.mark.asyncio
    async def test_extract_url_features_detail_page(self):
        """Verify detail page detection in URL features."""
        qp = QualityPredictor()
        result = await qp._extract_url_features(
            "https://boats.com/boat/12345", "", {}
        )
        assert result['is_detail_page'] is True

    @pytest.mark.asyncio
    async def test_extract_url_features_no_pagination(self):
        """Verify no false pagination detection."""
        qp = QualityPredictor()
        result = await qp._extract_url_features(
            "https://boats.com/search", "", {}
        )
        assert result['has_pagination'] is False

    @pytest.mark.asyncio
    async def test_extract_content_features_html(self):
        """Verify HTML content features are extracted correctly."""
        qp = QualityPredictor()
        result = await qp._extract_content_features("https://test.com", SAMPLE_BOAT_HTML, {})
        assert result['content_length'] > 0
        assert 0.0 <= result['html_structure_score'] <= 1.0
        assert 0.0 <= result['text_density'] <= 1.0
        assert result['image_count'] == 3

    @pytest.mark.asyncio
    async def test_extract_sailboat_features_with_keywords(self):
        """Verify sailboat feature detection with boat content."""
        qp = QualityPredictor()
        content = "This yacht has great sail area. Price: $50,000. Specifications: length 35ft"
        result = await qp._extract_sailboat_features("https://test.com", content, {})
        assert result['has_boat_keywords'] is True
        assert result['has_price_indicators'] is True
        assert result['has_specification_sections'] is True

    @pytest.mark.asyncio
    async def test_extract_sailboat_features_no_keywords(self):
        """Verify sailboat features are false for non-boat content."""
        qp = QualityPredictor()
        content = "This is a regular website about cooking recipes."
        result = await qp._extract_sailboat_features("https://test.com", content, {})
        assert result['has_boat_keywords'] is False
        assert result['has_price_indicators'] is False

    @pytest.mark.asyncio
    async def test_extract_domain_features_no_pattern_learning(self):
        """Verify domain features return defaults without pattern learning."""
        qp = QualityPredictor()
        result = await qp._extract_domain_features(
            "https://boats.com/listing/1", "", {}
        )
        assert result['domain_success_rate'] == 0.5
        assert result['recent_extraction_quality'] == 0.5

    @pytest.mark.asyncio
    async def test_extract_domain_features_with_pattern_learning(self):
        """Verify domain features use pattern learning service when available."""
        pl = Mock()
        pl.get_domain_performance.return_value = {
            'success_rate': 0.9,
            'recent_quality': 0.85,
            'time_since_last_success': 50.0
        }
        qp = QualityPredictor(pattern_learning=pl)
        result = await qp._extract_domain_features("https://boats.com/listing", "", {})
        assert result['domain_success_rate'] == 0.9
        assert result['recent_extraction_quality'] == 0.85

    @pytest.mark.asyncio
    async def test_extract_historical_features(self):
        """Verify historical features pull from metadata."""
        qp = QualityPredictor()
        result = await qp._extract_historical_features(
            "https://test.com", "", {'response_time': 2.5, 'status_code': 301}
        )
        assert result['response_time'] == 2.5
        assert result['status_code'] == 301

    @pytest.mark.asyncio
    async def test_extract_technical_features_utf8(self):
        """Verify technical features detect utf-8 encoding."""
        qp = QualityPredictor()
        result = await qp._extract_technical_features("https://test.com", "Hello", {})
        assert result['content_encoding'] == "utf-8"


# Scoring Helper Tests

class TestScoringHelpers:
    """Tests for _estimate_completeness, _estimate_relevance, etc."""

    def test_estimate_completeness_full(self):
        """Verify completeness score for fully specified detail page."""
        qp = QualityPredictor()
        features = make_features(
            is_detail_page=True,
            content_length=6000,
            has_specification_sections=True,
            has_price_indicators=True,
            has_contact_info=True
        )
        score = qp._estimate_completeness(features)
        assert score == pytest.approx(1.0, abs=0.01)

    def test_estimate_completeness_minimal(self):
        """Verify low completeness for minimal content."""
        qp = QualityPredictor()
        features = make_features(
            is_detail_page=False,
            content_length=500,
            has_specification_sections=False,
            has_price_indicators=False,
            has_contact_info=False
        )
        score = qp._estimate_completeness(features)
        assert score < 0.1

    def test_estimate_relevance_full(self):
        """Verify relevance score for sailboat content."""
        qp = QualityPredictor()
        features = make_features(
            has_boat_keywords=True,
            has_specification_sections=True,
            has_price_indicators=True,
            domain_success_rate=0.9
        )
        score = qp._estimate_relevance(features)
        assert score >= 0.9

    def test_estimate_relevance_no_boat_content(self):
        """Verify low relevance when no boat keywords present."""
        qp = QualityPredictor()
        features = make_features(
            has_boat_keywords=False,
            has_specification_sections=False,
            has_price_indicators=False,
            domain_success_rate=0.3
        )
        score = qp._estimate_relevance(features)
        assert score < 0.1

    def test_estimate_duplicate_likelihood_detail(self):
        """Verify detail pages have lower duplicate likelihood."""
        qp = QualityPredictor()
        detail = make_features(
            is_detail_page=True,
            content_length=5000,
            image_count=5,
            domain_success_rate=0.9
        )
        listing = make_features(
            is_detail_page=False,
            content_length=500,
            image_count=0,
            domain_success_rate=0.4
        )
        score_detail = qp._estimate_duplicate_likelihood(detail)
        score_listing = qp._estimate_duplicate_likelihood(listing)
        assert score_detail < score_listing


class TestProcessingPriority:
    """Tests for _calculate_processing_priority."""

    def test_high_quality_gets_high_priority(self):
        """Verify high quality content gets priority 2 or better."""
        qp = QualityPredictor()
        features = make_features(is_detail_page=False, domain_success_rate=0.5)
        priority = qp._calculate_processing_priority(0.9, features)
        assert priority <= 2

    def test_low_quality_gets_low_priority(self):
        """Verify low quality content gets low priority (high number)."""
        qp = QualityPredictor()
        features = make_features(is_detail_page=False, domain_success_rate=0.5)
        priority = qp._calculate_processing_priority(0.3, features)
        assert priority >= 7

    def test_detail_page_boost(self):
        """Verify detail pages get priority boost."""
        qp = QualityPredictor()
        normal = make_features(is_detail_page=False, domain_success_rate=0.5)
        detail = make_features(is_detail_page=True, domain_success_rate=0.5)
        priority_normal = qp._calculate_processing_priority(0.7, normal)
        priority_detail = qp._calculate_processing_priority(0.7, detail)
        assert priority_detail <= priority_normal

    def test_priority_clamped(self):
        """Verify priority is always in [1, 10]."""
        qp = QualityPredictor()
        features = make_features(is_detail_page=True, domain_success_rate=0.99)
        priority = qp._calculate_processing_priority(0.99, features)
        assert 1 <= priority <= 10


class TestRecommendStrategy:
    """Tests for _recommend_strategy."""

    def test_aggressive_for_high_quality(self):
        """Verify aggressive strategy for high quality predictions."""
        qp = QualityPredictor()
        assert qp._recommend_strategy(0.9, make_features()) == "aggressive"

    def test_standard_for_medium_quality(self):
        """Verify standard strategy for medium quality predictions."""
        qp = QualityPredictor()
        assert qp._recommend_strategy(0.65, make_features()) == "standard"

    def test_conservative_for_low_quality(self):
        """Verify conservative strategy for low quality predictions."""
        qp = QualityPredictor()
        assert qp._recommend_strategy(0.45, make_features()) == "conservative"

    def test_minimal_for_very_low_quality(self):
        """Verify minimal strategy for very low quality predictions."""
        qp = QualityPredictor()
        assert qp._recommend_strategy(0.2, make_features()) == "minimal"


class TestFallbackStrategies:
    """Tests for _suggest_fallback_strategies."""

    def test_low_quality_suggests_retry(self):
        """Verify low quality suggests retry with different user agent."""
        qp = QualityPredictor()
        fallbacks = qp._suggest_fallback_strategies(0.55, make_features())
        assert "retry_with_different_user_agent" in fallbacks

    def test_very_low_quality_suggests_simpler(self):
        """Verify very low quality suggests simpler extraction."""
        qp = QualityPredictor()
        fallbacks = qp._suggest_fallback_strategies(0.3, make_features())
        assert "use_simpler_extraction" in fallbacks
        assert "manual_review_queue" in fallbacks

    def test_non_detail_suggests_follow_links(self):
        """Verify non-detail pages suggest following detail links."""
        qp = QualityPredictor()
        features = make_features(is_detail_page=False)
        fallbacks = qp._suggest_fallback_strategies(0.8, features)
        assert "follow_detail_links" in fallbacks


# Prediction Pipeline Tests

class TestPredictQuality:
    """Tests for the full predict_quality pipeline."""

    @pytest.mark.asyncio
    async def test_predict_quality_returns_prediction(self):
        """Verify predict_quality returns a QualityPrediction object."""
        qp = QualityPredictor()
        result = await qp.predict_quality(
            "https://yachtworld.com/boat/123",
            SAMPLE_BOAT_HTML
        )
        assert isinstance(result, QualityPrediction)
        assert 0.0 <= result.predicted_quality <= 1.0
        assert 0.0 <= result.confidence_score <= 1.0

    @pytest.mark.asyncio
    async def test_prediction_uses_cache(self):
        """Verify subsequent calls use cached prediction."""
        qp = QualityPredictor()
        result1 = await qp.predict_quality(
            "https://yachtworld.com/boat/123",
            SAMPLE_BOAT_HTML
        )
        result2 = await qp.predict_quality(
            "https://yachtworld.com/boat/123",
            SAMPLE_BOAT_HTML
        )
        assert result1.predicted_quality == result2.predicted_quality
        # Only first call should increment
        assert qp.prediction_metrics['total_predictions'] == 1

    @pytest.mark.asyncio
    async def test_prediction_fallback_on_error(self):
        """Verify default prediction returned on unexpected error."""
        qp = QualityPredictor()
        # Break all models to force error path
        for model_type in list(qp.models.keys()):
            mock_model = AsyncMock()
            mock_model.predict = AsyncMock(side_effect=Exception("model error"))
            qp.models[model_type] = mock_model

        result = await qp.predict_quality("https://test.com", "<html></html>")
        assert isinstance(result, QualityPrediction)
        # Should still return a valid prediction
        assert 0.0 <= result.predicted_quality <= 1.0

    @pytest.mark.asyncio
    async def test_prediction_increments_metrics(self):
        """Verify prediction increments the total_predictions counter."""
        qp = QualityPredictor()
        await qp.predict_quality("https://test.com/1", "<html>sailboat</html>")
        await qp.predict_quality("https://test.com/2", "<html>yacht</html>")
        assert qp.prediction_metrics['total_predictions'] == 2


# Combine Predictions Tests

class TestCombinePredictions:
    """Tests for _combine_predictions."""

    @pytest.mark.asyncio
    async def test_empty_predictions_returns_default(self):
        """Verify empty model predictions return default prediction."""
        qp = QualityPredictor()
        features = make_features()
        result = await qp._combine_predictions({}, features)
        assert result.predicted_quality == 0.5
        assert result.confidence_score == 0.3

    @pytest.mark.asyncio
    async def test_single_model_prediction(self):
        """Verify single model prediction is used directly."""
        qp = QualityPredictor()
        features = make_features()
        predictions = {PredictionModel.DOMAIN_SPECIFIC: 0.8}
        result = await qp._combine_predictions(predictions, features)
        assert result.predicted_quality > 0.0

    @pytest.mark.asyncio
    async def test_confidence_decreases_with_disagreement(self):
        """Verify confidence is lower when models disagree."""
        qp = QualityPredictor()
        features = make_features()
        agreeing = {
            PredictionModel.DOMAIN_SPECIFIC: 0.8,
            PredictionModel.CONTENT_BASED: 0.8,
        }
        disagreeing = {
            PredictionModel.DOMAIN_SPECIFIC: 0.9,
            PredictionModel.CONTENT_BASED: 0.2,
        }
        result_agree = await qp._combine_predictions(agreeing, features)
        result_disagree = await qp._combine_predictions(disagreeing, features)
        assert result_agree.confidence_score > result_disagree.confidence_score


# Domain Adjustments Tests

class TestDomainAdjustments:
    """Tests for _apply_domain_adjustments."""

    @pytest.mark.asyncio
    async def test_poor_domain_lowers_quality(self):
        """Verify poor performing domain reduces predicted quality."""
        qp = QualityPredictor()
        qp.prediction_metrics['domain_accuracy']['bad-domain.com'] = 0.3
        prediction = QualityPrediction(
            predicted_quality=0.8,
            confidence_score=0.9,
            quality_breakdown={},
            recommended_threshold=0.7,
            processing_priority=3,
            model_used=PredictionModel.ENSEMBLE,
            features_used=[]
        )
        adjusted = await qp._apply_domain_adjustments(prediction, 'bad-domain.com')
        assert adjusted.predicted_quality < 0.8

    @pytest.mark.asyncio
    async def test_good_domain_boosts_quality(self):
        """Verify high performing domain increases predicted quality."""
        qp = QualityPredictor()
        qp.prediction_metrics['domain_accuracy']['good-domain.com'] = 0.95
        prediction = QualityPrediction(
            predicted_quality=0.7,
            confidence_score=0.9,
            quality_breakdown={},
            recommended_threshold=0.7,
            processing_priority=3,
            model_used=PredictionModel.ENSEMBLE,
            features_used=[]
        )
        adjusted = await qp._apply_domain_adjustments(prediction, 'good-domain.com')
        assert adjusted.predicted_quality > 0.7

    @pytest.mark.asyncio
    async def test_domain_adjustment_clamps_quality(self):
        """Verify domain adjustment does not exceed [0, 1] range."""
        qp = QualityPredictor()
        qp.prediction_metrics['domain_accuracy']['great.com'] = 0.99
        prediction = QualityPrediction(
            predicted_quality=0.95,
            confidence_score=0.9,
            quality_breakdown={},
            recommended_threshold=0.7,
            processing_priority=3,
            model_used=PredictionModel.ENSEMBLE,
            features_used=[]
        )
        adjusted = await qp._apply_domain_adjustments(prediction, 'great.com')
        assert adjusted.predicted_quality <= 1.0


# Learning Tests

class TestLearnFromResult:
    """Tests for learn_from_result."""

    @pytest.mark.asyncio
    async def test_accurate_prediction_updates_metrics(self):
        """Verify accurate prediction increments accurate_predictions counter."""
        qp = QualityPredictor()
        await qp.learn_from_result(
            "https://boats.com/boat/1", 0.8, 0.85, {}
        )
        assert qp.prediction_metrics['accurate_predictions'] == 1

    @pytest.mark.asyncio
    async def test_false_positive_detected(self):
        """Verify false positive detected when predicted > actual by large margin."""
        qp = QualityPredictor()
        await qp.learn_from_result(
            "https://boats.com/boat/1", 0.9, 0.3, {}
        )
        assert qp.prediction_metrics['false_positives'] == 1

    @pytest.mark.asyncio
    async def test_false_negative_detected(self):
        """Verify false negative detected when predicted < actual by large margin."""
        qp = QualityPredictor()
        await qp.learn_from_result(
            "https://boats.com/boat/1", 0.3, 0.9, {}
        )
        assert qp.prediction_metrics['false_negatives'] == 1

    @pytest.mark.asyncio
    async def test_threshold_increases_on_false_positive(self):
        """Verify domain threshold increases on false positive."""
        qp = QualityPredictor()
        domain = "boats.com"
        old_threshold = qp.domain_thresholds[domain]
        # actual < 0.5 and predicted > 0.7 => threshold goes up
        await qp.learn_from_result(f"https://{domain}/boat/1", 0.8, 0.3, {})
        assert qp.domain_thresholds[domain] > old_threshold

    @pytest.mark.asyncio
    async def test_threshold_decreases_on_false_negative(self):
        """Verify domain threshold decreases on false negative."""
        qp = QualityPredictor()
        domain = "boats.com"
        old_threshold = qp.domain_thresholds[domain]
        # actual > 0.7 and predicted < 0.5 => threshold goes down
        await qp.learn_from_result(f"https://{domain}/boat/1", 0.3, 0.9, {})
        assert qp.domain_thresholds[domain] < old_threshold

    @pytest.mark.asyncio
    async def test_training_data_stored(self):
        """Verify training samples are stored."""
        qp = QualityPredictor()
        await qp.learn_from_result("https://test.com/1", 0.5, 0.6, {})
        assert len(qp.training_data) == 1

    @pytest.mark.asyncio
    async def test_domain_training_data_stored(self):
        """Verify training samples are stored per domain."""
        qp = QualityPredictor()
        await qp.learn_from_result("https://boats.com/1", 0.5, 0.6, {})
        assert len(qp.domain_training_data['boats.com']) == 1


# Cache Key Tests

class TestCacheKey:
    """Tests for _generate_cache_key."""

    def test_same_inputs_same_key(self):
        """Verify identical inputs produce identical cache keys."""
        qp = QualityPredictor()
        key1 = qp._generate_cache_key("https://test.com", "content")
        key2 = qp._generate_cache_key("https://test.com", "content")
        assert key1 == key2

    def test_different_urls_different_keys(self):
        """Verify different URLs produce different cache keys."""
        qp = QualityPredictor()
        key1 = qp._generate_cache_key("https://test.com/1", "content")
        key2 = qp._generate_cache_key("https://test.com/2", "content")
        assert key1 != key2


# Metrics Tests

class TestGetPredictionMetrics:
    """Tests for get_prediction_metrics."""

    def test_initial_metrics(self):
        """Verify initial metrics have correct structure and zero values."""
        qp = QualityPredictor()
        metrics = qp.get_prediction_metrics()
        assert metrics['accuracy_rate'] == 0.0
        assert metrics['error_rate'] == 0.0
        assert metrics['cache_size'] == 0
        assert metrics['training_samples'] == 0

    @pytest.mark.asyncio
    async def test_metrics_after_predictions(self):
        """Verify metrics update after predictions and learning."""
        qp = QualityPredictor()
        await qp.predict_quality("https://test.com", "<html>sailboat</html>")
        await qp.learn_from_result("https://test.com", 0.7, 0.72, {})
        metrics = qp.get_prediction_metrics()
        assert metrics['total_predictions'] == 1
        assert metrics['training_samples'] == 1


# Cleanup Tests

class TestCleanup:
    """Tests for QualityPredictor cleanup."""

    @pytest.mark.asyncio
    async def test_cleanup_clears_state(self):
        """Verify cleanup clears cache and training data."""
        qp = QualityPredictor()
        await qp.predict_quality("https://test.com", "<html>boat</html>")
        await qp.learn_from_result("https://test.com", 0.5, 0.6, {})
        await qp.cleanup()
        assert len(qp.prediction_cache) == 0
        assert len(qp.cache_timestamps) == 0
        assert len(qp.training_data) == 0


# Global Function Tests

class TestGlobalFunctions:
    """Tests for module-level functions."""

    def test_get_quality_predictor_returns_instance(self):
        """Verify get_quality_predictor returns a QualityPredictor."""
        result = get_quality_predictor()
        assert isinstance(result, QualityPredictor)

    @pytest.mark.asyncio
    async def test_initialize_quality_predictor(self):
        """Verify initialize_quality_predictor creates new instance."""
        result = await initialize_quality_predictor()
        assert result is True

    @pytest.mark.asyncio
    async def test_initialize_with_services(self):
        """Verify initialization with optional services."""
        vs = Mock()
        pl = Mock()
        result = await initialize_quality_predictor(vector_service=vs, pattern_learning=pl)
        assert result is True
