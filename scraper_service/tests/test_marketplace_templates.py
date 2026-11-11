"""
Tests for marketplace site templates.

These tests verify the configuration and functionality of marketplace-specific
site templates including:
- SailboatData
- YachtWorld
- BoatTrader
- SailboatListings
- Boats.com

Key areas tested:
1. Selector validation for each template
2. Field mapping correctness
3. Page type detection
4. URL pattern matching
5. Edge cases: missing selectors, invalid configurations
"""

import pytest
import sys
import os
import re

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from templates.site_templates import (
    SiteTemplate,
    PageType,
    PaginationType,
    PaginationConfig,
    FieldTemplate,
    FieldType,
    get_template_for_domain,
    get_template_for_url,
)
from templates.sailboatdata_template import SAILBOATDATA_TEMPLATE
from templates.yachtworld_template import YACHTWORLD_TEMPLATE
from templates.boattrader_template import BOATTRADER_TEMPLATE
from templates.sailboatlistings_template import SAILBOATLISTINGS_TEMPLATE
from templates.boats_com_template import BOATS_COM_TEMPLATE


# Test Fixtures

@pytest.fixture
def all_templates():
    """Provide all marketplace templates for testing."""
    return [
        SAILBOATDATA_TEMPLATE,
        YACHTWORLD_TEMPLATE,
        BOATTRADER_TEMPLATE,
        SAILBOATLISTINGS_TEMPLATE,
        BOATS_COM_TEMPLATE,
    ]


@pytest.fixture
def template_names():
    """Map template objects to their names."""
    return {
        SAILBOATDATA_TEMPLATE: "SailboatData",
        YACHTWORLD_TEMPLATE: "YachtWorld",
        BOATTRADER_TEMPLATE: "BoatTrader",
        SAILBOATLISTINGS_TEMPLATE: "SailboatListings",
        BOATS_COM_TEMPLATE: "Boats.com",
    }


# SailboatData Template Tests

class TestSailboatDataTemplate:
    """Tests for SailboatData.com template."""

    def test_domain_configuration(self):
        """Test domain is correctly configured."""
        assert SAILBOATDATA_TEMPLATE.domain == "sailboatdata.com"
        assert SAILBOATDATA_TEMPLATE.name == "SailboatData"
        assert "www.sailboatdata.com" in SAILBOATDATA_TEMPLATE.alt_domains

    def test_browser_requirements(self):
        """Test browser requirements are set correctly."""
        assert SAILBOATDATA_TEMPLATE.requires_js is False
        assert SAILBOATDATA_TEMPLATE.requires_flaresolverr is True

    def test_main_container_selectors(self):
        """Test main container selectors are valid CSS."""
        selectors = SAILBOATDATA_TEMPLATE.main_container.split(",")
        assert len(selectors) >= 1
        # Should contain the primary container
        assert any(".sailboat-content-wrapper" in s for s in selectors)

    def test_specs_table_selector(self):
        """Test specs table selector is configured."""
        assert SAILBOATDATA_TEMPLATE.specs_table_selector is not None
        assert "div.spec" in SAILBOATDATA_TEMPLATE.specs_table_selector

    def test_specs_field_mapping_completeness(self):
        """Test that specs field mapping covers core boat specifications."""
        mapping = SAILBOATDATA_TEMPLATE.specs_field_mapping

        # Core dimension mappings should exist
        assert "LOA:" in mapping
        assert "Beam:" in mapping
        assert "Draft:" in mapping or "Max Draft:" in mapping
        assert "Displacement:" in mapping

        # Hull and rig info
        assert "Hull Type:" in mapping
        assert "Rigging Type:" in mapping

        # Production info
        assert "Designer:" in mapping
        assert "Builder:" in mapping

    def test_specs_field_mapping_values(self):
        """Test specs field mapping uses consistent field names."""
        mapping = SAILBOATDATA_TEMPLATE.specs_field_mapping

        # Verify field names are snake_case
        for key, value in mapping.items():
            assert "_" in value or value.isalpha(), f"Field name '{value}' should be snake_case"
            assert value.islower(), f"Field name '{value}' should be lowercase"

    def test_exclude_selectors_cover_noise(self):
        """Test exclude selectors cover common noise elements."""
        excludes = SAILBOATDATA_TEMPLATE.exclude_selectors

        # Should exclude cookie consent
        assert any("cookie" in s.lower() for s in excludes)

        # Should exclude header/footer/nav
        assert any("header" in s.lower() for s in excludes)
        assert any("footer" in s.lower() for s in excludes)
        assert any("nav" in s.lower() for s in excludes)

        # Should exclude ads
        assert any("ad" in s.lower() for s in excludes)

        # Should exclude scripts/styles
        assert "script" in excludes
        assert "style" in excludes

    def test_pagination_config(self):
        """Test pagination is configured correctly."""
        assert SAILBOATDATA_TEMPLATE.pagination.type == PaginationType.NONE
        assert SAILBOATDATA_TEMPLATE.pagination.max_pages == 1

    def test_url_pattern_detection_specs(self):
        """Test URL patterns detect specs pages correctly."""
        specs_urls = [
            "https://sailboatdata.com/sailboat/catalina-34/",
            "https://sailboatdata.com/boat/hunter-33/",
        ]

        for url in specs_urls:
            page_type = SAILBOATDATA_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.SPECS, f"Failed for URL: {url}"

    def test_url_pattern_detection_listing(self):
        """Test URL patterns detect listing pages correctly."""
        listing_urls = [
            "https://sailboatdata.com/search?q=catalina",
            "https://sailboatdata.com/browse?type=cruiser",
        ]

        for url in listing_urls:
            page_type = SAILBOATDATA_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.LISTING, f"Failed for URL: {url}"

    def test_domain_matching(self):
        """Test domain matching works correctly."""
        assert SAILBOATDATA_TEMPLATE.matches_domain("https://sailboatdata.com/sailboat/x/")
        assert SAILBOATDATA_TEMPLATE.matches_domain("https://www.sailboatdata.com/sailboat/x/")
        assert not SAILBOATDATA_TEMPLATE.matches_domain("https://yachtworld.com/boats/")


# YachtWorld Template Tests

class TestYachtWorldTemplate:
    """Tests for YachtWorld.com template."""

    def test_domain_configuration(self):
        """Test domain is correctly configured."""
        assert YACHTWORLD_TEMPLATE.domain == "yachtworld.com"
        assert YACHTWORLD_TEMPLATE.name == "YachtWorld"
        assert "www.yachtworld.com" in YACHTWORLD_TEMPLATE.alt_domains

    def test_browser_requirements(self):
        """Test browser requirements for React SPA."""
        assert YACHTWORLD_TEMPLATE.requires_js is True
        assert YACHTWORLD_TEMPLATE.requires_flaresolverr is True
        assert YACHTWORLD_TEMPLATE.page_load_delay >= 1.0

    def test_wait_for_selector(self):
        """Test wait_for_selector is configured for dynamic content."""
        assert YACHTWORLD_TEMPLATE.wait_for_selector is not None
        assert "listingPreviewCard" in YACHTWORLD_TEMPLATE.wait_for_selector

    def test_listing_fields_configuration(self):
        """Test listing fields are properly configured."""
        fields = YACHTWORLD_TEMPLATE.listing_fields

        assert len(fields) >= 5

        # Required fields should exist
        field_names = [f.name for f in fields]
        assert "title" in field_names
        assert "price" in field_names
        assert "url" in field_names

        # Title should be required
        title_field = next(f for f in fields if f.name == "title")
        assert title_field.required is True

    def test_detail_fields_configuration(self):
        """Test detail fields are properly configured."""
        fields = YACHTWORLD_TEMPLATE.detail_fields

        assert len(fields) >= 5

        field_names = [f.name for f in fields]
        assert "title" in field_names
        assert "price" in field_names
        assert "description" in field_names

    def test_listing_card_selector(self):
        """Test listing card selector is configured."""
        assert YACHTWORLD_TEMPLATE.listing_card_selector is not None
        assert "listingPreviewCard" in YACHTWORLD_TEMPLATE.listing_card_selector

    def test_pagination_config(self):
        """Test pagination is configured for query params."""
        assert YACHTWORLD_TEMPLATE.pagination.type == PaginationType.QUERY_PARAM
        assert YACHTWORLD_TEMPLATE.pagination.param_name == "page"
        assert YACHTWORLD_TEMPLATE.pagination.max_pages == 50

    def test_url_pattern_detection_listing(self):
        """Test URL patterns detect listing pages correctly."""
        listing_urls = [
            "https://yachtworld.com/boats-for-sale/sail/",
            "https://yachtworld.com/boats/?type=sail",
            "https://yachtworld.com/search?make=catalina",
        ]

        for url in listing_urls:
            page_type = YACHTWORLD_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.LISTING, f"Failed for URL: {url}"

    def test_url_pattern_detection_detail(self):
        """Test URL patterns detect detail pages correctly."""
        detail_urls = [
            "https://yachtworld.com/yacht/12345678/",
            "https://yachtworld.com/boat/9876543/",
        ]

        for url in detail_urls:
            page_type = YACHTWORLD_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.DETAIL, f"Failed for URL: {url}"

    def test_exclude_selectors_for_cookie_consent(self):
        """Test exclude selectors include TrustArc cookie consent."""
        excludes = YACHTWORLD_TEMPLATE.exclude_selectors

        assert any("truste" in s.lower() for s in excludes)


# BoatTrader Template Tests

class TestBoatTraderTemplate:
    """Tests for BoatTrader.com template."""

    def test_domain_configuration(self):
        """Test domain is correctly configured."""
        assert BOATTRADER_TEMPLATE.domain == "boattrader.com"
        assert BOATTRADER_TEMPLATE.name == "BoatTrader"
        assert "www.boattrader.com" in BOATTRADER_TEMPLATE.alt_domains

    def test_browser_requirements(self):
        """Test browser requirements are set."""
        assert BOATTRADER_TEMPLATE.requires_js is True
        assert BOATTRADER_TEMPLATE.requires_flaresolverr is True

    def test_main_container_selectors(self):
        """Test main container selectors are valid."""
        selectors = BOATTRADER_TEMPLATE.main_container.split(",")
        assert len(selectors) >= 1
        assert any("boat-listings" in s for s in selectors)

    def test_listing_fields_have_image_selectors(self):
        """Test listing fields include image extraction from CDN."""
        image_field = next(
            (f for f in BOATTRADER_TEMPLATE.listing_fields if f.name == "image"),
            None
        )

        assert image_field is not None
        assert "boattrader" in image_field.selector

    def test_detail_fields_cover_specs(self):
        """Test detail fields cover boat specifications."""
        field_names = [f.name for f in BOATTRADER_TEMPLATE.detail_fields]

        # Should have core specs
        assert "title" in field_names
        assert "price" in field_names
        assert "length" in field_names
        assert "beam" in field_names

        # Should have boat-specific fields
        assert "class" in field_names  # e.g., "Catamaran"
        assert "engine" in field_names

    def test_pagination_config(self):
        """Test pagination matches BoatTrader's format."""
        assert BOATTRADER_TEMPLATE.pagination.type == PaginationType.QUERY_PARAM
        assert BOATTRADER_TEMPLATE.pagination.param_name == "page"
        assert BOATTRADER_TEMPLATE.pagination.items_per_page == 28

    def test_url_pattern_detection_listing(self):
        """Test URL patterns detect listing pages correctly."""
        listing_urls = [
            "https://boattrader.com/boats/",
            "https://boattrader.com/boats-for-sale/",
            "https://boattrader.com/boats/type-sail/",
            "https://boattrader.com/boats/?page=2",
        ]

        for url in listing_urls:
            page_type = BOATTRADER_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.LISTING, f"Failed for URL: {url}"

    def test_url_pattern_detection_detail(self):
        """Test URL patterns detect detail pages correctly."""
        detail_urls = [
            "https://boattrader.com/boat/12345/",
            "https://boattrader.com/boat/9938155/",
        ]

        for url in detail_urls:
            page_type = BOATTRADER_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.DETAIL, f"Failed for URL: {url}"

    def test_exclude_selectors_for_adbutler(self):
        """Test exclude selectors include adbutler ads."""
        excludes = BOATTRADER_TEMPLATE.exclude_selectors

        assert any("adbutler" in s.lower() for s in excludes)


# SailboatListings Template Tests

class TestSailboatListingsTemplate:
    """Tests for SailboatListings.com template."""

    def test_domain_configuration(self):
        """Test domain is correctly configured."""
        assert SAILBOATLISTINGS_TEMPLATE.domain == "sailboatlistings.com"
        assert SAILBOATLISTINGS_TEMPLATE.name == "SailboatListings"
        assert "www.sailboatlistings.com" in SAILBOATLISTINGS_TEMPLATE.alt_domains

    def test_browser_requirements(self):
        """Test browser requirements for traditional server-rendered pages."""
        assert SAILBOATLISTINGS_TEMPLATE.requires_js is False
        assert SAILBOATLISTINGS_TEMPLATE.requires_flaresolverr is True

    def test_main_container_selectors(self):
        """Test main container selectors are valid."""
        assert SAILBOATLISTINGS_TEMPLATE.main_container is not None
        # Primary content is in div[align='center'], with body as fallback
        assert "div[align='center']" in SAILBOATLISTINGS_TEMPLATE.main_container
        assert "body" in SAILBOATLISTINGS_TEMPLATE.main_container

    def test_listing_fields_basic(self):
        """Test listing fields are configured."""
        field_names = [f.name for f in SAILBOATLISTINGS_TEMPLATE.listing_fields]

        assert "title" in field_names
        assert "price" in field_names
        assert "url" in field_names

    def test_detail_fields_sailboat_specific(self):
        """Test detail fields include sailboat-specific specs."""
        field_names = [f.name for f in SAILBOATLISTINGS_TEMPLATE.detail_fields]

        # Sailboat-specific fields
        assert "rig_type" in field_names
        assert "displacement" in field_names
        assert "hull_material" in field_names

    def test_pagination_config(self):
        """Test pagination uses offset-based CGI params."""
        assert SAILBOATLISTINGS_TEMPLATE.pagination.type == PaginationType.QUERY_PARAM
        assert SAILBOATLISTINGS_TEMPLATE.pagination.param_name == "nh"  # next hit
        assert SAILBOATLISTINGS_TEMPLATE.pagination.start_value == 0
        assert SAILBOATLISTINGS_TEMPLATE.pagination.increment == 25

    def test_url_pattern_detection_listing(self):
        """Test URL patterns detect CGI-based listing pages."""
        listing_urls = [
            "https://sailboatlistings.com/cgi-bin/saildata/db.cgi?view_records=1",
            "https://sailboatlistings.com/sailboats-for-sale/",
        ]

        for url in listing_urls:
            page_type = SAILBOATLISTINGS_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.LISTING, f"Failed for URL: {url}"

    def test_url_pattern_detection_detail(self):
        """Test URL patterns detect detail pages correctly."""
        detail_urls = [
            "https://sailboatlistings.com/view/12345",
            "https://sailboatlistings.com/listing?ID=12345",
        ]

        for url in detail_urls:
            page_type = SAILBOATLISTINGS_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.DETAIL, f"Failed for URL: {url}"


# Boats.com Template Tests

class TestBoatsComTemplate:
    """Tests for Boats.com template."""

    def test_domain_configuration(self):
        """Test domain is correctly configured."""
        assert BOATS_COM_TEMPLATE.domain == "boats.com"
        assert BOATS_COM_TEMPLATE.name == "Boats.com"
        assert "www.boats.com" in BOATS_COM_TEMPLATE.alt_domains

    def test_browser_requirements(self):
        """Test browser requirements for React-heavy site."""
        assert BOATS_COM_TEMPLATE.requires_js is True
        assert BOATS_COM_TEMPLATE.requires_flaresolverr is True
        assert BOATS_COM_TEMPLATE.page_load_delay >= 2.0  # Longer delay for aggregator

    def test_listing_card_selector(self):
        """Test listing card selector is configured."""
        assert BOATS_COM_TEMPLATE.listing_card_selector is not None

    def test_listing_fields_configuration(self):
        """Test listing fields are properly configured."""
        field_names = [f.name for f in BOATS_COM_TEMPLATE.listing_fields]

        assert "title" in field_names
        assert "price" in field_names
        assert "url" in field_names
        assert "image" in field_names

    def test_pagination_config(self):
        """Test pagination is configured."""
        assert BOATS_COM_TEMPLATE.pagination.type == PaginationType.QUERY_PARAM
        assert BOATS_COM_TEMPLATE.pagination.param_name == "page"

    def test_url_pattern_detection_listing(self):
        """Test URL patterns detect listing pages correctly."""
        listing_urls = [
            "https://boats.com/boats-for-sale/?boatType=Sail",
            "https://boats.com/sailing-boats/",
            "https://boats.com/search?q=sailboat",
        ]

        for url in listing_urls:
            page_type = BOATS_COM_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.LISTING, f"Failed for URL: {url}"

    def test_url_pattern_detection_detail(self):
        """Test URL patterns detect detail pages correctly."""
        detail_urls = [
            "https://boats.com/boat-details/Sail/2020-beneteau-oceanis-123",
            "https://boats.com/boat/12345",
        ]

        for url in detail_urls:
            page_type = BOATS_COM_TEMPLATE.detect_page_type(url)
            assert page_type == PageType.DETAIL, f"Failed for URL: {url}"

    def test_exclude_selectors_for_quick_search(self):
        """Test exclude selectors include quick search form."""
        excludes = BOATS_COM_TEMPLATE.exclude_selectors

        assert any("quick-search" in s.lower() for s in excludes)


# Cross-Template Validation Tests

class TestCrossTemplateValidation:
    """Tests that validate consistency across all templates."""

    def test_all_templates_have_required_fields(self, all_templates):
        """Test all templates have required basic fields."""
        for template in all_templates:
            assert template.domain is not None, f"{template.name} missing domain"
            assert template.name is not None, f"{template.name} missing name"
            assert template.main_container is not None, f"{template.name} missing main_container"

    def test_all_templates_have_exclude_selectors(self, all_templates):
        """Test all templates have exclude selectors configured."""
        for template in all_templates:
            assert len(template.exclude_selectors) > 0, f"{template.name} has no exclude_selectors"

            # All should exclude scripts and styles
            assert "script" in template.exclude_selectors, f"{template.name} should exclude script"
            assert "style" in template.exclude_selectors, f"{template.name} should exclude style"

    def test_all_templates_have_valid_pagination(self, all_templates):
        """Test all templates have valid pagination configuration."""
        for template in all_templates:
            pagination = template.pagination

            assert pagination is not None, f"{template.name} missing pagination"
            assert isinstance(pagination.type, PaginationType), f"{template.name} invalid pagination type"
            assert pagination.max_pages > 0, f"{template.name} invalid max_pages"

    def test_all_templates_unique_domains(self, all_templates):
        """Test all templates have unique primary domains."""
        domains = [t.domain for t in all_templates]
        assert len(domains) == len(set(domains)), "Duplicate domains found"

    def test_all_url_patterns_are_valid_regex(self, all_templates):
        """Test all URL patterns compile as valid regex."""
        for template in all_templates:
            all_patterns = (
                template.listing_url_patterns +
                template.detail_url_patterns +
                template.specs_url_patterns
            )

            for pattern in all_patterns:
                try:
                    re.compile(pattern)
                except re.error as e:
                    pytest.fail(f"{template.name} has invalid regex '{pattern}': {e}")

    def test_field_templates_have_valid_types(self, all_templates):
        """Test all field templates have valid field types."""
        for template in all_templates:
            all_fields = template.listing_fields + template.detail_fields

            for field in all_fields:
                assert isinstance(field.field_type, FieldType), \
                    f"{template.name}.{field.name} has invalid field_type"
                assert field.selector is not None or field.xpath is not None, \
                    f"{template.name}.{field.name} has no selector"

    def test_templates_registered_in_site_templates(self, all_templates):
        """Test all templates are registered in SITE_TEMPLATES."""
        for template in all_templates:
            registered = get_template_for_domain(template.domain)
            assert registered is not None, f"{template.name} not registered"
            assert registered.name == template.name


# Template Registry Tests

class TestTemplateRegistry:
    """Tests for the template registry system."""

    def test_get_template_for_url_sailboatdata(self):
        """Test getting SailboatData template by URL."""
        template = get_template_for_url("https://sailboatdata.com/sailboat/catalina-34/")

        assert template is not None
        assert template.name == "SailboatData"

    def test_get_template_for_url_yachtworld(self):
        """Test getting YachtWorld template by URL."""
        template = get_template_for_url("https://www.yachtworld.com/boats-for-sale/")

        assert template is not None
        assert template.name == "YachtWorld"

    def test_get_template_for_url_boattrader(self):
        """Test getting BoatTrader template by URL."""
        template = get_template_for_url("https://boattrader.com/boat/12345/")

        assert template is not None
        assert template.name == "BoatTrader"

    def test_get_template_for_url_unknown(self):
        """Test getting template for unknown URL returns None."""
        template = get_template_for_url("https://unknown-boat-site.test/boats/")

        assert template is None

    def test_get_template_for_domain_with_www(self):
        """Test getting template by domain with www prefix."""
        template = get_template_for_domain("www.sailboatdata.com")

        assert template is not None
        assert template.name == "SailboatData"

    def test_get_template_for_domain_case_insensitive(self):
        """Test getting template by domain is case insensitive."""
        template = get_template_for_domain("SAILBOATDATA.COM")

        assert template is not None
        assert template.name == "SailboatData"


# FieldTemplate Validation Tests

class TestFieldTemplateValidation:
    """Tests for FieldTemplate dataclass validation."""

    def test_field_template_requires_selector_or_xpath(self):
        """Test FieldTemplate requires either selector or xpath."""
        with pytest.raises(ValueError, match="must have either selector or xpath"):
            FieldTemplate(
                name="test_field",
                selector=None,
                xpath=None,
                field_type=FieldType.TEXT
            )

    def test_field_template_with_selector(self):
        """Test FieldTemplate with selector is valid."""
        field = FieldTemplate(
            name="test_field",
            selector=".test-class",
            field_type=FieldType.TEXT
        )

        assert field.name == "test_field"
        assert field.selector == ".test-class"

    def test_field_template_with_xpath(self):
        """Test FieldTemplate with xpath is valid."""
        field = FieldTemplate(
            name="test_field",
            selector=None,
            xpath="//div[@class='test']",
            field_type=FieldType.TEXT
        )

        assert field.name == "test_field"
        assert field.xpath == "//div[@class='test']"

    def test_field_template_defaults(self):
        """Test FieldTemplate has correct defaults."""
        field = FieldTemplate(
            name="test_field",
            selector=".test",
            field_type=FieldType.TEXT
        )

        assert field.required is False
        assert field.default is None
        assert field.multiple is False
        assert field.attribute is None


# PaginationConfig Tests

class TestPaginationConfig:
    """Tests for PaginationConfig dataclass."""

    def test_pagination_defaults(self):
        """Test PaginationConfig has sensible defaults."""
        config = PaginationConfig()

        assert config.type == PaginationType.QUERY_PARAM
        assert config.param_name == "page"
        assert config.start_value == 1
        assert config.increment == 1
        assert config.max_pages == 50

    def test_pagination_none_type(self):
        """Test PaginationConfig with NONE type."""
        config = PaginationConfig(type=PaginationType.NONE)

        assert config.type == PaginationType.NONE


# Edge Cases Tests

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    def test_matches_domain_with_malformed_url(self):
        """Test matches_domain handles malformed URLs."""
        # Should not raise exception
        result = SAILBOATDATA_TEMPLATE.matches_domain("not-a-valid-url")

        assert result is False

    def test_matches_domain_with_empty_url(self):
        """Test matches_domain handles empty URL."""
        result = SAILBOATDATA_TEMPLATE.matches_domain("")

        assert result is False

    def test_detect_page_type_with_empty_url(self):
        """Test detect_page_type handles empty URL."""
        # Should default to DETAIL
        result = SAILBOATDATA_TEMPLATE.detect_page_type("")

        assert result == PageType.DETAIL

    def test_get_template_for_url_with_none(self):
        """Test get_template_for_url handles None URL."""
        # Should not raise exception
        result = get_template_for_url(None)

        assert result is None

    def test_template_with_empty_exclude_selectors_list(self):
        """Test SiteTemplate can be created with empty exclude_selectors."""
        template = SiteTemplate(
            domain="test.com",
            name="Test",
            exclude_selectors=[]
        )

        assert template.exclude_selectors == []

    def test_template_with_no_url_patterns(self):
        """Test SiteTemplate with no URL patterns defaults to DETAIL."""
        template = SiteTemplate(
            domain="test.com",
            name="Test",
            listing_url_patterns=[],
            detail_url_patterns=[],
            specs_url_patterns=[]
        )

        result = template.detect_page_type("https://test.com/anything")

        assert result == PageType.DETAIL

    def test_get_fields_for_page_type_listing(self):
        """Test get_fields_for_page_type returns listing fields."""
        fields = YACHTWORLD_TEMPLATE.get_fields_for_page_type(PageType.LISTING)

        assert fields == YACHTWORLD_TEMPLATE.listing_fields

    def test_get_fields_for_page_type_detail(self):
        """Test get_fields_for_page_type returns detail fields."""
        fields = YACHTWORLD_TEMPLATE.get_fields_for_page_type(PageType.DETAIL)

        assert fields == YACHTWORLD_TEMPLATE.detail_fields

    def test_get_fields_for_page_type_specs(self):
        """Test get_fields_for_page_type returns detail fields for specs."""
        fields = YACHTWORLD_TEMPLATE.get_fields_for_page_type(PageType.SPECS)

        # SPECS uses detail_fields
        assert fields == YACHTWORLD_TEMPLATE.detail_fields

    def test_get_fields_for_page_type_search(self):
        """Test get_fields_for_page_type returns empty for search."""
        fields = YACHTWORLD_TEMPLATE.get_fields_for_page_type(PageType.SEARCH)

        assert fields == []


# Selector Format Validation Tests

class TestSelectorFormatValidation:
    """Tests to validate CSS selector format consistency."""

    def test_main_container_selector_format(self, all_templates):
        """Test main_container selectors use valid CSS format."""
        for template in all_templates:
            selectors = template.main_container.split(",")
            for selector in selectors:
                selector = selector.strip()
                # Should not be empty
                assert len(selector) > 0, f"{template.name} has empty selector"
                # Should not start with digit
                if selector[0].isdigit():
                    pytest.fail(f"{template.name} has selector starting with digit: {selector}")

    def test_exclude_selectors_no_duplicates(self, all_templates):
        """Test exclude_selectors have no duplicates."""
        for template in all_templates:
            selectors = template.exclude_selectors
            unique = set(selectors)
            if len(selectors) != len(unique):
                duplicates = [s for s in selectors if selectors.count(s) > 1]
                pytest.fail(f"{template.name} has duplicate selectors: {set(duplicates)}")

    def test_listing_card_selector_not_empty(self, all_templates):
        """Test listing_card_selector is not empty for marketplace templates."""
        # SailboatData doesn't have listing cards (it's a spec database)
        marketplace_templates = [
            YACHTWORLD_TEMPLATE,
            BOATTRADER_TEMPLATE,
            SAILBOATLISTINGS_TEMPLATE,
            BOATS_COM_TEMPLATE
        ]

        for template in marketplace_templates:
            assert template.listing_card_selector is not None, \
                f"{template.name} should have listing_card_selector"
            assert len(template.listing_card_selector) > 0, \
                f"{template.name} has empty listing_card_selector"


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
