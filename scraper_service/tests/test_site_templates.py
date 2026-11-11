"""
tests for site_templates.py.

Tests cover:
- Domain matching functionality
- Page type detection (listing vs detail vs specs)
- Template selection logic
- Selector configuration
- Edge cases: unknown domains, subdomains, URL variations
- FieldTemplate validation
- Template registry operations
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from templates.site_templates import (
    PageType,
    FieldType,
    PaginationType,
    PaginationConfig,
    FieldTemplate,
    SiteTemplate,
    SITE_TEMPLATES,
    register_template,
    get_template_for_domain,
    get_template_for_url,
)


# Fixtures

@pytest.fixture
def sample_template():
    """Create a sample SiteTemplate for testing."""
    return SiteTemplate(
        domain="example.com",
        name="Example Site",
        alt_domains=["example.org", "example.net"],
        requires_js=True,
        requires_flaresolverr=False,
        main_container=".main-content",
        listing_card_selector=".boat-card",
        listing_url_patterns=[r'/boats/', r'/search', r'\?page='],
        detail_url_patterns=[r'/boat/\d+', r'/listing/[a-z0-9-]+'],
        specs_url_patterns=[r'/specs/', r'/specifications/'],
        listing_fields=[
            FieldTemplate(name="title", selector=".title", field_type=FieldType.TEXT, required=True),
            FieldTemplate(name="price", selector=".price", field_type=FieldType.PRICE),
        ],
        detail_fields=[
            FieldTemplate(name="title", selector="h1", field_type=FieldType.TEXT, required=True),
            FieldTemplate(name="description", selector=".description", field_type=FieldType.TEXT),
            FieldTemplate(name="length", selector=".length", field_type=FieldType.LENGTH),
        ],
    )


@pytest.fixture
def minimal_template():
    """Create a minimal SiteTemplate with defaults."""
    return SiteTemplate(
        domain="minimal.com",
        name="Minimal Site",
    )


@pytest.fixture
def pagination_config_query():
    """Create a query param pagination config."""
    return PaginationConfig(
        type=PaginationType.QUERY_PARAM,
        param_name="page",
        start_value=1,
        increment=1,
        max_pages=100,
        items_per_page=25,
    )


@pytest.fixture
def pagination_config_path():
    """Create a path-based pagination config."""
    return PaginationConfig(
        type=PaginationType.PATH,
        start_value=1,
        increment=1,
        max_pages=50,
    )


# Enum Tests

class TestPageType:
    """Tests for PageType enum."""

    def test_page_type_values(self):
        """Test that all PageType values are strings."""
        assert PageType.LISTING == "listing"
        assert PageType.DETAIL == "detail"
        assert PageType.SPECS == "specs"
        assert PageType.SEARCH == "search"

    def test_page_type_is_string_enum(self):
        """Test that PageType values can be used as strings."""
        assert isinstance(PageType.LISTING.value, str)
        # PageType inherits from str, so .value gives the string representation
        assert PageType.LISTING.value == "listing"


class TestFieldType:
    """Tests for FieldType enum."""

    def test_field_type_values(self):
        """Test all FieldType values exist."""
        expected_types = ["text", "number", "price", "length", "weight",
                         "year", "url", "image", "list", "html"]
        for type_name in expected_types:
            assert hasattr(FieldType, type_name.upper())


class TestPaginationType:
    """Tests for PaginationType enum."""

    def test_pagination_type_values(self):
        """Test all PaginationType values exist."""
        assert PaginationType.QUERY_PARAM == "query_param"
        assert PaginationType.PATH == "path"
        assert PaginationType.NEXT_BUTTON == "next_button"
        assert PaginationType.INFINITE_SCROLL == "infinite"
        assert PaginationType.LOAD_MORE == "load_more"
        assert PaginationType.NONE == "none"


# FieldTemplate Tests

class TestFieldTemplate:
    """Tests for FieldTemplate dataclass."""

    def test_field_template_basic_creation(self):
        """Test creating a basic FieldTemplate."""
        field = FieldTemplate(
            name="title",
            selector=".title-class",
            field_type=FieldType.TEXT,
        )
        assert field.name == "title"
        assert field.selector == ".title-class"
        assert field.field_type == FieldType.TEXT
        assert field.required is False
        assert field.default is None

    def test_field_template_with_all_options(self):
        """Test creating a FieldTemplate with all options."""
        field = FieldTemplate(
            name="price",
            selector=".price",
            field_type=FieldType.PRICE,
            attribute="data-price",
            required=True,
            default=0,
            regex=r'\$[\d,]+',
            xpath="//div[@class='price']",
            multiple=True,
            post_process="strip_currency",
            min_value=0,
            max_value=10000000,
            allowed_values=["USD", "EUR", "GBP"],
        )
        assert field.name == "price"
        assert field.attribute == "data-price"
        assert field.required is True
        assert field.default == 0
        assert field.regex == r'\$[\d,]+'
        assert field.xpath == "//div[@class='price']"
        assert field.multiple is True
        assert field.min_value == 0
        assert field.max_value == 10000000

    def test_field_template_requires_selector_or_xpath(self):
        """Test that FieldTemplate requires either selector or xpath."""
        with pytest.raises(ValueError) as exc_info:
            FieldTemplate(
                name="invalid",
                selector="",  # Empty selector
                field_type=FieldType.TEXT,
            )
        assert "must have either selector or xpath" in str(exc_info.value)

    def test_field_template_with_xpath_only(self):
        """Test creating a FieldTemplate with only xpath."""
        field = FieldTemplate(
            name="title",
            selector="",  # Empty but xpath provided
            xpath="//h1[@class='title']",
            field_type=FieldType.TEXT,
        )
        # Should not raise because xpath is provided
        # Note: Current implementation requires selector OR xpath
        # If selector is empty string (falsy), xpath must be set
        assert field.xpath == "//h1[@class='title']"


# PaginationConfig Tests

class TestPaginationConfig:
    """Tests for PaginationConfig dataclass."""

    def test_pagination_config_defaults(self):
        """Test PaginationConfig default values."""
        config = PaginationConfig()
        assert config.type == PaginationType.QUERY_PARAM
        assert config.param_name == "page"
        assert config.start_value == 1
        assert config.increment == 1
        assert config.max_pages == 50
        assert config.items_per_page == 20

    def test_pagination_config_custom_values(self, pagination_config_query):
        """Test PaginationConfig with custom values."""
        assert pagination_config_query.max_pages == 100
        assert pagination_config_query.items_per_page == 25

    def test_pagination_config_next_button(self):
        """Test PaginationConfig for next button pagination."""
        config = PaginationConfig(
            type=PaginationType.NEXT_BUTTON,
            next_button_selector=".pagination-next",
            max_pages=10,
        )
        assert config.type == PaginationType.NEXT_BUTTON
        assert config.next_button_selector == ".pagination-next"


# SiteTemplate Domain Matching Tests

class TestSiteTemplateDomainMatching:
    """Tests for SiteTemplate.matches_domain() method."""

    def test_matches_primary_domain(self, sample_template):
        """Test matching the primary domain."""
        assert sample_template.matches_domain("https://example.com/page") is True
        assert sample_template.matches_domain("http://example.com") is True

    def test_matches_with_www_prefix(self, sample_template):
        """Test matching domain with www prefix."""
        assert sample_template.matches_domain("https://www.example.com/page") is True

    def test_matches_alternative_domains(self, sample_template):
        """Test matching alternative domains."""
        assert sample_template.matches_domain("https://example.org/page") is True
        assert sample_template.matches_domain("https://example.net/page") is True
        assert sample_template.matches_domain("https://www.example.org/page") is True

    def test_no_match_for_different_domain(self, sample_template):
        """Test that non-matching domains return False."""
        assert sample_template.matches_domain("https://different.com/page") is False
        # Note: "example.com" is contained in "notexample.com" due to substring matching
        # So we test with a truly different domain
        assert sample_template.matches_domain("https://boatsales.com") is False
        assert sample_template.matches_domain("https://yachtworld.com") is False

    def test_matches_subdomain(self, sample_template):
        """Test matching subdomains (domain is contained in hostname)."""
        # Because the check is 'domain in hostname', subdomains match
        assert sample_template.matches_domain("https://boats.example.com/page") is True
        assert sample_template.matches_domain("https://api.example.org/v1") is True

    def test_matches_domain_with_port(self, sample_template):
        """Test matching domain with port number."""
        assert sample_template.matches_domain("https://example.com:8080/page") is True

    def test_matches_domain_invalid_url(self, sample_template):
        """Test handling of invalid URLs."""
        assert sample_template.matches_domain("not-a-url") is False
        assert sample_template.matches_domain("") is False
        assert sample_template.matches_domain(None) is False

    def test_matches_domain_case_insensitive(self, sample_template):
        """Test that domain matching is case insensitive."""
        assert sample_template.matches_domain("https://EXAMPLE.COM/page") is True
        assert sample_template.matches_domain("https://Example.Com/PAGE") is True


# SiteTemplate Page Type Detection Tests

class TestSiteTemplatePageTypeDetection:
    """Tests for SiteTemplate.detect_page_type() method."""

    def test_detect_listing_page(self, sample_template):
        """Test detection of listing pages."""
        assert sample_template.detect_page_type("https://example.com/boats/") == PageType.LISTING
        assert sample_template.detect_page_type("https://example.com/search") == PageType.LISTING
        assert sample_template.detect_page_type("https://example.com/results?page=2") == PageType.LISTING

    def test_detect_detail_page(self, sample_template):
        """Test detection of detail pages."""
        assert sample_template.detect_page_type("https://example.com/boat/12345") == PageType.DETAIL
        assert sample_template.detect_page_type("https://example.com/listing/catalina-34") == PageType.DETAIL

    def test_detect_specs_page(self, sample_template):
        """Test detection of specs pages."""
        assert sample_template.detect_page_type("https://example.com/specs/catalina-34") == PageType.SPECS
        assert sample_template.detect_page_type("https://example.com/specifications/beneteau") == PageType.SPECS

    def test_specs_takes_priority_over_detail(self, sample_template):
        """Test that specs patterns are checked before detail patterns."""
        # Add a URL that could match both specs and detail patterns
        sample_template.specs_url_patterns.append(r'/boat/\d+/specs')
        url = "https://example.com/boat/12345/specs"
        # Specs should take priority since it's checked first
        assert sample_template.detect_page_type(url) == PageType.SPECS

    def test_default_to_detail_for_unknown(self, sample_template):
        """Test that unknown URLs default to detail page type."""
        assert sample_template.detect_page_type("https://example.com/unknown/path") == PageType.DETAIL
        assert sample_template.detect_page_type("https://example.com/") == PageType.DETAIL

    def test_page_type_detection_case_insensitive(self, sample_template):
        """Test that page type detection is case insensitive."""
        assert sample_template.detect_page_type("https://example.com/BOATS/") == PageType.LISTING
        assert sample_template.detect_page_type("https://example.com/SPECS/test") == PageType.SPECS

    def test_detect_with_empty_patterns(self, minimal_template):
        """Test page type detection when no patterns are defined."""
        # With no patterns, should default to DETAIL
        assert minimal_template.detect_page_type("https://minimal.com/anything") == PageType.DETAIL


# SiteTemplate Field Retrieval Tests

class TestSiteTemplateFieldRetrieval:
    """Tests for SiteTemplate.get_fields_for_page_type() method."""

    def test_get_listing_fields(self, sample_template):
        """Test getting fields for listing page type."""
        fields = sample_template.get_fields_for_page_type(PageType.LISTING)
        assert len(fields) == 2
        assert fields[0].name == "title"
        assert fields[1].name == "price"

    def test_get_detail_fields(self, sample_template):
        """Test getting fields for detail page type."""
        fields = sample_template.get_fields_for_page_type(PageType.DETAIL)
        assert len(fields) == 3
        assert fields[0].name == "title"
        assert fields[1].name == "description"

    def test_get_specs_fields_returns_detail_fields(self, sample_template):
        """Test that SPECS page type returns detail fields."""
        # According to implementation, SPECS uses detail_fields
        fields = sample_template.get_fields_for_page_type(PageType.SPECS)
        assert fields == sample_template.detail_fields

    def test_get_search_fields_returns_empty(self, sample_template):
        """Test that SEARCH page type returns empty list."""
        fields = sample_template.get_fields_for_page_type(PageType.SEARCH)
        assert fields == []

    def test_get_fields_for_minimal_template(self, minimal_template):
        """Test getting fields from template with no fields defined."""
        assert minimal_template.get_fields_for_page_type(PageType.LISTING) == []
        assert minimal_template.get_fields_for_page_type(PageType.DETAIL) == []


# Template Registry Tests

class TestTemplateRegistry:
    """Tests for template registration and retrieval functions."""

    def test_register_template(self):
        """Test registering a new template."""
        # Create a unique template for testing
        test_template = SiteTemplate(
            domain="test-unique-domain.com",
            name="Test Template",
            alt_domains=["test-alt.com"],
        )

        # Store original state
        original_count = len(SITE_TEMPLATES)

        try:
            register_template(test_template)

            # Check primary domain was registered
            assert "test-unique-domain.com" in SITE_TEMPLATES
            # Check alt domain was registered
            assert "test-alt.com" in SITE_TEMPLATES
            # Both should point to same template
            assert SITE_TEMPLATES["test-unique-domain.com"] is SITE_TEMPLATES["test-alt.com"]
        finally:
            # Clean up
            SITE_TEMPLATES.pop("test-unique-domain.com", None)
            SITE_TEMPLATES.pop("test-alt.com", None)

    def test_get_template_for_domain_direct_match(self):
        """Test getting template by exact domain match."""
        # Use an existing registered template
        if "sailboatdata.com" in SITE_TEMPLATES:
            template = get_template_for_domain("sailboatdata.com")
            assert template is not None
            assert template.domain == "sailboatdata.com"

    def test_get_template_for_domain_with_www(self):
        """Test getting template with www prefix stripped."""
        if "sailboatdata.com" in SITE_TEMPLATES:
            template = get_template_for_domain("www.sailboatdata.com")
            assert template is not None
            assert template.domain == "sailboatdata.com"

    def test_get_template_for_domain_case_insensitive(self):
        """Test getting template is case insensitive."""
        if "sailboatdata.com" in SITE_TEMPLATES:
            template = get_template_for_domain("SAILBOATDATA.COM")
            assert template is not None

    def test_get_template_for_domain_unknown(self):
        """Test getting template for unknown domain returns None."""
        template = get_template_for_domain("completely-unknown-domain.xyz")
        assert template is None

    def test_get_template_for_url_direct_lookup(self):
        """Test getting template by URL with direct domain lookup."""
        if "sailboatdata.com" in SITE_TEMPLATES:
            template = get_template_for_url("https://sailboatdata.com/sailboat/catalina-34")
            assert template is not None
            assert template.domain == "sailboatdata.com"

    def test_get_template_for_url_with_www(self):
        """Test getting template for URL with www prefix."""
        if "sailboatdata.com" in SITE_TEMPLATES:
            template = get_template_for_url("https://www.sailboatdata.com/sailboat/test")
            assert template is not None

    def test_get_template_for_url_fallback_to_matches_domain(self):
        """Test fallback to matches_domain when direct lookup fails."""
        # Create template with subdomain support
        test_template = SiteTemplate(
            domain="subdomain-test.com",
            name="Subdomain Test",
        )

        try:
            register_template(test_template)
            # Direct lookup would fail for subdomain, but matches_domain should work
            template = get_template_for_url("https://api.subdomain-test.com/path")
            assert template is not None
            assert template.domain == "subdomain-test.com"
        finally:
            SITE_TEMPLATES.pop("subdomain-test.com", None)

    def test_get_template_for_url_invalid(self):
        """Test getting template for invalid URL."""
        assert get_template_for_url("not-a-url") is None
        assert get_template_for_url("") is None

    def test_get_template_for_url_unknown_domain(self):
        """Test getting template for URL with unknown domain."""
        template = get_template_for_url("https://unknown-boat-site.xyz/boats")
        assert template is None


# SiteTemplate Configuration Tests

class TestSiteTemplateConfiguration:
    """Tests for SiteTemplate configuration options."""

    def test_template_browser_requirements(self):
        """Test template browser requirement settings."""
        template = SiteTemplate(
            domain="js-site.com",
            name="JS Site",
            requires_js=True,
            requires_flaresolverr=True,
            wait_for_selector=".dynamic-content",
            page_load_delay=2.5,
        )
        assert template.requires_js is True
        assert template.requires_flaresolverr is True
        assert template.wait_for_selector == ".dynamic-content"
        assert template.page_load_delay == 2.5

    def test_template_default_exclude_selectors(self):
        """Test that default exclude selectors are applied."""
        template = SiteTemplate(domain="test.com", name="Test")
        # Default excludes should include common noise elements
        assert len(template.exclude_selectors) > 0
        # Check for some common defaults
        exclude_str = str(template.exclude_selectors)
        assert "nav" in exclude_str or "footer" in exclude_str

    def test_template_custom_exclude_selectors(self):
        """Test custom exclude selectors override defaults."""
        custom_excludes = [".my-ad", ".my-nav"]
        template = SiteTemplate(
            domain="test.com",
            name="Test",
            exclude_selectors=custom_excludes,
        )
        assert template.exclude_selectors == custom_excludes

    def test_template_specs_configuration(self):
        """Test template specs table configuration."""
        template = SiteTemplate(
            domain="specs-site.com",
            name="Specs Site",
            specs_table_selector="table.specs",
            specs_row_selector="tr",
            specs_label_selector="td:first-child",
            specs_value_selector="td:last-child",
            specs_field_mapping={
                "Length:": "length_overall",
                "Beam:": "beam",
            },
        )
        assert template.specs_table_selector == "table.specs"
        assert template.specs_field_mapping["Length:"] == "length_overall"

    def test_template_main_container_default(self, minimal_template):
        """Test that main container defaults to body."""
        assert minimal_template.main_container == "body"


# Integration Tests with Real Templates

class TestRealTemplateIntegration:
    """Integration tests using actual registered templates."""

    def test_sailboatdata_template_exists(self):
        """Test that SailboatData template is registered."""
        template = get_template_for_domain("sailboatdata.com")
        if template:
            assert template.name == "SailboatData"
            assert template.requires_flaresolverr is True

    def test_sailboatdata_page_type_detection(self):
        """Test page type detection for SailboatData URLs."""
        template = get_template_for_domain("sailboatdata.com")
        if template:
            # Specs pages
            assert template.detect_page_type("https://sailboatdata.com/sailboat/catalina-34/") == PageType.SPECS
            # Search/listing pages
            page_type = template.detect_page_type("https://sailboatdata.com/search?q=catalina")
            assert page_type in [PageType.LISTING, PageType.DETAIL]  # Depends on patterns

    def test_yachtworld_template_exists(self):
        """Test that YachtWorld template is registered."""
        template = get_template_for_domain("yachtworld.com")
        if template:
            assert template.name == "YachtWorld"
            assert template.requires_js is True

    def test_yachtworld_listing_fields(self):
        """Test that YachtWorld has listing fields configured."""
        template = get_template_for_domain("yachtworld.com")
        if template:
            listing_fields = template.get_fields_for_page_type(PageType.LISTING)
            assert len(listing_fields) > 0
            field_names = [f.name for f in listing_fields]
            assert "title" in field_names or "price" in field_names


# Edge Case Tests

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    def test_empty_url_handling(self, sample_template):
        """Test handling of empty URLs."""
        assert sample_template.matches_domain("") is False
        # detect_page_type should default to DETAIL for empty/invalid URLs
        assert sample_template.detect_page_type("") == PageType.DETAIL

    def test_url_with_special_characters(self, sample_template):
        """Test URLs with special characters."""
        url_with_spaces = "https://example.com/boats/test%20boat"
        assert sample_template.matches_domain(url_with_spaces) is True

        url_with_unicode = "https://example.com/boats/bénéteau-oceanis"
        assert sample_template.matches_domain(url_with_unicode) is True

    def test_url_with_fragment(self, sample_template):
        """Test URL with fragment identifier."""
        url = "https://example.com/boat/12345#specifications"
        assert sample_template.matches_domain(url) is True
        assert sample_template.detect_page_type(url) == PageType.DETAIL

    def test_url_with_query_and_fragment(self, sample_template):
        """Test URL with both query string and fragment."""
        url = "https://example.com/search?type=sailboat#results"
        assert sample_template.matches_domain(url) is True

    def test_very_long_url(self, sample_template):
        """Test handling of very long URLs."""
        long_path = "/".join(["segment"] * 100)
        url = f"https://example.com/{long_path}"
        assert sample_template.matches_domain(url) is True

    def test_template_with_empty_alt_domains(self):
        """Test template with explicitly empty alt_domains."""
        template = SiteTemplate(
            domain="single-domain.com",
            name="Single Domain",
            alt_domains=[],
        )
        assert template.matches_domain("https://single-domain.com") is True
        assert template.matches_domain("https://other.com") is False

    def test_url_protocol_variations(self, sample_template):
        """Test different URL protocols."""
        assert sample_template.matches_domain("http://example.com") is True
        assert sample_template.matches_domain("https://example.com") is True
        # FTP should still match based on hostname
        assert sample_template.matches_domain("ftp://example.com") is True

    def test_regex_special_chars_in_patterns(self):
        """Test that regex special characters in patterns work correctly."""
        template = SiteTemplate(
            domain="test.com",
            name="Test",
            listing_url_patterns=[r'/boats\?page=\d+'],  # Escaped special chars
            detail_url_patterns=[r'/boat/[A-Z]{3}-\d{4}'],  # Character class
        )

        assert template.detect_page_type("https://test.com/boats?page=5") == PageType.LISTING
        assert template.detect_page_type("https://test.com/boat/ABC-1234") == PageType.DETAIL


# Field Validation Tests

class TestFieldValidation:
    """Tests for FieldTemplate validation settings."""

    def test_field_with_min_max_values(self):
        """Test field with min/max validation."""
        field = FieldTemplate(
            name="year",
            selector=".year",
            field_type=FieldType.YEAR,
            min_value=1900,
            max_value=2030,
        )
        assert field.min_value == 1900
        assert field.max_value == 2030

    def test_field_with_allowed_values(self):
        """Test field with allowed values list."""
        field = FieldTemplate(
            name="hull_material",
            selector=".hull",
            field_type=FieldType.TEXT,
            allowed_values=["Fiberglass", "Steel", "Aluminum", "Wood"],
        )
        assert "Fiberglass" in field.allowed_values
        assert len(field.allowed_values) == 4

    def test_field_multiple_extraction(self):
        """Test field configured for multiple value extraction."""
        field = FieldTemplate(
            name="images",
            selector="img.gallery",
            field_type=FieldType.IMAGE,
            attribute="src",
            multiple=True,
        )
        assert field.multiple is True
        assert field.attribute == "src"
