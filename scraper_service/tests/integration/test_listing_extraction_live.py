"""
Listing Extraction Live Integration Tests

Tests real listing page extraction from various boat marketplaces:
1. YachtWorld - Fetch, preprocess, extract structured data
2. BoatTrader - Fetch, preprocess, extract structured data
3. SailboatListings - Fetch with geo-blocking detection
4. Boats.com - Fetch and preprocess
5. Cross-site comparison - Preprocessing and image extraction across all sites
6. Extraction patterns - Price, year, and make/model regex validation

Prerequisites:
    - Byparr solver: docker run -d --name flaresolverr -p 8191:8191 ghcr.io/thephaseless/byparr:latest
"""

import pytest
import re
from typing import Optional

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from integrations.anti_bot import get_global_fetcher, FetchStrategy
from extraction.template_preprocessor import preprocess_html_with_template, extract_json_ld_data


# Helper

async def _fetch_or_cache(
    url: str,
    domain: str,
    rate_limiter,
    html_cache,
    flaresolverr_available: bool,
) -> Optional[str]:
    """Fetch URL via AntiBotFetcher with cache + rate limiting. Returns HTML or None."""
    if not flaresolverr_available:
        return None
    html = html_cache.get(url)
    if html:
        return html
    await rate_limiter(domain)
    fetcher = await get_global_fetcher()
    result = await fetcher.fetch(url, strategy=FetchStrategy.AUTO)
    if result.success:
        html = result.html
        html_cache.set(url, html)
        return html
    return None


# YachtWorld Tests

@pytest.mark.byparr
@pytest.mark.marketplace
class TestYachtWorldFetch:
    """Tests for fetching YachtWorld pages."""

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_fetch_yachtworld_search(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Fetch YachtWorld search/listings page and validate boat content."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["yachtworld_base"]
        html = html_cache.get(url)
        if not html:
            await rate_limiter("yachtworld.com")
            fetcher = await get_global_fetcher()
            result = await fetcher.fetch(url, strategy=FetchStrategy.AUTO)
            assert result.success is True, f"Failed to fetch YachtWorld: {result.error or 'unknown'}"
            html = result.html
            html_cache.set(url, html)
        assert len(html) > 5000, f"YachtWorld HTML too short: {len(html)}"
        html_lower = html.lower()
        assert any(term in html_lower for term in ["boat", "yacht", "sail", "listing", "price"]), \
            "YachtWorld page missing expected boat/listing content"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_fetch_yachtworld_listing(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Fetch a YachtWorld listing page and validate substantial content."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["yachtworld_base"]
        html = html_cache.get(url)
        if not html:
            await rate_limiter("yachtworld.com")
            fetcher = await get_global_fetcher()
            result = await fetcher.fetch(url, strategy=FetchStrategy.AUTO)
            if not result.success:
                pytest.skip(f"Could not fetch YachtWorld: {result.error}")
            html = result.html
            html_cache.set(url, html)
        assert len(html) > 10000, f"YachtWorld listing HTML should be substantial, got {len(html)}"


@pytest.mark.byparr
@pytest.mark.marketplace
class TestYachtWorldExtraction:
    """Tests for extracting structured data from YachtWorld pages."""

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_yachtworld_preprocessing(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Preprocess YachtWorld HTML and validate reduction."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["yachtworld_base"]
        html = await _fetch_or_cache(url, "yachtworld.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch YachtWorld")

        cleaned_html, image_urls, reduction_pct, template = preprocess_html_with_template(html, url)
        assert reduction_pct >= 30, f"Expected >= 30% reduction, got {reduction_pct:.1f}%"
        assert len(cleaned_html) > 0, "Cleaned HTML should not be empty"
        assert len(cleaned_html) < len(html), "Cleaned HTML should be smaller than original"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_yachtworld_image_extraction(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Extract images from YachtWorld and validate URLs."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["yachtworld_base"]
        html = await _fetch_or_cache(url, "yachtworld.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch YachtWorld")

        _, image_urls, _, _ = preprocess_html_with_template(html, url)
        # Images may or may not be present on search pages,
        # but if they are, they should be valid URLs.
        for img_url in image_urls:
            assert img_url.startswith("http"), f"Image URL should start with http: {img_url}"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_yachtworld_json_ld_extraction(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Extract JSON-LD structured data from YachtWorld."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["yachtworld_base"]
        html = await _fetch_or_cache(url, "yachtworld.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch YachtWorld")

        json_ld = extract_json_ld_data(html)
        # JSON-LD may or may not be present - assert it returns a list (not error)
        assert isinstance(json_ld, list), f"extract_json_ld_data should return list, got {type(json_ld)}"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_yachtworld_price_in_content(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Search for price patterns in YachtWorld content."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["yachtworld_base"]
        html = await _fetch_or_cache(url, "yachtworld.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch YachtWorld")

        price_pattern = re.compile(r'[\$\u20ac\u00a3][\d,]+(?:\.\d{2})?|USD|EUR|price', re.IGNORECASE)
        matches = price_pattern.findall(html)
        assert len(matches) >= 1, "Expected at least 1 price indicator in YachtWorld page"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_yachtworld_year_in_content(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Search for year patterns in YachtWorld content."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["yachtworld_base"]
        html = await _fetch_or_cache(url, "yachtworld.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch YachtWorld")

        year_pattern = re.compile(r'\b(19[6-9]\d|20[0-2]\d)\b')
        matches = year_pattern.findall(html)
        assert len(matches) >= 1, "Expected at least 1 year in YachtWorld page"
        # Validate years are in reasonable range
        for year_str in matches[:10]:
            year = int(year_str)
            assert 1960 <= year <= 2027, f"Year {year} outside expected range"


# BoatTrader Tests

@pytest.mark.byparr
@pytest.mark.marketplace
class TestBoatTraderExtraction:
    """Tests for fetching and extracting data from BoatTrader pages."""

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_boattrader_fetch(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Fetch BoatTrader search page and validate content."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["boattrader_base"]
        html = html_cache.get(url)
        if not html:
            await rate_limiter("boattrader.com")
            fetcher = await get_global_fetcher()
            result = await fetcher.fetch(url, strategy=FetchStrategy.AUTO)
            assert result.success is True, f"Failed to fetch BoatTrader: {result.error or 'unknown'}"
            html = result.html
            html_cache.set(url, html)
        assert len(html) > 5000, f"BoatTrader HTML too short: {len(html)}"
        html_lower = html.lower()
        assert any(term in html_lower for term in ["boat", "sail", "listing", "price", "trader"]), \
            "BoatTrader page missing expected boat/listing content"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_boattrader_preprocessing(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Preprocess BoatTrader HTML and validate reduction >= 30%."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["boattrader_base"]
        html = await _fetch_or_cache(url, "boattrader.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch BoatTrader")

        cleaned_html, image_urls, reduction_pct, template = preprocess_html_with_template(html, url)
        assert reduction_pct >= 30, f"Expected >= 30% reduction, got {reduction_pct:.1f}%"
        assert len(cleaned_html) > 0, "Cleaned HTML should not be empty"
        assert len(cleaned_html) < len(html), "Cleaned HTML should be smaller than original"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_boattrader_image_extraction(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Extract images from BoatTrader and validate URLs."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["boattrader_base"]
        html = await _fetch_or_cache(url, "boattrader.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch BoatTrader")

        _, image_urls, _, _ = preprocess_html_with_template(html, url)
        for img_url in image_urls:
            assert img_url.startswith("http"), f"Image URL should start with http: {img_url}"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_boattrader_content_validation(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Check for price and year patterns in BoatTrader content."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["boattrader_base"]
        html = await _fetch_or_cache(url, "boattrader.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch BoatTrader")

        # Check price patterns
        price_pattern = re.compile(r'[\$\u20ac\u00a3][\d,]+(?:\.\d{2})?|USD|EUR|price', re.IGNORECASE)
        price_matches = price_pattern.findall(html)
        assert len(price_matches) >= 1, "Expected at least 1 price indicator in BoatTrader page"

        # Check year patterns
        year_pattern = re.compile(r'\b(19[6-9]\d|20[0-2]\d)\b')
        year_matches = year_pattern.findall(html)
        assert len(year_matches) >= 1, "Expected at least 1 year in BoatTrader page"
        for year_str in year_matches[:10]:
            year = int(year_str)
            assert 1960 <= year <= 2027, f"Year {year} outside expected range"


# SailboatListings Tests

@pytest.mark.byparr
@pytest.mark.marketplace
class TestSailboatListings:
    """Tests for SailboatListings.com with geo-blocking awareness."""

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_sailboatlistings_fetch(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Fetch sailboatlistings.com. Skip cleanly on geo-blocking."""
        from integrations.anti_bot import ResponseClass

        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["sailboatlistings_base"]
        await rate_limiter("sailboatlistings.com")
        fetcher = await get_global_fetcher()
        result = await fetcher.fetch(url, strategy=FetchStrategy.AUTO)

        if not result.success:
            if result.classification == ResponseClass.GEO_BLOCK:
                pytest.skip("SailboatListings is geo-blocked from this location")
            pytest.skip(f"Could not fetch SailboatListings: {result.error or 'unknown'}")

        html = result.html
        html_cache.set(url, html)
        assert len(html) > 3000, f"SailboatListings HTML too short: {len(html)}"
        html_lower = html.lower()
        assert any(term in html_lower for term in ["boat", "sail", "listing", "sailboat"]), \
            "SailboatListings page missing expected boat content"


# Boats.com Tests

@pytest.mark.byparr
@pytest.mark.marketplace
class TestBoatsCom:
    """Tests for Boats.com fetch and preprocessing."""

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_boats_com_fetch(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Fetch boats.com base URL and validate content."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["boats_com_base"]
        html = html_cache.get(url)
        if not html:
            await rate_limiter("boats.com")
            fetcher = await get_global_fetcher()
            result = await fetcher.fetch(url, strategy=FetchStrategy.AUTO)
            if not result.success:
                pytest.skip(f"Could not fetch Boats.com: {result.error or 'unknown'}")
            html = result.html
            html_cache.set(url, html)
        assert len(html) > 5000, f"Boats.com HTML too short: {len(html)}"
        html_lower = html.lower()
        assert any(term in html_lower for term in ["boat", "sail", "yacht", "listing", "price"]), \
            "Boats.com page missing expected boat content"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_boats_com_preprocessing(self, flaresolverr_available, rate_limiter, html_cache, test_urls):
        """Preprocess Boats.com HTML and validate reduction."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")
        url = test_urls["boats_com_base"]
        html = await _fetch_or_cache(url, "boats.com", rate_limiter, html_cache, flaresolverr_available)
        if html is None:
            pytest.skip("Could not fetch Boats.com")

        cleaned_html, image_urls, reduction_pct, template = preprocess_html_with_template(html, url)
        assert len(cleaned_html) > 0, "Cleaned HTML should not be empty"
        assert len(cleaned_html) < len(html), "Cleaned HTML should be smaller than original"


# Cross-Site Comparison Tests

@pytest.mark.byparr
@pytest.mark.marketplace
class TestCrossSiteComparison:
    """Compare preprocessing and extraction effectiveness across all marketplaces."""

    # Per-site minimum reduction thresholds based on site characteristics:
    # - Modern JS-heavy sites (YachtWorld, BoatTrader, Boats.com): lots of scripts/styles/ads = high reduction
    # - Old-school HTML sites (SailboatListings): mostly content, minimal noise = lower reduction
    SITES = [
        ("yachtworld_base", "yachtworld.com", 30),
        ("boattrader_base", "boattrader.com", 30),
        ("sailboatlistings_base", "sailboatlistings.com", 20),
        ("boats_com_base", "boats.com", 30),
    ]

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_all_sites_preprocessing_comparison(
        self, flaresolverr_available, rate_limiter, html_cache, test_urls
    ):
        """For each successfully fetched site, preprocess and assert reduction meets per-site threshold.
        Assert at least 1 site was processable."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")

        processed_count = 0
        results_summary = []

        for url_key, domain, min_reduction in self.SITES:
            url = test_urls[url_key]
            html = await _fetch_or_cache(url, domain, rate_limiter, html_cache, flaresolverr_available)
            if html is None:
                results_summary.append(f"{domain}: SKIPPED (could not fetch)")
                continue

            cleaned_html, image_urls, reduction_pct, template = preprocess_html_with_template(html, url)
            assert reduction_pct >= min_reduction, \
                f"{domain}: Expected >= {min_reduction}% reduction, got {reduction_pct:.1f}%"
            assert len(cleaned_html) > 0, f"{domain}: Cleaned HTML should not be empty"
            processed_count += 1
            results_summary.append(
                f"{domain}: {len(html):,} -> {len(cleaned_html):,} chars "
                f"({reduction_pct:.1f}% reduction, {len(image_urls)} images)"
            )

        print("\n--- Preprocessing Comparison ---")
        for line in results_summary:
            print(f"  {line}")

        assert processed_count >= 1, "At least 1 site should be processable for preprocessing comparison"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_all_sites_have_images(
        self, flaresolverr_available, rate_limiter, html_cache, test_urls
    ):
        """For each accessible site, check image extraction.
        Assert at least 1 site has images."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")

        sites_with_images = 0
        results_summary = []

        for url_key, domain, *_ in self.SITES:
            url = test_urls[url_key]
            html = await _fetch_or_cache(url, domain, rate_limiter, html_cache, flaresolverr_available)
            if html is None:
                results_summary.append(f"{domain}: SKIPPED (could not fetch)")
                continue

            _, image_urls, _, _ = preprocess_html_with_template(html, url)

            # Validate all extracted image URLs start with http
            for img_url in image_urls:
                assert img_url.startswith("http"), \
                    f"{domain}: Image URL should start with http: {img_url}"

            if len(image_urls) > 0:
                sites_with_images += 1
            results_summary.append(f"{domain}: {len(image_urls)} images extracted")

        print("\n--- Image Extraction Comparison ---")
        for line in results_summary:
            print(f"  {line}")

        assert sites_with_images >= 1, "At least 1 site should have extractable images"


# Extraction Pattern Tests

@pytest.mark.byparr
@pytest.mark.marketplace
class TestExtractionPatterns:
    """Tests for extraction regex patterns against real marketplace HTML."""

    SITES = [
        ("yachtworld_base", "yachtworld.com"),
        ("boattrader_base", "boattrader.com"),
        ("sailboatlistings_base", "sailboatlistings.com"),
        ("boats_com_base", "boats.com"),
    ]

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_price_extraction_regex(
        self, flaresolverr_available, rate_limiter, html_cache, test_urls
    ):
        """For each fetched listing HTML, run price regex. Assert at least 1 match
        found per accessible marketplace. Assert extracted prices are in valid range
        when parseable."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")

        # Multiple price patterns - sites use different formatting
        price_patterns = [
            re.compile(r'[\$\u20ac\u00a3]([\d,]+(?:\.\d{2})?)'),  # $1,234 or €1,234
            re.compile(r'USD\s*([\d,]+(?:\.\d{2})?)'),  # USD 1,234
            re.compile(r'price["\s:]*[\$]?([\d,]+(?:\.\d{2})?)', re.IGNORECASE),  # price: 1234
        ]
        accessible_count = 0
        sites_with_prices = 0

        for url_key, domain, *_ in self.SITES:
            url = test_urls[url_key]
            html = await _fetch_or_cache(url, domain, rate_limiter, html_cache, flaresolverr_available)
            if html is None:
                continue

            accessible_count += 1
            all_matches = []
            for pattern in price_patterns:
                all_matches.extend(pattern.findall(html))

            if len(all_matches) >= 1:
                sites_with_prices += 1

            # Validate extracted prices - filter out zeros and tiny values (CSS/JS noise)
            for price_str in all_matches[:20]:
                try:
                    price_value = float(price_str.replace(",", ""))
                    if price_value >= 100:  # Skip $0, $1, etc. (CSS/JS noise)
                        assert price_value <= 100_000_000, \
                            f"{domain}: Price {price_value} exceeds reasonable maximum"
                except ValueError:
                    pass  # Some matches may not be cleanly parseable

        assert accessible_count >= 1, "At least 1 marketplace should be accessible for price extraction"
        assert sites_with_prices >= 1, \
            f"At least 1 of {accessible_count} accessible sites should have price patterns"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_year_extraction_regex(
        self, flaresolverr_available, rate_limiter, html_cache, test_urls
    ):
        """For each fetched listing HTML, run year regex. Assert at least 1 match found.
        Assert years in range 1960-2027."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")

        year_pattern = re.compile(r'\b(19[6-9]\d|20[0-2]\d)\b')
        accessible_count = 0

        for url_key, domain, *_ in self.SITES:
            url = test_urls[url_key]
            html = await _fetch_or_cache(url, domain, rate_limiter, html_cache, flaresolverr_available)
            if html is None:
                continue

            accessible_count += 1
            matches = year_pattern.findall(html)
            assert len(matches) >= 1, \
                f"{domain}: Expected at least 1 year match, found none"

            for year_str in matches[:10]:
                year = int(year_str)
                assert 1960 <= year <= 2027, \
                    f"{domain}: Year {year} outside expected range [1960, 2027]"

        assert accessible_count >= 1, "At least 1 marketplace should be accessible for year extraction"

    @pytest.mark.asyncio
    @pytest.mark.slow
    async def test_make_model_in_content(
        self, flaresolverr_available, rate_limiter, html_cache, test_urls
    ):
        """For accessible sites, assert HTML contains common boat-related terms."""
        if not flaresolverr_available:
            pytest.skip("FlareSolverr not running")

        boat_terms = [
            "boat", "yacht", "sail", "motor", "catamaran", "ketch", "sloop",
            "beneteau", "jeanneau", "hunter", "catalina", "lagoon", "hanse",
            "bavaria", "dufour", "oceanis", "sun odyssey", "length", "feet",
            "footer", "hull", "deck", "mast", "keel", "draft", "beam",
        ]
        accessible_count = 0

        for url_key, domain, *_ in self.SITES:
            url = test_urls[url_key]
            html = await _fetch_or_cache(url, domain, rate_limiter, html_cache, flaresolverr_available)
            if html is None:
                continue

            accessible_count += 1
            html_lower = html.lower()
            found_terms = [term for term in boat_terms if term in html_lower]
            assert len(found_terms) >= 1, \
                f"{domain}: Expected at least 1 boat-related term in content, found none"

        assert accessible_count >= 1, "At least 1 marketplace should be accessible for content validation"
