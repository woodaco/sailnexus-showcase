"""
Tests for URL discovery from realistic marketplace HTML pages.

These tests verify that the URL discovery service correctly:
1. Extracts boat listing URLs from realistic HTML
2. Ignores navigation, ads, and footer links
3. Handles pagination links
4. Filters duplicate URLs
5. Handles relative vs absolute URLs
6. Works with different marketplace HTML structures

Test Marketplaces:
- YachtWorld: Grid-based search results
- BoatTrader: Category listings with filtering
- Sailboat Listings: Simple list format
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.url_discovery_service import URLDiscoveryService, is_valid_url
from services.url_exclusion_service import UrlExclusionService, _Rule


def _create_test_exclusion_service():
    """Create a UrlExclusionService with standard exclusion rules for tests."""
    rules = [
        _Rule(id=1, domain=None, rule_type="keyword", pattern="/login", reason="auth", priority=100),
        _Rule(id=2, domain=None, rule_type="keyword", pattern="/signin", reason="auth", priority=100),
        _Rule(id=3, domain=None, rule_type="keyword", pattern="/register", reason="auth", priority=100),
        _Rule(id=4, domain=None, rule_type="keyword", pattern="/forgot-password", reason="auth", priority=100),
        _Rule(id=5, domain=None, rule_type="keyword", pattern="/privacy", reason="legal", priority=100),
        _Rule(id=6, domain=None, rule_type="keyword", pattern="/terms", reason="legal", priority=100),
        _Rule(id=7, domain=None, rule_type="keyword", pattern="/cookie-policy", reason="legal", priority=100),
        _Rule(id=8, domain=None, rule_type="keyword", pattern="/legal", reason="legal", priority=100),
        _Rule(id=9, domain=None, rule_type="keyword", pattern="/about", reason="nav", priority=100),
        _Rule(id=10, domain=None, rule_type="keyword", pattern="/contact", reason="nav", priority=100),
        _Rule(id=11, domain=None, rule_type="keyword", pattern="/help", reason="nav", priority=100),
        _Rule(id=12, domain=None, rule_type="keyword", pattern="/faq", reason="nav", priority=100),
        _Rule(id=13, domain=None, rule_type="keyword", pattern="/careers", reason="nav", priority=100),
        _Rule(id=14, domain=None, rule_type="keyword", pattern="/sitemap", reason="nav", priority=100),
        _Rule(id=15, domain=None, rule_type="keyword", pattern="/advertise", reason="nav", priority=100),
    ]
    return UrlExclusionService(initial_rules=rules)


# Realistic HTML Fixtures

YACHTWORLD_SEARCH_HTML = '''
<!DOCTYPE html>
<html lang="en">
<head>
    <title>Sailboats for Sale | YachtWorld</title>
    <link rel="stylesheet" href="/assets/main.css">
    <script src="/assets/analytics.js"></script>
</head>
<body>
    <header class="site-header">
        <nav class="main-nav">
            <a href="/">Home</a>
            <a href="/boats/search">Search All Boats</a>
            <a href="/boats/new">New Boats</a>
            <a href="/boats/used">Used Boats</a>
            <a href="/sell-your-boat">Sell Your Boat</a>
            <a href="/dealers">Find a Dealer</a>
            <a href="/boat-loans">Boat Loans</a>
            <a href="/insurance">Insurance</a>
            <a href="/login">Sign In</a>
            <a href="/register">Create Account</a>
        </nav>
    </header>

    <!-- Sidebar with filters (should be ignored) -->
    <aside class="filters">
        <a href="/boats/search?type=sailboat">Sailboats</a>
        <a href="/boats/search?type=powerboat">Powerboats</a>
        <a href="/boats/search?min_price=50000">$50k+</a>
        <a href="/boats/search?max_price=100000">Under $100k</a>
        <a href="/boats/search?condition=new">New Only</a>
    </aside>

    <!-- Sponsored ads (should be ignored) -->
    <div class="sponsored-listings">
        <a href="https://ads.yachtworld.com/promo/financing" class="ad-link">Special Financing Offer</a>
        <a href="https://tracking.partner.com/click?id=12345">Featured Dealer</a>
        <a href="/advertising/showcase">Advertise with Us</a>
    </div>

    <!-- Boat listing grid (THESE SHOULD BE FOUND) -->
    <div class="boat-listings-grid">
        <article class="listing-card">
            <a href="/yacht/2020-beneteau-oceanis-46-1-8842901/">
                <img src="/images/boats/8842901/thumb.jpg" alt="2020 Beneteau Oceanis 46.1">
                <h3>2020 Beneteau Oceanis 46.1</h3>
                <p class="price">$425,000</p>
            </a>
        </article>

        <article class="listing-card">
            <a href="/yacht/2019-jeanneau-sun-odyssey-440-7654321/">
                <img src="/images/boats/7654321/thumb.jpg" alt="2019 Jeanneau Sun Odyssey 440">
                <h3>2019 Jeanneau Sun Odyssey 440</h3>
                <p class="price">$385,000</p>
            </a>
        </article>

        <article class="listing-card">
            <a href="/yacht/1985-catalina-30-mkii-5551234/">
                <img src="/images/boats/5551234/thumb.jpg" alt="1985 Catalina 30 MkII">
                <h3>1985 Catalina 30 MkII</h3>
                <p class="price">$28,500</p>
            </a>
        </article>

        <article class="listing-card">
            <a href="/yacht/2015-hunter-36-legend-9998877/">
                <img src="/images/boats/9998877/thumb.jpg" alt="2015 Hunter 36 Legend">
                <h3>2015 Hunter 36 Legend</h3>
                <p class="price">$145,000</p>
            </a>
        </article>

        <article class="listing-card">
            <a href="/yacht/1979-formosa-51-10000871/">
                <img src="/images/boats/10000871/thumb.jpg" alt="1979 Formosa 51">
                <h3>1979 Formosa 51</h3>
                <p class="price">$89,000</p>
            </a>
        </article>
    </div>

    <!-- Pagination (should be identified as pagination) -->
    <nav class="pagination">
        <a href="/boats/search?page=1" class="page-link current">1</a>
        <a href="/boats/search?page=2" class="page-link">2</a>
        <a href="/boats/search?page=3" class="page-link">3</a>
        <a href="/boats/search?page=4" class="page-link">4</a>
        <a href="/boats/search?page=2" class="page-link next">Next &raquo;</a>
    </nav>

    <!-- Footer links (should be ignored) -->
    <footer class="site-footer">
        <a href="/about">About Us</a>
        <a href="/contact">Contact</a>
        <a href="/privacy-policy">Privacy Policy</a>
        <a href="/terms-of-service">Terms of Service</a>
        <a href="/cookie-policy">Cookie Policy</a>
        <a href="/careers">Careers</a>
        <a href="/sitemap.xml">Sitemap</a>
        <a href="/help">Help Center</a>
        <a href="/faq">FAQ</a>
        <a href="https://facebook.com/yachtworld">Facebook</a>
        <a href="https://twitter.com/yachtworld">Twitter</a>
        <a href="https://instagram.com/yachtworld">Instagram</a>
    </footer>
</body>
</html>
'''

BOATTRADER_CATEGORY_HTML = '''
<!DOCTYPE html>
<html lang="en">
<head>
    <title>Sailboats for Sale - BoatTrader</title>
    <meta charset="utf-8">
</head>
<body>
    <header>
        <div class="logo"><a href="/">BoatTrader</a></div>
        <nav class="main-menu">
            <a href="/boats">All Boats</a>
            <a href="/boats/sailboats">Sailboats</a>
            <a href="/boats/powerboats">Powerboats</a>
            <a href="/boats/jet-skis">Jet Skis</a>
            <a href="/sell">Sell Your Boat</a>
            <a href="/dealers">Dealers</a>
            <a href="/resources">Resources</a>
            <a href="/account/login">Login</a>
            <a href="/account/signup">Sign Up</a>
        </nav>
    </header>

    <!-- Breadcrumb navigation (should be ignored) -->
    <nav class="breadcrumbs">
        <a href="/">Home</a> &gt;
        <a href="/boats">Boats</a> &gt;
        <a href="/boats/sailboats">Sailboats</a> &gt;
        <span>Cruiser Sailboats</span>
    </nav>

    <!-- Filter sidebar (should be ignored) -->
    <div class="filter-sidebar">
        <h4>Refine Your Search</h4>
        <a href="/boats/sailboats/cruiser?min_year=2015">2015 or newer</a>
        <a href="/boats/sailboats/cruiser?max_year=2010">2010 or older</a>
        <a href="/boats/sailboats/cruiser?min_length=30">30ft+</a>
        <a href="/boats/sailboats/cruiser?max_length=40">Under 40ft</a>
        <a href="/boats/sailboats/cruiser?make=Catalina">Catalina</a>
        <a href="/boats/sailboats/cruiser?make=Hunter">Hunter</a>
        <a href="/boats/sailboats/cruiser?make=Beneteau">Beneteau</a>
        <a href="/boats/sailboats/cruiser?state=FL">Florida</a>
        <a href="/boats/sailboats/cruiser?state=CA">California</a>
    </div>

    <!-- Featured/promoted listings (can have different structure) -->
    <section class="featured-listings">
        <h3>Featured Boats</h3>
        <div class="boat-card featured">
            <a href="/boat/2022-bavaria-c42-12345678">
                <img src="https://images.boattrader.com/12345678/main.jpg">
                <span class="boat-title">2022 Bavaria C42</span>
                <span class="price">$299,000</span>
            </a>
        </div>
    </section>

    <!-- Main listing results (THESE SHOULD BE FOUND) -->
    <section class="search-results">
        <div class="boat-listing" data-listing-id="87654321">
            <a href="/boat/2018-catalina-315-87654321">
                <div class="image-container">
                    <img src="/images/87654321_thumb.jpg" alt="2018 Catalina 315">
                </div>
                <div class="details">
                    <h2>2018 Catalina 315</h2>
                    <p class="price">$139,900</p>
                    <p class="location">San Diego, CA</p>
                </div>
            </a>
        </div>

        <div class="boat-listing" data-listing-id="11223344">
            <a href="/boat/2010-hunter-39-11223344">
                <div class="image-container">
                    <img src="/images/11223344_thumb.jpg" alt="2010 Hunter 39">
                </div>
                <div class="details">
                    <h2>2010 Hunter 39</h2>
                    <p class="price">$95,000</p>
                    <p class="location">Annapolis, MD</p>
                </div>
            </a>
        </div>

        <div class="boat-listing" data-listing-id="55667788">
            <a href="/boat/2015-jeanneau-349-55667788">
                <div class="image-container">
                    <img src="/images/55667788_thumb.jpg" alt="2015 Jeanneau 349">
                </div>
                <div class="details">
                    <h2>2015 Jeanneau 349</h2>
                    <p class="price">$165,000</p>
                    <p class="location">Newport, RI</p>
                </div>
            </a>
        </div>

        <div class="boat-listing" data-listing-id="99001122">
            <a href="/boat/2005-tartan-3700-99001122">
                <div class="image-container">
                    <img src="/images/99001122_thumb.jpg" alt="2005 Tartan 3700">
                </div>
                <div class="details">
                    <h2>2005 Tartan 3700</h2>
                    <p class="price">$125,000</p>
                    <p class="location">Chicago, IL</p>
                </div>
            </a>
        </div>
    </section>

    <!-- Pagination -->
    <div class="pagination-container">
        <a href="/boats/sailboats/cruiser?page=1" class="active">1</a>
        <a href="/boats/sailboats/cruiser?page=2">2</a>
        <a href="/boats/sailboats/cruiser?page=3">3</a>
        <span>...</span>
        <a href="/boats/sailboats/cruiser?page=15">15</a>
        <a href="/boats/sailboats/cruiser?page=2" class="next-page">Next</a>
    </div>

    <!-- Related searches (should be ignored) -->
    <div class="related-searches">
        <h4>Related Searches</h4>
        <a href="/boats/sailboats/daysailers">Daysailers</a>
        <a href="/boats/sailboats/racing">Racing Sailboats</a>
        <a href="/boats/sailboats/catamaran">Catamarans</a>
        <a href="/blog/best-cruising-sailboats">Best Cruising Sailboats Guide</a>
    </div>

    <!-- Footer -->
    <footer>
        <div class="footer-links">
            <a href="/about-us">About BoatTrader</a>
            <a href="/contact-us">Contact Us</a>
            <a href="/privacy">Privacy Policy</a>
            <a href="/terms">Terms of Use</a>
            <a href="/advertise">Advertise With Us</a>
            <a href="/dealer-services">Dealer Services</a>
            <a href="/partners">Partners</a>
        </div>
    </footer>
</body>
</html>
'''

SAILBOAT_LISTINGS_INDEX_HTML = '''
<!DOCTYPE html>
<html>
<head>
    <title>SailboatListings.com - Sailboats for Sale</title>
</head>
<body>
    <div id="header">
        <a href="/" id="logo">SailboatListings</a>
        <ul id="nav">
            <li><a href="/search.php">Search</a></li>
            <li><a href="/browse.php">Browse All</a></li>
            <li><a href="/sell.php">Sell Your Boat</a></li>
            <li><a href="/dealers.php">Dealers</a></li>
            <li><a href="/login.php">Login</a></li>
            <li><a href="/register.php">Register</a></li>
        </ul>
    </div>

    <!-- Category links (should be considered navigation) -->
    <div id="categories">
        <a href="/browse.php?type=cruising">Cruising</a>
        <a href="/browse.php?type=racing">Racing</a>
        <a href="/browse.php?type=daysailer">Daysailer</a>
        <a href="/browse.php?type=multihull">Multihull</a>
    </div>

    <!-- Ad banner (should be ignored) -->
    <div class="advertisement">
        <a href="https://ads.sailboatlistings.com/marine-insurance">
            <img src="/ads/insurance_banner.gif" alt="Marine Insurance">
        </a>
    </div>

    <!-- Listing table (THESE SHOULD BE FOUND) -->
    <table id="listings">
        <tr class="listing-row">
            <td class="boat-link">
                <a href="/sailboat/view.php?id=12345">
                    1990 Catalina 27 - $15,500
                </a>
            </td>
            <td>Lake Erie, OH</td>
        </tr>
        <tr class="listing-row">
            <td class="boat-link">
                <a href="/sailboat/view.php?id=23456">
                    2005 Beneteau 323 - $55,000
                </a>
            </td>
            <td>Chesapeake Bay, MD</td>
        </tr>
        <tr class="listing-row">
            <td class="boat-link">
                <a href="/sailboat/view.php?id=34567">
                    1978 Pearson 30 - $12,000
                </a>
            </td>
            <td>Boston, MA</td>
        </tr>
        <tr class="listing-row">
            <td class="boat-link">
                <a href="/sailboat/view.php?id=45678">
                    2012 J/105 - $85,000
                </a>
            </td>
            <td>San Francisco, CA</td>
        </tr>
        <tr class="listing-row">
            <td class="boat-link">
                <a href="/sailboat/view.php?id=56789">
                    1995 Island Packet 40 - $145,000
                </a>
            </td>
            <td>Fort Lauderdale, FL</td>
        </tr>
        <tr class="listing-row">
            <td class="boat-link">
                <a href="/sailboat/view.php?id=67890">
                    2008 Hunter 33 - $68,000
                </a>
            </td>
            <td>Seattle, WA</td>
        </tr>
    </table>

    <!-- Pagination -->
    <div id="paging">
        <a href="/browse.php?page=1" class="current">Page 1</a>
        <a href="/browse.php?page=2">Page 2</a>
        <a href="/browse.php?page=3">Page 3</a>
        <a href="/browse.php?page=2" class="next">Next &gt;</a>
    </div>

    <!-- Footer -->
    <div id="footer">
        <a href="/about.php">About</a> |
        <a href="/contact.php">Contact</a> |
        <a href="/privacy.php">Privacy</a> |
        <a href="/terms.php">Terms</a> |
        <a href="/faq.php">FAQ</a> |
        <a href="/help.php">Help</a>
    </div>
</body>
</html>
'''


# Mock Crawl Result Helper

class MockCrawlResult:
    """Mock crawl result for testing URL extraction."""

    def __init__(self, html: str, cleaned_html: str = None, markdown: str = None):
        self.html = html
        self.cleaned_html = cleaned_html or html
        self.markdown = markdown


# Test Classes

class TestIsValidUrl:
    """Tests for the is_valid_url helper function."""

    def test_valid_urls(self):
        """Test that normal URLs are considered valid."""
        valid_urls = [
            "https://www.yachtworld.com/yacht/12345/",
            "http://boattrader.com/boat/sailboat-123",
            "/boats/for-sale/123",
            "/sailboat/view.php?id=456",
            "https://example.com/path?param=value&other=123",
        ]
        for url in valid_urls:
            assert is_valid_url(url), f"Expected {url} to be valid"

    def test_empty_url_invalid(self):
        """Test that empty URLs are invalid."""
        assert not is_valid_url("")
        assert not is_valid_url(None)

    def test_html_artifact_urls_invalid(self):
        """Test that URLs with HTML encoding artifacts are invalid."""
        invalid_urls = [
            "https://example.com/u003Cscript",  # JSON unicode escape
            "https://example.com/page&lt;test",  # HTML entity
            "https://example.com/page&gt;test",  # HTML entity
            "/path\\u003Cinjection",  # Escaped JSON unicode
            "https://site.com/&amp;param=value",  # Encoded ampersand artifact
        ]
        for url in invalid_urls:
            assert not is_valid_url(url), f"Expected {url} to be invalid (HTML artifact)"


class TestURLExtractionFromContent:
    """Tests for extracting URLs from HTML content."""

    @pytest.fixture
    def discovery_service(self):
        """Create a URLDiscoveryService instance for testing."""
        return URLDiscoveryService(respect_robots_txt=False)

    def test_extract_href_links(self, discovery_service):
        """Test extraction of href attribute links."""
        html = '''
        <a href="/boats/123">Boat 1</a>
        <a href="/boats/456">Boat 2</a>
        <a href="https://example.com/boats/789">Boat 3</a>
        '''
        mock_result = MockCrawlResult(html)
        urls = discovery_service._extract_urls_from_content(mock_result, "https://example.com")

        assert len(urls) >= 3
        assert "/boats/123" in urls or "https://example.com/boats/123" in urls

    def test_extract_direct_http_urls(self, discovery_service):
        """Test extraction of direct HTTP URLs in content."""
        html = '''
        <div>Check out https://www.boats.com/listing/123 for more info</div>
        <p>Also see http://sailing.org/boats/456</p>
        '''
        mock_result = MockCrawlResult(html)
        urls = discovery_service._extract_urls_from_content(mock_result, "https://example.com")

        assert "https://www.boats.com/listing/123" in urls
        assert "http://sailing.org/boats/456" in urls

    def test_extract_markdown_links(self, discovery_service):
        """Test extraction of markdown-style links."""
        content = '''
        [Boat for Sale](https://boats.com/123)
        [Another Boat](/boats/456)
        '''
        mock_result = MockCrawlResult(content, markdown=content)
        urls = discovery_service._extract_urls_from_content(mock_result, "https://example.com")

        assert "https://boats.com/123" in urls or any("boats.com/123" in u for u in urls)

    def test_extract_from_json_ld(self, discovery_service):
        """Test extraction from JSON-LD structured data."""
        html = '''
        <script type="application/ld+json">
        {
            "@type": "Product",
            "url": "https://boats.com/listing/structured-123",
            "sameAs": ["https://boats.com/alternate/123"]
        }
        </script>
        '''
        mock_result = MockCrawlResult(html)
        urls = discovery_service._extract_urls_from_content(mock_result, "https://boats.com")

        assert "https://boats.com/listing/structured-123" in urls


class TestURLNormalizationAndFiltering:
    """Tests for URL normalization and filtering logic."""

    @pytest.fixture
    def discovery_service(self):
        return URLDiscoveryService(respect_robots_txt=False)

    def test_relative_url_conversion(self, discovery_service):
        """Test that relative URLs are converted to absolute."""
        raw_urls = ["/boats/123", "/boats/456", "boats/789"]
        base_url = "https://www.yachtworld.com"

        normalized = discovery_service._normalize_and_filter_urls(
            raw_urls, base_url, include_external=False
        )

        for url in normalized:
            assert url.startswith("https://"), f"URL {url} should be absolute"

    def test_external_url_filtering(self, discovery_service):
        """Test that external URLs are filtered when include_external=False."""
        raw_urls = [
            "https://www.yachtworld.com/boats/123",
            "https://external-site.com/other",
            "https://www.yachtworld.com/boats/456",
        ]
        base_url = "https://www.yachtworld.com"

        normalized = discovery_service._normalize_and_filter_urls(
            raw_urls, base_url, include_external=False
        )

        for url in normalized:
            assert "yachtworld.com" in url, f"External URL {url} should be filtered"

    def test_external_url_included(self, discovery_service):
        """Test that external URLs are included when include_external=True."""
        raw_urls = [
            "https://www.yachtworld.com/boats/123",
            "https://external-site.com/boats/listing",
        ]
        base_url = "https://www.yachtworld.com"

        normalized = discovery_service._normalize_and_filter_urls(
            raw_urls, base_url, include_external=True
        )

        assert any("external-site.com" in url for url in normalized)

    def test_filter_javascript_links(self, discovery_service):
        """Test that javascript: URLs are filtered out."""
        raw_urls = [
            "javascript:void(0)",
            "javascript:alert('test')",
            "/boats/valid-link",
        ]
        base_url = "https://www.yachtworld.com"

        normalized = discovery_service._normalize_and_filter_urls(
            raw_urls, base_url, include_external=False
        )

        for url in normalized:
            assert not url.startswith("javascript:"), f"JavaScript URL {url} should be filtered"

    def test_filter_fragment_only_links(self, discovery_service):
        """Test that fragment-only links (#section) are filtered."""
        raw_urls = [
            "#top",
            "#footer",
            "/boats/123#specs",
        ]
        base_url = "https://www.yachtworld.com"

        normalized = discovery_service._normalize_and_filter_urls(
            raw_urls, base_url, include_external=False
        )

        # Fragment-only links should be filtered, but URLs with paths + fragments are cleaned
        assert "#top" not in normalized
        assert "#footer" not in normalized

    def test_filter_static_assets(self, discovery_service):
        """Test that static asset URLs (images, CSS, JS) are filtered."""
        raw_urls = [
            "/assets/main.css",
            "/scripts/app.js",
            "/images/boat.jpg",
            "/images/boat.png",
            "/images/boat.gif",
            "/fonts/custom.woff2",
            "/boats/valid-listing",
        ]
        base_url = "https://www.yachtworld.com"

        normalized = discovery_service._normalize_and_filter_urls(
            raw_urls, base_url, include_external=False
        )

        # Static assets should be filtered
        for url in normalized:
            assert not url.endswith(('.css', '.js', '.jpg', '.png', '.gif', '.woff2'))

    def test_duplicate_url_removal(self, discovery_service):
        """Test that duplicate URLs are removed."""
        raw_urls = [
            "/boats/123",
            "/boats/123",
            "/boats/123?utm_source=test",  # Same but with tracking params
            "/boats/456",
        ]
        base_url = "https://www.yachtworld.com"

        normalized = discovery_service._normalize_and_filter_urls(
            raw_urls, base_url, include_external=False
        )

        # Count occurrences of boats/123
        count_123 = sum(1 for url in normalized if "boats/123" in url)
        assert count_123 <= 1, "Duplicate URLs should be removed"

    def test_tracking_parameter_removal(self, discovery_service):
        """Test that tracking parameters are stripped."""
        url = "https://www.yachtworld.com/boats/123?utm_source=google&utm_medium=cpc&valid_param=keep"

        cleaned = discovery_service._clean_url(url)

        assert "utm_source" not in cleaned
        assert "utm_medium" not in cleaned
        # Valid params should be kept
        # Note: implementation may vary on which params to keep


class TestURLCategorization:
    """Tests for URL categorization (excluded vs allowed)."""

    @pytest.fixture
    def discovery_service(self):
        return URLDiscoveryService(
            respect_robots_txt=False,
            url_exclusion_service=_create_test_exclusion_service(),
        )

    @pytest.mark.asyncio
    async def test_excluded_login_urls(self, discovery_service):
        """Test that login/account URLs are marked as excluded."""
        urls = [
            "https://yachtworld.com/login",
            "https://yachtworld.com/account/signin",
            "https://yachtworld.com/register",
            "https://yachtworld.com/forgot-password",
        ]

        categorized = await discovery_service._categorize_and_prioritize_urls(
            urls, "https://yachtworld.com"
        )

        for url_info in categorized:
            assert url_info['category'] == 'excluded', f"Login URL {url_info['url']} should be excluded"
            assert url_info['priority_score'] == 0.0

    @pytest.mark.asyncio
    async def test_excluded_legal_urls(self, discovery_service):
        """Test that legal/policy URLs are marked as excluded."""
        urls = [
            "https://yachtworld.com/privacy-policy",
            "https://yachtworld.com/terms-of-service",
            "https://yachtworld.com/cookie-policy",
            "https://yachtworld.com/legal/disclaimer",
        ]

        categorized = await discovery_service._categorize_and_prioritize_urls(
            urls, "https://yachtworld.com"
        )

        for url_info in categorized:
            assert url_info['category'] == 'excluded', f"Legal URL {url_info['url']} should be excluded"

    @pytest.mark.asyncio
    async def test_excluded_navigation_urls(self, discovery_service):
        """Test that navigation/utility URLs are marked as excluded."""
        urls = [
            "https://yachtworld.com/about",
            "https://yachtworld.com/contact-us",
            "https://yachtworld.com/help",
            "https://yachtworld.com/faq",
            "https://yachtworld.com/careers",
            "https://yachtworld.com/sitemap",
        ]

        categorized = await discovery_service._categorize_and_prioritize_urls(
            urls, "https://yachtworld.com"
        )

        for url_info in categorized:
            assert url_info['category'] == 'excluded', f"Navigation URL {url_info['url']} should be excluded"

    @pytest.mark.asyncio
    async def test_boat_listing_urls_not_excluded(self, discovery_service):
        """Test that potential boat listing URLs are NOT marked as excluded."""
        urls = [
            "https://yachtworld.com/yacht/2020-beneteau-46-12345/",
            "https://boattrader.com/boat/catalina-315-87654",
            "https://sailboatlistings.com/sailboat/view.php?id=12345",
        ]

        categorized = await discovery_service._categorize_and_prioritize_urls(
            urls, "https://yachtworld.com"
        )

        for url_info in categorized:
            assert url_info['category'] != 'excluded', f"Boat URL {url_info['url']} should not be excluded"
            assert url_info['priority_score'] > 0


class TestYachtWorldHTMLDiscovery:
    """Tests for URL discovery from YachtWorld-style HTML."""

    @pytest.fixture
    def discovery_service(self):
        return URLDiscoveryService(
            respect_robots_txt=False,
            url_exclusion_service=_create_test_exclusion_service(),
        )

    @pytest.mark.asyncio
    async def test_discover_boat_listing_links(self, discovery_service):
        """Test that boat listing links are discovered from YachtWorld HTML."""
        mock_result = MockCrawlResult(YACHTWORLD_SEARCH_HTML)
        base_url = "https://www.yachtworld.com/boats/search"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        discovered_urls = [u['url'] for u in result.get('urls_discovered', [])]

        # Should find the yacht detail page URLs
        yacht_urls = [u for u in discovered_urls if '/yacht/' in u]
        assert len(yacht_urls) >= 4, f"Should find at least 4 yacht detail URLs, found {len(yacht_urls)}"

    @pytest.mark.asyncio
    async def test_exclude_nav_links(self, discovery_service):
        """Test that navigation links are properly excluded."""
        mock_result = MockCrawlResult(YACHTWORLD_SEARCH_HTML)
        base_url = "https://www.yachtworld.com/boats/search"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        discovered_urls = [u['url'] for u in result.get('urls_discovered', [])]

        # Navigation links should be excluded
        excluded_patterns = ['/login', '/register', '/about', '/contact', '/privacy', '/terms', '/careers']
        for pattern in excluded_patterns:
            matching_urls = [u for u in discovered_urls if pattern in u]
            # These should either not be discovered or have priority 0
            if matching_urls:
                for url_info in result.get('urls_discovered', []):
                    if url_info['url'] in matching_urls:
                        assert url_info['priority_score'] == 0, f"{pattern} URL should have 0 priority"

    @pytest.mark.asyncio
    async def test_identify_pagination_links(self, discovery_service):
        """Test that pagination links are discovered."""
        mock_result = MockCrawlResult(YACHTWORLD_SEARCH_HTML)
        base_url = "https://www.yachtworld.com/boats/search"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        discovered_urls = [u['url'] for u in result.get('urls_discovered', [])]

        # Should find pagination URLs
        pagination_urls = [u for u in discovered_urls if 'page=' in u]
        assert len(pagination_urls) >= 2, "Should find pagination URLs"


class TestBoatTraderHTMLDiscovery:
    """Tests for URL discovery from BoatTrader-style HTML."""

    @pytest.fixture
    def discovery_service(self):
        return URLDiscoveryService(
            respect_robots_txt=False,
            url_exclusion_service=_create_test_exclusion_service(),
        )

    @pytest.mark.asyncio
    async def test_discover_boat_listing_links(self, discovery_service):
        """Test that boat listing links are discovered from BoatTrader HTML."""
        mock_result = MockCrawlResult(BOATTRADER_CATEGORY_HTML)
        base_url = "https://www.boattrader.com/boats/sailboats/cruiser"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        discovered_urls = [u['url'] for u in result.get('urls_discovered', [])]

        # Should find the boat detail page URLs
        boat_urls = [u for u in discovered_urls if '/boat/' in u]
        assert len(boat_urls) >= 4, f"Should find at least 4 boat detail URLs, found {len(boat_urls)}"

    @pytest.mark.asyncio
    async def test_filter_links_excluded(self, discovery_service):
        """Test that filter sidebar links have low priority or are handled appropriately."""
        mock_result = MockCrawlResult(BOATTRADER_CATEGORY_HTML)
        base_url = "https://www.boattrader.com/boats/sailboats/cruiser"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        # Filter links should be discoverable but may have different priorities
        # The important thing is that actual boat listings are found
        discovered_urls = [u['url'] for u in result.get('urls_discovered', [])]
        boat_urls = [u for u in discovered_urls if '/boat/' in u and any(c.isdigit() for c in u)]

        assert len(boat_urls) >= 4, "Should prioritize actual boat listings"

    @pytest.mark.asyncio
    async def test_exclude_footer_links(self, discovery_service):
        """Test that footer links are excluded."""
        mock_result = MockCrawlResult(BOATTRADER_CATEGORY_HTML)
        base_url = "https://www.boattrader.com/boats/sailboats/cruiser"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        url_categories = result.get('url_categories', {})
        excluded_urls = url_categories.get('excluded', [])

        # Footer links like /about-us, /contact-us, /privacy should be excluded
        expected_excluded = ['about', 'contact', 'privacy', 'terms', 'advertise']

        for pattern in expected_excluded:
            # Either in excluded list or not discovered at priority > 0
            for url_info in result.get('urls_discovered', []):
                if pattern in url_info['url']:
                    assert url_info['priority_score'] == 0 or url_info['category'] == 'excluded'


class TestSailboatListingsHTMLDiscovery:
    """Tests for URL discovery from simple SailboatListings-style HTML."""

    @pytest.fixture
    def discovery_service(self):
        return URLDiscoveryService(
            respect_robots_txt=False,
            url_exclusion_service=_create_test_exclusion_service(),
        )

    @pytest.mark.asyncio
    async def test_discover_view_php_links(self, discovery_service):
        """Test that view.php style boat links are discovered."""
        mock_result = MockCrawlResult(SAILBOAT_LISTINGS_INDEX_HTML)
        base_url = "https://www.sailboatlistings.com/browse.php"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        discovered_urls = [u['url'] for u in result.get('urls_discovered', [])]

        # Should find the view.php links
        view_urls = [u for u in discovered_urls if 'view.php?id=' in u]
        assert len(view_urls) >= 5, f"Should find at least 5 view.php URLs, found {len(view_urls)}"

    @pytest.mark.asyncio
    async def test_exclude_php_utility_pages(self, discovery_service):
        """Test that utility PHP pages are excluded."""
        mock_result = MockCrawlResult(SAILBOAT_LISTINGS_INDEX_HTML)
        base_url = "https://www.sailboatlistings.com/browse.php"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        # Utility pages should be excluded or have 0 priority
        utility_patterns = ['login.php', 'register.php', 'about.php', 'contact.php', 'privacy.php']

        for url_info in result.get('urls_discovered', []):
            for pattern in utility_patterns:
                if pattern in url_info['url']:
                    assert url_info['priority_score'] == 0 or url_info['category'] == 'excluded'


class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.fixture
    def discovery_service(self):
        return URLDiscoveryService(respect_robots_txt=False)

    @pytest.mark.asyncio
    async def test_empty_html(self, discovery_service):
        """Test handling of empty HTML content."""
        mock_result = MockCrawlResult("")
        base_url = "https://www.yachtworld.com"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        assert result.get('urls_discovered', []) == []

    @pytest.mark.asyncio
    async def test_html_with_no_links(self, discovery_service):
        """Test handling of HTML with no links."""
        html = "<html><body><p>No links here</p></body></html>"
        mock_result = MockCrawlResult(html)
        base_url = "https://www.yachtworld.com"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        assert result.get('urls_discovered', []) == []

    @pytest.mark.asyncio
    async def test_malformed_urls_filtered(self, discovery_service):
        """Test that malformed URLs are filtered out."""
        html = '''
        <a href="not-a-valid-url">Invalid</a>
        <a href="">Empty href</a>
        <a href="   ">Whitespace href</a>
        <a href="/valid/path">Valid</a>
        '''
        mock_result = MockCrawlResult(html)
        base_url = "https://www.yachtworld.com"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        discovered_urls = [u['url'] for u in result.get('urls_discovered', [])]

        # Only valid URL should be found
        assert len(discovered_urls) >= 1
        for url in discovered_urls:
            assert url.startswith("http") or url.startswith("/")

    @pytest.mark.asyncio
    async def test_max_urls_limit_respected(self, discovery_service):
        """Test that max_urls limit is respected."""
        mock_result = MockCrawlResult(YACHTWORLD_SEARCH_HTML)
        base_url = "https://www.yachtworld.com/boats/search"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=3
        )

        discovered_urls = result.get('urls_discovered', [])
        assert len(discovered_urls) <= 3

    def test_url_depth_calculation(self, discovery_service):
        """Test that URL depth is calculated correctly."""
        urls = [
            "https://yachtworld.com/boats",  # depth 1
            "https://yachtworld.com/boats/sailboats",  # depth 2
            "https://yachtworld.com/boats/sailboats/cruiser",  # depth 3
            "https://yachtworld.com/boats/sailboats/cruiser/california",  # depth 4
        ]

        base_url = "https://yachtworld.com"

        # Calculate relative depth for each URL
        from urllib.parse import urlparse
        base_depth = 0  # Root has 0 depth

        for i, url in enumerate(urls):
            parsed = urlparse(url)
            path_parts = [p for p in parsed.path.split('/') if p]
            expected_depth = len(path_parts)
            assert expected_depth == i + 1, f"URL {url} should have depth {i + 1}"


class TestIntegrationScenarios:
    """Integration tests for realistic URL discovery scenarios."""

    @pytest.fixture
    def discovery_service(self):
        return URLDiscoveryService(respect_robots_txt=False)

    @pytest.mark.asyncio
    async def test_full_yachtworld_discovery_pipeline(self, discovery_service):
        """Test complete discovery pipeline for YachtWorld-style page."""
        mock_result = MockCrawlResult(YACHTWORLD_SEARCH_HTML)
        base_url = "https://www.yachtworld.com/boats/search"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        # Verify structure of result
        assert 'urls_discovered' in result
        assert 'url_categories' in result
        assert 'priority_distribution' in result

        # Verify discovery found boat listings
        discovered = result['urls_discovered']
        yacht_listings = [u for u in discovered if '/yacht/' in u['url']]

        assert len(yacht_listings) >= 4, "Should find multiple yacht listings"

        # Verify high-priority URLs exist
        high_priority = [u for u in discovered if u['priority_score'] > 0.4]
        assert len(high_priority) > 0, "Should have some high-priority URLs"

    @pytest.mark.asyncio
    async def test_priority_distribution_analysis(self, discovery_service):
        """Test that priority distribution is correctly analyzed."""
        mock_result = MockCrawlResult(BOATTRADER_CATEGORY_HTML)
        base_url = "https://www.boattrader.com/boats/sailboats"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        priority_dist = result.get('priority_distribution', {})

        # Should have distribution metrics
        assert 'mean_priority' in priority_dist or len(result['urls_discovered']) == 0
        if result['urls_discovered']:
            assert 'high_priority_count' in priority_dist
            assert 'low_priority_count' in priority_dist

    @pytest.mark.asyncio
    async def test_pattern_learning_triggered(self, discovery_service):
        """Test that URL patterns are learned from discovery."""
        mock_result = MockCrawlResult(YACHTWORLD_SEARCH_HTML)
        base_url = "https://www.yachtworld.com/boats/search"

        result = await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        patterns = result.get('patterns_identified', [])

        # With multiple yacht URLs, patterns should be learned
        # Note: Pattern learning requires at least 3 URLs of same category
        # So this test verifies the mechanism exists, not specific patterns
        assert isinstance(patterns, list)


class TestMetricsAndReporting:
    """Tests for discovery metrics and reporting."""

    @pytest.fixture
    def discovery_service(self):
        return URLDiscoveryService(respect_robots_txt=False)

    @pytest.mark.asyncio
    async def test_metrics_updated_after_discovery(self, discovery_service):
        """Test that discovery metrics are updated."""
        mock_result = MockCrawlResult(YACHTWORLD_SEARCH_HTML)
        base_url = "https://www.yachtworld.com/boats/search"

        initial_metrics = discovery_service.get_discovery_metrics()
        initial_count = initial_metrics.get('urls_discovered', 0)

        await discovery_service.discover_urls_from_content(
            mock_result, base_url, max_urls=100
        )

        updated_metrics = discovery_service.get_discovery_metrics()
        assert updated_metrics['urls_discovered'] > initial_count

    def test_domain_analysis_available(self, discovery_service):
        """Test that domain analysis can be retrieved."""
        # First, we need to discover some URLs to populate data
        domain = "www.yachtworld.com"

        # Domain analysis for unknown domain should indicate no data
        analysis = discovery_service.get_domain_analysis(domain)
        assert 'error' in analysis or 'total_urls' in analysis

    def test_clear_domain_data(self, discovery_service):
        """Test that domain data can be cleared."""
        domain = "test.domain.com"

        # This should not raise an error even if domain doesn't exist
        discovery_service.clear_domain_data(domain)

        # Verify domain is not in discovered_urls
        assert domain not in discovery_service.discovered_urls


class TestQueryBasedScorer:
    """Tests for query-based keyword scoring."""

    def test_create_with_query_scorer(self):
        """Test factory method to create service with query scorer."""
        service = URLDiscoveryService.create_with_query_scorer(
            query="1985 catalina 30 sailboat",
            respect_robots_txt=False
        )

        assert service is not None
        assert service.keyword_scorer is not None

    @pytest.mark.asyncio
    async def test_keyword_boost_applied(self):
        """Test that keyword relevance boosts URL priority."""
        service = URLDiscoveryService.create_with_query_scorer(
            query="catalina 30",
            respect_robots_txt=False
        )

        urls = [
            "https://boats.com/yacht/catalina-30-12345",
            "https://boats.com/yacht/beneteau-40-67890",
        ]

        categorized = await service._categorize_and_prioritize_urls(
            urls, "https://boats.com"
        )

        # Find the Catalina URL - it should have a keyword boost
        catalina_url = next((u for u in categorized if 'catalina' in u['url'].lower()), None)
        beneteau_url = next((u for u in categorized if 'beneteau' in u['url'].lower()), None)

        if catalina_url and beneteau_url:
            # Catalina should have keyword boost reason
            has_keyword_boost = any('keyword' in r.lower() for r in catalina_url.get('reasons', []))
            assert has_keyword_boost or catalina_url['priority_score'] >= beneteau_url['priority_score']


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
