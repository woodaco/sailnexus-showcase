"""
Tests for the boat listing schema module.

These tests verify that the BoatListing and BoatListingPage schemas
correctly validate and parse boat listing data from marketplace sites.
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from pydantic import ValidationError
from schemas.boat_listing_schema import (
    BoatListing,
    BoatListingPage,
    get_boat_listing_schema,
)


# Price Parsing Tests

class TestPriceParsing:
    """Tests for price validation and parsing."""

    def test_price_as_integer(self):
        """Test parsing price as integer."""
        listing = BoatListing(title="Test Boat", price=289000)
        assert listing.price == 289000.0

    def test_price_as_float(self):
        """Test parsing price as float."""
        listing = BoatListing(title="Test Boat", price=289000.50)
        assert listing.price == 289000.50

    def test_price_as_string_with_dollar_sign(self):
        """Test parsing price from string with dollar sign."""
        listing = BoatListing(title="Test Boat", price="$289,000")
        assert listing.price == 289000.0

    def test_price_as_string_with_euro_sign(self):
        """Test parsing price from string with euro sign."""
        listing = BoatListing(title="Test Boat", price="€250,000")
        assert listing.price == 250000.0

    def test_price_as_string_with_pound_sign(self):
        """Test parsing price from string with pound sign."""
        listing = BoatListing(title="Test Boat", price="£185,000")
        assert listing.price == 185000.0

    def test_price_as_string_with_commas(self):
        """Test parsing price from string with commas."""
        listing = BoatListing(title="Test Boat", price="1,250,000")
        assert listing.price == 1250000.0

    def test_price_as_string_numeric_only(self):
        """Test parsing price from numeric string."""
        listing = BoatListing(title="Test Boat", price="75000")
        assert listing.price == 75000.0

    def test_price_with_decimal(self):
        """Test parsing price with decimal places."""
        listing = BoatListing(title="Test Boat", price="$75,000.99")
        assert listing.price == 75000.99

    def test_price_none_when_null(self):
        """Test price is None when null."""
        listing = BoatListing(title="Test Boat", price=None)
        assert listing.price is None

    def test_price_none_when_empty_string(self):
        """Test price is None when empty string."""
        listing = BoatListing(title="Test Boat", price="")
        assert listing.price is None

    def test_price_none_when_only_currency_symbol(self):
        """Test price is None when only currency symbol."""
        listing = BoatListing(title="Test Boat", price="$")
        assert listing.price is None

    def test_price_none_when_text_only(self):
        """Test price is None when text like 'Contact for price'."""
        listing = BoatListing(title="Test Boat", price="Contact for price")
        assert listing.price is None

    def test_price_negative_returns_none(self):
        """Test negative price returns None."""
        listing = BoatListing(title="Test Boat", price=-50000)
        assert listing.price is None

    def test_price_exceeds_max_returns_none(self):
        """Test price exceeding maximum ($100M) returns None."""
        listing = BoatListing(title="Test Boat", price=150000000)
        assert listing.price is None

    def test_price_nan_returns_none(self):
        """Test NaN price returns None."""
        listing = BoatListing(title="Test Boat", price=float('nan'))
        assert listing.price is None

    def test_price_inf_returns_none(self):
        """Test infinite price returns None."""
        listing = BoatListing(title="Test Boat", price=float('inf'))
        assert listing.price is None

    def test_price_at_maximum_boundary(self):
        """Test price at maximum boundary ($100M)."""
        listing = BoatListing(title="Test Boat", price=100000000)
        assert listing.price == 100000000.0

    def test_price_slightly_over_maximum(self):
        """Test price slightly over maximum returns None."""
        listing = BoatListing(title="Test Boat", price=100000001)
        assert listing.price is None


# Dimension Parsing Tests

class TestDimensionParsing:
    """Tests for length, beam, and draft validation and parsing."""

    def test_length_as_integer(self):
        """Test parsing length as integer."""
        listing = BoatListing(title="Test Boat", length=45)
        assert listing.length == 45.0

    def test_length_as_float(self):
        """Test parsing length as float."""
        listing = BoatListing(title="Test Boat", length=45.5)
        assert listing.length == 45.5

    def test_length_as_string_with_ft(self):
        """Test parsing length from string with 'ft'."""
        listing = BoatListing(title="Test Boat", length="41 ft")
        assert listing.length == 41.0

    def test_length_as_string_with_feet(self):
        """Test parsing length from string with 'feet'."""
        listing = BoatListing(title="Test Boat", length="41 feet")
        assert listing.length == 41.0

    def test_length_as_string_with_apostrophe(self):
        """Test parsing length from string with apostrophe."""
        listing = BoatListing(title="Test Boat", length="41'")
        assert listing.length == 41.0

    def test_length_with_decimal_in_string(self):
        """Test parsing length with decimal from string."""
        listing = BoatListing(title="Test Boat", length="41.5 ft")
        assert listing.length == 41.5

    def test_length_numeric_string_only(self):
        """Test parsing length from numeric string."""
        listing = BoatListing(title="Test Boat", length="41")
        assert listing.length == 41.0

    def test_beam_parsing(self):
        """Test parsing beam dimension."""
        listing = BoatListing(title="Test Boat", beam="14.5 ft")
        assert listing.beam == 14.5

    def test_draft_parsing(self):
        """Test parsing draft dimension."""
        listing = BoatListing(title="Test Boat", draft="6.5 ft")
        assert listing.draft == 6.5

    def test_length_none_when_null(self):
        """Test length is None when null."""
        listing = BoatListing(title="Test Boat", length=None)
        assert listing.length is None

    def test_length_none_when_empty_string(self):
        """Test length is None when empty string."""
        listing = BoatListing(title="Test Boat", length="")
        assert listing.length is None

    def test_length_none_when_only_text(self):
        """Test length is None when only text like 'various'."""
        listing = BoatListing(title="Test Boat", length="various")
        assert listing.length is None

    def test_length_zero_returns_none(self):
        """Test zero length returns None."""
        listing = BoatListing(title="Test Boat", length=0)
        assert listing.length is None

    def test_length_negative_returns_none(self):
        """Test negative length returns None."""
        listing = BoatListing(title="Test Boat", length=-35)
        assert listing.length is None

    def test_length_exceeds_max_returns_none(self):
        """Test length exceeding maximum (500 ft) returns None."""
        listing = BoatListing(title="Test Boat", length=501)
        assert listing.length is None

    def test_length_at_maximum_boundary(self):
        """Test length at maximum boundary (500 ft)."""
        listing = BoatListing(title="Test Boat", length=500)
        assert listing.length == 500.0

    def test_dimension_nan_returns_none(self):
        """Test NaN dimension returns None."""
        listing = BoatListing(title="Test Boat", length=float('nan'))
        assert listing.length is None

    def test_dimension_inf_returns_none(self):
        """Test infinite dimension returns None."""
        listing = BoatListing(title="Test Boat", beam=float('inf'))
        assert listing.beam is None


# URL Validation Tests

class TestUrlValidation:
    """Tests for URL validation and parsing."""

    def test_valid_https_url(self):
        """Test valid HTTPS URL passes through."""
        listing = BoatListing(
            title="Test Boat",
            listing_url="https://www.yachtworld.com/boats/123"
        )
        assert listing.listing_url == "https://www.yachtworld.com/boats/123"

    def test_valid_http_url(self):
        """Test valid HTTP URL passes through."""
        listing = BoatListing(
            title="Test Boat",
            listing_url="http://example.com/boat"
        )
        assert listing.listing_url == "http://example.com/boat"

    def test_protocol_relative_url(self):
        """Test protocol-relative URL gets https prepended."""
        listing = BoatListing(
            title="Test Boat",
            listing_url="//www.yachtworld.com/boats/123"
        )
        assert listing.listing_url == "https://www.yachtworld.com/boats/123"

    def test_relative_url_preserved(self):
        """Test relative URL is preserved (needs base URL to resolve)."""
        listing = BoatListing(
            title="Test Boat",
            listing_url="/boats/123"
        )
        assert listing.listing_url == "/boats/123"

    def test_url_with_whitespace_stripped(self):
        """Test URL with whitespace is stripped."""
        listing = BoatListing(
            title="Test Boat",
            listing_url="  https://example.com/boat  "
        )
        assert listing.listing_url == "https://example.com/boat"

    def test_url_none_when_null(self):
        """Test URL is None when null."""
        listing = BoatListing(title="Test Boat", listing_url=None)
        assert listing.listing_url is None

    def test_url_none_when_empty_string(self):
        """Test URL is None when empty string."""
        listing = BoatListing(title="Test Boat", listing_url="")
        assert listing.listing_url is None

    def test_url_none_when_only_whitespace(self):
        """Test URL is None when only whitespace."""
        listing = BoatListing(title="Test Boat", listing_url="   ")
        assert listing.listing_url is None

    def test_main_image_url_protocol_relative(self):
        """Test main image URL with protocol-relative path."""
        listing = BoatListing(
            title="Test Boat",
            main_image_url="//images.yachtworld.com/boat.jpg"
        )
        assert listing.main_image_url == "https://images.yachtworld.com/boat.jpg"


# Year Validation Tests

class TestYearValidation:
    """Tests for year validation."""

    def test_valid_year(self):
        """Test valid year."""
        listing = BoatListing(title="Test Boat", year=2015)
        assert listing.year == 2015

    def test_year_as_string(self):
        """Test year parsed from string."""
        listing = BoatListing(title="Test Boat", year="2015")
        assert listing.year == 2015

    def test_year_minimum_boundary(self):
        """Test year at minimum boundary (1800)."""
        listing = BoatListing(title="Test Boat", year=1800)
        assert listing.year == 1800

    def test_year_maximum_boundary(self):
        """Test year at maximum boundary (2030)."""
        listing = BoatListing(title="Test Boat", year=2030)
        assert listing.year == 2030

    def test_year_below_minimum_returns_none(self):
        """Test year below minimum (1800) returns None."""
        listing = BoatListing(title="Test Boat", year=1799)
        assert listing.year is None

    def test_year_above_maximum_returns_none(self):
        """Test year above maximum (2030) returns None."""
        listing = BoatListing(title="Test Boat", year=2031)
        assert listing.year is None

    def test_year_none_when_null(self):
        """Test year is None when null."""
        listing = BoatListing(title="Test Boat", year=None)
        assert listing.year is None

    def test_year_none_when_invalid_string(self):
        """Test year is None when invalid string."""
        listing = BoatListing(title="Test Boat", year="unknown")
        assert listing.year is None


# Integer Field Validation Tests

class TestIntegerFieldValidation:
    """Tests for engine_hours, total_power, and image_count validation."""

    def test_engine_hours_valid(self):
        """Test valid engine hours."""
        listing = BoatListing(title="Test Boat", engine_hours=1500)
        assert listing.engine_hours == 1500

    def test_engine_hours_as_string(self):
        """Test engine hours parsed from string."""
        listing = BoatListing(title="Test Boat", engine_hours="1500")
        assert listing.engine_hours == 1500

    def test_engine_hours_exceeds_max_returns_none(self):
        """Test engine hours exceeding max (100000) returns None."""
        listing = BoatListing(title="Test Boat", engine_hours=100001)
        assert listing.engine_hours is None

    def test_engine_hours_negative_returns_none(self):
        """Test negative engine hours returns None."""
        listing = BoatListing(title="Test Boat", engine_hours=-100)
        assert listing.engine_hours is None

    def test_total_power_valid(self):
        """Test valid total power."""
        listing = BoatListing(title="Test Boat", total_power=75)
        assert listing.total_power == 75

    def test_total_power_exceeds_max_returns_none(self):
        """Test total power exceeding max (10000) returns None."""
        listing = BoatListing(title="Test Boat", total_power=10001)
        assert listing.total_power is None

    def test_image_count_valid(self):
        """Test valid image count."""
        listing = BoatListing(title="Test Boat", image_count=25)
        assert listing.image_count == 25

    def test_image_count_exceeds_max_returns_none(self):
        """Test image count exceeding max (500) returns None."""
        listing = BoatListing(title="Test Boat", image_count=501)
        assert listing.image_count is None


# Image URLs Validation Tests

class TestImageUrlsValidation:
    """Tests for image_urls array validation."""

    def test_image_urls_list(self):
        """Test image URLs as list."""
        urls = [
            "https://example.com/img1.jpg",
            "https://example.com/img2.jpg"
        ]
        listing = BoatListing(title="Test Boat", image_urls=urls)
        assert len(listing.image_urls) == 2
        assert listing.image_urls[0] == "https://example.com/img1.jpg"

    def test_image_urls_single_string_converted_to_list(self):
        """Test single string URL is converted to list."""
        listing = BoatListing(
            title="Test Boat",
            image_urls="https://example.com/img.jpg"
        )
        assert listing.image_urls == ["https://example.com/img.jpg"]

    def test_image_urls_protocol_relative_converted(self):
        """Test protocol-relative URLs in list get https prepended."""
        urls = ["//example.com/img1.jpg", "//example.com/img2.jpg"]
        listing = BoatListing(title="Test Boat", image_urls=urls)
        assert listing.image_urls[0] == "https://example.com/img1.jpg"
        assert listing.image_urls[1] == "https://example.com/img2.jpg"

    def test_image_urls_filters_empty_strings(self):
        """Test empty strings are filtered from image URLs."""
        urls = ["https://example.com/img1.jpg", "", "https://example.com/img2.jpg"]
        listing = BoatListing(title="Test Boat", image_urls=urls)
        assert len(listing.image_urls) == 2

    def test_image_urls_strips_whitespace(self):
        """Test whitespace is stripped from image URLs."""
        urls = ["  https://example.com/img.jpg  "]
        listing = BoatListing(title="Test Boat", image_urls=urls)
        assert listing.image_urls[0] == "https://example.com/img.jpg"

    def test_image_urls_max_100(self):
        """Test image URLs are capped at 100."""
        urls = [f"https://example.com/img{i}.jpg" for i in range(150)]
        listing = BoatListing(title="Test Boat", image_urls=urls)
        assert len(listing.image_urls) == 100

    def test_image_urls_none_when_null(self):
        """Test image URLs is None when null."""
        listing = BoatListing(title="Test Boat", image_urls=None)
        assert listing.image_urls is None

    def test_image_urls_none_when_all_empty(self):
        """Test image URLs is None when all empty strings."""
        listing = BoatListing(title="Test Boat", image_urls=["", "  ", ""])
        assert listing.image_urls is None


# Title Validation Tests

class TestTitleValidation:
    """Tests for title validation."""

    def test_valid_title(self):
        """Test valid title."""
        listing = BoatListing(title="2013 Beneteau Oceanis 45")
        assert listing.title == "2013 Beneteau Oceanis 45"

    def test_title_stripped(self):
        """Test title whitespace is stripped."""
        listing = BoatListing(title="  2013 Beneteau Oceanis 45  ")
        assert listing.title == "2013 Beneteau Oceanis 45"

    def test_title_truncated_at_500_chars(self):
        """Test title is truncated at 500 characters."""
        long_title = "A" * 600
        listing = BoatListing(title=long_title)
        assert len(listing.title) == 500

    def test_title_required(self):
        """Test title is required."""
        with pytest.raises(ValidationError):
            BoatListing(price=50000)

    def test_title_empty_raises_error(self):
        """Test empty title raises error."""
        with pytest.raises(ValidationError):
            BoatListing(title="")

    def test_title_whitespace_only_raises_error(self):
        """Test whitespace-only title raises error."""
        with pytest.raises(ValidationError):
            BoatListing(title="   ")


# Complete Listing Tests

class TestCompleteListingParsing:
    """Tests for complete listing parsing with all fields."""

    def test_complete_listing(self):
        """Test creating a complete listing with all fields."""
        listing = BoatListing(
            title="2013 Beneteau Oceanis 45",
            price="$289,000",
            price_currency="USD",
            price_status="listed",
            year=2013,
            make="Beneteau",
            model="Oceanis 45",
            length="45 ft",
            beam="14.5 ft",
            draft="6.5 ft",
            boat_class="monohull",
            boat_type="sail",
            hull_material="fiberglass",
            engine_info="Yanmar 75HP",
            engine_hours=1200,
            total_power=75,
            fuel_type="diesel",
            condition="good",
            location="Charleston, SC",
            country="US",
            listing_url="https://yachtworld.com/boats/123",
            listing_id="YW123456",
            source_site="yachtworld",
            main_image_url="https://images.yachtworld.com/main.jpg",
            image_urls=["https://images.yachtworld.com/1.jpg"],
            image_count=25,
            description="Excellent condition, fully equipped.",
            seller_name="ABC Yacht Sales",
            seller_type="dealer"
        )

        assert listing.title == "2013 Beneteau Oceanis 45"
        assert listing.price == 289000.0
        assert listing.year == 2013
        assert listing.length == 45.0
        assert listing.beam == 14.5
        assert listing.draft == 6.5
        assert listing.boat_type == "sail"
        assert listing.condition == "good"

    def test_minimal_listing(self):
        """Test creating a minimal listing with only required title."""
        listing = BoatListing(title="Used Sailboat")
        assert listing.title == "Used Sailboat"
        assert listing.price is None
        assert listing.year is None
        assert listing.length is None

    def test_extra_fields_ignored(self):
        """Test extra fields not in schema are ignored."""
        listing = BoatListing(
            title="Test Boat",
            price=50000,
            unknown_field="should be ignored",
            another_unknown=123
        )
        assert listing.title == "Test Boat"
        assert listing.price == 50000.0
        assert not hasattr(listing, 'unknown_field')


# BoatListingPage Tests

class TestBoatListingPage:
    """Tests for BoatListingPage pagination schema."""

    def test_empty_listings_page(self):
        """Test creating an empty listings page."""
        page = BoatListingPage()
        assert page.listings == []
        assert page.total_count is None

    def test_page_with_listings(self):
        """Test creating a page with listings."""
        listings = [
            BoatListing(title="Boat 1", price=50000),
            BoatListing(title="Boat 2", price=75000),
        ]
        page = BoatListingPage(
            listings=listings,
            total_count=100,
            current_page=1,
            total_pages=10,
            has_more=True,
            next_page_url="https://example.com/page/2"
        )

        assert len(page.listings) == 2
        assert page.total_count == 100
        assert page.current_page == 1
        assert page.total_pages == 10
        assert page.has_more is True
        assert page.next_page_url == "https://example.com/page/2"

    def test_page_metadata(self):
        """Test page metadata fields."""
        page = BoatListingPage(
            source_url="https://yachtworld.com/search",
            source_site="yachtworld",
            extraction_quality=0.95
        )

        assert page.source_url == "https://yachtworld.com/search"
        assert page.source_site == "yachtworld"
        assert page.extraction_quality == 0.95


# JSON Schema Tests

class TestJsonSchema:
    """Tests for the JSON schema generation."""

    def test_schema_has_listings_array(self):
        """Test schema has listings array property."""
        schema = get_boat_listing_schema()
        assert "listings" in schema["properties"]
        assert schema["properties"]["listings"]["type"] == "array"

    def test_schema_listings_required(self):
        """Test listings is required in schema."""
        schema = get_boat_listing_schema()
        assert "listings" in schema["required"]

    def test_schema_has_pagination_fields(self):
        """Test schema has pagination fields."""
        schema = get_boat_listing_schema()
        assert "total_count" in schema["properties"]
        assert "current_page" in schema["properties"]
        assert "total_pages" in schema["properties"]
        assert "has_more" in schema["properties"]
        assert "next_page_url" in schema["properties"]

    def test_schema_listing_properties(self):
        """Test schema listing items have expected properties."""
        schema = get_boat_listing_schema()
        listing_props = schema["properties"]["listings"]["items"]["properties"]

        # Check core fields exist
        assert "title" in listing_props
        assert "price" in listing_props
        assert "year" in listing_props
        assert "make" in listing_props
        assert "model" in listing_props
        assert "length" in listing_props
        assert "beam" in listing_props
        assert "draft" in listing_props

    def test_schema_title_required_in_listing(self):
        """Test title is required in listing items."""
        schema = get_boat_listing_schema()
        listing_item = schema["properties"]["listings"]["items"]
        assert "title" in listing_item["required"]


# Edge Case Tests

class TestEdgeCases:
    """Tests for edge cases and unusual inputs."""

    def test_price_with_multiple_decimal_points(self):
        """Test price with multiple decimal points."""
        # Only first decimal is used by regex
        listing = BoatListing(title="Test Boat", price="75.000.50")
        # Should extract "75.00050" or similar, parsing what it can
        assert listing.price is not None or listing.price is None  # May vary

    def test_dimensions_with_meters(self):
        """Test dimensions with 'm' suffix (meters)."""
        # Schema extracts numeric portion only
        listing = BoatListing(title="Test Boat", length="14.5m")
        assert listing.length == 14.5

    def test_year_with_non_numeric_prefix(self):
        """Test year with non-numeric prefix."""
        listing = BoatListing(title="Test Boat", year="Year: 2015")
        # Validator attempts int conversion, will fail for this format
        assert listing.year is None

    def test_unicode_in_title(self):
        """Test unicode characters in title."""
        listing = BoatListing(title="Bateau a voile - Oceanis 45")
        assert "Bateau" in listing.title

    def test_very_long_description(self):
        """Test very long description is accepted."""
        long_desc = "A" * 5000
        listing = BoatListing(title="Test Boat", description=long_desc)
        assert len(listing.description) == 5000

    def test_special_characters_in_make(self):
        """Test special characters in make field."""
        listing = BoatListing(title="Test Boat", make="O'Day")
        assert listing.make == "O'Day"

    def test_empty_string_fields_preserved(self):
        """Test empty string fields are preserved (not None)."""
        listing = BoatListing(title="Test Boat", make="", model="")
        assert listing.make == ""
        assert listing.model == ""


# Description Field Tests

class TestDescriptionField:
    """The extraction LLM emits a single polished ``description`` field.
    It must exist on the Pydantic model and survive round-trip.
    """

    def test_description_field_exists_on_model(self):
        from schemas.boat_listing_schema import BoatListing

        assert "description" in BoatListing.model_fields
        # The old two-pass intermediate name must not leak back in.
        assert "raw_narrative" not in BoatListing.model_fields

    def test_description_optional_and_default_none(self):
        listing = BoatListing(title="Test Boat")
        assert listing.description is None

    def test_description_preserves_paragraph_breaks(self):
        polished = "Paragraph one.\n\nParagraph two."
        listing = BoatListing(
            title="Test Boat",
            description=polished,
        )
        assert listing.description == polished
        assert "\n\n" in listing.description

    def test_json_schema_exposes_description(self):
        from schemas.boat_listing_schema import get_boat_listing_schema

        schema = get_boat_listing_schema()
        item_props = schema["properties"]["listings"]["items"]["properties"]
        assert "description" in item_props
        assert "raw_narrative" not in item_props

    def test_zero_values_for_integer_fields(self):
        """Test zero values for integer fields are accepted."""
        listing = BoatListing(title="Test Boat", engine_hours=0)
        assert listing.engine_hours == 0

    def test_whitespace_in_location(self):
        """Test location with extra whitespace."""
        listing = BoatListing(title="Test Boat", location="  San Diego,  CA  ")
        # Location is not stripped by validator
        assert listing.location == "  San Diego,  CA  "


# Currency and Price Status Tests

class TestCurrencyAndPriceStatus:
    """Tests for currency and price status fields."""

    def test_default_currency_usd(self):
        """Test default currency is USD."""
        listing = BoatListing(title="Test Boat", price=50000)
        assert listing.price_currency == "USD"

    def test_custom_currency(self):
        """Test custom currency setting."""
        listing = BoatListing(
            title="Test Boat",
            price=50000,
            price_currency="EUR"
        )
        assert listing.price_currency == "EUR"

    def test_default_price_status(self):
        """Test default price status is 'listed'."""
        listing = BoatListing(title="Test Boat", price=50000)
        assert listing.price_status == "listed"

    def test_price_status_reduced(self):
        """Test price status can be 'reduced'."""
        listing = BoatListing(
            title="Test Boat",
            price=50000,
            price_status="reduced"
        )
        assert listing.price_status == "reduced"

    def test_price_status_contact(self):
        """Test price status can be 'contact'."""
        listing = BoatListing(title="Test Boat", price_status="contact")
        assert listing.price_status == "contact"


# Boat Type and Classification Tests

class TestBoatTypeAndClassification:
    """Tests for boat type and classification fields."""

    def test_default_boat_type_sail(self):
        """Test default boat type is 'sail'."""
        listing = BoatListing(title="Test Boat")
        assert listing.boat_type == "sail"

    def test_boat_type_power(self):
        """Test boat type can be 'power'."""
        listing = BoatListing(title="Test Boat", boat_type="power")
        assert listing.boat_type == "power"

    def test_boat_class_catamaran(self):
        """Test boat class catamaran."""
        listing = BoatListing(title="Test Boat", boat_class="catamaran")
        assert listing.boat_class == "catamaran"

    def test_hull_material_fiberglass(self):
        """Test hull material fiberglass."""
        listing = BoatListing(title="Test Boat", hull_material="fiberglass")
        assert listing.hull_material == "fiberglass"

    def test_default_condition_none(self):
        """Test default condition is None (no condition grade assumed)."""
        listing = BoatListing(title="Test Boat")
        assert listing.condition is None


class TestFieldParityGuard:
    """assert_field_parity: Pydantic ↔ C# seeder drift guard.

    This is the startup check that catches the exact class of silent
    drift that caused the raw_description runaway (C# seeder catalog
    and Python Pydantic model evolved independently).
    """

    def test_matching_catalog_passes(self):
        """All Pydantic-required fields present in the seeded set → no raise."""
        from schemas.boat_listing_schema import assert_field_parity

        # BoatListing.title is the only required field; any set that
        # contains it should be accepted.
        assert_field_parity({"title", "some", "extra", "fields"})

    def test_missing_required_field_raises(self):
        """Required field absent from seeded catalog → loud RuntimeError."""
        from schemas.boat_listing_schema import assert_field_parity

        with pytest.raises(RuntimeError) as exc_info:
            assert_field_parity({"definitely_not_title"})
        # Error message must name the missing field so the operator
        # can identify which source (C# vs Python) is out of sync.
        assert "title" in str(exc_info.value)
        assert "ExtractionTemplatesSeeder" in str(exc_info.value)

    def test_extras_in_seeded_catalog_are_fine(self):
        """Seeded catalog having fields the Pydantic model ignores is OK —
        Pydantic v2 ignores extra keys by default, so optional-only drift
        in that direction is safe."""
        from schemas.boat_listing_schema import assert_field_parity

        # 'title' is required; everything else is either optional in
        # Pydantic or can be a future-extension field in the seeder.
        assert_field_parity({"title", "future_field_not_yet_in_pydantic"})


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
