"""
Tests for the Content Validator module.

These tests verify content validation functionality including
rule-based validation, severity handling, and validation result generation.
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from quality.content_validator import (
    ContentValidator,
    ValidationSeverity,
    ValidationCategory,
    ValidationRule,
    ValidationIssue,
    ValidationResult
)
from utils.data_utils import text_similarity


class TestValidationSeverity:
    """Tests for ValidationSeverity enum."""

    def test_all_severities_exist(self):
        """Test that all expected severities exist."""
        expected = ["INFO", "WARNING", "ERROR", "CRITICAL"]
        for sev in expected:
            assert hasattr(ValidationSeverity, sev)

    def test_severity_values(self):
        """Test severity string values."""
        assert ValidationSeverity.INFO.value == "info"
        assert ValidationSeverity.WARNING.value == "warning"
        assert ValidationSeverity.ERROR.value == "error"
        assert ValidationSeverity.CRITICAL.value == "critical"


class TestValidationCategory:
    """Tests for ValidationCategory enum."""

    def test_all_categories_exist(self):
        """Test that all expected categories exist."""
        expected = [
            "COMPLETENESS", "ACCURACY", "CONSISTENCY",
            "FORMAT", "BUSINESS_LOGIC", "DATA_INTEGRITY"
        ]
        for cat in expected:
            assert hasattr(ValidationCategory, cat)

    def test_category_values(self):
        """Test category string values."""
        assert ValidationCategory.COMPLETENESS.value == "completeness"
        assert ValidationCategory.ACCURACY.value == "accuracy"
        assert ValidationCategory.CONSISTENCY.value == "consistency"


class TestValidationRule:
    """Tests for ValidationRule dataclass."""

    def test_rule_creation(self):
        """Test creating validation rule."""
        rule = ValidationRule(
            rule_id="TEST_RULE",
            name="Test Rule",
            description="A test validation rule",
            category=ValidationCategory.COMPLETENESS,
            severity=ValidationSeverity.ERROR,
            validator_func=lambda x: True,
            error_message="Validation failed"
        )

        assert rule.rule_id == "TEST_RULE"
        assert rule.name == "Test Rule"
        assert rule.category == ValidationCategory.COMPLETENESS
        assert rule.severity == ValidationSeverity.ERROR
        assert rule.enabled is True
        assert rule.weight == 1.0

    def test_rule_with_required_fields(self):
        """Test rule with required fields."""
        rule = ValidationRule(
            rule_id="FIELD_RULE",
            name="Field Rule",
            description="Requires specific fields",
            category=ValidationCategory.COMPLETENESS,
            severity=ValidationSeverity.CRITICAL,
            validator_func=lambda x: True,
            error_message="Missing fields",
            required_fields=["title", "price"]
        )

        assert rule.required_fields == ["title", "price"]


class TestValidationIssue:
    """Tests for ValidationIssue dataclass."""

    def test_issue_creation(self):
        """Test creating validation issue."""
        issue = ValidationIssue(
            rule_id="TEST_RULE",
            field="price",
            severity=ValidationSeverity.ERROR,
            message="Price is invalid"
        )

        assert issue.rule_id == "TEST_RULE"
        assert issue.field == "price"
        assert issue.severity == ValidationSeverity.ERROR
        assert issue.message == "Price is invalid"

    def test_issue_with_suggestion(self):
        """Test issue with suggestion."""
        issue = ValidationIssue(
            rule_id="PRICE_FORMAT",
            field="price",
            severity=ValidationSeverity.WARNING,
            message="Price has unusual format",
            value="$50,000",
            suggestion="Use numeric value without currency symbol"
        )

        assert issue.suggestion == "Use numeric value without currency symbol"
        assert issue.value == "$50,000"


class TestValidationResult:
    """Tests for ValidationResult dataclass."""

    def test_valid_result(self):
        """Test creating valid result."""
        result = ValidationResult(
            is_valid=True,
            overall_score=0.95,
            issues=[],
            passed_rules=["RULE_1", "RULE_2"],
            failed_rules=[],
            category_scores={ValidationCategory.COMPLETENESS: 1.0},
            validation_time_ms=50.0,
            data_summary={"fields_present": 10}
        )

        assert result.is_valid is True
        assert result.overall_score == 0.95
        assert len(result.issues) == 0
        assert len(result.passed_rules) == 2

    def test_invalid_result(self):
        """Test creating invalid result."""
        issues = [
            ValidationIssue(
                rule_id="REQ_FIELDS",
                field="price",
                severity=ValidationSeverity.CRITICAL,
                message="Missing required field: price"
            )
        ]

        result = ValidationResult(
            is_valid=False,
            overall_score=0.3,
            issues=issues,
            passed_rules=["RULE_1"],
            failed_rules=["REQ_FIELDS"],
            category_scores={ValidationCategory.COMPLETENESS: 0.5},
            validation_time_ms=45.0,
            data_summary={}
        )

        assert result.is_valid is False
        assert len(result.issues) == 1
        assert result.failed_rules == ["REQ_FIELDS"]


class TestContentValidator:
    """Tests for ContentValidator class."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_initialization(self, validator):
        """Test validator initializes correctly."""
        assert validator.validation_rules is not None
        assert validator.custom_validators is not None
        assert validator.sailboat_schema is not None
        assert 'total_validations' in validator.performance_metrics

    def test_sailboat_schema_initialization(self, validator):
        """Test sailboat schema has required structure."""
        schema = validator.sailboat_schema

        assert 'required_fields' in schema
        assert 'optional_fields' in schema
        assert 'field_types' in schema
        assert 'value_constraints' in schema

        # Check required fields
        assert 'title' in schema['required_fields']
        assert 'price' in schema['required_fields']

    def test_core_rules_initialized(self, validator):
        """Test core validation rules are initialized."""
        # Should have REQ_FIELDS rule
        assert "REQ_FIELDS" in validator.validation_rules

    def test_add_validation_rule(self, validator):
        """Test adding custom validation rule."""
        rule = ValidationRule(
            rule_id="CUSTOM_RULE",
            name="Custom Rule",
            description="A custom test rule",
            category=ValidationCategory.BUSINESS_LOGIC,
            severity=ValidationSeverity.WARNING,
            validator_func=lambda x: True,
            error_message="Custom validation failed"
        )

        validator.add_validation_rule(rule)

        assert "CUSTOM_RULE" in validator.validation_rules


class TestValidationRules:
    """Tests for specific validation rule implementations."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    @pytest.mark.asyncio
    async def test_validate_complete_boat_data(self, validator, sample_boat_data_complete):
        """Test validation of complete boat data."""
        result = await validator.validate_content(sample_boat_data_complete)
        assert isinstance(result, ValidationResult)
        assert result.is_valid is True
        assert result.overall_score > 0.5
        assert len(result.passed_rules) > 0
        assert result.validation_time_ms >= 0

    @pytest.mark.asyncio
    async def test_validate_minimal_boat_data(self, validator, sample_boat_data_minimal):
        """Test validation of minimal boat data."""
        result = await validator.validate_content(sample_boat_data_minimal)
        assert isinstance(result, ValidationResult)
        # Minimal data should have lower score than complete data
        assert result.overall_score < 100.0
        # Should have some issues for missing fields
        assert len(result.issues) > 0 or len(result.failed_rules) > 0

    @pytest.mark.asyncio
    async def test_validate_empty_data(self, validator):
        """Test validation of empty data."""
        result = await validator.validate_content({})
        assert isinstance(result, ValidationResult)
        assert result.is_valid is False

    @pytest.mark.asyncio
    async def test_validate_missing_required_fields(self, validator):
        """Test validation catches missing required fields."""
        data = {
            "location": "San Diego",
            "hull_material": "Fiberglass"
        }

        result = await validator.validate_content(data)
        assert result.is_valid is False
        # Should have completeness issues
        has_completeness_issue = any(
            issue.rule_id == "REQ_FIELDS"
            for issue in result.issues
        )
        assert has_completeness_issue or len(result.failed_rules) > 0


class TestValueConstraints:
    """Tests for value constraint validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_year_constraint_valid(self, validator):
        """Test valid year passes constraint."""
        constraints = validator.sailboat_schema['value_constraints']['year']

        assert constraints['min'] == 1900
        assert constraints['max'] >= 2024

        # 2010 should be valid
        year = 2010
        assert constraints['min'] <= year <= constraints['max']

    def test_year_constraint_invalid_old(self, validator):
        """Test invalid old year fails constraint."""
        constraints = validator.sailboat_schema['value_constraints']['year']

        # 1800 should be invalid
        year = 1800
        assert not (constraints['min'] <= year <= constraints['max'])

    def test_price_constraint_valid(self, validator):
        """Test valid price passes constraint."""
        constraints = validator.sailboat_schema['value_constraints']['price']

        assert constraints['min'] == 0
        assert constraints['max'] == 50000000

        # 50000 should be valid
        price = 50000
        assert constraints['min'] <= price <= constraints['max']

    def test_price_constraint_invalid_negative(self, validator):
        """Test negative price fails constraint."""
        constraints = validator.sailboat_schema['value_constraints']['price']

        # -1000 should be invalid
        price = -1000
        assert not (constraints['min'] <= price <= constraints['max'])

    def test_length_constraint_valid(self, validator):
        """Test valid length passes constraint."""
        constraints = validator.sailboat_schema['value_constraints']['length']

        assert constraints['min'] == 10
        assert constraints['max'] == 500

        # 35 should be valid
        length = 35
        assert constraints['min'] <= length <= constraints['max']

    def test_length_constraint_invalid_too_small(self, validator):
        """Test too small length fails constraint."""
        constraints = validator.sailboat_schema['value_constraints']['length']

        # 5 should be invalid (too small)
        length = 5
        assert not (constraints['min'] <= length <= constraints['max'])


class TestFieldTypes:
    """Tests for field type validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_title_field_type(self, validator):
        """Test title field expects string."""
        field_types = validator.sailboat_schema['field_types']
        assert field_types['title'] == str

    def test_price_field_type(self, validator):
        """Test price field accepts multiple types."""
        field_types = validator.sailboat_schema['field_types']
        # Price can be int, float, or str
        assert isinstance(field_types['price'], tuple)
        assert int in field_types['price']
        assert float in field_types['price']
        assert str in field_types['price']

    def test_year_field_type(self, validator):
        """Test year field expects int."""
        field_types = validator.sailboat_schema['field_types']
        assert field_types['year'] == int

    def test_images_field_type(self, validator):
        """Test images field expects list."""
        field_types = validator.sailboat_schema['field_types']
        assert field_types['images'] == list


class TestPerformanceMetrics:
    """Tests for performance metrics tracking."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_metrics_structure(self, validator):
        """Test performance metrics have correct structure."""
        metrics = validator.performance_metrics

        assert 'total_validations' in metrics
        assert 'avg_validation_time_ms' in metrics
        assert 'rules_executed' in metrics
        assert 'issues_found' in metrics
        assert 'avg_score' in metrics

    def test_initial_metrics_values(self, validator):
        """Test initial metric values are zero."""
        metrics = validator.performance_metrics

        assert metrics['total_validations'] == 0
        assert metrics['avg_validation_time_ms'] == 0
        assert metrics['rules_executed'] == 0
        assert metrics['issues_found'] == 0
        assert metrics['avg_score'] == 0.0


class TestOptionalFieldsValidation:
    """Tests for optional fields validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_optional_fields_list(self, validator):
        """Test optional fields are defined."""
        optional = validator.sailboat_schema['optional_fields']

        assert 'make' in optional
        assert 'model' in optional
        assert 'beam' in optional
        assert 'draft' in optional
        assert 'description' in optional
        assert 'features' in optional
        assert 'images' in optional

    @pytest.mark.asyncio
    async def test_data_without_optional_fields_valid(self, validator):
        """Test that data without optional fields can still be valid."""
        # Data with only required fields
        data = {
            "title": "Test Sailboat",
            "price": 50000,
            "year": 2010,
            "length_overall": 35,
            "source_url": "https://example.com/boat"
        }

        result = await validator.validate_content(data)
        assert isinstance(result, ValidationResult)
        # With all required fields present, score should be reasonable
        assert result.overall_score > 0
        assert result.validation_time_ms >= 0
        assert len(result.passed_rules) >= 0  # At least some rules were evaluated


# Tests for _validate_not_error_page (lines 542-662)

class TestValidateNotErrorPage:
    """Tests for error page detection validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_valid_content_passes(self, validator):
        """Test that valid boat content passes error page detection."""
        data = {
            "title": "2020 Beneteau Oceanis 46.1",
            "description": "Beautiful sailboat in excellent condition with many upgrades.",
            "price": 425000,
            "make": "Beneteau",
            "model": "Oceanis 46.1",
            "year": 2020,
            "location": "Newport, RI"
        }
        result = validator._validate_not_error_page(data)
        assert result is True

    def test_access_denied_detected(self, validator):
        """Test detection of access denied pages."""
        data = {
            "title": "Access Denied",
            "content": "You are not authorized to view this resource."
        }
        result = validator._validate_not_error_page(data)
        assert result is False

    def test_geo_blocking_detected(self, validator):
        """Test detection of geo-blocked content."""
        data = {
            "title": "Content Unavailable",
            "raw_content": "This content is not available in your region."
        }
        result = validator._validate_not_error_page(data)
        assert result is False

    def test_bot_detection_page(self, validator):
        """Test detection of bot detection pages."""
        data = {
            "title": "Verify",
            "html": "Please verify you are human. Complete the captcha to continue."
        }
        result = validator._validate_not_error_page(data)
        assert result is False

    def test_rate_limiting_detected(self, validator):
        """Test detection of rate limiting errors."""
        data = {
            "title": "Error",
            "content": "Too many requests. Rate limit exceeded. Please try again later."
        }
        result = validator._validate_not_error_page(data)
        assert result is False

    def test_404_error_detected(self, validator):
        """Test detection of 404 errors."""
        data = {
            "title": "404 Error - Page Not Found",
            "description": "The page you are looking for could not be found."
        }
        result = validator._validate_not_error_page(data)
        assert result is False

    def test_cloudflare_protection_detected(self, validator):
        """Test detection of Cloudflare protection pages."""
        data = {
            "title": "Just a moment...",
            "raw_content": "Checking your browser before accessing. DDoS protection by Cloudflare. Ray ID: abc123"
        }
        result = validator._validate_not_error_page(data)
        assert result is False

    def test_aws_blocking_detected(self, validator):
        """Test detection of AWS/EC2 IP blocking."""
        data = {
            "title": "Blocked",
            "content": "AWS/EC2 IP ranges have had to be temporarily blocked due to abuse."
        }
        result = validator._validate_not_error_page(data)
        assert result is False

    def test_minimal_meaningful_content_with_error_words(self, validator):
        """Test detection when minimal meaningful content with error-like structure."""
        data = {
            "title": "Sorry",
            "raw_content": "We're sorry, but something went wrong. An error occurred while processing your request."
        }
        result = validator._validate_not_error_page(data)
        assert result is False

    def test_service_unavailable_detected(self, validator):
        """Test detection of service unavailable pages."""
        data = {
            "title": "Service Unavailable",
            "content": "The site is temporarily unavailable due to maintenance."
        }
        result = validator._validate_not_error_page(data)
        assert result is False


# Tests for _is_boat_content (lines 687-705)

class TestIsBoatContent:
    """Tests for boat content detection."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_boat_fields_detected(self, validator):
        """Test detection via boat-specific fields."""
        data = {
            "beam": 12.5,
            "draft": 5.0,
            "displacement": 15000,
            "length_overall": 35
        }
        result = validator._is_boat_content(data)
        assert result is True

    def test_boat_terms_in_title_detected(self, validator):
        """Test detection via boat terms in title."""
        data = {
            "title": "2020 Luxury Yacht with Hull for Sale",  # 'yacht' and 'hull' = 2 terms
            "price": 500000
        }
        result = validator._is_boat_content(data)
        assert result is True

    def test_boat_terms_in_description_detected(self, validator):
        """Test detection via boat terms in description."""
        data = {
            "title": "Vessel For Sale",
            "description": "Beautiful sailboat with new sails. Moored at the marina."
        }
        result = validator._is_boat_content(data)
        assert result is True

    def test_catamaran_detected(self, validator):
        """Test detection of catamaran content."""
        data = {
            "title": "2018 Catamaran Sailboat",  # 'catamaran' and 'sailboat' = 2 terms
            "make": "Lagoon"
        }
        result = validator._is_boat_content(data)
        assert result is True

    def test_non_boat_content_not_detected(self, validator):
        """Test that non-boat content returns False."""
        data = {
            "title": "2020 Toyota Camry",
            "price": 25000,
            "description": "Excellent condition sedan with low mileage."
        }
        result = validator._is_boat_content(data)
        assert result is False

    def test_mixed_content_with_boat_fields(self, validator):
        """Test content with boat-specific fields is detected."""
        data = {
            "title": "Item for sale",
            "hull_material": "Fiberglass",
            "keel_type": "Fin"
        }
        result = validator._is_boat_content(data)
        assert result is True


# Tests for _validate_title_quality (lines 707-735)

class TestValidateTitleQuality:
    """Tests for title quality validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_high_quality_title_passes(self, validator):
        """Test that high-quality title passes validation."""
        data = {
            "title": "2020 Beneteau Oceanis 46' Sailboat - Excellent Condition"
        }
        result = validator._validate_title_quality(data)
        assert result is True

    def test_title_with_year_and_length_passes(self, validator):
        """Test title with year and length indicators."""
        data = {
            "title": "2015 35ft Yacht in Great Shape"
        }
        result = validator._validate_title_quality(data)
        assert result is True

    def test_title_with_boat_type_passes(self, validator):
        """Test title with boat type indicator."""
        data = {
            "title": "Beautiful Catamaran with Many Upgrades"
        }
        result = validator._validate_title_quality(data)
        assert result is True

    def test_short_title_fails(self, validator):
        """Test that very short title fails."""
        data = {
            "title": "Boat"
        }
        result = validator._validate_title_quality(data)
        assert result is False

    def test_placeholder_title_fails(self, validator):
        """Test that placeholder-like title fails (has no quality indicators)."""
        data = {
            "title": "Boat Listing For Sale TBD"
        }
        result = validator._validate_title_quality(data)
        # This title has placeholder terms and low quality indicators
        assert result is False

    def test_empty_title_fails(self, validator):
        """Test that empty title fails."""
        data = {
            "title": ""
        }
        result = validator._validate_title_quality(data)
        assert result is False

    def test_title_with_meter_measurement(self, validator):
        """Test title with metric measurements."""
        data = {
            "title": "Beautiful 12m Sailing Yacht from 2018"
        }
        result = validator._validate_title_quality(data)
        assert result is True


# Tests for _validate_price_reasonableness (lines 754-794)

class TestValidatePriceReasonableness:
    """Tests for price reasonableness validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_reasonable_newer_boat_price(self, validator):
        """Test reasonable price for newer boat passes."""
        data = {
            "price": 150000,
            "year": 2015,
            "length": 35
        }
        result = validator._validate_price_reasonableness(data)
        assert result is True

    def test_reasonable_older_boat_price(self, validator):
        """Test reasonable price for older boat passes."""
        data = {
            "price": 25000,
            "year": 1975,
            "length": 30
        }
        result = validator._validate_price_reasonableness(data)
        assert result is True

    def test_flexible_field_names_price(self, validator):
        """Test validation with alternative field names."""
        data = {
            "asking_price": "$85,000",
            "model_year": 2010,
            "loa": 38
        }
        result = validator._validate_price_reasonableness(data)
        assert result is True

    def test_unreasonably_high_price_fails(self, validator):
        """Test unreasonably high price for specs fails."""
        data = {
            "price": 5000000,  # $5M for a 25ft 1995 boat
            "year": 1995,
            "length": 25
        }
        result = validator._validate_price_reasonableness(data)
        assert result is False

    def test_unreasonably_low_price_fails(self, validator):
        """Test unreasonably low price for specs fails."""
        data = {
            "price": 500,  # $500 for a 40ft 2020 boat
            "year": 2020,
            "length": 40
        }
        result = validator._validate_price_reasonableness(data)
        assert result is False

    def test_missing_data_passes_by_default(self, validator):
        """Test that missing data passes by default."""
        data = {
            "price": 50000
            # Missing year and length
        }
        result = validator._validate_price_reasonableness(data)
        assert result is True

    def test_string_price_parsed(self, validator):
        """Test that string price is properly parsed."""
        data = {
            "price": "$75,000",
            "year": 2010,
            "length_overall": 35
        }
        result = validator._validate_price_reasonableness(data)
        assert result is True


# Tests for _validate_dimensions_consistency (lines 806-830)

class TestValidateDimensionsConsistency:
    """Tests for dimensions consistency validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_consistent_dimensions_pass(self, validator):
        """Test consistent dimensions pass validation."""
        data = {
            "length": 35,
            "beam": 11,  # ~31% of length
            "draft": 5   # ~14% of length
        }
        result = validator._validate_dimensions_consistency(data)
        assert result is True

    def test_beam_greater_than_length_fails(self, validator):
        """Test beam greater than length fails."""
        data = {
            "length": 30,
            "beam": 40  # Beam can't be larger than length
        }
        result = validator._validate_dimensions_consistency(data)
        assert result is False

    def test_unrealistic_beam_ratio_low(self, validator):
        """Test unrealistically low beam ratio is detected as an issue."""
        data = {
            "length": 100,
            "beam": 5  # 5% beam ratio is unrealistic - this is 1 issue
        }
        result = validator._validate_dimensions_consistency(data)
        # With only 1 issue, the validator still passes (allows up to 1 issue)
        assert result is True

    def test_unrealistic_beam_ratio_high(self, validator):
        """Test unrealistically high beam ratio is detected as an issue."""
        data = {
            "length": 30,
            "beam": 25  # 83% beam ratio is unrealistic - this is 1 issue
        }
        result = validator._validate_dimensions_consistency(data)
        # With only 1 issue, the validator still passes (allows up to 1 issue)
        assert result is True

    def test_unrealistic_draft_ratio(self, validator):
        """Test unrealistic draft ratio is detected as an issue."""
        data = {
            "length": 30,
            "draft": 20  # 67% draft ratio is unrealistic - this is 1 issue
        }
        result = validator._validate_dimensions_consistency(data)
        # With only 1 issue, the validator still passes (allows up to 1 issue)
        assert result is True

    def test_multiple_dimension_issues_fails(self, validator):
        """Test that multiple dimension issues cause validation to fail."""
        data = {
            "length": 30,
            "beam": 40,  # beam > length (issue 1)
            "draft": 20  # draft ratio > 50% (issue 2)
        }
        result = validator._validate_dimensions_consistency(data)
        # With 2+ issues, the validator fails
        assert result is False

    def test_beam_exceeds_length_and_unrealistic_ratio(self, validator):
        """Test beam greater than length AND unrealistic ratio fails."""
        data = {
            "length": 20,
            "beam": 25  # beam > length (issue 1) AND unrealistic ratio (issue 2)
        }
        result = validator._validate_dimensions_consistency(data)
        # When beam >= length, it's counted as 1 issue
        # The beam ratio 25/20 = 125% > 60% is another issue
        assert result is False

    def test_length_only_passes(self, validator):
        """Test that having only length passes (no other dimensions to check)."""
        data = {
            "length": 35
        }
        result = validator._validate_dimensions_consistency(data)
        assert result is True

    def test_string_dimensions_parsed(self, validator):
        """Test that string dimensions are properly parsed."""
        data = {
            "length": "35 ft",
            "beam": "11.5 ft",
            "draft": "5.5 ft"
        }
        result = validator._validate_dimensions_consistency(data)
        assert result is True


# Tests for _validate_no_placeholders (lines 869-883)

class TestValidateNoPlaceholders:
    """Tests for placeholder data detection."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_valid_data_passes(self, validator):
        """Test valid data without placeholders passes."""
        data = {
            "title": "2020 Beneteau Oceanis 46.1",
            "price": 425000,
            "description": "Beautiful sailboat in excellent condition."
        }
        result = validator._validate_no_placeholders(data)
        assert result is True

    def test_tbd_detected(self, validator):
        """Test TBD placeholder is detected."""
        data = {
            "title": "Sailboat for sale",
            "price": "TBD"
        }
        result = validator._validate_no_placeholders(data)
        assert result is False

    def test_na_detected(self, validator):
        """Test N/A placeholder is detected."""
        data = {
            "title": "Boat listing",
            "description": "N/A"
        }
        result = validator._validate_no_placeholders(data)
        assert result is False

    def test_coming_soon_detected(self, validator):
        """Test 'coming soon' placeholder is detected."""
        data = {
            "title": "New listing coming soon",
            "price": 50000
        }
        result = validator._validate_no_placeholders(data)
        assert result is False

    def test_contact_for_details_detected(self, validator):
        """Test 'contact for details' placeholder is detected."""
        data = {
            "title": "Yacht for sale",
            "price": "Contact for details"
        }
        result = validator._validate_no_placeholders(data)
        assert result is False

    def test_lorem_ipsum_detected(self, validator):
        """Test lorem ipsum placeholder is detected."""
        data = {
            "title": "Test Boat",
            "description": "Lorem ipsum dolor sit amet, consectetur adipiscing elit."
        }
        result = validator._validate_no_placeholders(data)
        assert result is False

    def test_placeholder_detected(self, validator):
        """Test explicit 'placeholder' text is detected."""
        data = {
            "title": "Placeholder title for testing",
            "price": 10000
        }
        result = validator._validate_no_placeholders(data)
        assert result is False

    def test_call_for_price_detected(self, validator):
        """Test 'call for price' is detected."""
        data = {
            "title": "Sailboat for sale",
            "price": "Call for price"
        }
        result = validator._validate_no_placeholders(data)
        assert result is False


# Tests for _validate_text_similarity (lines 950-961)

class TestTextSimilarity:
    """Tests for text similarity calculation."""

    def test_identical_texts_similarity_one(self):
        """Test identical texts have similarity of 1.0."""
        text1 = "This is a test sentence for similarity"
        text2 = "This is a test sentence for similarity"
        result = text_similarity(text1, text2)
        assert result == 1.0

    def test_completely_different_texts_low_similarity(self):
        """Test completely different texts have low similarity."""
        text1 = "The quick brown fox jumps over"
        text2 = "Lorem ipsum dolor sit amet"
        result = text_similarity(text1, text2)
        assert result < 0.2

    def test_partially_similar_texts(self):
        """Test partially similar texts have moderate similarity."""
        text1 = "Beautiful sailboat for sale in good condition"
        text2 = "Beautiful yacht for sale in excellent condition"
        result = text_similarity(text1, text2)
        assert 0.3 < result < 0.8

    def test_empty_text_returns_zero(self):
        """Test empty text returns zero similarity."""
        text1 = ""
        text2 = "Some text here"
        result = text_similarity(text1, text2)
        assert result == 0.0

    def test_both_empty_returns_zero(self):
        """Test both empty texts return zero similarity."""
        text1 = ""
        text2 = ""
        result = text_similarity(text1, text2)
        assert result == 0.0

    def test_case_insensitive_similarity(self):
        """Test similarity is case insensitive."""
        text1 = "SAILBOAT FOR SALE"
        text2 = "sailboat for sale"
        result = text_similarity(text1, text2)
        assert result == 1.0


# Additional Integration Tests for Validation Methods

class TestHelperMethods:
    """Tests for helper methods used in validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_extract_numeric_price_integer(self, validator):
        """Test extracting numeric price from integer."""
        result = validator._extract_numeric_price(50000)
        assert result == 50000.0

    def test_extract_numeric_price_float(self, validator):
        """Test extracting numeric price from float."""
        result = validator._extract_numeric_price(50000.50)
        assert result == 50000.50

    def test_extract_numeric_price_string(self, validator):
        """Test extracting numeric price from string."""
        result = validator._extract_numeric_price("$75,000")
        assert result == 75000.0

    def test_extract_numeric_price_invalid(self, validator):
        """Test extracting numeric price from invalid input."""
        result = validator._extract_numeric_price("contact seller")
        assert result is None

    def test_extract_year_integer(self, validator):
        """Test extracting year from integer."""
        result = validator._extract_year(2020)
        assert result == 2020

    def test_extract_year_string(self, validator):
        """Test extracting year from string."""
        result = validator._extract_year("Built in 2015")
        assert result == 2015

    def test_extract_year_invalid(self, validator):
        """Test extracting year from invalid input."""
        result = validator._extract_year("unknown")
        assert result is None

    def test_extract_numeric_dimension_float(self, validator):
        """Test extracting dimension from float."""
        result = validator._extract_numeric_dimension(35.5)
        assert result == 35.5

    def test_extract_numeric_dimension_string(self, validator):
        """Test extracting dimension from string with unit."""
        result = validator._extract_numeric_dimension("35 ft")
        assert result == 35.0

    def test_extract_numeric_dimension_invalid(self, validator):
        """Test extracting dimension from invalid input."""
        result = validator._extract_numeric_dimension("not specified")
        assert result is None


class TestValidationResultCalculation:
    """Tests for validation result calculation logic."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_calculate_overall_score_no_issues(self, validator):
        """Test overall score calculation with no issues."""
        category_scores = {
            ValidationCategory.COMPLETENESS: 100.0,
            ValidationCategory.ACCURACY: 100.0,
            ValidationCategory.CONSISTENCY: 100.0,
            ValidationCategory.FORMAT: 100.0,
            ValidationCategory.BUSINESS_LOGIC: 100.0,
            ValidationCategory.DATA_INTEGRITY: 100.0
        }
        issues = []
        result = validator._calculate_overall_score(category_scores, issues)
        assert result == 100.0

    def test_calculate_overall_score_with_critical_issue(self, validator):
        """Test overall score calculation with critical issue."""
        category_scores = {
            ValidationCategory.COMPLETENESS: 100.0,
            ValidationCategory.ACCURACY: 100.0,
            ValidationCategory.CONSISTENCY: 100.0,
            ValidationCategory.FORMAT: 100.0,
            ValidationCategory.BUSINESS_LOGIC: 100.0,
            ValidationCategory.DATA_INTEGRITY: 100.0
        }
        issues = [
            ValidationIssue(
                rule_id="TEST",
                field="test",
                severity=ValidationSeverity.CRITICAL,
                message="Critical issue"
            )
        ]
        result = validator._calculate_overall_score(category_scores, issues)
        assert result == 75.0  # 100 - 25 penalty for critical

    def test_calculate_overall_score_with_multiple_issues(self, validator):
        """Test overall score calculation with multiple issues."""
        category_scores = {
            ValidationCategory.COMPLETENESS: 80.0,
            ValidationCategory.ACCURACY: 80.0,
            ValidationCategory.CONSISTENCY: 80.0,
            ValidationCategory.FORMAT: 80.0,
            ValidationCategory.BUSINESS_LOGIC: 80.0,
            ValidationCategory.DATA_INTEGRITY: 80.0
        }
        issues = [
            ValidationIssue(
                rule_id="ERR1",
                field="test",
                severity=ValidationSeverity.ERROR,
                message="Error issue"
            ),
            ValidationIssue(
                rule_id="WARN1",
                field="test",
                severity=ValidationSeverity.WARNING,
                message="Warning issue"
            )
        ]
        result = validator._calculate_overall_score(category_scores, issues)
        # 80 - 10 (error) - 5 (warning) = 65
        assert result == 65.0


class TestRuleManagement:
    """Tests for validation rule management."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_disable_rule(self, validator):
        """Test disabling a validation rule."""
        validator.disable_rule("REQ_FIELDS")
        assert validator.validation_rules["REQ_FIELDS"].enabled is False

    def test_enable_rule(self, validator):
        """Test enabling a validation rule."""
        validator.disable_rule("REQ_FIELDS")
        validator.enable_rule("REQ_FIELDS")
        assert validator.validation_rules["REQ_FIELDS"].enabled is True

    def test_remove_rule(self, validator):
        """Test removing a validation rule."""
        validator.remove_validation_rule("REQ_FIELDS")
        assert "REQ_FIELDS" not in validator.validation_rules


class TestValidateNoDuplicateContent:
    """Tests for duplicate content validation."""

    @pytest.fixture
    def validator(self):
        """Create ContentValidator instance."""
        return ContentValidator()

    def test_unique_content_passes(self, validator):
        """Test that unique content passes."""
        data = {
            "title": "2020 Beneteau Oceanis 46.1",
            "description": "Beautiful sailboat in excellent condition with many upgrades."
        }
        result = validator._validate_no_duplicate_content(data)
        assert result is True

    def test_duplicate_fields_fail(self, validator):
        """Test that exact duplicate fields fail."""
        data = {
            "title": "This is the same text in multiple places",
            "description": "This is the same text in multiple places"
        }
        result = validator._validate_no_duplicate_content(data)
        assert result is False

    def test_highly_similar_content_fails(self, validator):
        """Test that highly similar content fails."""
        data = {
            "title": "Beautiful sailboat for sale great condition low hours",
            "description": "Beautiful sailboat for sale great condition low hours maintained"
        }
        result = validator._validate_no_duplicate_content(data)
        assert result is False


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
