"""
Tests for the Learned Rules Service module.

These tests verify the learned rules service functionality including:
- Rule fetching from ASP.NET backend
- Caching functionality
- Rule application to content
- Rule prioritization
- Edge cases: no rules, expired cache, conflicting rules
"""

import pytest
import asyncio
import sys
import os
from unittest.mock import Mock, AsyncMock, patch
from datetime import datetime, timedelta, timezone

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.learned_rules_service import (
    AvoidSelectorRule,
    ValidationRule,
    ParsingRule,
    FallbackRule,
    DomainRules,
    LearnedRulesService,
    get_learned_rules_service,
    preload_rules_for_domain,
)


# AvoidSelectorRule Tests

class TestAvoidSelectorRule:
    """Tests for AvoidSelectorRule dataclass."""

    def test_creation(self):
        """Test creating an avoid selector rule."""
        rule = AvoidSelectorRule(
            field_name="Price",
            selector="//div[@class='price']",
            reason="Extracts wrong currency",
            confidence=0.85
        )

        assert rule.field_name == "Price"
        assert rule.selector == "//div[@class='price']"
        assert rule.reason == "Extracts wrong currency"
        assert rule.confidence == 0.85

    def test_all_fields_required(self):
        """Test that all fields are required."""
        rule = AvoidSelectorRule(
            field_name="Year",
            selector=".year-field",
            reason="Extracts manufacturing year instead of model year",
            confidence=0.92
        )

        assert rule.field_name == "Year"
        assert rule.confidence == 0.92


# ValidationRule Tests

class TestValidationRule:
    """Tests for ValidationRule dataclass."""

    def test_creation(self):
        """Test creating a validation rule."""
        config = {"min_value": 1000, "max_value": 1000000}
        rule = ValidationRule(
            field_name="Price",
            config=config,
            reason="Price often extracted incorrectly"
        )

        assert rule.field_name == "Price"
        assert rule.config == config
        assert rule.reason == "Price often extracted incorrectly"

    def test_empty_config(self):
        """Test validation rule with empty config."""
        rule = ValidationRule(
            field_name="Year",
            config={},
            reason="Year needs validation"
        )

        assert rule.config == {}


# ParsingRule Tests

class TestParsingRule:
    """Tests for ParsingRule dataclass."""

    def test_creation_parsing_adjustment(self):
        """Test creating a parsing adjustment rule."""
        rule = ParsingRule(
            field_name="Price",
            rule_type="PARSING_ADJUSTMENT",
            config={"strip_currency": True, "parse_as_number": True},
            reason="Price format varies widely"
        )

        assert rule.field_name == "Price"
        assert rule.rule_type == "PARSING_ADJUSTMENT"
        assert rule.config["strip_currency"] is True

    def test_creation_currency_check(self):
        """Test creating a currency check rule."""
        rule = ParsingRule(
            field_name="Price",
            rule_type="CURRENCY_CHECK",
            config={"expected_currency": "USD"},
            reason="Some listings show EUR prices"
        )

        assert rule.rule_type == "CURRENCY_CHECK"
        assert rule.config["expected_currency"] == "USD"


# FallbackRule Tests

class TestFallbackRule:
    """Tests for FallbackRule dataclass."""

    def test_creation(self):
        """Test creating a fallback rule."""
        rule = FallbackRule(
            field_name="Description",
            config={"alternative_selectors": [".desc", ".boat-description", "#description"]},
            reason="Primary selector often fails"
        )

        assert rule.field_name == "Description"
        assert len(rule.config["alternative_selectors"]) == 3


# DomainRules Tests

class TestDomainRules:
    """Tests for DomainRules dataclass."""

    def test_creation_empty(self):
        """Test creating empty domain rules."""
        rules = DomainRules(domain="yachtworld.com", rules_count=0)

        assert rules.domain == "yachtworld.com"
        assert rules.rules_count == 0
        assert rules.avoid_selectors == []
        assert rules.validation_rules == []
        assert rules.parsing_rules == []
        assert rules.fallback_rules == []

    def test_creation_with_rules(self):
        """Test creating domain rules with all rule types."""
        avoid = [AvoidSelectorRule("Price", ".bad-price", "Wrong", 0.9)]
        validation = [ValidationRule("Year", {}, "Check year")]
        parsing = [ParsingRule("Price", "CURRENCY_CHECK", {}, "Check currency")]
        fallback = [FallbackRule("Description", {}, "Use fallback")]

        rules = DomainRules(
            domain="boats.com",
            rules_count=4,
            avoid_selectors=avoid,
            validation_rules=validation,
            parsing_rules=parsing,
            fallback_rules=fallback
        )

        assert rules.rules_count == 4
        assert len(rules.avoid_selectors) == 1
        assert len(rules.validation_rules) == 1
        assert len(rules.parsing_rules) == 1
        assert len(rules.fallback_rules) == 1

    def test_is_stale_fresh(self):
        """Test that freshly fetched rules are not stale."""
        rules = DomainRules(
            domain="yachtworld.com",
            rules_count=0,
            fetched_at=datetime.now(timezone.utc)
        )

        assert rules.is_stale(max_age_minutes=30) is False

    def test_is_stale_expired(self):
        """Test that old rules are considered stale."""
        rules = DomainRules(
            domain="yachtworld.com",
            rules_count=0,
            fetched_at=datetime.now(timezone.utc) - timedelta(minutes=60)
        )

        assert rules.is_stale(max_age_minutes=30) is True

    def test_is_stale_custom_max_age(self):
        """Test is_stale with custom max age."""
        rules = DomainRules(
            domain="yachtworld.com",
            rules_count=0,
            fetched_at=datetime.now(timezone.utc) - timedelta(minutes=10)
        )

        assert rules.is_stale(max_age_minutes=5) is True
        assert rules.is_stale(max_age_minutes=15) is False

    def test_is_stale_no_fetched_at(self):
        """Test that rules with None fetched_at are considered stale."""
        rules = DomainRules(
            domain="yachtworld.com",
            rules_count=0,
            fetched_at=None
        )

        assert rules.is_stale(max_age_minutes=30) is True


# LearnedRulesService Tests

class TestLearnedRulesService:
    """Tests for LearnedRulesService class."""

    @pytest.fixture
    def service(self):
        """Create a LearnedRulesService instance."""
        return LearnedRulesService()

    def test_initialization(self, service):
        """Test service initializes correctly."""
        assert service._cache == {}
        assert service._cache_max_age_minutes == 30

    def test_normalize_domain(self, service):
        """Test domain normalization."""
        assert service._normalize_domain("yachtworld.com") == "yachtworld.com"
        assert service._normalize_domain("YACHTWORLD.COM") == "yachtworld.com"
        assert service._normalize_domain("www.yachtworld.com") == "yachtworld.com"
        assert service._normalize_domain("  www.YACHTWORLD.com  ") == "yachtworld.com"

    def test_clear_cache_all(self, service):
        """Test clearing entire cache."""
        service._cache["domain1.com"] = DomainRules(domain="domain1.com", rules_count=1)
        service._cache["domain2.com"] = DomainRules(domain="domain2.com", rules_count=2)

        service.clear_cache()

        assert service._cache == {}

    def test_clear_cache_specific_domain(self, service):
        """Test clearing cache for specific domain."""
        service._cache["domain1.com"] = DomainRules(domain="domain1.com", rules_count=1)
        service._cache["domain2.com"] = DomainRules(domain="domain2.com", rules_count=2)

        service.clear_cache("domain1.com")

        assert "domain1.com" not in service._cache
        assert "domain2.com" in service._cache

    def test_clear_cache_nonexistent_domain(self, service):
        """Test clearing cache for nonexistent domain does not raise."""
        service._cache["domain1.com"] = DomainRules(domain="domain1.com", rules_count=1)

        # Should not raise
        service.clear_cache("nonexistent.com")

        assert "domain1.com" in service._cache


# Rule Checking Methods Tests

class TestRuleCheckingMethods:
    """Tests for rule checking methods."""

    @pytest.fixture
    def service_with_rules(self):
        """Create a service with pre-populated rules."""
        service = LearnedRulesService()

        avoid_selectors = [
            AvoidSelectorRule("Price", "//div[@class='bad-price']", "Wrong value", 0.9),
            AvoidSelectorRule("Price", ".secondary-price", "Shows deposit", 0.85),
            AvoidSelectorRule("Year", ".manufactured-year", "Wrong year type", 0.88),
        ]

        validation_rules = [
            ValidationRule("Price", {"min": 1000, "max": 10000000}, "Needs validation"),
            ValidationRule("Year", {"min": 1900, "max": 2025}, "Year range check"),
        ]

        parsing_rules = [
            ParsingRule("Price", "CURRENCY_CHECK", {"expected": "USD"}, "Check currency"),
            ParsingRule("Length", "PARSING_ADJUSTMENT", {"unit": "feet"}, "Convert units"),
        ]

        fallback_rules = [
            FallbackRule("Description", {"selectors": [".alt-desc"]}, "Use fallback"),
        ]

        rules = DomainRules(
            domain="yachtworld.com",
            rules_count=8,
            avoid_selectors=avoid_selectors,
            validation_rules=validation_rules,
            parsing_rules=parsing_rules,
            fallback_rules=fallback_rules,
            fetched_at=datetime.now(timezone.utc)
        )

        service._cache["yachtworld.com"] = rules
        return service

    def test_should_avoid_selector_exact_match(self, service_with_rules):
        """Test should_avoid_selector with exact match."""
        result = service_with_rules.should_avoid_selector(
            "yachtworld.com",
            "Price",
            "//div[@class='bad-price']"
        )
        assert result is True

    def test_should_avoid_selector_substring_match(self, service_with_rules):
        """Test should_avoid_selector with substring match."""
        result = service_with_rules.should_avoid_selector(
            "yachtworld.com",
            "Price",
            ".secondary-price span"
        )
        assert result is True

    def test_should_avoid_selector_no_match(self, service_with_rules):
        """Test should_avoid_selector with no match."""
        result = service_with_rules.should_avoid_selector(
            "yachtworld.com",
            "Price",
            ".good-price"
        )
        assert result is False

    def test_should_avoid_selector_case_insensitive_field(self, service_with_rules):
        """Test should_avoid_selector is case insensitive for field names."""
        result = service_with_rules.should_avoid_selector(
            "yachtworld.com",
            "price",  # lowercase
            "//div[@class='bad-price']"
        )
        assert result is True

    def test_should_avoid_selector_unknown_domain(self, service_with_rules):
        """Test should_avoid_selector returns False for unknown domain."""
        result = service_with_rules.should_avoid_selector(
            "unknown.com",
            "Price",
            "//div[@class='bad-price']"
        )
        assert result is False

    def test_get_avoid_selectors_for_field(self, service_with_rules):
        """Test getting all avoid selectors for a field."""
        selectors = service_with_rules.get_avoid_selectors_for_field(
            "yachtworld.com",
            "Price"
        )

        assert len(selectors) == 2
        assert "//div[@class='bad-price']" in selectors
        assert ".secondary-price" in selectors

    def test_get_avoid_selectors_for_field_empty(self, service_with_rules):
        """Test getting avoid selectors for field with none."""
        selectors = service_with_rules.get_avoid_selectors_for_field(
            "yachtworld.com",
            "Description"
        )

        assert selectors == []

    def test_requires_validation_true(self, service_with_rules):
        """Test requires_validation returns True for validated field."""
        result = service_with_rules.requires_validation("yachtworld.com", "Price")
        assert result is True

    def test_requires_validation_false(self, service_with_rules):
        """Test requires_validation returns False for non-validated field."""
        result = service_with_rules.requires_validation("yachtworld.com", "Description")
        assert result is False

    def test_requires_validation_unknown_domain(self, service_with_rules):
        """Test requires_validation returns False for unknown domain."""
        result = service_with_rules.requires_validation("unknown.com", "Price")
        assert result is False

    def test_get_validation_config(self, service_with_rules):
        """Test getting validation config for a field."""
        config = service_with_rules.get_validation_config("yachtworld.com", "Price")

        assert config is not None
        assert config["min"] == 1000
        assert config["max"] == 10000000

    def test_get_validation_config_none(self, service_with_rules):
        """Test get_validation_config returns None for unvalidated field."""
        config = service_with_rules.get_validation_config("yachtworld.com", "Description")
        assert config is None

    def test_needs_currency_check_true(self, service_with_rules):
        """Test needs_currency_check returns True when needed."""
        result = service_with_rules.needs_currency_check("yachtworld.com", "Price")
        assert result is True

    def test_needs_currency_check_false(self, service_with_rules):
        """Test needs_currency_check returns False when not needed."""
        result = service_with_rules.needs_currency_check("yachtworld.com", "Year")
        assert result is False

    def test_needs_custom_parser_true(self, service_with_rules):
        """Test needs_custom_parser returns True when needed."""
        result = service_with_rules.needs_custom_parser("yachtworld.com", "Length")
        assert result is True

    def test_needs_custom_parser_false(self, service_with_rules):
        """Test needs_custom_parser returns False when not needed."""
        result = service_with_rules.needs_custom_parser("yachtworld.com", "Price")
        assert result is False

    def test_get_parsing_config(self, service_with_rules):
        """Test getting parsing config for a field."""
        config = service_with_rules.get_parsing_config("yachtworld.com", "Length")

        assert config is not None
        assert config["unit"] == "feet"

    def test_needs_fallback_true(self, service_with_rules):
        """Test needs_fallback returns True when needed."""
        result = service_with_rules.needs_fallback("yachtworld.com", "Description")
        assert result is True

    def test_needs_fallback_false(self, service_with_rules):
        """Test needs_fallback returns False when not needed."""
        result = service_with_rules.needs_fallback("yachtworld.com", "Price")
        assert result is False

    def test_get_fields_requiring_validation(self, service_with_rules):
        """Test getting all fields requiring validation."""
        fields = service_with_rules.get_fields_requiring_validation("yachtworld.com")

        assert "Price" in fields
        assert "Year" in fields
        assert len(fields) == 2

    def test_get_problematic_fields(self, service_with_rules):
        """Test getting summary of problematic fields."""
        problems = service_with_rules.get_problematic_fields("yachtworld.com")

        assert "Price" in problems
        assert "Year" in problems
        assert "Description" in problems
        assert "Length" in problems

        # Price should have multiple issues
        assert any("avoid_selector" in issue for issue in problems["Price"])
        assert any("requires_validation" in issue for issue in problems["Price"])
        assert any("parsing_issue" in issue for issue in problems["Price"])

    def test_get_problematic_fields_unknown_domain(self, service_with_rules):
        """Test get_problematic_fields returns empty dict for unknown domain."""
        problems = service_with_rules.get_problematic_fields("unknown.com")
        assert problems == {}


# Async Fetching Tests

class TestAsyncFetching:
    """Tests for async rule fetching functionality."""

    @pytest.fixture
    def service(self):
        """Create a LearnedRulesService instance."""
        return LearnedRulesService()

    @pytest.mark.asyncio
    async def test_get_rules_for_domain_from_cache(self, service):
        """Test getting rules from cache."""
        # Pre-populate cache
        cached_rules = DomainRules(
            domain="yachtworld.com",
            rules_count=5,
            fetched_at=datetime.now(timezone.utc)
        )
        service._cache["yachtworld.com"] = cached_rules

        rules = await service.get_rules_for_domain("yachtworld.com")

        assert rules == cached_rules
        assert rules.rules_count == 5

    @pytest.mark.asyncio
    async def test_get_rules_for_domain_normalizes_input(self, service):
        """Test that domain is normalized when getting rules."""
        cached_rules = DomainRules(
            domain="yachtworld.com",
            rules_count=3,
            fetched_at=datetime.now(timezone.utc)
        )
        service._cache["yachtworld.com"] = cached_rules

        # Use www prefix and uppercase
        rules = await service.get_rules_for_domain("www.YACHTWORLD.COM")

        assert rules == cached_rules

    @pytest.mark.asyncio
    async def test_get_rules_for_domain_force_refresh(self, service, mock_aspnet_client):
        """Test force refresh bypasses cache."""
        cached_rules = DomainRules(
            domain="yachtworld.com",
            rules_count=5,
            fetched_at=datetime.now(timezone.utc)
        )
        service._cache["yachtworld.com"] = cached_rules

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "domain": "yachtworld.com",
            "rulesCount": 10,
            "avoidSelectors": [],
            "validationRules": [],
            "parsingRules": [],
            "fallbackRules": []
        }

        mock_http_client = AsyncMock()
        mock_http_client.get = AsyncMock(return_value=mock_response)

        mock_aspnet = AsyncMock()
        mock_aspnet._get_client = AsyncMock(return_value=mock_http_client)
        mock_aspnet.aspnet_base_url = "http://localhost:5000"

        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet):
            rules = await service.get_rules_for_domain("yachtworld.com", force_refresh=True)

        assert rules.rules_count == 10

    @pytest.mark.asyncio
    async def test_get_rules_for_domain_stale_cache_refetches(self, service, mock_aspnet_client):
        """Test that stale cache triggers refetch."""
        stale_rules = DomainRules(
            domain="yachtworld.com",
            rules_count=5,
            fetched_at=datetime.now(timezone.utc) - timedelta(hours=1)
        )
        service._cache["yachtworld.com"] = stale_rules

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "domain": "yachtworld.com",
            "rulesCount": 15,
            "avoidSelectors": [],
            "validationRules": [],
            "parsingRules": [],
            "fallbackRules": []
        }

        mock_http_client = AsyncMock()
        mock_http_client.get = AsyncMock(return_value=mock_response)

        mock_aspnet = AsyncMock()
        mock_aspnet._get_client = AsyncMock(return_value=mock_http_client)
        mock_aspnet.aspnet_base_url = "http://localhost:5000"

        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet):
            rules = await service.get_rules_for_domain("yachtworld.com")

        assert rules.rules_count == 15

    @pytest.mark.asyncio
    async def test_get_rules_for_domain_fetch_error_returns_empty(self, service):
        """Test that fetch errors return empty rules."""
        mock_aspnet = AsyncMock()
        mock_aspnet._get_client = AsyncMock(side_effect=Exception("Connection failed"))
        mock_aspnet.aspnet_base_url = "http://localhost:5000"

        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet):
            rules = await service.get_rules_for_domain("yachtworld.com")

        assert rules.domain == "yachtworld.com"
        assert rules.rules_count == 0

    @pytest.mark.asyncio
    async def test_get_rules_for_domain_unauthorized(self, service):
        """Test handling 401 unauthorized response."""
        mock_response = Mock()
        mock_response.status_code = 401

        mock_http_client = AsyncMock()
        mock_http_client.get = AsyncMock(return_value=mock_response)

        mock_aspnet = AsyncMock()
        mock_aspnet._get_client = AsyncMock(return_value=mock_http_client)
        mock_aspnet.aspnet_base_url = "http://localhost:5000"

        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet):
            rules = await service.get_rules_for_domain("yachtworld.com")

        assert rules.rules_count == 0

    @pytest.mark.asyncio
    async def test_get_rules_for_domain_server_error(self, service):
        """Test handling 500 server error response."""
        mock_response = Mock()
        mock_response.status_code = 500
        mock_response.text = "Internal Server Error"

        mock_http_client = AsyncMock()
        mock_http_client.get = AsyncMock(return_value=mock_response)

        mock_aspnet = AsyncMock()
        mock_aspnet._get_client = AsyncMock(return_value=mock_http_client)
        mock_aspnet.aspnet_base_url = "http://localhost:5000"

        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet):
            rules = await service.get_rules_for_domain("yachtworld.com")

        assert rules.rules_count == 0


# Parse Rules Response Tests

class TestParseRulesResponse:
    """Tests for parsing API response into DomainRules."""

    @pytest.fixture
    def service(self):
        """Create a LearnedRulesService instance."""
        return LearnedRulesService()

    def test_parse_empty_response(self, service):
        """Test parsing empty response."""
        data = {
            "domain": "test.com",
            "rulesCount": 0
        }

        rules = service._parse_rules_response(data)

        assert rules.domain == "test.com"
        assert rules.rules_count == 0
        assert rules.avoid_selectors == []

    def test_parse_full_response(self, service):
        """Test parsing response with all rule types."""
        data = {
            "domain": "yachtworld.com",
            "rulesCount": 5,
            "avoidSelectors": [
                {
                    "fieldName": "Price",
                    "selector": ".bad-selector",
                    "reason": "Wrong value",
                    "confidence": 0.9
                }
            ],
            "validationRules": [
                {
                    "fieldName": "Year",
                    "configJson": '{"min": 1900, "max": 2025}',
                    "reason": "Year validation"
                }
            ],
            "parsingRules": [
                {
                    "fieldName": "Price",
                    "ruleType": "CURRENCY_CHECK",
                    "configJson": '{"expected": "USD"}',
                    "reason": "Currency check"
                }
            ],
            "fallbackRules": [
                {
                    "fieldName": "Description",
                    "configJson": '{"selectors": [".alt"]}',
                    "reason": "Use fallback"
                }
            ],
            "lastUpdated": "2024-01-15T10:30:00Z"
        }

        rules = service._parse_rules_response(data)

        assert rules.domain == "yachtworld.com"
        assert rules.rules_count == 5
        assert len(rules.avoid_selectors) == 1
        assert len(rules.validation_rules) == 1
        assert len(rules.parsing_rules) == 1
        assert len(rules.fallback_rules) == 1
        assert rules.last_updated is not None

    def test_parse_response_with_null_config_json(self, service):
        """Test parsing response with null configJson."""
        data = {
            "domain": "test.com",
            "rulesCount": 1,
            "validationRules": [
                {
                    "fieldName": "Price",
                    "configJson": None,
                    "reason": "Needs validation"
                }
            ]
        }

        rules = service._parse_rules_response(data)

        assert len(rules.validation_rules) == 1
        assert rules.validation_rules[0].config == {}

    def test_parse_response_with_empty_config_json(self, service):
        """Test parsing response with empty configJson string."""
        data = {
            "domain": "test.com",
            "rulesCount": 1,
            "parsingRules": [
                {
                    "fieldName": "Price",
                    "ruleType": "PARSING_ADJUSTMENT",
                    "configJson": "",
                    "reason": "Needs parsing"
                }
            ]
        }

        rules = service._parse_rules_response(data)

        assert len(rules.parsing_rules) == 1
        assert rules.parsing_rules[0].config == {}

    def test_parse_response_with_invalid_date(self, service):
        """Test parsing response with invalid date."""
        data = {
            "domain": "test.com",
            "rulesCount": 0,
            "lastUpdated": "invalid-date"
        }

        rules = service._parse_rules_response(data)

        assert rules.last_updated is None

    def test_parse_response_missing_fields(self, service):
        """Test parsing response with missing optional fields."""
        data = {
            "domain": "test.com",
            "rulesCount": 1,
            "avoidSelectors": [
                {
                    "fieldName": "Price",
                    # Missing selector, reason, confidence
                }
            ]
        }

        rules = service._parse_rules_response(data)

        assert len(rules.avoid_selectors) == 1
        assert rules.avoid_selectors[0].selector == ""
        assert rules.avoid_selectors[0].reason == ""
        assert rules.avoid_selectors[0].confidence == 0.0


# Singleton and Global Functions Tests

class TestSingletonAndGlobalFunctions:
    """Tests for singleton pattern and global functions."""

    def test_get_learned_rules_service_returns_instance(self):
        """Test that get_learned_rules_service returns instance."""
        import extraction.learned_rules_service as service_module
        service_module._learned_rules_service = None

        service = get_learned_rules_service()

        assert service is not None
        assert isinstance(service, LearnedRulesService)

    def test_get_learned_rules_service_returns_same_instance(self):
        """Test that get_learned_rules_service returns same instance."""
        import extraction.learned_rules_service as service_module
        service_module._learned_rules_service = None

        service1 = get_learned_rules_service()
        service2 = get_learned_rules_service()

        assert service1 is service2

    @pytest.mark.asyncio
    async def test_preload_rules_for_domain(self):
        """Test preload_rules_for_domain function."""
        import extraction.learned_rules_service as service_module
        service_module._learned_rules_service = None

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "domain": "yachtworld.com",
            "rulesCount": 3,
            "avoidSelectors": [],
            "validationRules": [],
            "parsingRules": [],
            "fallbackRules": []
        }

        mock_http_client = AsyncMock()
        mock_http_client.get = AsyncMock(return_value=mock_response)

        mock_aspnet = AsyncMock()
        mock_aspnet._get_client = AsyncMock(return_value=mock_http_client)
        mock_aspnet.aspnet_base_url = "http://localhost:5000"

        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet):
            await preload_rules_for_domain("yachtworld.com")

        service = get_learned_rules_service()
        assert "yachtworld.com" in service._cache


# Edge Cases and Integration Tests

class TestEdgeCases:
    """Tests for edge cases and special scenarios."""

    @pytest.fixture
    def service(self):
        """Create a LearnedRulesService instance."""
        return LearnedRulesService()

    def test_empty_domain_string(self, service):
        """Test handling empty domain string."""
        result = service._normalize_domain("")
        assert result == ""

    def test_domain_with_only_www(self, service):
        """Test handling domain that is just 'www.'."""
        result = service._normalize_domain("www.")
        assert result == ""

    def test_should_avoid_selector_empty_cache(self, service):
        """Test should_avoid_selector with empty cache."""
        result = service.should_avoid_selector("any.com", "Price", ".selector")
        assert result is False

    def test_requires_validation_empty_cache(self, service):
        """Test requires_validation with empty cache."""
        result = service.requires_validation("any.com", "Price")
        assert result is False

    def test_needs_currency_check_empty_cache(self, service):
        """Test needs_currency_check with empty cache."""
        result = service.needs_currency_check("any.com", "Price")
        assert result is False

    def test_needs_custom_parser_empty_cache(self, service):
        """Test needs_custom_parser with empty cache."""
        result = service.needs_custom_parser("any.com", "Length")
        assert result is False

    def test_needs_fallback_empty_cache(self, service):
        """Test needs_fallback with empty cache."""
        result = service.needs_fallback("any.com", "Description")
        assert result is False

    def test_get_parsing_config_empty_cache(self, service):
        """Test get_parsing_config with empty cache."""
        result = service.get_parsing_config("any.com", "Price")
        assert result is None

    def test_get_fields_requiring_validation_empty_cache(self, service):
        """Test get_fields_requiring_validation with empty cache."""
        result = service.get_fields_requiring_validation("any.com")
        assert result == set()

    @pytest.mark.asyncio
    async def test_concurrent_rule_fetching(self, service):
        """Test concurrent fetching for same domain."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "domain": "test.com",
            "rulesCount": 1,
            "avoidSelectors": [],
            "validationRules": [],
            "parsingRules": [],
            "fallbackRules": []
        }

        mock_http_client = AsyncMock()
        mock_http_client.get = AsyncMock(return_value=mock_response)

        mock_aspnet = AsyncMock()
        mock_aspnet._get_client = AsyncMock(return_value=mock_http_client)
        mock_aspnet.aspnet_base_url = "http://localhost:5000"

        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet):
            # Fetch concurrently
            tasks = [
                service.get_rules_for_domain("test.com"),
                service.get_rules_for_domain("test.com"),
                service.get_rules_for_domain("test.com")
            ]
            results = await asyncio.gather(*tasks)

        # All should succeed
        assert all(r.domain == "test.com" for r in results)


class TestRulePrioritization:
    """Tests for rule prioritization scenarios."""

    @pytest.fixture
    def service_with_multiple_rules(self):
        """Create service with multiple rules for same field."""
        service = LearnedRulesService()

        avoid_selectors = [
            AvoidSelectorRule("Price", ".price-1", "First rule", 0.7),
            AvoidSelectorRule("Price", ".price-2", "Second rule", 0.9),
            AvoidSelectorRule("Price", ".price-3", "Third rule", 0.8),
        ]

        rules = DomainRules(
            domain="test.com",
            rules_count=3,
            avoid_selectors=avoid_selectors,
            fetched_at=datetime.now(timezone.utc)
        )

        service._cache["test.com"] = rules
        return service

    def test_get_all_avoid_selectors_for_field(self, service_with_multiple_rules):
        """Test getting all selectors regardless of confidence."""
        selectors = service_with_multiple_rules.get_avoid_selectors_for_field("test.com", "Price")

        assert len(selectors) == 3
        assert ".price-1" in selectors
        assert ".price-2" in selectors
        assert ".price-3" in selectors

    def test_should_avoid_any_matching_selector(self, service_with_multiple_rules):
        """Test that any matching selector returns True."""
        assert service_with_multiple_rules.should_avoid_selector("test.com", "Price", ".price-1")
        assert service_with_multiple_rules.should_avoid_selector("test.com", "Price", ".price-2")
        assert service_with_multiple_rules.should_avoid_selector("test.com", "Price", ".price-3")


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
