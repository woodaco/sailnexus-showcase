"""Rule registration and schema initialization for ContentValidator."""

from datetime import datetime
from typing import Any, Dict, Optional

import structlog

logger = structlog.get_logger(__name__)
class RulesMixin:
    def _initialize_sailboat_schema(self) -> Dict[str, Any]:
        """Initialize sailboat data schema"""
        return {
            'required_fields': [
                'title', 'price', 'year', 'length_overall', 'source_url'  # Relaxed for boats
            ],
            'optional_fields': [
                'make', 'model', 'beam', 'draft', 'displacement', 'engine',
                'fuel_type', 'description', 'features', 'images', 'contact',
                'listing_date', 'boat_type', 'hull_material', 'condition'
            ],
            'field_types': {
                'title': str,
                'price': (int, float, str),
                'year': int,
                'length': (int, float, str),
                'beam': (int, float, str),
                'draft': (int, float, str),
                'displacement': (int, float, str),
                'location': str,
                'url': str,
                'make': str,
                'model': str,
                'description': str,
                'images': list,
                'features': list,
                'contact': dict,
                'listing_date': (str, datetime),
                'boat_type': str,
                'hull_material': str,
                'condition': str,
                'engine': str,
                'fuel_type': str
            },
            'value_constraints': {
                'year': {'min': 1900, 'max': datetime.now().year + 2},
                'price': {'min': 0, 'max': 50000000},
                'length': {'min': 10, 'max': 500},
                'beam': {'min': 3, 'max': 100},
                'draft': {'min': 0.5, 'max': 50}
            }
        }

    def _initialize_core_rules(self):
        """Initialize core validation rules"""
        # Local import to avoid module-import cycle (orchestrator defines ValidationRule etc.)
        from quality.content_validator import (
            ValidationRule,
            ValidationCategory,
            ValidationSeverity,
        )

        # ERROR PAGE DETECTION - Must be first! Fail fast on blocked/error pages
        self.add_validation_rule(ValidationRule(
            rule_id="ERROR_PAGE_DETECTION",
            name="Error/Blocked Page Detection",
            description="Detect blocked, geo-restricted, or error pages before processing",
            category=ValidationCategory.DATA_INTEGRITY,
            severity=ValidationSeverity.CRITICAL,
            validator_func=self._validate_not_error_page,
            error_message="Content appears to be an error page, blocked page, or access denied response"
        ))

        # Completeness rules
        self.add_validation_rule(ValidationRule(
            rule_id="REQ_FIELDS",
            name="Required Fields Present",
            description="Check that all required fields are present",
            category=ValidationCategory.COMPLETENESS,
            severity=ValidationSeverity.CRITICAL,
            validator_func=self._validate_required_fields,
            error_message="Missing required fields: {missing_fields}"
        ))

        self.add_validation_rule(ValidationRule(
            rule_id="TITLE_QUALITY",
            name="Title Quality",
            description="Validate title completeness and quality",
            category=ValidationCategory.COMPLETENESS,
            severity=ValidationSeverity.ERROR,
            validator_func=self._validate_title_quality,
            error_message="Title quality issues detected",
            required_fields=['title']
        ))

        # Price validation rules
        self.add_validation_rule(ValidationRule(
            rule_id="PRICE_FORMAT",
            name="Price Format",
            description="Validate price format and range",
            category=ValidationCategory.FORMAT,
            severity=ValidationSeverity.ERROR,
            validator_func=self._validate_price_format,
            error_message="Invalid price format or range",
            required_fields=['price']
        ))

        self.add_validation_rule(ValidationRule(
            rule_id="PRICE_REASONABLENESS",
            name="Price Reasonableness",
            description="Check if price is reasonable for boat specifications",
            category=ValidationCategory.BUSINESS_LOGIC,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_price_reasonableness,
            error_message="Price appears unreasonable for boat specifications",
            required_fields=['price', 'year', 'length']
        ))

        # Year validation
        self.add_validation_rule(ValidationRule(
            rule_id="YEAR_RANGE",
            name="Year Range",
            description="Validate year is within reasonable range",
            category=ValidationCategory.ACCURACY,
            severity=ValidationSeverity.ERROR,
            validator_func=self._validate_year_range,
            error_message="Year is outside acceptable range",
            required_fields=['year']
        ))

        # Dimensions validation
        self.add_validation_rule(ValidationRule(
            rule_id="DIMENSIONS_CONSISTENCY",
            name="Dimensions Consistency",
            description="Check dimensional consistency (beam < length, etc.)",
            category=ValidationCategory.CONSISTENCY,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_dimensions_consistency,
            error_message="Dimensional inconsistencies detected",
            required_fields=['length']
        ))

        # Location validation
        self.add_validation_rule(ValidationRule(
            rule_id="LOCATION_FORMAT",
            name="Location Format",
            description="Validate location format and completeness",
            category=ValidationCategory.FORMAT,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_location_format,
            error_message="Invalid location format",
            required_fields=['location']
        ))

        # URL validation
        self.add_validation_rule(ValidationRule(
            rule_id="URL_VALID",
            name="Valid URL",
            description="Ensure URL is valid and accessible",
            category=ValidationCategory.FORMAT,
            severity=ValidationSeverity.ERROR,
            validator_func=self._validate_url_format,
            error_message="Invalid URL format",
            required_fields=['url']
        ))

        # Data integrity rules
        self.add_validation_rule(ValidationRule(
            rule_id="NO_PLACEHOLDER_DATA",
            name="No Placeholder Data",
            description="Check for placeholder or template data",
            category=ValidationCategory.DATA_INTEGRITY,
            severity=ValidationSeverity.ERROR,
            validator_func=self._validate_no_placeholders,
            error_message="Placeholder data detected"
        ))

        self.add_validation_rule(ValidationRule(
            rule_id="DUPLICATE_CONTENT",
            name="No Duplicate Content",
            description="Check for duplicate or repeated content within fields",
            category=ValidationCategory.DATA_INTEGRITY,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_no_duplicate_content,
            error_message="Duplicate content detected"
        ))

        # Advanced business logic rules
        self.add_validation_rule(ValidationRule(
            rule_id="BOAT_SPECIFICATIONS_LOGIC",
            name="Boat Specifications Logic",
            description="Validate boat-specific specifications and relationships",
            category=ValidationCategory.BUSINESS_LOGIC,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_boat_specifications_logic,
            error_message="Boat specifications logic validation failed"
        ))

        self.add_validation_rule(ValidationRule(
            rule_id="MARKET_REASONABLENESS",
            name="Market Reasonableness",
            description="Check if pricing and specifications align with market norms",
            category=ValidationCategory.BUSINESS_LOGIC,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_market_reasonableness,
            error_message="Market reasonableness validation failed"
        ))

        self.add_validation_rule(ValidationRule(
            rule_id="CONTENT_QUALITY_SCORE",
            name="Content Quality Score",
            description="Evaluate overall content quality using ML metrics",
            category=ValidationCategory.ACCURACY,
            severity=ValidationSeverity.INFO,
            validator_func=self._validate_content_quality_score,
            error_message="Content quality below threshold"
        ))

        self.add_validation_rule(ValidationRule(
            rule_id="DATA_FRESHNESS",
            name="Data Freshness",
            description="Check if data is recent and relevant",
            category=ValidationCategory.ACCURACY,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_data_freshness,
            error_message="Data may be stale or outdated",
            required_fields=['listing_date']
        ))

        self.add_validation_rule(ValidationRule(
            rule_id="CONTACT_COMPLETENESS",
            name="Contact Information Completeness",
            description="Ensure adequate contact information is provided",
            category=ValidationCategory.COMPLETENESS,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_contact_completeness,
            error_message="Insufficient contact information"
        ))

        self.add_validation_rule(ValidationRule(
            rule_id="IMAGE_QUALITY_CHECK",
            name="Image Quality Check",
            description="Validate image availability and quality indicators",
            category=ValidationCategory.COMPLETENESS,
            severity=ValidationSeverity.WARNING,
            validator_func=self._validate_image_quality,
            error_message="Image quality issues detected"
        ))

    def add_validation_rule(self, rule):
        """Add custom validation rule"""
        self.validation_rules[rule.rule_id] = rule
        logger.debug(f"Added validation rule: {rule.rule_id}")

    def remove_validation_rule(self, rule_id: str):
        """Remove validation rule"""
        if rule_id in self.validation_rules:
            del self.validation_rules[rule_id]
            logger.debug(f"Removed validation rule: {rule_id}")

    def disable_rule(self, rule_id: str):
        """Disable validation rule"""
        if rule_id in self.validation_rules:
            self.validation_rules[rule_id].enabled = False

    def enable_rule(self, rule_id: str):
        """Enable validation rule"""
        if rule_id in self.validation_rules:
            self.validation_rules[rule_id].enabled = True

    def _generate_suggestion(self, rule, data: Dict[str, Any], field: Optional[str]) -> Optional[str]:
        """Generate helpful suggestion for fixing validation issue"""
        suggestions = {
            "ERROR_PAGE_DETECTION": "Content appears to be an error/blocked page. Check if the source is blocking your IP or requires authentication. Consider using FlareSolverr or residential proxies.",
            "TITLE_QUALITY": "Ensure title includes boat make, model, year, and length",
            "PRICE_FORMAT": "Format price as a number (e.g., 45000 or '$45,000')",
            "PRICE_REASONABLENESS": "Verify price matches boat specifications and market value",
            "YEAR_RANGE": f"Year should be between 1900 and {datetime.now().year + 2}",
            "LOCATION_FORMAT": "Include city and state/country (e.g., 'Miami, FL' or 'Newport, RI')",
            "URL_VALID": "Ensure URL starts with http:// or https:// and is accessible",
            "NO_PLACEHOLDER_DATA": "Remove placeholder text like 'TBD', 'N/A', 'Coming Soon'",
            "DUPLICATE_CONTENT": "Remove repeated or duplicate information from fields"
        }

        return suggestions.get(rule.rule_id)
