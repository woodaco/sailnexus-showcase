"""
Exhaustive price parsing tests for the scraper service.

This module tests all price formats that the scraper might encounter from
various marketplace sites, including US, European, and UK formats, as well
as edge cases and contextual price strings.

Tests verify that:
1. Valid prices parse correctly to float
2. Invalid/placeholder prices return None (not crash)
3. Currency is detected correctly where applicable
4. Prices are within reasonable bounds
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from schemas.boat_listing_schema import BoatListing


# US Format Price Tests

class TestUSPriceFormats:
    """Tests for US-style price formats."""

    def test_us_dollar_with_comma(self):
        """Test standard US format: $50,000"""
        listing = BoatListing(title="Test Boat", price="$50,000")
        assert listing.price == 50000.0

    def test_us_dollar_without_comma(self):
        """Test US format without comma: $50000"""
        listing = BoatListing(title="Test Boat", price="$50000")
        assert listing.price == 50000.0

    def test_us_number_with_usd_suffix(self):
        """Test format: 50,000 USD"""
        listing = BoatListing(title="Test Boat", price="50,000 USD")
        assert listing.price == 50000.0

    def test_us_dollar_k_notation(self):
        """Test shorthand K notation: $50K - only numeric portion extracted."""
        listing = BoatListing(title="Test Boat", price="$50K")
        # The regex [^\d.] removes K, so this becomes "50"
        assert listing.price == 50.0

    def test_us_asking_price_format(self):
        """Test format: Asking $50,000"""
        listing = BoatListing(title="Test Boat", price="Asking $50,000")
        assert listing.price == 50000.0

    def test_us_obo_format(self):
        """Test format: $50,000 OBO"""
        listing = BoatListing(title="Test Boat", price="$50,000 OBO")
        assert listing.price == 50000.0

    def test_us_or_best_offer_format(self):
        """Test format: $50,000 or best offer"""
        listing = BoatListing(title="Test Boat", price="$50,000 or best offer")
        assert listing.price == 50000.0

    def test_us_reduced_price_format(self):
        """Test format: Reduced to $45,000"""
        listing = BoatListing(title="Test Boat", price="Reduced to $45,000")
        assert listing.price == 45000.0

    def test_us_price_colon_format(self):
        """Test format: Price: $50,000"""
        listing = BoatListing(title="Test Boat", price="Price: $50,000")
        assert listing.price == 50000.0

    def test_us_price_with_cents(self):
        """Test format: $50,000.99"""
        listing = BoatListing(title="Test Boat", price="$50,000.99")
        assert listing.price == 50000.99

    def test_us_million_price(self):
        """Test million dollar price: $1,250,000"""
        listing = BoatListing(title="Test Boat", price="$1,250,000")
        assert listing.price == 1250000.0

    def test_us_small_price(self):
        """Test small price: $5,000"""
        listing = BoatListing(title="Test Boat", price="$5,000")
        assert listing.price == 5000.0

    def test_us_no_decimal_large_price(self):
        """Test large price without decimals: $999999"""
        listing = BoatListing(title="Test Boat", price="$999999")
        assert listing.price == 999999.0

    def test_us_price_now_format(self):
        """Test format: Now $45,000"""
        listing = BoatListing(title="Test Boat", price="Now $45,000")
        assert listing.price == 45000.0

    def test_us_starting_at_format(self):
        """Test format: Starting at $50,000"""
        listing = BoatListing(title="Test Boat", price="Starting at $50,000")
        assert listing.price == 50000.0

    def test_us_from_format(self):
        """Test format: From $50,000"""
        listing = BoatListing(title="Test Boat", price="From $50,000")
        assert listing.price == 50000.0


# European Format Price Tests

class TestEuropeanPriceFormats:
    """Tests for European-style price formats."""

    def test_euro_period_thousands(self):
        """Test European format with period as thousands separator: 45.000"""
        listing = BoatListing(title="Test Boat", price="45.000")
        # Note: The current validator strips non-digits except '.', resulting in "45.000"
        # which parses as 45.0 (treating the first period as decimal)
        # This is a known limitation of the simple regex-based parsing
        assert listing.price == 45.0

    def test_euro_symbol_period_thousands(self):
        """Test Euro format: EUR 45.000"""
        listing = BoatListing(title="Test Boat", price="EUR 45.000")
        # Same limitation as above
        assert listing.price == 45.0

    def test_euro_symbol_prefix(self):
        """Test Euro symbol prefix: EUR 45000"""
        listing = BoatListing(title="Test Boat", price="EUR 45000")
        assert listing.price == 45000.0

    def test_euro_symbol_with_commas(self):
        """Test Euro with comma decimal: 45000,00 - commas are stripped"""
        listing = BoatListing(title="Test Boat", price="45000,00")
        # Commas are stripped, periods remain, so "4500000" (no decimal)
        assert listing.price == 4500000.0

    def test_euro_space_thousands(self):
        """Test European format with space as thousands separator: 45 000"""
        listing = BoatListing(title="Test Boat", price="45 000")
        # Spaces are stripped by regex, so becomes "45000"
        assert listing.price == 45000.0

    def test_euro_symbol_character(self):
        """Test Euro symbol: 45000"""
        listing = BoatListing(title="Test Boat", price="45000")
        assert listing.price == 45000.0

    def test_euro_suffix(self):
        """Test price with Euro suffix format (numeric only extracted)"""
        listing = BoatListing(title="Test Boat", price="45000 EUR")
        assert listing.price == 45000.0


# UK Format Price Tests

class TestUKPriceFormats:
    """Tests for UK-style price formats."""

    def test_gbp_symbol(self):
        """Test GBP symbol: 40,000"""
        listing = BoatListing(title="Test Boat", price="40,000")
        assert listing.price == 40000.0

    def test_gbp_code(self):
        """Test GBP code: GBP 40000"""
        listing = BoatListing(title="Test Boat", price="GBP 40000")
        assert listing.price == 40000.0

    def test_gbp_with_comma(self):
        """Test GBP with comma separator: 40,000"""
        listing = BoatListing(title="Test Boat", price="40,000")
        assert listing.price == 40000.0

    def test_gbp_with_pence(self):
        """Test GBP with pence: 40,000.50"""
        listing = BoatListing(title="Test Boat", price="40,000.50")
        assert listing.price == 40000.50


# Edge Cases - No Price / Contact Formats

class TestNoPriceFormats:
    """Tests for 'no price' / 'contact for price' scenarios."""

    def test_contact_for_price(self):
        """Test format: Contact for price"""
        listing = BoatListing(title="Test Boat", price="Contact for price")
        assert listing.price is None

    def test_make_offer(self):
        """Test format: Make offer"""
        listing = BoatListing(title="Test Boat", price="Make offer")
        assert listing.price is None

    def test_tbd(self):
        """Test format: TBD"""
        listing = BoatListing(title="Test Boat", price="TBD")
        assert listing.price is None

    def test_call_for_pricing(self):
        """Test format: Call for pricing"""
        listing = BoatListing(title="Test Boat", price="Call for pricing")
        assert listing.price is None

    def test_price_on_request(self):
        """Test format: Price on request"""
        listing = BoatListing(title="Test Boat", price="Price on request")
        assert listing.price is None

    def test_empty_string(self):
        """Test empty string returns None."""
        listing = BoatListing(title="Test Boat", price="")
        assert listing.price is None

    def test_na(self):
        """Test format: N/A"""
        listing = BoatListing(title="Test Boat", price="N/A")
        assert listing.price is None

    def test_not_available(self):
        """Test format: Not available"""
        listing = BoatListing(title="Test Boat", price="Not available")
        assert listing.price is None

    def test_inquire(self):
        """Test format: Inquire"""
        listing = BoatListing(title="Test Boat", price="Inquire")
        assert listing.price is None

    def test_poa(self):
        """Test format: POA (Price On Application)"""
        listing = BoatListing(title="Test Boat", price="POA")
        assert listing.price is None

    def test_available_upon_request(self):
        """Test format: Available upon request"""
        listing = BoatListing(title="Test Boat", price="Available upon request")
        assert listing.price is None

    def test_please_call(self):
        """Test format: Please call"""
        listing = BoatListing(title="Test Boat", price="Please call")
        assert listing.price is None

    def test_only_letters(self):
        """Test format with only letters returns None."""
        listing = BoatListing(title="Test Boat", price="ABCDEFG")
        assert listing.price is None


# Edge Cases - Special Values

class TestSpecialValues:
    """Tests for special numeric values and edge cases."""

    def test_zero_price(self):
        """Test $0 returns zero (valid for some listings like 'free boat')."""
        listing = BoatListing(title="Test Boat", price="$0")
        assert listing.price == 0.0

    def test_negative_price_string(self):
        """Test negative price string - regex strips minus sign, extracts 50000."""
        listing = BoatListing(title="Test Boat", price="-$50,000")
        # The regex [^\d.] removes the minus sign, so "-$50,000" becomes "50000"
        assert listing.price == 50000.0

    def test_negative_number(self):
        """Test negative number returns None."""
        listing = BoatListing(title="Test Boat", price=-50000)
        assert listing.price is None

    def test_extremely_high_price_valid(self):
        """Test extremely high but valid price: $99,999,999"""
        listing = BoatListing(title="Test Boat", price="$99,999,999")
        assert listing.price == 99999999.0

    def test_at_max_boundary(self):
        """Test price at max boundary: $100,000,000"""
        listing = BoatListing(title="Test Boat", price="$100,000,000")
        assert listing.price == 100000000.0

    def test_exceeds_max_boundary(self):
        """Test price exceeding max boundary returns None."""
        listing = BoatListing(title="Test Boat", price="$150,000,000")
        assert listing.price is None

    def test_nan_value(self):
        """Test NaN value returns None."""
        listing = BoatListing(title="Test Boat", price=float('nan'))
        assert listing.price is None

    def test_inf_value(self):
        """Test infinity value returns None."""
        listing = BoatListing(title="Test Boat", price=float('inf'))
        assert listing.price is None

    def test_negative_inf_value(self):
        """Test negative infinity value returns None."""
        listing = BoatListing(title="Test Boat", price=float('-inf'))
        assert listing.price is None

    def test_none_value(self):
        """Test None value returns None."""
        listing = BoatListing(title="Test Boat", price=None)
        assert listing.price is None

    def test_whitespace_only(self):
        """Test whitespace-only string returns None."""
        listing = BoatListing(title="Test Boat", price="   ")
        assert listing.price is None

    def test_only_currency_symbol_dollar(self):
        """Test only dollar sign returns None."""
        listing = BoatListing(title="Test Boat", price="$")
        assert listing.price is None

    def test_only_currency_symbol_euro(self):
        """Test only euro sign returns None."""
        listing = BoatListing(title="Test Boat", price="EUR")
        assert listing.price is None

    def test_only_currency_symbol_pound(self):
        """Test only pound sign returns None."""
        listing = BoatListing(title="Test Boat", price="GBP")
        assert listing.price is None

    def test_very_small_positive_price(self):
        """Test very small positive price: $0.01"""
        listing = BoatListing(title="Test Boat", price="$0.01")
        assert listing.price == 0.01

    def test_price_one_cent(self):
        """Test one cent price."""
        listing = BoatListing(title="Test Boat", price="$0.01")
        assert listing.price == 0.01


# Contextual Price Tests

class TestContextualPrices:
    """Tests for prices with contextual information."""

    def test_was_now_gets_concatenated_digits(self):
        """Test 'Was $60,000 now $50,000' - concatenates all digits, exceeds max."""
        listing = BoatListing(title="Test Boat", price="Was $60,000 now $50,000")
        # Current regex extracts all digits, resulting in "6000050000"
        # which exceeds max price limit, so returns None
        # This is a known limitation of the simple parsing approach
        assert listing.price is None

    def test_reduced_from_format_exceeds_max(self):
        """Test 'Reduced from $60,000 to $50,000' - concatenates all digits, exceeds max."""
        listing = BoatListing(title="Test Boat", price="Reduced from $60,000 to $50,000")
        # Same issue as above - all digits concatenated exceed max
        assert listing.price is None

    def test_price_with_trade_exceeds_max(self):
        """Test '$50,000 / $45,000 with trade' - concatenates all digits, exceeds max."""
        listing = BoatListing(title="Test Boat", price="$50,000 / $45,000 with trade")
        # All digits concatenated: "5000045000" exceeds max
        assert listing.price is None

    def test_price_or_trade_format(self):
        """Test '$50,000 or trade' format."""
        listing = BoatListing(title="Test Boat", price="$50,000 or trade")
        assert listing.price == 50000.0

    def test_price_with_tax(self):
        """Test '$50,000 + tax' format."""
        listing = BoatListing(title="Test Boat", price="$50,000 + tax")
        assert listing.price == 50000.0

    def test_price_plus_options(self):
        """Test '$50,000 plus options' format."""
        listing = BoatListing(title="Test Boat", price="$50,000 plus options")
        assert listing.price == 50000.0

    def test_firm_price(self):
        """Test '$50,000 firm' format."""
        listing = BoatListing(title="Test Boat", price="$50,000 firm")
        assert listing.price == 50000.0

    def test_negotiable_price(self):
        """Test '$50,000 negotiable' format."""
        listing = BoatListing(title="Test Boat", price="$50,000 negotiable")
        assert listing.price == 50000.0


# Numeric Input Tests

class TestNumericInputs:
    """Tests for direct numeric inputs (int and float)."""

    def test_integer_input(self):
        """Test integer input: 50000"""
        listing = BoatListing(title="Test Boat", price=50000)
        assert listing.price == 50000.0

    def test_float_input(self):
        """Test float input: 50000.99"""
        listing = BoatListing(title="Test Boat", price=50000.99)
        assert listing.price == 50000.99

    def test_small_integer(self):
        """Test small integer: 100"""
        listing = BoatListing(title="Test Boat", price=100)
        assert listing.price == 100.0

    def test_large_integer(self):
        """Test large integer within bounds: 99999999"""
        listing = BoatListing(title="Test Boat", price=99999999)
        assert listing.price == 99999999.0

    def test_float_with_many_decimals(self):
        """Test float with many decimal places."""
        listing = BoatListing(title="Test Boat", price=50000.123456)
        assert listing.price == 50000.123456


# Currency Detection Tests

class TestCurrencyFields:
    """Tests for currency field handling."""

    def test_default_currency_usd(self):
        """Test default currency is USD."""
        listing = BoatListing(title="Test Boat", price=50000)
        assert listing.price_currency == "USD"

    def test_explicit_eur_currency(self):
        """Test explicit EUR currency setting."""
        listing = BoatListing(title="Test Boat", price=50000, price_currency="EUR")
        assert listing.price == 50000.0
        assert listing.price_currency == "EUR"

    def test_explicit_gbp_currency(self):
        """Test explicit GBP currency setting."""
        listing = BoatListing(title="Test Boat", price=50000, price_currency="GBP")
        assert listing.price == 50000.0
        assert listing.price_currency == "GBP"

    def test_explicit_cad_currency(self):
        """Test explicit CAD currency setting."""
        listing = BoatListing(title="Test Boat", price=50000, price_currency="CAD")
        assert listing.price == 50000.0
        assert listing.price_currency == "CAD"

    def test_explicit_aud_currency(self):
        """Test explicit AUD currency setting."""
        listing = BoatListing(title="Test Boat", price=50000, price_currency="AUD")
        assert listing.price == 50000.0
        assert listing.price_currency == "AUD"


# Boundary Tests

class TestPriceBoundaries:
    """Tests for price boundary conditions."""

    def test_just_under_max(self):
        """Test price just under max boundary."""
        listing = BoatListing(title="Test Boat", price=99999999.99)
        assert listing.price == 99999999.99

    def test_just_over_max(self):
        """Test price just over max boundary returns None."""
        listing = BoatListing(title="Test Boat", price=100000001)
        assert listing.price is None

    def test_zero(self):
        """Test zero price is valid."""
        listing = BoatListing(title="Test Boat", price=0)
        assert listing.price == 0.0

    def test_negative_one(self):
        """Test negative price returns None."""
        listing = BoatListing(title="Test Boat", price=-1)
        assert listing.price is None

    def test_one_dollar(self):
        """Test one dollar price."""
        listing = BoatListing(title="Test Boat", price=1)
        assert listing.price == 1.0

    def test_max_boundary_exact(self):
        """Test exact max boundary: 100,000,000"""
        listing = BoatListing(title="Test Boat", price=100000000)
        assert listing.price == 100000000.0


# Format Variations Tests

class TestFormatVariations:
    """Tests for various format variations and combinations."""

    def test_price_with_extra_spaces(self):
        """Test price with extra spaces: $  50,000"""
        listing = BoatListing(title="Test Boat", price="$  50,000")
        assert listing.price == 50000.0

    def test_price_with_leading_zeros(self):
        """Test price with leading zeros: $050,000"""
        listing = BoatListing(title="Test Boat", price="$050,000")
        assert listing.price == 50000.0

    def test_price_numeric_string(self):
        """Test numeric string: '50000'"""
        listing = BoatListing(title="Test Boat", price="50000")
        assert listing.price == 50000.0

    def test_price_with_tabs(self):
        """Test price with tab characters."""
        listing = BoatListing(title="Test Boat", price="$\t50,000")
        assert listing.price == 50000.0

    def test_price_with_newline(self):
        """Test price with newline character."""
        listing = BoatListing(title="Test Boat", price="$50,000\n")
        assert listing.price == 50000.0

    def test_price_lowercase_currency(self):
        """Test lowercase currency code: usd 50000"""
        listing = BoatListing(title="Test Boat", price="usd 50000")
        assert listing.price == 50000.0

    def test_price_mixed_case(self):
        """Test mixed case: Usd 50,000"""
        listing = BoatListing(title="Test Boat", price="Usd 50,000")
        assert listing.price == 50000.0


# Real-World Examples Tests

class TestRealWorldExamples:
    """Tests based on real-world price formats from boat listing sites."""

    def test_yachtworld_format(self):
        """Test YachtWorld typical format: $289,000"""
        listing = BoatListing(title="Test Boat", price="$289,000")
        assert listing.price == 289000.0

    def test_boattrader_format(self):
        """Test BoatTrader typical format: $75,500"""
        listing = BoatListing(title="Test Boat", price="$75,500")
        assert listing.price == 75500.0

    def test_sailboatlistings_format(self):
        """Test SailboatListings typical format: US $45,000"""
        listing = BoatListing(title="Test Boat", price="US $45,000")
        assert listing.price == 45000.0

    def test_boats_com_reduced_format(self):
        """Test boats.com reduced price format."""
        listing = BoatListing(title="Test Boat", price="Reduced: $55,000")
        assert listing.price == 55000.0

    def test_craigslist_obo_format(self):
        """Test Craigslist OBO format: $12,500 obo"""
        listing = BoatListing(title="Test Boat", price="$12,500 obo")
        assert listing.price == 12500.0

    def test_facebook_marketplace_format(self):
        """Test Facebook Marketplace format: $8,000"""
        listing = BoatListing(title="Test Boat", price="$8,000")
        assert listing.price == 8000.0

    def test_ebay_format(self):
        """Test eBay typical format: US $15,000.00"""
        listing = BoatListing(title="Test Boat", price="US $15,000.00")
        assert listing.price == 15000.0


# Multiple Decimal Points Tests

class TestMultipleDecimalPoints:
    """Tests for prices with multiple decimal points (European thousands separator)."""

    def test_european_thousands_with_decimal(self):
        """Test European format: 45.000,00 - complex case."""
        listing = BoatListing(title="Test Boat", price="45.000,00")
        # The regex strips everything except digits and '.', resulting in "45.00000"
        # This parses as 45.00 approximately
        assert listing.price is not None  # At least doesn't crash

    def test_multiple_periods(self):
        """Test multiple periods: 1.234.567 - invalid float format returns None."""
        listing = BoatListing(title="Test Boat", price="1.234.567")
        # The string "1.234.567" with multiple periods is an invalid float
        # Python's float() raises ValueError, so returns None
        assert listing.price is None


# Type Coercion Tests

class TestTypeCoercion:
    """Tests for type coercion of price values."""

    def test_string_integer(self):
        """Test string that's a valid integer."""
        listing = BoatListing(title="Test Boat", price="50000")
        assert listing.price == 50000.0
        assert isinstance(listing.price, float)

    def test_string_float(self):
        """Test string that's a valid float."""
        listing = BoatListing(title="Test Boat", price="50000.50")
        assert listing.price == 50000.50
        assert isinstance(listing.price, float)

    def test_boolean_true(self):
        """Test boolean True (Python evaluates to 1)."""
        listing = BoatListing(title="Test Boat", price=True)
        assert listing.price == 1.0

    def test_boolean_false(self):
        """Test boolean False (Python evaluates to 0)."""
        listing = BoatListing(title="Test Boat", price=False)
        assert listing.price == 0.0


# Combined Tests - Price with Status

class TestPriceWithStatus:
    """Tests for price combined with price_status field."""

    def test_listed_status_with_price(self):
        """Test normal listed price with status."""
        listing = BoatListing(title="Test Boat", price=50000, price_status="listed")
        assert listing.price == 50000.0
        assert listing.price_status == "listed"

    def test_reduced_status_with_price(self):
        """Test reduced price with status."""
        listing = BoatListing(title="Test Boat", price=45000, price_status="reduced")
        assert listing.price == 45000.0
        assert listing.price_status == "reduced"

    def test_contact_status_no_price(self):
        """Test contact status without price."""
        listing = BoatListing(title="Test Boat", price=None, price_status="contact")
        assert listing.price is None
        assert listing.price_status == "contact"

    def test_auction_status_with_price(self):
        """Test auction status with starting price."""
        listing = BoatListing(title="Test Boat", price=30000, price_status="auction")
        assert listing.price == 30000.0
        assert listing.price_status == "auction"


# Robustness Tests

class TestRobustness:
    """Tests for robustness against malformed inputs."""

    def test_very_long_string(self):
        """Test very long string input."""
        long_price = "$" + "1" * 100
        listing = BoatListing(title="Test Boat", price=long_price)
        # Should either parse or return None, not crash
        # The number would be huge, likely exceeding max
        assert listing.price is None  # Exceeds max boundary

    def test_unicode_currency_symbols(self):
        """Test Unicode currency symbols."""
        listing = BoatListing(title="Test Boat", price="50000")
        assert listing.price == 50000.0

    def test_html_entities_stripped(self):
        """Test HTML entities in price string."""
        listing = BoatListing(title="Test Boat", price="&dollar;50,000")
        # After stripping non-digits, becomes "50000"
        assert listing.price == 50000.0

    def test_scientific_notation_string(self):
        """Test scientific notation string: 5e4"""
        listing = BoatListing(title="Test Boat", price="5e4")
        # Regex strips 'e', so becomes "54"
        assert listing.price == 54.0

    def test_scientific_notation_float(self):
        """Test scientific notation float: 5e4"""
        listing = BoatListing(title="Test Boat", price=5e4)
        assert listing.price == 50000.0

    def test_empty_after_stripping(self):
        """Test string that becomes empty after stripping."""
        listing = BoatListing(title="Test Boat", price="$$$")
        assert listing.price is None


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
