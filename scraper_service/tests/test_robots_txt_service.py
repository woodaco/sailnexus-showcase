"""
Tests for the Robots.txt Service module.

These tests verify robots.txt parsing, caching, crawl delay extraction,
user-agent handling, allow/disallow rules, and edge cases.
"""

import pytest
import asyncio
import sys
import os
from unittest.mock import Mock, AsyncMock, patch
from datetime import datetime, timedelta, timezone
import httpx

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from services.robots_txt_service import (
    RobotsTxtService,
    RobotsTxtEntry,
    RobotsTxtCheckResult,
    get_robots_txt_service,
    initialize_robots_txt_service,
)


# Sample Robots.txt Content Fixtures

@pytest.fixture
def sample_robots_txt_allow_all():
    """Robots.txt that allows all crawling."""
    return """
User-agent: *
Allow: /
"""


@pytest.fixture
def sample_robots_txt_disallow_all():
    """Robots.txt that disallows all crawling."""
    return """
User-agent: *
Disallow: /
"""


@pytest.fixture
def sample_robots_txt_with_crawl_delay():
    """Robots.txt with crawl-delay directive."""
    return """
User-agent: *
Crawl-delay: 5
Allow: /

User-agent: SailNexus-Bot/1.0
Crawl-delay: 2
Allow: /
"""


@pytest.fixture
def sample_robots_txt_specific_paths():
    """Robots.txt with specific path rules."""
    return """
User-agent: *
Disallow: /admin/
Disallow: /private/
Disallow: /api/internal/
Allow: /api/public/
Allow: /boats/
"""


@pytest.fixture
def sample_robots_txt_user_agent_specific():
    """Robots.txt with user-agent specific rules."""
    return """
User-agent: Googlebot
Allow: /

User-agent: SailNexus-Bot
Disallow: /restricted/
Allow: /

User-agent: BadBot
Disallow: /

User-agent: *
Disallow: /private/
"""


@pytest.fixture
def sample_robots_txt_malformed():
    """Malformed robots.txt content."""
    return """
This is not a valid robots.txt
Random text here
User-agent without colon *
Disallow without path
: Invalid line
"""


@pytest.fixture
def sample_robots_txt_empty():
    """Empty robots.txt content."""
    return ""


# RobotsTxtEntry Tests

class TestRobotsTxtEntry:
    """Tests for RobotsTxtEntry dataclass."""

    def test_entry_creation_minimal(self):
        """Test creating minimal RobotsTxtEntry."""
        from urllib.robotparser import RobotFileParser
        parser = RobotFileParser()

        entry = RobotsTxtEntry(
            parser=parser,
            fetched_at=datetime.now(timezone.utc)
        )

        assert entry.parser is not None
        assert entry.fetched_at is not None
        assert entry.crawl_delay is None
        assert entry.fetch_error is None
        assert entry.is_allowed_default is True

    def test_entry_creation_with_crawl_delay(self):
        """Test creating RobotsTxtEntry with crawl delay."""
        from urllib.robotparser import RobotFileParser
        parser = RobotFileParser()

        entry = RobotsTxtEntry(
            parser=parser,
            fetched_at=datetime.now(timezone.utc),
            crawl_delay=5.0
        )

        assert entry.crawl_delay == 5.0

    def test_entry_creation_with_error(self):
        """Test creating RobotsTxtEntry with fetch error."""
        from urllib.robotparser import RobotFileParser
        parser = RobotFileParser()

        entry = RobotsTxtEntry(
            parser=parser,
            fetched_at=datetime.now(timezone.utc),
            fetch_error="Connection timeout"
        )

        assert entry.fetch_error == "Connection timeout"


# RobotsTxtCheckResult Tests

class TestRobotsTxtCheckResult:
    """Tests for RobotsTxtCheckResult dataclass."""

    def test_result_creation_allowed(self):
        """Test creating allowed check result."""
        result = RobotsTxtCheckResult(
            is_allowed=True,
            reason="allowed by robots.txt",
            domain="https://example.com"
        )

        assert result.is_allowed is True
        assert result.reason == "allowed by robots.txt"
        assert result.domain == "https://example.com"
        assert result.crawl_delay is None
        assert result.checked_at is not None

    def test_result_creation_disallowed(self):
        """Test creating disallowed check result."""
        result = RobotsTxtCheckResult(
            is_allowed=False,
            crawl_delay=3.0,
            reason="disallowed by robots.txt",
            domain="https://example.com"
        )

        assert result.is_allowed is False
        assert result.crawl_delay == 3.0


# RobotsTxtService Initialization Tests

class TestRobotsTxtServiceInitialization:
    """Tests for RobotsTxtService initialization."""

    def test_default_initialization(self):
        """Test service initializes with default values."""
        service = RobotsTxtService()

        assert service._cache == {}
        assert service._cache_ttl == timedelta(seconds=3600)
        assert service._fetch_timeout == 10
        assert service._user_agent == "SailNexus-Bot/1.0"
        assert service._stats['cache_hits'] == 0
        assert service._stats['cache_misses'] == 0

    def test_custom_initialization(self):
        """Test service initializes with custom values."""
        service = RobotsTxtService(
            cache_ttl_seconds=1800,
            fetch_timeout_seconds=20,
            user_agent="CustomBot/2.0"
        )

        assert service._cache_ttl == timedelta(seconds=1800)
        assert service._fetch_timeout == 20
        assert service._user_agent == "CustomBot/2.0"

    def test_stats_initialized(self):
        """Test statistics are properly initialized."""
        service = RobotsTxtService()

        expected_stats = [
            'cache_hits', 'cache_misses', 'fetch_successes',
            'fetch_failures', 'urls_allowed', 'urls_blocked'
        ]

        for stat in expected_stats:
            assert stat in service._stats
            assert service._stats[stat] == 0


# Domain and URL Extraction Tests

class TestDomainExtraction:
    """Tests for domain extraction methods."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    def test_get_domain_https(self, service):
        """Test domain extraction from HTTPS URL."""
        url = "https://example.com/boats/listing/123"
        domain = service._get_domain(url)

        assert domain == "https://example.com"

    def test_get_domain_http(self, service):
        """Test domain extraction from HTTP URL."""
        url = "http://example.com/boats/listing/123"
        domain = service._get_domain(url)

        assert domain == "http://example.com"

    def test_get_domain_with_port(self, service):
        """Test domain extraction from URL with port."""
        url = "https://example.com:8080/boats"
        domain = service._get_domain(url)

        assert domain == "https://example.com:8080"

    def test_get_domain_with_subdomain(self, service):
        """Test domain extraction from URL with subdomain."""
        url = "https://www.subdomain.example.com/path"
        domain = service._get_domain(url)

        assert domain == "https://www.subdomain.example.com"

    def test_get_robots_url(self, service):
        """Test robots.txt URL generation."""
        url = "https://example.com/boats/listing/123"
        robots_url = service._get_robots_url(url)

        assert robots_url == "https://example.com/robots.txt"

    def test_get_robots_url_with_port(self, service):
        """Test robots.txt URL generation with port."""
        url = "https://example.com:8080/boats"
        robots_url = service._get_robots_url(url)

        assert robots_url == "https://example.com:8080/robots.txt"


# Cache Validity Tests

class TestCacheValidity:
    """Tests for cache validity checking."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance with short TTL."""
        return RobotsTxtService(cache_ttl_seconds=60)

    def test_cache_valid_recent_entry(self, service):
        """Test that recent cache entry is valid."""
        from urllib.robotparser import RobotFileParser

        entry = RobotsTxtEntry(
            parser=RobotFileParser(),
            fetched_at=datetime.now(timezone.utc)
        )

        assert service._is_cache_valid(entry) is True

    def test_cache_invalid_expired_entry(self, service):
        """Test that expired cache entry is invalid."""
        from urllib.robotparser import RobotFileParser

        # Create entry from 2 minutes ago (TTL is 60 seconds)
        entry = RobotsTxtEntry(
            parser=RobotFileParser(),
            fetched_at=datetime.now(timezone.utc) - timedelta(minutes=2)
        )

        assert service._is_cache_valid(entry) is False

    def test_cache_edge_case_just_expired(self, service):
        """Test cache entry that just expired."""
        from urllib.robotparser import RobotFileParser

        # Create entry from exactly 61 seconds ago
        entry = RobotsTxtEntry(
            parser=RobotFileParser(),
            fetched_at=datetime.now(timezone.utc) - timedelta(seconds=61)
        )

        assert service._is_cache_valid(entry) is False


# Robots.txt Fetching Tests (Mocked)

class TestRobotsTxtFetching:
    """Tests for robots.txt fetching with mocked HTTP responses."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    @pytest.mark.asyncio
    async def test_fetch_successful_200(self, service, sample_robots_txt_allow_all):
        """Test successful robots.txt fetch with 200 response."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            assert entry.fetch_error is None
            assert entry.is_allowed_default is True
            assert service._stats['fetch_successes'] == 1

    @pytest.mark.asyncio
    async def test_fetch_404_not_found(self, service):
        """Test robots.txt fetch with 404 response (no robots.txt)."""
        mock_response = Mock()
        mock_response.status_code = 404

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            # 404 means no robots.txt, everything should be allowed
            assert entry.fetch_error is None
            assert entry.is_allowed_default is True
            assert service._stats['fetch_successes'] == 1

    @pytest.mark.asyncio
    async def test_fetch_403_forbidden(self, service):
        """Test robots.txt fetch with 403 response."""
        mock_response = Mock()
        mock_response.status_code = 403

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            assert entry.fetch_error == "HTTP 403"
            assert entry.is_allowed_default is True  # Conservative: allow on auth error
            assert service._stats['fetch_failures'] == 1

    @pytest.mark.asyncio
    async def test_fetch_401_unauthorized(self, service):
        """Test robots.txt fetch with 401 response."""
        mock_response = Mock()
        mock_response.status_code = 401

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            assert entry.fetch_error == "HTTP 401"
            assert entry.is_allowed_default is True

    @pytest.mark.asyncio
    async def test_fetch_500_server_error(self, service):
        """Test robots.txt fetch with 500 server error."""
        mock_response = Mock()
        mock_response.status_code = 500

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            assert entry.fetch_error == "HTTP 500"
            assert entry.is_allowed_default is True

    @pytest.mark.asyncio
    async def test_fetch_timeout(self, service):
        """Test robots.txt fetch with timeout error."""
        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=httpx.TimeoutException("Timeout"))
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            assert entry.fetch_error == "Timeout"
            assert entry.is_allowed_default is True
            assert service._stats['fetch_failures'] == 1

    @pytest.mark.asyncio
    async def test_fetch_network_error(self, service):
        """Test robots.txt fetch with network error."""
        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=Exception("Connection refused"))
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            assert entry.fetch_error == "Connection refused"
            assert entry.is_allowed_default is True


# Robots.txt Parsing Tests

class TestRobotsTxtParsing:
    """Tests for robots.txt parsing functionality."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    @pytest.mark.asyncio
    async def test_parse_allow_all(self, service, sample_robots_txt_allow_all):
        """Test parsing robots.txt that allows all."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            # Parser should allow any path
            assert entry.parser.can_fetch("*", "https://example.com/any/path")

    @pytest.mark.asyncio
    async def test_parse_disallow_all(self, service, sample_robots_txt_disallow_all):
        """Test parsing robots.txt that disallows all."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_disallow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            # Parser should disallow any path
            assert not entry.parser.can_fetch("*", "https://example.com/any/path")

    @pytest.mark.asyncio
    async def test_parse_specific_paths(self, service, sample_robots_txt_specific_paths):
        """Test parsing robots.txt with specific path rules."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_specific_paths

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            # Check allowed paths
            assert entry.parser.can_fetch("*", "https://example.com/boats/listing")
            assert entry.parser.can_fetch("*", "https://example.com/api/public/data")

            # Check disallowed paths
            assert not entry.parser.can_fetch("*", "https://example.com/admin/settings")
            assert not entry.parser.can_fetch("*", "https://example.com/private/data")
            assert not entry.parser.can_fetch("*", "https://example.com/api/internal/data")


# Crawl Delay Tests

class TestCrawlDelay:
    """Tests for crawl delay extraction."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    @pytest.mark.asyncio
    async def test_crawl_delay_extraction(self, service):
        """Test extracting crawl delay from robots.txt."""
        robots_txt = "User-agent: *\nCrawl-delay: 5\nAllow: /\n"
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = robots_txt

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            # Crawl-delay for wildcard user-agent should be 5
            assert entry.crawl_delay == 5

    @pytest.mark.asyncio
    async def test_get_crawl_delay_method(self, service):
        """Test get_crawl_delay public method."""
        robots_txt = "User-agent: *\nCrawl-delay: 5\nAllow: /\n"
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = robots_txt

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            delay = await service.get_crawl_delay("https://example.com/boats")

            assert delay == 5

    @pytest.mark.asyncio
    async def test_crawl_delay_none_when_not_specified(self, service, sample_robots_txt_allow_all):
        """Test crawl delay is None when not specified."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            delay = await service.get_crawl_delay("https://example.com/boats")

            assert delay is None


# User Agent Handling Tests

class TestUserAgentHandling:
    """Tests for user-agent specific rule handling."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService(user_agent="SailNexus-Bot")

    def test_set_user_agent(self, service):
        """Test setting user agent."""
        service.set_user_agent("NewBot/1.0")
        assert service._user_agent == "NewBot/1.0"

    @pytest.mark.asyncio
    async def test_user_agent_specific_rules(self, service, sample_robots_txt_user_agent_specific):
        """Test user-agent specific rule matching."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_user_agent_specific

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            # SailNexus-Bot should be allowed on most paths but not /restricted/
            assert entry.parser.can_fetch("SailNexus-Bot", "https://example.com/boats")
            assert not entry.parser.can_fetch("SailNexus-Bot", "https://example.com/restricted/data")

            # BadBot should be disallowed everywhere
            assert not entry.parser.can_fetch("BadBot", "https://example.com/")

            # Googlebot should be allowed everywhere
            assert entry.parser.can_fetch("Googlebot", "https://example.com/restricted/data")


# URL Allowed Check Tests

class TestIsUrlAllowed:
    """Tests for is_url_allowed method."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    @pytest.mark.asyncio
    async def test_url_allowed(self, service, sample_robots_txt_allow_all):
        """Test checking if URL is allowed."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            result = await service.is_url_allowed("https://example.com/boats/123")

            assert result.is_allowed is True
            assert "allowed" in result.reason
            assert result.domain == "https://example.com"
            assert service._stats['urls_allowed'] == 1

    @pytest.mark.asyncio
    async def test_url_disallowed(self, service, sample_robots_txt_disallow_all):
        """Test checking if URL is disallowed."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_disallow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            result = await service.is_url_allowed("https://example.com/boats/123")

            assert result.is_allowed is False
            assert "disallowed" in result.reason
            assert service._stats['urls_blocked'] == 1

    @pytest.mark.asyncio
    async def test_url_check_with_fetch_error(self, service):
        """Test URL check when robots.txt fetch fails."""
        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=httpx.TimeoutException("Timeout"))
            mock_get_client.return_value = mock_client

            result = await service.is_url_allowed("https://example.com/boats/123")

            # Should allow by default on error
            assert result.is_allowed is True
            assert "error" in result.reason.lower()


# URL Filtering Tests

class TestFilterAllowedUrls:
    """Tests for filter_allowed_urls method."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    @pytest.mark.asyncio
    async def test_filter_urls_all_allowed(self, service, sample_robots_txt_allow_all):
        """Test filtering when all URLs are allowed."""
        urls = [
            "https://example.com/boats/1",
            "https://example.com/boats/2",
            "https://example.com/boats/3"
        ]

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            allowed, blocked = await service.filter_allowed_urls(urls)

            assert len(allowed) == 3
            assert len(blocked) == 0

    @pytest.mark.asyncio
    async def test_filter_urls_some_blocked(self, service, sample_robots_txt_specific_paths):
        """Test filtering with some URLs blocked."""
        urls = [
            "https://example.com/boats/1",
            "https://example.com/admin/settings",
            "https://example.com/api/public/data",
            "https://example.com/private/info"
        ]

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_specific_paths

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            allowed, blocked = await service.filter_allowed_urls(urls)

            assert "https://example.com/boats/1" in allowed
            assert "https://example.com/api/public/data" in allowed
            assert "https://example.com/admin/settings" in blocked
            assert "https://example.com/private/info" in blocked


# Caching Functionality Tests

class TestCachingFunctionality:
    """Tests for caching functionality."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    @pytest.mark.asyncio
    async def test_cache_hit(self, service, sample_robots_txt_allow_all):
        """Test that second request uses cache."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            # First request
            await service.get_robots_txt("https://example.com/boats/1")

            # Second request should hit cache
            await service.get_robots_txt("https://example.com/boats/2")

            assert service._stats['cache_misses'] == 1
            assert service._stats['cache_hits'] == 1

    @pytest.mark.asyncio
    async def test_force_refresh_bypasses_cache(self, service, sample_robots_txt_allow_all):
        """Test that force_refresh bypasses cache."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            # First request
            await service.get_robots_txt("https://example.com/boats/1")

            # Force refresh should bypass cache
            await service.get_robots_txt("https://example.com/boats/2", force_refresh=True)

            assert service._stats['cache_misses'] == 2

    def test_clear_cache_specific_domain(self, service):
        """Test clearing cache for specific domain."""
        from urllib.robotparser import RobotFileParser

        # Add entries to cache
        service._cache["https://example.com"] = RobotsTxtEntry(
            parser=RobotFileParser(),
            fetched_at=datetime.now(timezone.utc)
        )
        service._cache["https://other.com"] = RobotsTxtEntry(
            parser=RobotFileParser(),
            fetched_at=datetime.now(timezone.utc)
        )

        # Clear only one domain
        service.clear_cache("https://example.com")

        assert "https://example.com" not in service._cache
        assert "https://other.com" in service._cache

    def test_clear_cache_all(self, service):
        """Test clearing all cache."""
        from urllib.robotparser import RobotFileParser

        # Add entries to cache
        service._cache["https://example.com"] = RobotsTxtEntry(
            parser=RobotFileParser(),
            fetched_at=datetime.now(timezone.utc)
        )
        service._cache["https://other.com"] = RobotsTxtEntry(
            parser=RobotFileParser(),
            fetched_at=datetime.now(timezone.utc)
        )

        # Clear all
        service.clear_cache()

        assert len(service._cache) == 0


# Statistics Tests

class TestStatistics:
    """Tests for statistics tracking."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    def test_get_stats_structure(self, service):
        """Test get_stats returns correct structure."""
        stats = service.get_stats()

        expected_keys = [
            'cache_hits', 'cache_misses', 'fetch_successes',
            'fetch_failures', 'urls_allowed', 'urls_blocked',
            'cached_domains', 'cache_ttl_seconds', 'user_agent'
        ]

        for key in expected_keys:
            assert key in stats

    def test_stats_include_config(self, service):
        """Test stats include configuration info."""
        stats = service.get_stats()

        assert stats['cache_ttl_seconds'] == 3600.0
        assert stats['user_agent'] == "SailNexus-Bot/1.0"
        assert stats['cached_domains'] == 0


# Edge Cases Tests

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    @pytest.mark.asyncio
    async def test_malformed_robots_txt(self, service, sample_robots_txt_malformed):
        """Test handling malformed robots.txt content."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_malformed

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            # Should not raise exception
            entry = await service._fetch_robots_txt("https://example.com")

            # Parser should still be created, likely allowing everything
            assert entry is not None
            assert entry.fetch_error is None

    @pytest.mark.asyncio
    async def test_empty_robots_txt(self, service, sample_robots_txt_empty):
        """Test handling empty robots.txt content."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_empty

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            entry = await service._fetch_robots_txt("https://example.com")

            # Empty robots.txt should allow everything
            assert entry is not None
            assert entry.parser.can_fetch("*", "https://example.com/any/path")

    @pytest.mark.asyncio
    async def test_url_with_query_params(self, service, sample_robots_txt_allow_all):
        """Test URL checking with query parameters."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            result = await service.is_url_allowed(
                "https://example.com/boats?page=1&sort=price"
            )

            assert result.is_allowed is True
            assert result.domain == "https://example.com"

    @pytest.mark.asyncio
    async def test_url_with_fragment(self, service, sample_robots_txt_allow_all):
        """Test URL checking with fragment identifier."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            result = await service.is_url_allowed(
                "https://example.com/boats/123#details"
            )

            assert result.is_allowed is True

    @pytest.mark.asyncio
    async def test_multiple_domains_in_batch(self, service, sample_robots_txt_allow_all):
        """Test filtering URLs from multiple domains."""
        urls = [
            "https://example.com/boats/1",
            "https://other.com/boats/2",
            "https://example.com/boats/3"
        ]

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_get_client.return_value = mock_client

            allowed, blocked = await service.filter_allowed_urls(urls)

            assert len(allowed) == 3
            assert len(blocked) == 0


# Singleton and Factory Tests

class TestSingletonAndFactory:
    """Tests for singleton pattern and factory functions."""

    def test_get_robots_txt_service_singleton(self):
        """Test that get_robots_txt_service returns singleton."""
        # Reset singleton
        import services.robots_txt_service as module
        module._robots_txt_service = None

        service1 = get_robots_txt_service()
        service2 = get_robots_txt_service()

        assert service1 is service2

    @pytest.mark.asyncio
    async def test_initialize_robots_txt_service(self):
        """Test initialize_robots_txt_service creates configured service."""
        # Reset singleton
        import services.robots_txt_service as module
        module._robots_txt_service = None

        service = await initialize_robots_txt_service(
            user_agent="TestBot/1.0",
            cache_ttl_seconds=900
        )

        assert service._user_agent == "TestBot/1.0"
        assert service._cache_ttl == timedelta(seconds=900)

        # Should also update the singleton
        assert get_robots_txt_service() is service


# Concurrency Tests

class TestConcurrency:
    """Tests for concurrent access handling."""

    @pytest.fixture
    def service(self):
        """Create RobotsTxtService instance."""
        return RobotsTxtService()

    @pytest.mark.asyncio
    async def test_concurrent_fetch_same_domain(self, service, sample_robots_txt_allow_all):
        """Test concurrent fetches for same domain use lock."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.text = sample_robots_txt_allow_all

        fetch_count = 0

        async def mock_get(*args, **kwargs):
            nonlocal fetch_count
            fetch_count += 1
            await asyncio.sleep(0.1)  # Simulate network delay
            return mock_response

        with patch('services.robots_txt_service.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = mock_get
            mock_get_client.return_value = mock_client

            # Launch concurrent requests for same domain
            tasks = [
                service.get_robots_txt("https://example.com/boats/1"),
                service.get_robots_txt("https://example.com/boats/2"),
                service.get_robots_txt("https://example.com/boats/3")
            ]

            await asyncio.gather(*tasks)

            # Due to locking, should only fetch once
            # (subsequent requests wait for lock and hit cache)
            assert fetch_count == 1


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
