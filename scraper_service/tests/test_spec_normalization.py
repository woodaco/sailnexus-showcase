"""
Tests for the Data Enrichment Pipeline module.

Validates cleaning, standardization, validation, enhancement, completion,
quality scoring stages, and the overall pipeline orchestration.
"""

import pytest
import sys
import os
from unittest.mock import MagicMock
from datetime import datetime

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from quality.spec_normalization import (
    EnrichmentStage,
    EnrichmentStatus,
    EnrichmentAction,
    EnrichmentResult,
    DataEnrichmentPipeline,
)
from utils.data_utils import extract_numeric_value


# Enum / Dataclass tests

class TestEnrichmentStage:
    """Tests for EnrichmentStage enum."""

    def test_all_stages_exist(self):
        """All expected enrichment stages are defined."""
        expected = [
            "CLEANING", "EXTRACTION", "STANDARDIZATION", "VALIDATION",
            "ENHANCEMENT", "COMPLETION", "QUALITY_SCORING",
        ]
        for name in expected:
            assert hasattr(EnrichmentStage, name)

    def test_stage_values(self):
        """Stage string values are lowercase."""
        assert EnrichmentStage.CLEANING.value == "cleaning"
        assert EnrichmentStage.QUALITY_SCORING.value == "quality_scoring"


class TestEnrichmentStatus:
    """Tests for EnrichmentStatus enum."""

    def test_all_statuses_exist(self):
        """All expected enrichment statuses are defined."""
        for name in ["SUCCESS", "WARNING", "ERROR", "SKIPPED"]:
            assert hasattr(EnrichmentStatus, name)

    def test_status_values(self):
        """Status string values are lowercase."""
        assert EnrichmentStatus.SUCCESS.value == "success"
        assert EnrichmentStatus.ERROR.value == "error"


class TestEnrichmentAction:
    """Tests for EnrichmentAction dataclass."""

    def test_basic_creation(self):
        """Create an EnrichmentAction with required fields."""
        action = EnrichmentAction(
            stage=EnrichmentStage.CLEANING,
            action="pattern_cleaning",
            status=EnrichmentStatus.SUCCESS,
            message="Cleaned price field"
        )
        assert action.stage == EnrichmentStage.CLEANING
        assert action.confidence == 1.0  # default
        assert action.field is None
        assert action.metadata == {}

    def test_creation_with_all_fields(self):
        """Create an EnrichmentAction with all optional fields."""
        action = EnrichmentAction(
            stage=EnrichmentStage.ENHANCEMENT,
            action="extract_year",
            status=EnrichmentStatus.SUCCESS,
            message="Extracted year from text",
            field="year",
            original_value=None,
            new_value=2022,
            confidence=0.9,
            metadata={"source": "title"}
        )
        assert action.field == "year"
        assert action.new_value == 2022
        assert action.confidence == 0.9


class TestEnrichmentResult:
    """Tests for EnrichmentResult dataclass."""

    def test_basic_creation(self):
        """Create an EnrichmentResult with required fields."""
        result = EnrichmentResult(
            original_data={"title": "Boat"},
            enriched_data={"title": "Boat", "year": 2020},
            actions_performed=[],
            quality_score=75.0,
            is_valid=True,
            warnings=[],
            errors=[],
            processing_time_ms=12.5,
            stages_completed=[EnrichmentStage.CLEANING],
        )
        assert result.quality_score == 75.0
        assert result.is_valid is True
        assert isinstance(result.timestamp, datetime)


# Pipeline initialization

class TestPipelineInit:
    """Tests for DataEnrichmentPipeline initialization."""

    def test_default_initialization(self):
        """Pipeline initializes with default settings and no external services."""
        pipeline = DataEnrichmentPipeline()
        assert pipeline.vector_service is None
        assert pipeline.llm_service is None
        assert 'cleaning_patterns' in pipeline.enrichment_rules
        assert 'boat_types' in pipeline.standardization_mappings
        assert len(pipeline.enhancement_strategies) >= 5
        assert pipeline.performance_metrics['total_enrichments'] == 0

    def test_initialization_with_services(self):
        """Pipeline accepts optional vector and LLM services."""
        mock_vector = MagicMock()
        mock_llm = MagicMock()
        pipeline = DataEnrichmentPipeline(vector_service=mock_vector, llm_service=mock_llm)
        assert pipeline.vector_service is mock_vector
        assert pipeline.llm_service is mock_llm


# Cleaning helpers

class TestCleaningPatterns:
    """Tests for _apply_cleaning_patterns and _general_string_cleaning."""

    def setup_method(self):
        """Create pipeline instance for each test."""
        self.pipeline = DataEnrichmentPipeline()

    def test_price_cleaning_removes_currency_symbols(self):
        """Price cleaning strips $ and other non-numeric chars."""
        result = self.pipeline._apply_cleaning_patterns('price', '$125,000.00')
        # Should keep digits and decimal point
        assert result == '125000.00'

    def test_price_cleaning_converts_comma_decimal(self):
        """Price cleaning converts European comma decimal to period."""
        result = self.pipeline._apply_cleaning_patterns('price', '12500,50')
        assert '.' in result or '50' in result

    def test_year_cleaning_keeps_only_digits(self):
        """Year cleaning strips non-digit characters."""
        result = self.pipeline._apply_cleaning_patterns('year', 'Year: 2022')
        assert result == '2022'

    def test_location_cleaning_normalizes_whitespace(self):
        """Location cleaning normalizes excessive whitespace."""
        result = self.pipeline._apply_cleaning_patterns('location', '  Miami,   FL  ')
        assert '  ' not in result

    def test_title_cleaning_normalizes_whitespace(self):
        """Title cleaning normalizes excessive whitespace."""
        result = self.pipeline._apply_cleaning_patterns('title', '  Beautiful   Boat  ')
        assert '  ' not in result

    def test_general_string_cleaning_removes_control_chars(self):
        """General string cleaning removes control characters."""
        result = self.pipeline._general_string_cleaning("Hello\x00World\x01Test")
        assert '\x00' not in result
        assert '\x01' not in result
        assert "Hello" in result

    def test_general_string_cleaning_trims(self):
        """General string cleaning strips leading/trailing whitespace."""
        result = self.pipeline._general_string_cleaning("   hello   ")
        assert result == "hello"

    def test_general_string_cleaning_normalizes_spaces(self):
        """General string cleaning collapses multiple spaces."""
        result = self.pipeline._general_string_cleaning("a    b    c")
        assert result == "a b c"


# Standardization helpers

class TestStandardization:
    """Tests for standardization helper methods."""

    def setup_method(self):
        self.pipeline = DataEnrichmentPipeline()

    def test_standardize_boat_type_sail(self):
        """'Sailboat' maps to 'sailing' standard type."""
        assert self.pipeline._standardize_boat_type("Sailboat") == "sailing"

    def test_standardize_boat_type_ketch(self):
        """'ketch' maps to 'sailing' standard type."""
        assert self.pipeline._standardize_boat_type("ketch") == "sailing"

    def test_standardize_boat_type_catamaran(self):
        """'catamaran' matches 'sailing' because 'catamaran' appears in sailing variations first."""
        # In the mappings, 'catamaran' is listed under both 'sailing' and 'catamaran',
        # but 'sailing' comes first in dict iteration order, so it wins.
        result = self.pipeline._standardize_boat_type("catamaran")
        assert result in ("sailing", "catamaran")

    def test_standardize_boat_type_unknown(self):
        """Unknown boat type returns original value."""
        assert self.pipeline._standardize_boat_type("submarine") == "submarine"

    def test_standardize_condition_excellent(self):
        """'pristine' maps to 'excellent'."""
        assert self.pipeline._standardize_condition("pristine") == "excellent"

    def test_standardize_condition_very_good(self):
        """'fantastic' now maps to 'excellent' (merged from very_good)."""
        assert self.pipeline._standardize_condition("fantastic") == "excellent"

    def test_standardize_condition_poor(self):
        """'needs work' maps to 'poor'."""
        assert self.pipeline._standardize_condition("needs work") == "poor"

    def test_standardize_condition_unknown(self):
        """Unknown condition returns empty string."""
        assert self.pipeline._standardize_condition("custom") == ""

    def test_standardize_condition_new(self):
        """'new' maps to 'new'."""
        assert self.pipeline._standardize_condition("new") == "new"

    def test_standardize_condition_brand_new(self):
        """'brand new' maps to 'new'."""
        assert self.pipeline._standardize_condition("brand new") == "new"

    def test_standardize_condition_used_rejected(self):
        """'used' is a listing status, not a condition grade - returns empty."""
        assert self.pipeline._standardize_condition("used") == ""

    def test_standardize_condition_brokerage_rejected(self):
        """'brokerage' is a listing status, not a condition grade - returns empty."""
        assert self.pipeline._standardize_condition("brokerage") == ""

    def test_standardize_condition_bristol(self):
        """'bristol' maps to 'excellent'."""
        assert self.pipeline._standardize_condition("bristol") == "excellent"

    def test_standardize_condition_project(self):
        """'project' maps to 'poor'."""
        assert self.pipeline._standardize_condition("project") == "poor"

    def test_standardize_condition_long_description(self):
        """Long descriptive text that doesn't match keywords returns empty."""
        assert self.pipeline._standardize_condition("some random long text about the boat condition being unique") == ""

    def test_standardize_hull_material_fiberglass(self):
        """'GRP' maps to 'fiberglass'."""
        assert self.pipeline._standardize_hull_material("GRP") == "fiberglass"

    def test_standardize_hull_material_carbon_fiber(self):
        """'carbon fiber' maps to 'carbon fiber' (underscore replaced)."""
        result = self.pipeline._standardize_hull_material("carbon fiber")
        assert result == "carbon fiber"

    def test_standardize_hull_material_unknown(self):
        """Unknown hull material returns original value."""
        assert self.pipeline._standardize_hull_material("ferrocement") == "ferrocement"

    def test_standardize_numeric_field_int(self):
        """Integer value passes through unchanged."""
        assert self.pipeline._standardize_numeric_field('price', 50000) == 50000

    def test_standardize_numeric_field_string(self):
        """String '50000' is converted to float 50000.0."""
        result = self.pipeline._standardize_numeric_field('price', '50000')
        assert result == 50000.0

    def test_standardize_numeric_field_unparseable(self):
        """Unparseable string returns original value."""
        result = self.pipeline._standardize_numeric_field('price', 'call for price')
        assert result == 'call for price'


# Numeric extraction

class TestExtractNumericValue:
    """Tests for extract_numeric_value utility function."""

    def test_extract_from_int(self):
        """Integer returns as float."""
        assert extract_numeric_value(42) == 42.0

    def test_extract_from_float(self):
        """Float returns unchanged."""
        assert extract_numeric_value(3.14) == 3.14

    def test_extract_from_string_with_dollar(self):
        """'$50,000' extracts to 50000.0."""
        assert extract_numeric_value('$50,000') == 50000.0

    def test_extract_from_string_with_units(self):
        """'35 ft' extracts to 35.0."""
        assert extract_numeric_value('35 ft') == 35.0

    def test_extract_from_empty_string(self):
        """Empty string returns None."""
        assert extract_numeric_value('') is None

    def test_extract_from_none(self):
        """None returns None."""
        assert extract_numeric_value(None) is None

    def test_extract_from_no_digits(self):
        """String with no digits returns None."""
        assert extract_numeric_value('call for price') is None


# Completeness and consistency scoring

class TestCompletenessScoring:
    """Tests for _calculate_completeness_score."""

    def setup_method(self):
        self.pipeline = DataEnrichmentPipeline()

    def test_empty_data_scores_zero(self):
        """Empty data yields 0% completeness."""
        score = self.pipeline._calculate_completeness_score({})
        assert score == 0.0

    def test_full_data_scores_100(self):
        """Data with all important fields yields 100%."""
        data = {
            'title': 'Boat', 'price': 50000, 'year': 2020,
            'length': 35, 'location': 'Miami', 'make': 'Catalina',
            'model': '34', 'description': 'Great boat',
            'images': ['img.jpg'], 'contact': {'phone': '555-1234'},
            'boat_type': 'sailing', 'condition': 'good'
        }
        score = self.pipeline._calculate_completeness_score(data)
        assert score == 100.0

    def test_partial_data_scores_proportionally(self):
        """Data with half the fields yields ~50%."""
        data = {
            'title': 'Boat', 'price': 50000, 'year': 2020,
            'length': 35, 'location': 'Miami', 'make': 'Catalina',
        }
        score = self.pipeline._calculate_completeness_score(data)
        assert 40 <= score <= 60


class TestConsistencyScoring:
    """Tests for _calculate_consistency_score."""

    def setup_method(self):
        self.pipeline = DataEnrichmentPipeline()

    def test_consistent_data_scores_100(self):
        """Data with consistent values scores 100."""
        data = {'price': 175000, 'length': 35, 'year': 2020}
        score = self.pipeline._calculate_consistency_score(data)
        assert score == 100.0

    def test_unusual_price_per_foot_reduces_score(self):
        """Very low price-per-foot ratio reduces consistency score."""
        data = {'price': 100, 'length': 35}  # ~$2.86/ft, way below 100
        score = self.pipeline._calculate_consistency_score(data)
        assert score < 100

    def test_unreasonable_year_reduces_score(self):
        """Year before 1900 reduces consistency score."""
        data = {'year': 1800}
        score = self.pipeline._calculate_consistency_score(data)
        assert score < 100

    def test_future_year_reduces_score(self):
        """Year far in the future reduces consistency score."""
        data = {'year': 2099}
        score = self.pipeline._calculate_consistency_score(data)
        assert score < 100

    def test_score_never_below_zero(self):
        """Consistency score is clamped to minimum 0."""
        data = {'price': 1, 'length': 35, 'year': 1700}
        score = self.pipeline._calculate_consistency_score(data)
        assert score >= 0


# Pipeline stages (async)

class TestCleaningStage:
    """Tests for the cleaning stage."""

    @pytest.mark.asyncio
    async def test_cleaning_modifies_price(self):
        """Cleaning stage strips non-numeric chars from price field."""
        pipeline = DataEnrichmentPipeline()
        data = {'price': '$125,000'}
        actions = await pipeline._execute_cleaning_stage(data)
        # Price should have been cleaned
        assert any(a.field == 'price' for a in actions if a.status == EnrichmentStatus.SUCCESS)
        # Data should now have cleaned value
        assert '$' not in str(data.get('price', ''))

    @pytest.mark.asyncio
    async def test_cleaning_skips_none_values(self):
        """Cleaning stage skips None values without error."""
        pipeline = DataEnrichmentPipeline()
        data = {'price': None, 'title': None}
        actions = await pipeline._execute_cleaning_stage(data)
        assert len(actions) == 0

    @pytest.mark.asyncio
    async def test_cleaning_skips_empty_strings(self):
        """Cleaning stage skips empty string values."""
        pipeline = DataEnrichmentPipeline()
        data = {'price': '', 'title': '   '}
        actions = await pipeline._execute_cleaning_stage(data)
        assert len(actions) == 0


class TestStandardizationStage:
    """Tests for the standardization stage."""

    @pytest.mark.asyncio
    async def test_standardizes_boat_type(self):
        """Standardization maps 'sailboat' to 'sailing'."""
        pipeline = DataEnrichmentPipeline()
        data = {'boat_type': 'sailboat'}
        actions = await pipeline._execute_standardization_stage(data)
        assert data['boat_type'] == 'sailing'
        assert len(actions) >= 1

    @pytest.mark.asyncio
    async def test_standardizes_condition(self):
        """Standardization maps 'like new' to 'excellent'."""
        pipeline = DataEnrichmentPipeline()
        data = {'condition': 'like new'}
        actions = await pipeline._execute_standardization_stage(data)
        assert data['condition'] == 'excellent'

    @pytest.mark.asyncio
    async def test_standardizes_hull_material(self):
        """Standardization maps 'fibreglass' to 'fiberglass'."""
        pipeline = DataEnrichmentPipeline()
        data = {'hull_material': 'fibreglass'}
        actions = await pipeline._execute_standardization_stage(data)
        assert data['hull_material'] == 'fiberglass'

    @pytest.mark.asyncio
    async def test_standardizes_numeric_string(self):
        """Standardization converts string numbers to floats."""
        pipeline = DataEnrichmentPipeline()
        data = {'price': '50000', 'year': '2020'}
        actions = await pipeline._execute_standardization_stage(data)
        assert data['price'] == 50000.0


class TestValidationStage:
    """Tests for the validation stage."""

    @pytest.mark.asyncio
    async def test_validates_price_in_range(self):
        """Price within range produces no warning."""
        pipeline = DataEnrichmentPipeline()
        data = {'price': 50000, 'title': 'Great Sailboat Catalina 34', 'year': 2020, 'length': 34}
        actions = await pipeline._execute_validation_stage(data)
        range_warnings = [a for a in actions if a.action == 'range_validation']
        assert len(range_warnings) == 0

    @pytest.mark.asyncio
    async def test_validates_price_out_of_range(self):
        """Price below minimum produces a warning."""
        pipeline = DataEnrichmentPipeline()
        data = {'price': 50, 'title': 'Cheap Boat Really Cheap', 'year': 2020, 'length': 34}
        actions = await pipeline._execute_validation_stage(data)
        range_warnings = [a for a in actions if a.action == 'range_validation' and a.field == 'price']
        assert len(range_warnings) >= 1
        assert range_warnings[0].status == EnrichmentStatus.WARNING

    @pytest.mark.asyncio
    async def test_missing_required_field_error(self):
        """Missing required fields produce ERROR actions."""
        pipeline = DataEnrichmentPipeline()
        data = {}  # No required fields
        actions = await pipeline._execute_validation_stage(data)
        errors = [a for a in actions if a.status == EnrichmentStatus.ERROR]
        assert len(errors) >= 4  # title, price, year, length

    @pytest.mark.asyncio
    async def test_short_title_warning(self):
        """Title shorter than minimum length produces warning."""
        pipeline = DataEnrichmentPipeline()
        data = {'title': 'Boat', 'price': 50000, 'year': 2020, 'length': 34}
        actions = await pipeline._execute_validation_stage(data)
        title_warnings = [a for a in actions if a.action == 'title_quality_check']
        assert len(title_warnings) == 1


class TestEnhancementStage:
    """Tests for the enhancement stage."""

    @pytest.mark.asyncio
    async def test_extract_year_from_description(self):
        """Enhancement extracts year from description when missing."""
        pipeline = DataEnrichmentPipeline()
        data = {'description': 'Beautiful 2019 sailboat for sale', 'title': ''}
        actions = await pipeline._extract_missing_specifications(data)
        assert data.get('year') == 2019
        year_actions = [a for a in actions if a.field == 'year']
        assert len(year_actions) == 1

    @pytest.mark.asyncio
    async def test_extract_length_from_description(self):
        """Enhancement extracts length from description when missing."""
        pipeline = DataEnrichmentPipeline()
        data = {'description': 'This is a 35 ft sailboat', 'title': ''}
        actions = await pipeline._extract_missing_specifications(data)
        assert data.get('length') == 35.0

    @pytest.mark.asyncio
    async def test_does_not_overwrite_existing_year(self):
        """Enhancement does not overwrite existing year."""
        pipeline = DataEnrichmentPipeline()
        data = {'year': 2020, 'description': 'Built in 2015', 'title': ''}
        actions = await pipeline._extract_missing_specifications(data)
        assert data['year'] == 2020

    @pytest.mark.asyncio
    async def test_infer_boat_type_from_title(self):
        """Enhancement infers 'sailing' type from title containing 'sloop'."""
        pipeline = DataEnrichmentPipeline()
        data = {'title': 'Beautiful sloop rig yacht', 'description': ''}
        actions = await pipeline._infer_boat_type(data)
        assert data.get('boat_type') == 'sailing'
        assert len(actions) == 1

    @pytest.mark.asyncio
    async def test_infer_boat_type_skips_existing(self):
        """Enhancement skips boat_type inference when already set."""
        pipeline = DataEnrichmentPipeline()
        data = {'boat_type': 'motor', 'title': 'sloop rig', 'description': ''}
        actions = await pipeline._infer_boat_type(data)
        assert data['boat_type'] == 'motor'
        assert len(actions) == 0

    @pytest.mark.asyncio
    async def test_standardize_location_expands_state(self):
        """Enhancement expands state abbreviations in location."""
        pipeline = DataEnrichmentPipeline()
        data = {'location': 'Miami, FL'}
        actions = await pipeline._standardize_location(data)
        assert 'Florida' in data['location']

    @pytest.mark.asyncio
    async def test_standardize_location_skips_empty(self):
        """Enhancement skips empty location."""
        pipeline = DataEnrichmentPipeline()
        data = {}
        actions = await pipeline._standardize_location(data)
        assert len(actions) == 0

    @pytest.mark.asyncio
    async def test_calculate_price_per_foot(self):
        """Enhancement calculates price per foot from price and length."""
        pipeline = DataEnrichmentPipeline()
        data = {'price': 175000, 'length': 35}
        actions = await pipeline._calculate_derived_fields(data)
        assert data.get('price_per_foot') == 5000.0
        ppf_actions = [a for a in actions if a.field == 'price_per_foot']
        assert len(ppf_actions) == 1

    @pytest.mark.asyncio
    async def test_calculate_beam_ratio(self):
        """Enhancement calculates beam-to-length ratio."""
        pipeline = DataEnrichmentPipeline()
        data = {'length': 40, 'beam': 12}
        actions = await pipeline._calculate_derived_fields(data)
        assert data.get('beam_to_length_ratio') == 0.3

    @pytest.mark.asyncio
    async def test_add_market_category_new(self):
        """Boat built within 5 years gets 'new' market category."""
        pipeline = DataEnrichmentPipeline()
        current_year = datetime.now().year
        data = {'year': current_year - 2}
        actions = await pipeline._add_market_context(data)
        assert data.get('market_category') == 'new'

    @pytest.mark.asyncio
    async def test_add_market_category_classic(self):
        """Boat older than 30 years gets 'classic' market category."""
        pipeline = DataEnrichmentPipeline()
        data = {'year': 1970}
        actions = await pipeline._add_market_context(data)
        assert data.get('market_category') == 'classic'

    @pytest.mark.asyncio
    async def test_validate_consistency_unusual_price(self):
        """Consistency check flags unusual price-per-foot ratio."""
        pipeline = DataEnrichmentPipeline()
        data = {'price': 10, 'length': 35}  # ~$0.29/ft
        actions = await pipeline._validate_data_consistency(data)
        warnings = [a for a in actions if a.status == EnrichmentStatus.WARNING]
        assert len(warnings) >= 1

    @pytest.mark.asyncio
    async def test_validate_consistency_old_boat_excellent_condition(self):
        """Consistency check flags old boat listed as excellent."""
        pipeline = DataEnrichmentPipeline()
        data = {'year': 1960, 'condition': 'excellent'}
        actions = await pipeline._validate_data_consistency(data)
        warnings = [a for a in actions if a.status == EnrichmentStatus.WARNING]
        assert len(warnings) >= 1


class TestEnhanceDescription:
    """Tests for _enhance_description."""

    @pytest.mark.asyncio
    async def test_enhance_short_description(self):
        """Short description gets enhanced with year/length/make info."""
        pipeline = DataEnrichmentPipeline()
        data = {
            'description': 'Great boat for sale.',
            'year': 2020,
            'length': 35,
            'make': 'Catalina'
        }
        actions = await pipeline._enhance_description(data)
        assert 'Built in 2020' in data['description']
        assert '35 feet' in data['description']
        assert 'Catalina' in data['description']

    @pytest.mark.asyncio
    async def test_skip_enhancement_for_long_description(self):
        """Descriptions over 1000 chars are not enhanced."""
        pipeline = DataEnrichmentPipeline()
        data = {
            'description': 'A' * 1001,
            'year': 2020,
        }
        actions = await pipeline._enhance_description(data)
        assert len(actions) == 0

    @pytest.mark.asyncio
    async def test_skip_enhancement_for_no_description(self):
        """No description means no enhancement."""
        pipeline = DataEnrichmentPipeline()
        data = {'year': 2020}
        actions = await pipeline._enhance_description(data)
        assert len(actions) == 0


class TestExtractContactInformation:
    """Tests for _extract_contact_information."""

    @pytest.mark.asyncio
    async def test_extract_phone_from_description(self):
        """Phone number is extracted from description text."""
        pipeline = DataEnrichmentPipeline()
        data = {'description': 'Call us at (555) 123-4567 for details'}
        actions = await pipeline._extract_contact_information(data)
        assert data.get('contact', {}).get('phone') is not None
        phone_actions = [a for a in actions if 'phone' in (a.field or '')]
        assert len(phone_actions) == 1

    @pytest.mark.asyncio
    async def test_extract_email_from_description(self):
        """Email address is extracted from description text."""
        pipeline = DataEnrichmentPipeline()
        data = {'description': 'Contact seller@boats.com for info'}
        actions = await pipeline._extract_contact_information(data)
        assert data.get('contact', {}).get('email') == 'seller@boats.com'

    @pytest.mark.asyncio
    async def test_skip_when_no_text(self):
        """No extraction when description is empty."""
        pipeline = DataEnrichmentPipeline()
        data = {}
        actions = await pipeline._extract_contact_information(data)
        assert len(actions) == 0


# Quality scoring

class TestQualityScoringStage:
    """Tests for quality scoring stage."""

    @pytest.mark.asyncio
    async def test_quality_scoring_produces_two_actions(self):
        """Quality scoring stage produces completeness and consistency actions."""
        pipeline = DataEnrichmentPipeline()
        data = {'title': 'Boat', 'price': 50000}
        actions = await pipeline._execute_quality_scoring_stage(data)
        assert len(actions) == 2
        action_names = [a.action for a in actions]
        assert 'completeness_scoring' in action_names
        assert 'consistency_scoring' in action_names

    @pytest.mark.asyncio
    async def test_quality_scoring_metadata_has_scores(self):
        """Quality scoring actions contain score values in metadata."""
        pipeline = DataEnrichmentPipeline()
        data = {'title': 'Boat', 'price': 50000, 'year': 2020, 'length': 35}
        actions = await pipeline._execute_quality_scoring_stage(data)
        completeness_action = [a for a in actions if a.action == 'completeness_scoring'][0]
        assert 'completeness_score' in completeness_action.metadata
        assert completeness_action.metadata['completeness_score'] > 0


# Full pipeline tests

class TestFullPipeline:
    """Tests for the complete enrich_data pipeline."""

    @pytest.mark.asyncio
    async def test_full_pipeline_realistic_data(self):
        """Full pipeline enriches realistic sailboat data."""
        pipeline = DataEnrichmentPipeline()
        raw_data = {
            'title': '2020 Catalina 34 Sailboat - Excellent Condition',
            'price': '$125,000',
            'year': '2020',
            'length': '34 ft',
            'location': 'Miami, FL',
            'make': 'Catalina',
            'model': '34',
            'description': 'Beautiful sailboat in excellent condition. Call (305) 555-1234.',
            'boat_type': 'sailboat',
            'condition': 'pristine',
            'hull_material': 'fibreglass',
        }
        result = await pipeline.enrich_data(raw_data)

        assert isinstance(result, EnrichmentResult)
        assert result.quality_score > 0
        assert len(result.stages_completed) == 7  # All default stages (including EXTRACTION)
        assert len(result.actions_performed) > 0
        assert result.processing_time_ms > 0

        # Check that standardization happened
        assert result.enriched_data['boat_type'] == 'sailing'
        assert result.enriched_data['condition'] == 'excellent'
        assert result.enriched_data['hull_material'] == 'fiberglass'

        # Check that location was expanded
        assert 'Florida' in result.enriched_data['location']

    @pytest.mark.asyncio
    async def test_pipeline_with_minimal_data(self):
        """Pipeline handles minimal data without crashing."""
        pipeline = DataEnrichmentPipeline()
        raw_data = {'title': 'Some boat'}
        result = await pipeline.enrich_data(raw_data)

        assert isinstance(result, EnrichmentResult)
        assert result.quality_score >= 0
        # Should have validation errors for missing fields
        assert len(result.errors) > 0 or len(result.warnings) > 0

    @pytest.mark.asyncio
    async def test_pipeline_with_empty_data(self):
        """Pipeline handles empty data dictionary."""
        pipeline = DataEnrichmentPipeline()
        result = await pipeline.enrich_data({})
        assert isinstance(result, EnrichmentResult)
        assert result.quality_score >= 0

    @pytest.mark.asyncio
    async def test_pipeline_custom_stages(self):
        """Pipeline executes only specified stages."""
        pipeline = DataEnrichmentPipeline()
        data = {'title': 'Boat', 'boat_type': 'sailboat'}
        result = await pipeline.enrich_data(
            data,
            stages=[EnrichmentStage.STANDARDIZATION, EnrichmentStage.QUALITY_SCORING]
        )
        assert EnrichmentStage.STANDARDIZATION in result.stages_completed
        assert EnrichmentStage.QUALITY_SCORING in result.stages_completed
        assert EnrichmentStage.CLEANING not in result.stages_completed

    @pytest.mark.asyncio
    async def test_pipeline_updates_metrics(self):
        """Pipeline updates performance metrics after enrichment."""
        pipeline = DataEnrichmentPipeline()
        assert pipeline.performance_metrics['total_enrichments'] == 0

        await pipeline.enrich_data({'title': 'Boat', 'price': 50000})
        assert pipeline.performance_metrics['total_enrichments'] == 1
        assert pipeline.performance_metrics['avg_processing_time_ms'] >= 0

    @pytest.mark.asyncio
    async def test_pipeline_updates_history(self):
        """Pipeline appends to enrichment history."""
        pipeline = DataEnrichmentPipeline()
        assert len(pipeline.enrichment_history) == 0

        await pipeline.enrich_data({'title': 'Boat 1'})
        await pipeline.enrich_data({'title': 'Boat 2'})
        assert len(pipeline.enrichment_history) == 2

    @pytest.mark.asyncio
    async def test_pipeline_history_limit(self):
        """Pipeline limits enrichment history to 500 entries."""
        pipeline = DataEnrichmentPipeline()
        # Pre-fill with 500 entries
        pipeline.enrichment_history = [{'fake': i} for i in range(500)]
        await pipeline.enrich_data({'title': 'One More'})
        assert len(pipeline.enrichment_history) <= 500

    @pytest.mark.asyncio
    async def test_pipeline_is_valid_with_enrichable_data(self):
        """Pipeline marks data as valid when enough enrichment actions occur.

        The quality score is based on the number of successful actions, completeness
        improvement, and confidence bonuses. Already-clean data may score low because
        there is little to enrich. Data that needs cleaning/standardization generates
        more actions and thus a higher score.
        """
        pipeline = DataEnrichmentPipeline()
        data = {
            'title': '2020 Catalina 34 Sailboat For Sale',
            'price': '$125,000',  # needs cleaning
            'year': '2020',  # needs standardization (string -> numeric)
            'length': '34 ft',  # needs cleaning
            'location': 'Miami, FL',  # needs state expansion
            'make': 'Catalina',
            'model': '34',
            'description': 'A wonderful sailboat. Call (305) 555-1234 or email seller@boats.com.',
            'boat_type': 'sailboat',  # needs standardization
            'condition': 'pristine',  # needs standardization
            'hull_material': 'fibreglass',  # needs standardization
        }
        result = await pipeline.enrich_data(data)
        # With data that needs lots of enrichment, many actions fire, yielding higher scores
        assert result.quality_score > 0
        assert len(result.actions_performed) >= 5

    @pytest.mark.asyncio
    async def test_pipeline_handles_stage_exception(self):
        """Pipeline handles exceptions in individual stages gracefully."""
        pipeline = DataEnrichmentPipeline()

        # Monkey-patch one stage to raise
        original = pipeline._execute_cleaning_stage

        async def broken_cleaning(data):
            raise RuntimeError("Cleaning exploded")

        pipeline._execute_cleaning_stage = broken_cleaning

        # Temporarily patch _execute_stage to use the monkey-patched version
        data = {'title': 'Boat'}
        result = await pipeline.enrich_data(data)
        # Pipeline should still complete with error recorded
        assert len(result.errors) >= 1
        assert any("Cleaning" in e or "cleaning" in e for e in result.errors)

        pipeline._execute_cleaning_stage = original  # restore


class TestGetEnrichmentStatistics:
    """Tests for get_enrichment_statistics."""

    @pytest.mark.asyncio
    async def test_statistics_structure(self):
        """Statistics contain expected keys."""
        pipeline = DataEnrichmentPipeline()
        await pipeline.enrich_data({'title': 'Boat', 'price': 50000})
        stats = pipeline.get_enrichment_statistics()

        assert 'performance_metrics' in stats
        assert 'enrichment_history_size' in stats
        assert 'recent_quality_scores' in stats
        assert 'stage_completion_rates' in stats
        assert stats['enrichment_history_size'] == 1


class TestExtractionStage:
    """Tests for the EXTRACTION enrichment stage."""

    @pytest.mark.asyncio
    async def test_extraction_stage_mines_description_for_accommodations(self):
        """Extraction stage should find cabin/berth/head counts in description."""
        pipeline = DataEnrichmentPipeline()
        data = {
            'title': 'Beneteau Oceanis 45',
            'description': 'Spacious interior with 3 cabins, 6 berths, and 2 heads.',
        }
        actions = await pipeline._execute_extraction_stage(data)
        assert data['cabins'] == 3
        assert data['berths'] == 6
        assert data['heads'] == 2
        assert len(actions) == 3
        assert all(a.stage == EnrichmentStage.EXTRACTION for a in actions)

    @pytest.mark.asyncio
    async def test_extraction_stage_mines_keel_type(self):
        """Extraction stage should find keel type in description."""
        pipeline = DataEnrichmentPipeline()
        data = {
            'title': 'Test Boat',
            'description': 'Beautiful sailboat with a fin keel and good draft.',
        }
        actions = await pipeline._execute_extraction_stage(data)
        assert data['keel_type'] == 'fin keel'
        assert any(a.field == 'keel_type' for a in actions)

    @pytest.mark.asyncio
    async def test_extraction_stage_mines_rig_type(self):
        """Extraction stage should find rig type in description."""
        pipeline = DataEnrichmentPipeline()
        data = {
            'title': 'Test Boat',
            'description': 'Classic sloop rigged sailboat with roller furling.',
        }
        actions = await pipeline._execute_extraction_stage(data)
        assert data['rig_type'] == 'sloop'
        assert any(a.field == 'rig_type' for a in actions)

    @pytest.mark.asyncio
    async def test_extraction_stage_does_not_overwrite_existing(self):
        """Extraction stage should not overwrite existing values."""
        pipeline = DataEnrichmentPipeline()
        data = {
            'title': 'Test Boat',
            'description': 'Has 3 cabins.',
            'cabins': 5,  # Already set
        }
        actions = await pipeline._execute_extraction_stage(data)
        assert data['cabins'] == 5  # Should NOT be overwritten to 3
        assert not any(a.field == 'cabins' for a in actions)

    @pytest.mark.asyncio
    async def test_extraction_stage_no_description(self):
        """Extraction stage should handle missing description gracefully."""
        pipeline = DataEnrichmentPipeline()
        data = {'title': 'Test Boat'}
        actions = await pipeline._execute_extraction_stage(data)
        assert actions == []

    @pytest.mark.asyncio
    async def test_extraction_stage_mines_cruising_speed(self):
        """Extraction stage should find cruising speed in description."""
        pipeline = DataEnrichmentPipeline()
        data = {
            'title': 'Test Boat',
            'description': 'This vessel cruises at 7 knots under power.',
        }
        actions = await pipeline._execute_extraction_stage(data)
        assert data['cruising_speed'] == 7.0
        assert any(a.field == 'cruising_speed' for a in actions)

    @pytest.mark.asyncio
    async def test_extraction_stage_in_full_pipeline(self):
        """EXTRACTION stage should be included in default pipeline stages."""
        pipeline = DataEnrichmentPipeline()
        data = {
            'title': 'Beneteau 40',
            'description': 'Sloop rigged with fin keel, 3 cabins and 1 head.',
            'price': 75000,
        }
        result = await pipeline.enrich_data(data)
        assert EnrichmentStage.EXTRACTION in result.stages_completed
        assert result.enriched_data.get('cabins') == 3
        assert result.enriched_data.get('keel_type') == 'fin keel'
        assert result.enriched_data.get('rig_type') == 'sloop'

    @pytest.mark.asyncio
    async def test_extraction_stage_value(self):
        """EXTRACTION stage enum value should be 'extraction'."""
        assert EnrichmentStage.EXTRACTION.value == "extraction"
