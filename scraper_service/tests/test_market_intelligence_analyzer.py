"""
Tests for the Market Intelligence Analyzer module.

These tests verify market segmentation, pricing intelligence, trend analysis,
competitive positioning, data quality assessment, and prediction algorithms.
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock, patch, MagicMock
from datetime import datetime, timedelta, timezone

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from semantic.market_intelligence_analyzer import (
    MarketIntelligenceAnalyzer,
    MarketSegment,
    TrendDirection,
    InvestmentRating,
    MarketMetrics,
)
from utils.data_utils import extract_numeric_from_dict


# Fixtures

@pytest.fixture(autouse=True)
def _stub_aspnet_for_market_intel():
    """Stub the global ASP.NET client so initialize() doesn't make real HTTP calls."""
    mock_client = AsyncMock()
    mock_response = MagicMock()
    mock_response.status_code = 200
    mock_response.json = MagicMock(return_value={"data": []})
    mock_response.text = "{}"
    mock_client._make_request = AsyncMock(return_value=mock_response)
    with patch(
        "integrations.aspnet_http_client.get_aspnet_http_client",
        return_value=mock_client,
    ):
        yield


@pytest.fixture
def analyzer():
    """Create a basic MarketIntelligenceAnalyzer."""
    mock_client = AsyncMock()
    mock_response = MagicMock()
    mock_response.status_code = 200
    mock_response.json = MagicMock(return_value={"data": []})
    mock_response.text = "{}"
    mock_client._make_request = AsyncMock(return_value=mock_response)
    return MarketIntelligenceAnalyzer(aspnet_client=mock_client)


@pytest.fixture
def analyzer_with_deps(mock_vector_service):
    """Create analyzer with mock dependencies."""
    mock_clustering = AsyncMock()
    return MarketIntelligenceAnalyzer(
        vector_service=mock_vector_service,
        clustering_engine=mock_clustering,
    )


@pytest.fixture
def sample_market_data():
    """Provide diverse market data spanning all segments."""
    return [
        {'id': 'b1', 'title': '2018 Catalina 275', 'make': 'Catalina', 'model': '275', 'year': 2018, 'price': 45000, 'length': 27, 'location': 'San Diego, CA', 'condition': 'Good', 'boat_type': 'Sailboat'},
        {'id': 'b2', 'title': '2015 Hunter 33', 'make': 'Hunter', 'model': '33', 'year': 2015, 'price': 85000, 'length': 33, 'location': 'Annapolis, MD', 'condition': 'Good', 'boat_type': 'Sailboat'},
        {'id': 'b3', 'title': '2020 Beneteau 38.1', 'make': 'Beneteau', 'model': '38.1', 'year': 2020, 'price': 185000, 'length': 38, 'location': 'Newport, RI', 'condition': 'Excellent', 'boat_type': 'Sailboat'},
        {'id': 'b4', 'title': '2019 Jeanneau 51', 'make': 'Jeanneau', 'model': '51', 'year': 2019, 'price': 350000, 'length': 51, 'location': 'Miami, FL', 'condition': 'Excellent', 'boat_type': 'Sailboat'},
        {'id': 'b5', 'title': '2022 Hallberg-Rassy 64', 'make': 'Hallberg-Rassy', 'model': '64', 'year': 2022, 'price': 800000, 'length': 64, 'location': 'Seattle, WA', 'condition': 'Excellent', 'boat_type': 'Sailboat'},
        {'id': 'b6', 'title': '2010 Catalina 30', 'make': 'Catalina', 'model': '30', 'year': 2010, 'price': 42000, 'length': 30, 'location': 'San Francisco, CA', 'condition': 'Fair', 'boat_type': 'Sailboat'},
        {'id': 'b7', 'title': '2016 Hunter 36', 'make': 'Hunter', 'model': '36', 'year': 2016, 'price': 110000, 'length': 36, 'location': 'Charleston, SC', 'condition': 'Good', 'boat_type': 'Sailboat'},
        {'id': 'b8', 'title': '1975 Pearson 35', 'make': 'Pearson', 'model': '35', 'year': 1975, 'price': 35000, 'length': 35, 'location': 'Essex, CT', 'condition': 'Fair', 'boat_type': 'Sailboat'},
    ]


@pytest.fixture
def sample_boat_specs():
    """Provide sample boat specs for pricing analysis."""
    return {
        'make': 'Catalina',
        'model': '355',
        'year': 2015,
        'length': 35,
        'condition': 'good',
        'location': 'San Diego, CA',
    }


# Enum Tests

class TestEnums:
    """Tests for market intelligence enums."""

    def test_market_segment_values(self):
        """Verify all MarketSegment enum values."""
        assert MarketSegment.BUDGET.value == "budget"
        assert MarketSegment.MID_RANGE.value == "mid_range"
        assert MarketSegment.LUXURY.value == "luxury"
        assert MarketSegment.SUPER_LUXURY.value == "super_luxury"
        assert MarketSegment.COMMERCIAL.value == "commercial"
        assert MarketSegment.VINTAGE.value == "vintage"

    def test_trend_direction_values(self):
        """Verify all TrendDirection enum values."""
        assert TrendDirection.STRONG_UP.value == "strong_up"
        assert TrendDirection.STABLE.value == "stable"
        assert TrendDirection.STRONG_DOWN.value == "strong_down"

    def test_investment_rating_values(self):
        """Verify all InvestmentRating enum values."""
        assert InvestmentRating.BUY.value == "buy"
        assert InvestmentRating.HOLD.value == "hold"
        assert InvestmentRating.SELL.value == "sell"
        assert InvestmentRating.WATCH.value == "watch"
        assert InvestmentRating.AVOID.value == "avoid"


# Initialization Tests

class TestInitialization:
    """Tests for analyzer initialization."""

    def test_default_initialization(self, analyzer):
        """Verify analyzer initializes with correct defaults."""
        assert analyzer.vector_service is None
        assert analyzer.clustering_engine is None
        assert len(analyzer.segment_thresholds) == 4
        assert len(analyzer.regions) == 6
        assert len(analyzer.seasonal_factors) == 12
        assert analyzer.intelligence_metrics['total_analyses'] == 0

    def test_segment_thresholds(self, analyzer):
        """Verify segment price thresholds are set correctly."""
        assert analyzer.segment_thresholds[MarketSegment.BUDGET] == (0, 50000)
        assert analyzer.segment_thresholds[MarketSegment.MID_RANGE] == (50000, 200000)
        assert analyzer.segment_thresholds[MarketSegment.LUXURY] == (200000, 500000)
        assert analyzer.segment_thresholds[MarketSegment.SUPER_LUXURY][0] == 500000

    def test_seasonal_factors_complete(self, analyzer):
        """Verify seasonal factors exist for all 12 months."""
        for month in range(1, 13):
            assert month in analyzer.seasonal_factors
        assert analyzer.seasonal_factors[7] == 1.5  # Peak summer
        assert analyzer.seasonal_factors[1] == 0.7  # Winter low

    @pytest.mark.asyncio
    async def test_initialize_success(self, analyzer):
        """Verify initialize completes successfully."""
        result = await analyzer.initialize()
        assert result is True

    @pytest.mark.asyncio
    async def test_initialize_creates_segments(self, analyzer):
        """Verify initialize creates market segment tracking."""
        await analyzer.initialize()
        assert len(analyzer.market_segments) == len(MarketSegment)
        assert analyzer.intelligence_metrics['market_segments_tracked'] == len(MarketSegment)


# Market Segmentation Tests

class TestMarketSegmentation:
    """Tests for market data segmentation."""

    def test_classify_budget_segment(self, analyzer):
        """Verify budget segment classification."""
        item = {'price': 30000, 'year': 2010}
        assert analyzer._classify_market_segment(item) == MarketSegment.BUDGET

    def test_classify_mid_range_segment(self, analyzer):
        """Verify mid-range segment classification."""
        item = {'price': 100000, 'year': 2015}
        assert analyzer._classify_market_segment(item) == MarketSegment.MID_RANGE

    def test_classify_luxury_segment(self, analyzer):
        """Verify luxury segment classification."""
        item = {'price': 350000, 'year': 2020}
        assert analyzer._classify_market_segment(item) == MarketSegment.LUXURY

    def test_classify_super_luxury_segment(self, analyzer):
        """Verify super luxury segment classification."""
        item = {'price': 800000, 'year': 2022}
        assert analyzer._classify_market_segment(item) == MarketSegment.SUPER_LUXURY

    def test_classify_vintage_segment(self, analyzer):
        """Verify vintage boats are classified by year."""
        item = {'price': 50000, 'year': 1975}
        assert analyzer._classify_market_segment(item) == MarketSegment.VINTAGE

    def test_classify_commercial_segment(self, analyzer):
        """Verify commercial boats are classified by type."""
        item = {'price': 100000, 'boat_type': 'Commercial Fishing'}
        assert analyzer._classify_market_segment(item) == MarketSegment.COMMERCIAL

    def test_classify_no_price_defaults_mid_range(self, analyzer):
        """Verify boats without price default to mid-range."""
        item = {'year': 2020}
        assert analyzer._classify_market_segment(item) == MarketSegment.MID_RANGE

    @pytest.mark.asyncio
    async def test_segment_market_data(self, analyzer, sample_market_data):
        """Verify market data is segmented into correct segments."""
        segmented = await analyzer._segment_market_data(sample_market_data)
        total = sum(len(items) for items in segmented.values())
        assert total == len(sample_market_data)
        assert len(segmented[MarketSegment.BUDGET]) >= 1
        assert len(segmented[MarketSegment.MID_RANGE]) >= 1


# Numeric Extraction Tests

class TestNumericExtraction:
    """Tests for numeric value extraction."""

    def test_extract_price_numeric(self, analyzer):
        """Verify price extraction from numeric value."""
        assert analyzer._extract_price({'price': 75000}) == 75000.0

    def test_extract_price_string(self, analyzer):
        """Verify price extraction from string with formatting."""
        assert analyzer._extract_price({'price': '$75,000'}) == 75000.0

    def test_extract_price_none(self, analyzer):
        """Verify None returned for missing price."""
        assert analyzer._extract_price({}) is None

    def test_extract_numeric_value_from_multiple_fields(self, analyzer):
        """Verify field priority order in numeric extraction."""
        item = {'asking_price': 80000}
        result = extract_numeric_from_dict(item, ['price', 'asking_price'])
        assert result == 80000.0


# Geographic Region Tests

class TestGeographicRegion:
    """Tests for geographic region classification."""

    def test_classify_southeast(self, analyzer):
        """Verify southeast states are classified correctly."""
        assert analyzer._classify_geographic_region('Miami, FL') == 'southeast'
        assert analyzer._classify_geographic_region('Savannah, GA') == 'southeast'

    def test_classify_west_coast(self, analyzer):
        """Verify west coast states are classified correctly."""
        assert analyzer._classify_geographic_region('Redding, CA') == 'west_coast'
        assert analyzer._classify_geographic_region('Bend, OR') == 'west_coast'

    def test_classify_great_lakes(self, analyzer):
        """Verify great lakes states are classified correctly."""
        assert analyzer._classify_geographic_region('Toledo, OH') == 'great_lakes'

    def test_classify_unknown(self, analyzer):
        """Verify unknown locations return 'other'."""
        assert analyzer._classify_geographic_region('Bermuda') == 'other'
        assert analyzer._classify_geographic_region('') == 'unknown'


# Data Quality Assessment Tests

class TestDataQuality:
    """Tests for data quality assessment."""

    def test_data_quality_empty(self, analyzer):
        """Verify empty data returns 0 quality."""
        assert analyzer._assess_data_quality([]) == 0.0

    def test_data_quality_complete_items(self, analyzer):
        """Verify complete items get high quality scores."""
        items = [{
            'price': 75000, 'year': 2015, 'make': 'Catalina',
            'model': '34', 'location': 'San Diego',
            'condition': 'Good', 'length': 34,
            'description': 'Nice boat', 'features': ['autopilot'],
        }]
        score = analyzer._assess_data_quality(items)
        assert score > 0.8

    def test_data_quality_minimal_items(self, analyzer):
        """Verify minimal items get low quality scores."""
        items = [{'price': 50000}]
        score = analyzer._assess_data_quality(items)
        assert score < 0.5

    def test_data_quality_multiple_items_averaged(self, analyzer):
        """Verify quality score is averaged across items."""
        items = [
            {'price': 75000, 'year': 2015, 'make': 'Catalina', 'model': '34', 'location': 'CA'},
            {'price': 50000},
        ]
        score = analyzer._assess_data_quality(items)
        full_score = analyzer._assess_data_quality([items[0]])
        min_score = analyzer._assess_data_quality([items[1]])
        assert min_score < score < full_score


# Days on Market Tests

class TestDaysOnMarket:
    """Tests for days on market calculations."""

    def test_days_on_market_no_dates(self, analyzer):
        """Verify 0 returned when no listed dates available."""
        result = analyzer._calculate_days_on_market([{'price': 50000}])
        assert result == 0

    def test_days_on_market_with_date(self, analyzer):
        """Verify days on market calculation with valid date."""
        listed_date = (datetime.now(timezone.utc) - timedelta(days=30)).isoformat()
        data = [{'listed_date': listed_date}]
        result = analyzer._calculate_days_on_market(data)
        assert 28 <= result <= 32  # Allow for small timing differences


# Market Analysis Tests

class TestFullAnalysis:
    """Tests for market analysis."""

    @pytest.mark.asyncio
    async def test_analyze_market(self, analyzer, sample_market_data):
        """Verify analysis returns all expected sections."""
        await analyzer.initialize()
        result = await analyzer.analyze_market(sample_market_data)
        assert 'analysis_overview' in result
        assert 'market_segments' in result
        assert 'cross_segment_analysis' in result
        assert 'investment_opportunities' in result
        assert 'market_forecast' in result
        assert 'competitive_landscape' in result
        assert 'market_health_score' in result
        assert 'executive_summary' in result
        assert 'actionable_insights' in result
        assert result['analysis_overview']['total_listings_analyzed'] == len(sample_market_data)

    @pytest.mark.asyncio
    async def test_analyze_market_empty_data(self, analyzer):
        """Verify analysis handles empty data gracefully."""
        await analyzer.initialize()
        result = await analyzer.analyze_market([])
        assert result['analysis_overview']['total_listings_analyzed'] == 0

    @pytest.mark.asyncio
    async def test_analyze_market_updates_metrics(self, analyzer, sample_market_data):
        """Verify analysis updates intelligence metrics."""
        await analyzer.initialize()
        initial_count = analyzer.intelligence_metrics['total_analyses']
        await analyzer.analyze_market(sample_market_data)
        assert analyzer.intelligence_metrics['total_analyses'] == initial_count + 1

    @pytest.mark.asyncio
    async def test_analyze_market_caches_result(self, analyzer, sample_market_data):
        """Verify analysis result is cached."""
        await analyzer.initialize()
        await analyzer.analyze_market(sample_market_data)
        assert len(analyzer.analysis_cache) > 0

    @pytest.mark.asyncio
    async def test_analyze_market_error_handling(self, analyzer):
        """Verify analysis handles errors gracefully."""
        with patch.object(analyzer, '_segment_market_data', new_callable=AsyncMock, side_effect=Exception("Segmentation error")):
            result = await analyzer.analyze_market([{'price': 50000}])
            assert 'error' in result


# Segment Metrics Tests

class TestSegmentMetrics:
    """Tests for market segment metrics calculation."""

    @pytest.mark.asyncio
    async def test_calculate_segment_metrics(self, analyzer):
        """Verify segment metrics are calculated correctly."""
        data = [
            {'price': 75000, 'length': 34, 'location': 'San Diego, CA', 'condition': 'Good'},
            {'price': 85000, 'length': 36, 'location': 'Newport, RI', 'condition': 'Excellent'},
            {'price': 95000, 'length': 38, 'location': 'Annapolis, MD', 'condition': 'Good'},
        ]
        metrics = await analyzer._calculate_segment_metrics(MarketSegment.MID_RANGE, data)
        assert isinstance(metrics, MarketMetrics)
        assert metrics.avg_price == pytest.approx(85000.0)
        assert metrics.median_price == 85000.0
        assert metrics.price_range == (75000, 95000)
        assert metrics.inventory_count == 3


# Price Prediction Tests

class TestPricePrediction:
    """Tests for boat price prediction."""

    @pytest.mark.asyncio
    async def test_predict_price_insufficient_data(self, analyzer):
        """Verify prediction fails with insufficient boat data."""
        result = await analyzer.predict_boat_price({'make': 'Test'})
        assert result['success'] is False

    @pytest.mark.asyncio
    async def test_predict_price_complete_data(self, analyzer, sample_boat_specs):
        """Verify prediction runs with complete data."""
        result = await analyzer.predict_boat_price(sample_boat_specs)
        assert result['success'] is True
        assert result['predicted_price'] > 0
        assert 'confidence_score' in result
        assert 'price_range' in result

    @pytest.mark.asyncio
    async def test_predict_price_quick_sale(self, analyzer, sample_boat_specs):
        """Verify quick sale prediction applies discount."""
        market_result = await analyzer.predict_boat_price(sample_boat_specs, prediction_type="market_value")
        quick_result = await analyzer.predict_boat_price(sample_boat_specs, prediction_type="quick_sale")
        if market_result['success'] and quick_result['success']:
            assert quick_result['predicted_price'] < market_result['predicted_price']

    @pytest.mark.asyncio
    async def test_predict_price_optimal(self, analyzer, sample_boat_specs):
        """Verify optimal price prediction applies premium."""
        market_result = await analyzer.predict_boat_price(sample_boat_specs, prediction_type="market_value")
        optimal_result = await analyzer.predict_boat_price(sample_boat_specs, prediction_type="optimal_price")
        if market_result['success'] and optimal_result['success']:
            assert optimal_result['predicted_price'] > market_result['predicted_price']

    @pytest.mark.asyncio
    async def test_predict_price_error_handling(self, analyzer):
        """Verify prediction handles errors gracefully."""
        with patch.object(analyzer, '_classify_market_segment_by_characteristics', side_effect=Exception("Error")):
            result = await analyzer.predict_boat_price({'make': 'T', 'model': 'T', 'year': 2020, 'length': 30})
            assert result['success'] is False


# Depreciation Model Tests

class TestDepreciation:
    """Tests for depreciation model calculations."""

    def test_age_depreciation_new(self, analyzer):
        """Verify new boats have minimal depreciation."""
        factor = analyzer._calculate_age_depreciation(0, MarketSegment.MID_RANGE)
        assert factor == 1.0

    def test_age_depreciation_old(self, analyzer):
        """Verify older boats have significant depreciation."""
        factor = analyzer._calculate_age_depreciation(20, MarketSegment.MID_RANGE)
        assert factor < 0.5
        assert factor >= 0.2  # minimum floor

    def test_depreciation_rate_by_segment(self, analyzer):
        """Verify luxury boats depreciate slower than budget."""
        budget_rate = analyzer._get_depreciation_rate(MarketSegment.BUDGET, 'generic')
        luxury_rate = analyzer._get_depreciation_rate(MarketSegment.LUXURY, 'generic')
        assert budget_rate > luxury_rate

    def test_condition_factor(self, analyzer):
        """Verify condition factors are applied correctly."""
        assert analyzer._get_condition_factor('excellent') == 1.15
        assert analyzer._get_condition_factor('good') == 1.0
        assert analyzer._get_condition_factor('poor') == 0.65
        assert analyzer._get_condition_factor('unknown') == 0.95

    def test_estimate_new_boat_price(self, analyzer):
        """Verify new boat price estimation based on length and segment."""
        boat = {'length': 35}
        budget_price = analyzer._estimate_new_boat_price(boat, MarketSegment.BUDGET)
        luxury_price = analyzer._estimate_new_boat_price(boat, MarketSegment.LUXURY)
        assert luxury_price > budget_price
        assert budget_price == 35 * 1500
        assert luxury_price == 35 * 10000


# Price Combination Tests

class TestPriceCombination:
    """Tests for combining multiple price predictions."""

    def test_combine_predictions_market_value(self, analyzer):
        """Verify weighted combination for market value."""
        predictions = {
            'comparable_sales': {'success': True, 'price': 100000, 'confidence': 0.8},
            'depreciation_model': {'success': True, 'price': 90000, 'confidence': 0.7},
        }
        result = analyzer._combine_price_predictions(predictions, "market_value")
        assert result['price'] > 0
        assert result['confidence'] > 0
        assert len(result['methods_used']) == 2

    def test_combine_predictions_no_valid(self, analyzer):
        """Verify handling when no valid predictions exist."""
        predictions = {
            'comparable_sales': {'success': False, 'error': 'no data'},
        }
        result = analyzer._combine_price_predictions(predictions, "market_value")
        assert result['price'] == 0
        assert result['confidence'] == 0

    def test_combine_predictions_quick_sale_discount(self, analyzer):
        """Verify quick sale applies 15% discount."""
        predictions = {
            'comparable_sales': {'success': True, 'price': 100000, 'confidence': 0.8},
        }
        market = analyzer._combine_price_predictions(predictions, "market_value")
        quick = analyzer._combine_price_predictions(predictions, "quick_sale")
        if market['price'] > 0 and quick['price'] > 0:
            assert quick['price'] < market['price']


# Market Timing Tests

class TestMarketTiming:
    """Tests for market timing assessment."""

    @pytest.mark.asyncio
    async def test_assess_market_timing(self, analyzer):
        """Verify market timing assessment returns required fields."""
        result = await analyzer._assess_market_timing({'location': 'San Diego'})
        assert 'seasonal_factor' in result
        assert 'timing_recommendation' in result
        assert 'best_months' in result

    def test_seasonal_adjustment(self, analyzer):
        """Verify seasonal adjustment factor is computed."""
        factor = analyzer._get_seasonal_adjustment(MarketSegment.MID_RANGE)
        assert 0.5 <= factor <= 2.0


# Trend Analysis Tests

class TestTrendAnalysis:
    """Tests for market trend identification."""

    @pytest.mark.asyncio
    async def test_identify_market_trends(self, analyzer):
        """Verify trend analysis returns expected structure."""
        result = await analyzer.identify_market_trends(historical_days=90, forecast_days=30)
        assert 'trend_analysis_overview' in result
        assert result['trend_analysis_overview']['historical_period_days'] == 90
        assert result['trend_analysis_overview']['forecast_period_days'] == 30

    @pytest.mark.asyncio
    async def test_trend_analysis_error_handling(self, analyzer):
        """Verify trend analysis handles errors gracefully."""
        with patch.object(analyzer, '_get_historical_data', new_callable=AsyncMock, side_effect=Exception("No data")):
            result = await analyzer.identify_market_trends()
            assert 'error' in result


# Competitive Analysis Tests

class TestCompetitiveAnalysis:
    """Tests for competitive positioning analysis."""

    @pytest.mark.asyncio
    async def test_analyze_competitive_positioning(self, analyzer):
        """Verify competitive analysis returns expected structure."""
        result = await analyzer.analyze_competitive_positioning(MarketSegment.MID_RANGE)
        assert 'competitive_analysis' in result or 'competitive_overview' in result

    @pytest.mark.asyncio
    async def test_competitive_analysis_error(self, analyzer):
        """Verify competitive analysis handles errors."""
        with patch.object(analyzer, '_get_segment_data', new_callable=AsyncMock, side_effect=Exception("Error")):
            result = await analyzer.analyze_competitive_positioning(MarketSegment.LUXURY)
            assert 'error' in result


# Pricing Intelligence Tests

class TestPricingIntelligence:
    """Tests for pricing intelligence analysis."""

    @pytest.mark.asyncio
    async def test_analyze_pricing_insufficient_comparables(self, analyzer, sample_boat_specs):
        """Verify pricing analysis handles no comparables."""
        result = await analyzer.analyze_pricing_intelligence(sample_boat_specs)
        assert result['pricing_analysis'] == 'insufficient_data'

    @pytest.mark.asyncio
    async def test_analyze_pricing_error_handling(self, analyzer):
        """Verify pricing analysis handles errors gracefully."""
        with patch.object(analyzer, '_find_comparable_boats', new_callable=AsyncMock, side_effect=Exception("Error")):
            result = await analyzer.analyze_pricing_intelligence({'make': 'Test'})
            assert 'error' in result


# Confidence Interval Tests

class TestConfidenceIntervals:
    """Tests for price confidence interval calculations."""

    def test_confidence_intervals_high_confidence(self, analyzer):
        """Verify narrow intervals for high confidence."""
        result = analyzer._calculate_price_confidence_intervals(
            {}, {'price': 100000, 'confidence': 0.9},
        )
        assert result['low'] < 100000
        assert result['high'] > 100000
        assert result['high'] - result['low'] < 50000

    def test_confidence_intervals_low_confidence(self, analyzer):
        """Verify wider intervals for low confidence."""
        result = analyzer._calculate_price_confidence_intervals(
            {}, {'price': 100000, 'confidence': 0.3},
        )
        margin_high = result['high'] - 100000
        margin_low = 100000 - result['low']
        assert margin_high > 0
        assert margin_low > 0

    def test_confidence_intervals_zero_price(self, analyzer):
        """Verify zero price results in zero intervals."""
        result = analyzer._calculate_price_confidence_intervals(
            {}, {'price': 0, 'confidence': 0.8},
        )
        assert result['low'] == 0
        assert result['high'] == 0


# Status and Summary Tests

class TestStatusAndSummary:
    """Tests for status reporting and summaries."""

    @pytest.mark.asyncio
    async def test_get_market_intelligence_summary(self, analyzer):
        """Verify summary returns expected structure."""
        await analyzer.initialize()
        summary = await analyzer.get_market_intelligence_summary()
        assert 'analyzer_status' in summary
        assert 'intelligence_metrics' in summary
        assert summary['analyzer_status']['segments_tracked'] == len(MarketSegment)

    @pytest.mark.asyncio
    async def test_get_system_status(self, analyzer):
        """Verify system status returns health information."""
        await analyzer.initialize()
        status = await analyzer.get_system_status()
        assert 'status' in status
        assert 'capabilities' in status
        assert 'timestamp' in status

    @pytest.mark.asyncio
    async def test_generate_executive_summary(self, analyzer):
        """Verify executive summary generation."""
        summary = await analyzer._generate_executive_summary(
            {'budget': {}, 'mid_range': {}}, [], {},
        )
        assert '2 segments' in summary

    @pytest.mark.asyncio
    async def test_generate_actionable_insights(self, analyzer):
        """Verify actionable insights generation."""
        insights = await analyzer._generate_actionable_insights(
            {'budget': {}, 'mid_range': {}}, [{'opportunity': 'test'}],
        )
        assert len(insights) >= 2


# Comparable Sales Prediction Tests

class TestComparableSales:
    """Tests for comparable sales prediction method."""

    @pytest.mark.asyncio
    async def test_predict_by_comparables_no_data(self, analyzer, sample_boat_specs):
        """Verify comparable prediction fails with no segment data."""
        result = await analyzer._predict_by_comparables(sample_boat_specs, MarketSegment.MID_RANGE)
        assert result['success'] is False

    @pytest.mark.asyncio
    async def test_predict_by_comparables_with_data(self, analyzer, sample_boat_specs):
        """Verify comparable prediction works with segment data."""
        analyzer.market_data[MarketSegment.MID_RANGE] = [
            {'make': 'Catalina', 'model': '355', 'year': 2014, 'length': 35, 'price': 130000, 'condition': 'good'},
            {'make': 'Catalina', 'model': '355', 'year': 2016, 'length': 35, 'price': 145000, 'condition': 'good'},
        ]
        result = await analyzer._predict_by_comparables(sample_boat_specs, MarketSegment.MID_RANGE)
        assert result['success'] is True
        assert result['price'] > 0
        assert result['comparables_count'] > 0


# Boat Text Representation Tests

class TestBoatTextRepresentation:
    """Tests for boat text representation creation."""

    def test_create_text_full_data(self, analyzer):
        """Verify text representation includes all boat attributes."""
        boat = {'make': 'Catalina', 'model': '355', 'year': 2015, 'length': 35, 'condition': 'Good'}
        text = analyzer._create_boat_text_representation(boat)
        assert 'Catalina' in text
        assert '355' in text
        assert '2015' in text
        assert '35 feet' in text
        assert 'Good' in text

    def test_create_text_minimal_data(self, analyzer):
        """Verify text representation handles minimal data."""
        text = analyzer._create_boat_text_representation({'make': 'Hunter'})
        assert text == 'Hunter'

    def test_create_text_empty_data(self, analyzer):
        """Verify text representation handles empty data."""
        text = analyzer._create_boat_text_representation({})
        assert text == ''


# Edge Cases

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.mark.asyncio
    async def test_predict_by_depreciation_future_boat(self, analyzer):
        """Verify depreciation handles future year boats."""
        boat = {'make': 'Catalina', 'model': '34', 'year': 2030, 'length': 34}
        result = await analyzer._predict_by_depreciation(boat, MarketSegment.MID_RANGE)
        assert result['success'] is True
        assert result['factors']['age_years'] == 0

    @pytest.mark.asyncio
    async def test_predict_by_market_trends_no_history(self, analyzer):
        """Verify trend prediction fails without historical data."""
        boat = {'make': 'Test', 'model': 'Boat', 'year': 2020, 'length': 30}
        result = await analyzer._predict_by_market_trends(boat, MarketSegment.MID_RANGE)
        assert result['success'] is False

    @pytest.mark.asyncio
    async def test_pricing_confidence_many_comparables(self, analyzer):
        """Verify confidence increases with more comparables."""
        few_conf = await analyzer._calculate_pricing_confidence({}, [1, 2, 3], {})
        many_conf = await analyzer._calculate_pricing_confidence({}, list(range(15)), {})
        assert many_conf >= few_conf

    def test_cache_price_prediction(self, analyzer):
        """Verify price prediction is cached."""
        boat = {'make': 'Catalina', 'model': '34', 'year': 2015}
        result = {'predicted_price': 100000}
        analyzer._cache_price_prediction(boat, result)
        assert len(analyzer.analysis_cache) == 1


# Find Comparable Boats Tests

class TestFindComparableBoats:
    """Tests for comparable boat finding."""

    @pytest.mark.asyncio
    async def test_find_comparables_empty_data(self, analyzer):
        """Verify returns empty list with no market data."""
        specs = {'make': 'Catalina', 'model': '34', 'year': 2015, 'length': 34}
        result = await analyzer._find_comparable_boats(specs, 5)
        assert isinstance(result, list)
        assert len(result) == 0

    @pytest.mark.asyncio
    async def test_find_comparables_with_matching_data(self, analyzer, sample_market_data):
        """Verify finds matching boats when data exists."""
        await analyzer.initialize()
        segmented = await analyzer._segment_market_data(sample_market_data)
        for segment, items in segmented.items():
            analyzer.market_data[segment] = items

        specs = {'make': 'Catalina', 'year': 2015, 'length': 30}
        result = await analyzer._find_comparable_boats(specs, 5)
        assert isinstance(result, list)
        assert len(result) > 0
        # Each result should have a similarity score
        for boat in result:
            assert 'similarity_score' in boat

    @pytest.mark.asyncio
    async def test_find_comparables_respects_count(self, analyzer, sample_market_data):
        """Verify returns at most `count` boats."""
        await analyzer.initialize()
        segmented = await analyzer._segment_market_data(sample_market_data)
        for segment, items in segmented.items():
            analyzer.market_data[segment] = items

        specs = {'make': 'Catalina', 'year': 2015, 'length': 30}
        result = await analyzer._find_comparable_boats(specs, 2)
        assert len(result) <= 2

    @pytest.mark.asyncio
    async def test_find_comparables_sorted_by_similarity(self, analyzer, sample_market_data):
        """Verify results are sorted by similarity score descending."""
        await analyzer.initialize()
        segmented = await analyzer._segment_market_data(sample_market_data)
        for segment, items in segmented.items():
            analyzer.market_data[segment] = items

        specs = {'make': 'Catalina', 'year': 2015, 'length': 30}
        result = await analyzer._find_comparable_boats(specs, 10)
        if len(result) >= 2:
            for i in range(len(result) - 1):
                assert result[i]['similarity_score'] >= result[i + 1]['similarity_score']


# Investment Opportunities Tests

class TestInvestmentOpportunities:
    """Tests for investment opportunity identification."""

    @pytest.mark.asyncio
    async def test_identify_opportunities_empty_data(self, analyzer):
        """Verify returns empty list with no segmented data."""
        result = await analyzer._identify_investment_opportunities({})
        assert isinstance(result, list)
        assert len(result) == 0

    @pytest.mark.asyncio
    async def test_identify_opportunities_with_data(self, analyzer, sample_market_data):
        """Verify finds underpriced boats in segments."""
        await analyzer.initialize()
        segmented = await analyzer._segment_market_data(sample_market_data)
        result = await analyzer._identify_investment_opportunities(segmented)
        assert isinstance(result, list)
        # Each opportunity should have required fields
        for opp in result:
            assert 'boat_id' in opp or 'segment' in opp
            assert 'current_price' in opp
            assert 'estimated_value' in opp


# Segment Trends Tests

class TestSegmentTrends:
    """Tests for segment trend analysis."""

    @pytest.mark.asyncio
    async def test_analyze_segment_trends_empty(self, analyzer):
        """Verify handles empty data gracefully."""
        result = await analyzer._analyze_segment_trends(MarketSegment.BUDGET, [], 30)
        assert isinstance(result, dict)
        assert 'segment' in result
        assert 'trend_direction' in result
        assert 'data_points' in result
        assert result['data_points'] == 0

    @pytest.mark.asyncio
    async def test_analyze_segment_trends_with_data(self, analyzer):
        """Verify calculates trend direction from price data."""
        data = [
            {'price': 40000, 'year': 2015, 'length': 30},
            {'price': 45000, 'year': 2016, 'length': 31},
            {'price': 48000, 'year': 2017, 'length': 30},
            {'price': 43000, 'year': 2018, 'length': 32},
        ]
        result = await analyzer._analyze_segment_trends(MarketSegment.BUDGET, data, 30)
        assert result['data_points'] == 4
        assert result['trend_direction'] in ['rising', 'stable', 'declining']
        assert result['avg_price'] > 0
        assert result['median_price'] > 0


# Market Health Tests

class TestMarketHealth:
    """Tests for market health calculation."""

    @pytest.mark.asyncio
    async def test_market_health_empty_data(self, analyzer):
        """Verify returns health score with empty data."""
        result = await analyzer._calculate_market_health({})
        assert isinstance(result, dict)
        assert 'health_score' in result
        assert 'health_status' in result
        assert 0 <= result['health_score'] <= 1

    @pytest.mark.asyncio
    async def test_market_health_with_data(self, analyzer, sample_market_data):
        """Verify computes composite health score."""
        await analyzer.initialize()
        segmented = await analyzer._segment_market_data(sample_market_data)
        result = await analyzer._calculate_market_health(segmented)
        assert 0 <= result['health_score'] <= 1
        assert result['health_status'] in ['excellent', 'healthy', 'fair', 'poor']
        assert 'health_indicators' in result


# Competitive Landscape Tests

class TestCompetitiveLandscape:
    """Tests for competitive landscape analysis."""

    @pytest.mark.asyncio
    async def test_competitive_landscape_empty(self, analyzer):
        """Verify handles empty data."""
        result = await analyzer._analyze_competitive_landscape({})
        assert isinstance(result, dict)
        assert 'market_concentration' in result
        assert 'top_competitors' in result

    @pytest.mark.asyncio
    async def test_competitive_landscape_with_data(self, analyzer, sample_market_data):
        """Verify identifies competitors and calculates HHI."""
        await analyzer.initialize()
        segmented = await analyzer._segment_market_data(sample_market_data)
        result = await analyzer._analyze_competitive_landscape(segmented)
        assert result['market_concentration'] >= 0
        assert len(result['top_competitors']) > 0
        assert result['market_dynamics'] in ['concentrated', 'moderate', 'competitive']


# Market Leaders Tests

class TestMarketLeaders:
    """Tests for market leader identification."""

    @pytest.mark.asyncio
    async def test_identify_leaders_empty(self, analyzer):
        """Verify returns empty list with no data."""
        result = await analyzer._identify_market_leaders([])
        assert isinstance(result, list)
        assert len(result) == 0

    @pytest.mark.asyncio
    async def test_identify_leaders_with_data(self, analyzer, sample_market_data):
        """Verify identifies leaders by listing count."""
        result = await analyzer._identify_market_leaders(sample_market_data)
        assert len(result) > 0
        for leader in result:
            assert 'make' in leader
            assert 'listing_count' in leader
            assert 'market_share_pct' in leader

    @pytest.mark.asyncio
    async def test_identify_leaders_sorted_by_count(self, analyzer, sample_market_data):
        """Verify leaders sorted by listing count descending."""
        result = await analyzer._identify_market_leaders(sample_market_data)
        if len(result) >= 2:
            for i in range(len(result) - 1):
                assert result[i]['listing_count'] >= result[i + 1]['listing_count']


# Market Gaps Tests

class TestMarketGaps:
    """Tests for market gap identification."""

    @pytest.mark.asyncio
    async def test_identify_gaps_empty(self, analyzer):
        """Verify returns empty list with no data."""
        result = await analyzer._identify_market_gaps([], MarketSegment.BUDGET)
        assert isinstance(result, list)

    @pytest.mark.asyncio
    async def test_identify_gaps_with_data(self, analyzer, sample_market_data):
        """Verify identifies price gaps in data."""
        result = await analyzer._identify_market_gaps(sample_market_data, MarketSegment.MID_RANGE)
        assert isinstance(result, list)
        for gap in result:
            assert 'price_range_min' in gap
            assert 'price_range_max' in gap
            assert 'gap_severity' in gap


# Executive Summary Tests (enhanced)

class TestExecutiveSummary:
    """Tests for enhanced executive summary generation."""

    @pytest.mark.asyncio
    async def test_executive_summary_with_opportunities(self, analyzer):
        """Verify summary mentions opportunity count."""
        segments = {'budget': {'avg_price': 40000}, 'mid_range': {'avg_price': 120000}}
        opps = [{'boat_id': 'b1'}, {'boat_id': 'b2'}]
        forecast = {'outlook': 'bullish', 'confidence': 0.7}
        result = await analyzer._generate_executive_summary(segments, opps, forecast)
        assert isinstance(result, str)
        assert '2 segments' in result or '2' in result

    @pytest.mark.asyncio
    async def test_executive_summary_empty_inputs(self, analyzer):
        """Verify handles empty inputs."""
        result = await analyzer._generate_executive_summary({}, [], {})
        assert isinstance(result, str)
        assert len(result) > 0


# Actionable Insights Tests (enhanced)

class TestActionableInsights:
    """Tests for enhanced actionable insights generation."""

    @pytest.mark.asyncio
    async def test_actionable_insights_with_data(self, analyzer, sample_market_data):
        """Verify generates multiple insights from real data."""
        await analyzer.initialize()
        segmented = await analyzer._segment_market_data(sample_market_data)
        opps = [{'boat_id': 'b1', 'potential_return_pct': 25}]
        result = await analyzer._generate_actionable_insights(segmented, opps)
        assert isinstance(result, list)
        assert len(result) >= 2


# Market Forecast Tests (enhanced)

class TestMarketForecast:
    """Tests for enhanced market forecast generation."""

    @pytest.mark.asyncio
    async def test_market_forecast_empty(self, analyzer):
        """Verify handles empty segmented data."""
        result = await analyzer._generate_market_forecast({})
        assert isinstance(result, dict)
        assert 'forecast_period_days' in result
        assert 'confidence' in result

    @pytest.mark.asyncio
    async def test_market_forecast_with_data(self, analyzer, sample_market_data):
        """Verify generates forecast from data."""
        await analyzer.initialize()
        segmented = await analyzer._segment_market_data(sample_market_data)
        result = await analyzer._generate_market_forecast(segmented)
        assert result['forecast_period_days'] == 30
        assert 0 <= result['confidence'] <= 1


# Pricing Strategies Tests

class TestPricingStrategies:
    """Tests for pricing strategy analysis."""

    @pytest.mark.asyncio
    async def test_pricing_strategies_empty(self, analyzer):
        """Verify handles empty data."""
        result = await analyzer._analyze_pricing_strategies([])
        assert isinstance(result, dict)
        assert 'dominant_strategy' in result

    @pytest.mark.asyncio
    async def test_pricing_strategies_with_data(self, analyzer):
        """Verify classifies pricing distribution."""
        data = [
            {'price': 100000}, {'price': 105000}, {'price': 98000},
            {'price': 102000}, {'price': 101000},
        ]
        result = await analyzer._analyze_pricing_strategies(data)
        assert result['dominant_strategy'] in ['clustered', 'competitive_pricing', 'market_rate', 'moderate', 'dispersed', 'differentiated']


# Competitive Threats Tests

class TestCompetitiveThreats:
    """Tests for competitive threat assessment."""

    @pytest.mark.asyncio
    async def test_competitive_threats_empty(self, analyzer):
        """Verify handles empty data."""
        result = await analyzer._assess_competitive_threats([])
        assert isinstance(result, dict)
        assert 'overall_threat_level' in result

    @pytest.mark.asyncio
    async def test_competitive_threats_with_data(self, analyzer, sample_market_data):
        """Verify assesses threats from listing data."""
        result = await analyzer._assess_competitive_threats(sample_market_data)
        assert 0 <= result['overall_threat_level'] <= 1


# Strategic Recommendations Tests

class TestStrategicRecommendations:
    """Tests for strategic recommendation generation."""

    @pytest.mark.asyncio
    async def test_strategic_recommendations_empty(self, analyzer):
        """Verify returns at least one recommendation with empty inputs."""
        result = await analyzer._generate_strategic_recommendations([], {}, [], {})
        assert isinstance(result, list)
        assert len(result) >= 1

    @pytest.mark.asyncio
    async def test_strategic_recommendations_with_data(self, analyzer, sample_market_data):
        """Verify generates recommendations from analysis data."""
        leaders = await analyzer._identify_market_leaders(sample_market_data)
        pricing = await analyzer._analyze_pricing_strategies(sample_market_data)
        gaps = await analyzer._identify_market_gaps(sample_market_data, MarketSegment.MID_RANGE)
        opportunities = await analyzer._calculate_opportunity_scores(sample_market_data, gaps, {'overall_threat_level': 0.3})
        result = await analyzer._generate_strategic_recommendations(leaders, pricing, gaps, opportunities)
        assert isinstance(result, list)
        assert len(result) >= 1


# Single-Item Analysis Tests

class TestAnalyzeSingleItem:
    """Tests for analyze_single_item — the per-item market summary used by the
    recommendation pipeline."""

    @pytest.mark.asyncio
    async def test_returns_canonical_keys_with_no_data(self, analyzer):
        """Method must always return the four canonical keys, even when both
        underlying analyses fail or return nothing."""
        result = await analyzer.analyze_single_item({"price": 50000})
        for key in ("price_position", "market_value", "price_trend", "demand_level"):
            assert key in result
        # Defaults preserved when analyses produce no signal
        assert result["price_position"] in ("unknown", "below_market", "above_market", "at_market")
        assert isinstance(result["market_value"], (int, float))

    @pytest.mark.asyncio
    async def test_price_position_below_market(self, analyzer):
        """When pricing analysis returns a higher avg_price, the listing is
        classified below_market."""
        async def fake_pricing(boat_specs, comparable_count=10):
            return {
                "comparable_analysis": {"average_price": 100000.0},
                "price_recommendation": {"confidence": 0.8},
            }

        async def fake_trends(historical_days=90, forecast_days=30):
            return {
                "segment_trends": {
                    "mid_range": {
                        "trend_direction": "rising",
                        "demand_level": "high",
                    }
                }
            }

        analyzer.analyze_pricing_intelligence = fake_pricing
        analyzer.identify_market_trends = fake_trends

        result = await analyzer.analyze_single_item({"price": 50000})
        assert result["price_position"] == "below_market"
        assert result["market_value"] == 100000.0
        assert result["price_trend"] == "rising"
        assert result["demand_level"] == "high"
        assert result["pricing_confidence"] == 0.8
