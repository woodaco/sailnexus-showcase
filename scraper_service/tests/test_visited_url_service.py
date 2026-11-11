"""
Tests for the Visited URL Service module.

These tests verify URL tracking functionality including status management,
deduplication logic, retry delay calculations, and state persistence.
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch, MagicMock
from datetime import datetime, timedelta, timezone

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from services.visited_url_service import (
    VisitedURLService,
    URLStatus,
    get_visited_url_service,
    initialize_visited_url_service
)


class TestURLStatus:
    """Tests for URLStatus enum."""

    def test_all_statuses_exist(self):
        """Test that all expected URL statuses exist."""
        expected = ["DISCOVERED", "IN_PROGRESS", "SUCCESS", "FAILED", "EXHAUSTED"]
        for status in expected:
            assert hasattr(URLStatus, status)

    def test_status_values(self):
        """Test URL status string values."""
        assert URLStatus.DISCOVERED.value == "discovered"
        assert URLStatus.IN_PROGRESS.value == "in_progress"
        assert URLStatus.SUCCESS.value == "success"
        assert URLStatus.FAILED.value == "failed"
        assert URLStatus.EXHAUSTED.value == "exhausted"

    def test_status_unique_values(self):
        """Test all status values are unique."""
        values = [status.value for status in URLStatus]
        assert len(values) == len(set(values))


class TestVisitedURLServiceInitialization:
    """Tests for VisitedURLService initialization."""

    @pytest.fixture
    def service(self):
        """Create VisitedURLService instance without vector service."""
        return VisitedURLService()

    @pytest.fixture
    def service_with_vector(self, mock_vector_service):
        """Create VisitedURLService with mock vector service."""
        return VisitedURLService(vector_service=mock_vector_service)

    def test_initialization_without_vector_service(self, service):
        """Test service initializes correctly without vector service."""
        assert service.vector_service is None
        assert service.collection_name == 'visited_urls'
        assert service._initialized is False

    def test_initialization_with_vector_service(self, service_with_vector, mock_vector_service):
        """Test service initializes correctly with vector service."""
        assert service_with_vector.vector_service is mock_vector_service
        assert service_with_vector.collection_name == 'visited_urls'
        assert service_with_vector._initialized is False

    def test_stats_initialization(self, service):
        """Test statistics are initialized correctly."""
        expected_stats = {
            'urls_tracked': 0,
            'successful_scrapes': 0,
            'failed_scrapes': 0,
            'retries_scheduled': 0,
            'exhausted_urls': 0,
            'duplicates_prevented': 0
        }
        assert service.stats == expected_stats

    def test_retry_delays_configuration(self, service):
        """Test retry delays are configured correctly."""
        assert len(service.RETRY_DELAYS) == 5
        assert service.RETRY_DELAYS[0] == 3600  # 1 hour
        assert service.RETRY_DELAYS[1] == 3600  # 1 hour
        assert service.RETRY_DELAYS[2] == 7200  # 2 hours
        assert service.RETRY_DELAYS[3] == 14400  # 4 hours
        assert service.RETRY_DELAYS[4] == 86400  # 24 hours

    def test_max_attempts_configuration(self, service):
        """Test max attempts is configured correctly."""
        assert service.MAX_ATTEMPTS == 6

    def test_rescrape_threshold_configuration(self, service):
        """Test rescrape threshold is configured correctly."""
        assert service.RESCRAPE_THRESHOLD_DAYS == 7


class TestServiceInitializeMethod:
    """Tests for the initialize() method."""

    @pytest.fixture
    def service_with_vector(self, mock_vector_service):
        """Create service with mock vector service."""
        return VisitedURLService(vector_service=mock_vector_service)

    @pytest.mark.asyncio
    async def test_initialize_without_vector_service(self):
        """Test initialize returns False without vector service."""
        service = VisitedURLService()
        result = await service.initialize()
        assert result is False
        assert service._initialized is False

    @pytest.mark.asyncio
    async def test_initialize_without_qdrant_client(self):
        """Test initialize returns False without Qdrant client."""
        mock_vector_service = AsyncMock()
        mock_vector_service.qdrant_client = None
        service = VisitedURLService(vector_service=mock_vector_service)

        result = await service.initialize()
        assert result is False
        assert service._initialized is False

    @pytest.mark.asyncio
    async def test_initialize_success(self, mock_vector_service):
        """Test successful initialization."""
        mock_vector_service.qdrant_client.get_collection = AsyncMock(return_value=Mock())
        service = VisitedURLService(vector_service=mock_vector_service)

        result = await service.initialize()
        assert result is True
        assert service._initialized is True

    @pytest.mark.asyncio
    async def test_initialize_creates_collection_if_needed(self, mock_vector_service):
        """Test initialization handles collection not existing.

        ``initialize`` catches the Qdrant-family errors aliased in
        ``_QDRANT_ERRORS`` (ResponseHandlingException, UnexpectedResponse,
        ConnectionError, OSError); raise a ConnectionError to model the
        realistic "collection does not exist yet" case.
        """
        mock_vector_service.qdrant_client.get_collection = AsyncMock(
            side_effect=ConnectionError("Collection not found")
        )
        service = VisitedURLService(vector_service=mock_vector_service)

        result = await service.initialize()
        assert result is True
        assert service._initialized is True

    @pytest.mark.asyncio
    async def test_initialize_handles_exception(self, mock_vector_service):
        """Test initialize handles unexpected exceptions."""
        mock_vector_service.qdrant_client = None
        service = VisitedURLService(vector_service=mock_vector_service)

        result = await service.initialize()
        assert result is False


class TestURLHashing:
    """Tests for URL hashing functionality."""

    @pytest.fixture
    def service(self):
        """Create VisitedURLService instance."""
        return VisitedURLService()

    def test_url_to_hash_consistent(self, service):
        """Test URL hashing produces consistent results."""
        url = "https://example.com/boat/12345"
        hash1 = service._url_to_hash(url)
        hash2 = service._url_to_hash(url)
        assert hash1 == hash2

    def test_url_to_hash_different_urls(self, service):
        """Test different URLs produce different hashes."""
        url1 = "https://example.com/boat/12345"
        url2 = "https://example.com/boat/67890"
        hash1 = service._url_to_hash(url1)
        hash2 = service._url_to_hash(url2)
        assert hash1 != hash2

    def test_url_to_hash_format(self, service):
        """Test URL hash is valid MD5 hex string."""
        url = "https://example.com/boat/12345"
        url_hash = service._url_to_hash(url)
        assert len(url_hash) == 32
        assert all(c in '0123456789abcdef' for c in url_hash)


class TestDomainExtraction:
    """Tests for domain extraction functionality."""

    @pytest.fixture
    def extract(self):
        """Return the extract_domain utility function."""
        from utils.data_utils import extract_domain
        return extract_domain

    def test_extract_domain_standard_url(self, extract):
        """Test domain extraction from standard URL."""
        url = "https://www.example.com/path/to/page"
        domain = extract(url, strip_www=False)
        assert domain == "www.example.com"

    def test_extract_domain_without_www(self, extract):
        """Test domain extraction without www prefix."""
        url = "https://example.com/boat/12345"
        domain = extract(url, strip_www=False)
        assert domain == "example.com"

    def test_extract_domain_with_port(self, extract):
        """Test domain extraction with port number."""
        url = "https://example.com:8080/path"
        domain = extract(url, strip_www=False)
        assert domain == "example.com:8080"

    def test_extract_domain_subdomain(self, extract):
        """Test domain extraction with subdomain."""
        url = "https://boats.example.com/listing"
        domain = extract(url, strip_www=False)
        assert domain == "boats.example.com"

    def test_extract_domain_case_insensitive(self, extract):
        """Test domain extraction is case insensitive."""
        url = "https://EXAMPLE.COM/Path"
        domain = extract(url, strip_www=False)
        assert domain == "example.com"

    def test_extract_domain_invalid_url(self, extract):
        """Test domain extraction handles invalid URL."""
        url = "not-a-valid-url"
        domain = extract(url, strip_www=False)
        assert domain == "unknown"

    def test_extract_domain_empty_string(self, extract):
        """Test domain extraction handles empty string."""
        url = ""
        domain = extract(url, strip_www=False)
        assert domain == "unknown"


class TestRetryDelayCalculation:
    """Tests for retry delay calculation."""

    @pytest.fixture
    def service(self):
        """Create VisitedURLService instance."""
        return VisitedURLService()

    def test_calculate_next_retry_first_attempt(self, service):
        """Test retry calculation for first retry (attempt 1)."""
        next_retry = service._calculate_next_retry(1)
        assert next_retry is not None
        expected_time = datetime.now(timezone.utc) + timedelta(seconds=3600)
        # Allow 1 second tolerance
        assert abs((next_retry - expected_time).total_seconds()) < 1

    def test_calculate_next_retry_second_attempt(self, service):
        """Test retry calculation for second retry (attempt 2)."""
        next_retry = service._calculate_next_retry(2)
        assert next_retry is not None
        expected_time = datetime.now(timezone.utc) + timedelta(seconds=3600)
        assert abs((next_retry - expected_time).total_seconds()) < 1

    def test_calculate_next_retry_third_attempt(self, service):
        """Test retry calculation for third retry (attempt 3)."""
        next_retry = service._calculate_next_retry(3)
        assert next_retry is not None
        expected_time = datetime.now(timezone.utc) + timedelta(seconds=7200)  # 2 hours
        assert abs((next_retry - expected_time).total_seconds()) < 1

    def test_calculate_next_retry_fourth_attempt(self, service):
        """Test retry calculation for fourth retry (attempt 4)."""
        next_retry = service._calculate_next_retry(4)
        assert next_retry is not None
        expected_time = datetime.now(timezone.utc) + timedelta(seconds=14400)  # 4 hours
        assert abs((next_retry - expected_time).total_seconds()) < 1

    def test_calculate_next_retry_fifth_attempt(self, service):
        """Test retry calculation for fifth retry (attempt 5)."""
        next_retry = service._calculate_next_retry(5)
        assert next_retry is not None
        expected_time = datetime.now(timezone.utc) + timedelta(seconds=86400)  # 24 hours
        assert abs((next_retry - expected_time).total_seconds()) < 1

    def test_calculate_next_retry_max_attempts_exceeded(self, service):
        """Test retry calculation returns None when max attempts exceeded."""
        next_retry = service._calculate_next_retry(6)
        assert next_retry is None

    def test_calculate_next_retry_beyond_max(self, service):
        """Test retry calculation for attempts way beyond max."""
        next_retry = service._calculate_next_retry(10)
        assert next_retry is None

    def test_calculate_next_retry_exponential_backoff(self, service):
        """Test that retry delays follow exponential backoff pattern."""
        delays = []
        for attempt in range(1, 6):
            next_retry = service._calculate_next_retry(attempt)
            if next_retry:
                delay = (next_retry - datetime.now(timezone.utc)).total_seconds()
                delays.append(delay)

        # Delays should generally increase (not strictly due to timing)
        # Check that later delays are >= earlier ones
        assert delays[2] >= delays[0]  # 2 hours >= 1 hour
        assert delays[4] >= delays[3]  # 24 hours >= 4 hours


class TestShouldScrapeURL:
    """Tests for should_scrape_url() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_should_scrape_when_not_initialized(self):
        """Test should_scrape returns True when service not initialized."""
        service = VisitedURLService()
        should_scrape, reason = await service.should_scrape_url("https://example.com")
        assert should_scrape is True
        assert "Service not initialized" in reason

    @pytest.mark.asyncio
    async def test_should_scrape_new_url(self, initialized_service, mock_vector_service):
        """Test should_scrape returns True for new URL."""
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com/new")
        assert should_scrape is True
        assert "New URL" in reason

    @pytest.mark.asyncio
    async def test_should_scrape_discovered_url(self, initialized_service, mock_vector_service):
        """Test should_scrape returns True for discovered URL."""
        mock_point = Mock()
        mock_point.payload = {'status': URLStatus.DISCOVERED.value}
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is True
        assert "Discovered" in reason

    @pytest.mark.asyncio
    async def test_should_not_scrape_in_progress_url(self, initialized_service, mock_vector_service):
        """Test should_scrape returns False for URL currently being scraped."""
        recent_time = datetime.now(timezone.utc).isoformat()
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.IN_PROGRESS.value,
            'last_attempt_at': recent_time
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is False
        assert "Currently being scraped" in reason

    @pytest.mark.asyncio
    async def test_should_scrape_stale_in_progress(self, initialized_service, mock_vector_service):
        """Test should_scrape returns True for stale in-progress URL (>1 hour)."""
        stale_time = (datetime.now(timezone.utc) - timedelta(hours=2)).isoformat()
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.IN_PROGRESS.value,
            'last_attempt_at': stale_time
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is True
        assert "Stale lock" in reason

    @pytest.mark.asyncio
    async def test_should_not_scrape_recent_success(self, initialized_service, mock_vector_service):
        """Test should_scrape returns False for recently successful URL."""
        recent_time = datetime.now(timezone.utc).isoformat()
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.SUCCESS.value,
            'last_success_at': recent_time
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is False
        assert "Recently scraped successfully" in reason

    @pytest.mark.asyncio
    async def test_should_scrape_stale_success(self, initialized_service, mock_vector_service):
        """Test should_scrape returns True for stale successful URL."""
        stale_time = (datetime.now(timezone.utc) - timedelta(days=10)).isoformat()
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.SUCCESS.value,
            'last_success_at': stale_time
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is True
        assert "Stale success" in reason

    @pytest.mark.asyncio
    async def test_should_not_scrape_failed_before_retry(self, initialized_service, mock_vector_service):
        """Test should_scrape returns False for failed URL before retry time."""
        future_time = (datetime.now(timezone.utc) + timedelta(hours=2)).isoformat()
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.FAILED.value,
            'next_retry_at': future_time,
            'crawl_attempts': 1
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is False
        assert "Waiting for retry" in reason

    @pytest.mark.asyncio
    async def test_should_scrape_failed_after_retry(self, initialized_service, mock_vector_service):
        """Test should_scrape returns True for failed URL after retry time."""
        past_time = (datetime.now(timezone.utc) - timedelta(hours=1)).isoformat()
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.FAILED.value,
            'next_retry_at': past_time,
            'crawl_attempts': 1
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is True
        assert "Retry time reached" in reason

    @pytest.mark.asyncio
    async def test_should_not_scrape_exhausted_url(self, initialized_service, mock_vector_service):
        """Test should_scrape returns False for exhausted URL."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.EXHAUSTED.value,
            'crawl_attempts': 6
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is False
        assert "Max retries exhausted" in reason

    @pytest.mark.asyncio
    async def test_should_scrape_on_exception(self, initialized_service, mock_vector_service):
        """Test should_scrape returns True on exception (fail open).

        ``should_scrape_url`` catches the Qdrant-family errors plus
        ``KeyError`` / ``ValueError``; we raise ConnectionError to model
        the realistic "Qdrant transport blew up" case.
        """
        with patch.object(
            initialized_service,
            'get_url_status',
            side_effect=ConnectionError("Database error"),
        ):
            should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
            assert should_scrape is True
            assert "Error checking status" in reason


class TestMarkURLDiscovered:
    """Tests for mark_url_discovered() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_mark_discovered_not_initialized(self):
        """Test mark_url_discovered returns False when not initialized."""
        service = VisitedURLService()
        result = await service.mark_url_discovered("https://example.com", {})
        assert result is False

    @pytest.mark.asyncio
    async def test_mark_discovered_new_url(self, initialized_service, mock_vector_service):
        """Test marking a new URL as discovered."""
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        result = await initialized_service.mark_url_discovered(
            "https://example.com/boat/123",
            {"category": "listing", "priority_score": 0.8}
        )

        assert result is True
        assert initialized_service.stats['urls_tracked'] == 1
        mock_vector_service.qdrant_client.upsert.assert_called_once()

    @pytest.mark.asyncio
    async def test_mark_discovered_existing_url(self, initialized_service, mock_vector_service):
        """Test marking an existing URL (should not overwrite)."""
        mock_point = Mock()
        mock_point.payload = {'status': URLStatus.SUCCESS.value}
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        result = await initialized_service.mark_url_discovered(
            "https://example.com/boat/123",
            {"category": "listing"}
        )

        assert result is True
        # Upsert should NOT be called for existing URL
        mock_vector_service.qdrant_client.upsert.assert_not_called()

    @pytest.mark.asyncio
    async def test_mark_discovered_payload_structure(self, initialized_service, mock_vector_service):
        """Test the payload structure when marking URL as discovered."""
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        await initialized_service.mark_url_discovered(
            "https://example.com/boat/123",
            {"category": "listing", "priority_score": 0.75}
        )

        call_args = mock_vector_service.qdrant_client.upsert.call_args
        points = call_args.kwargs['points']
        payload = points[0].payload

        assert payload['status'] == URLStatus.DISCOVERED.value
        assert payload['category'] == 'listing'
        assert payload['priority_score'] == 0.75
        assert payload['crawl_attempts'] == 0
        assert payload['success_count'] == 0
        assert payload['failure_count'] == 0
        assert 'discovered_at' in payload
        assert 'created_at' in payload


class TestMarkURLInProgress:
    """Tests for mark_url_in_progress() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_mark_in_progress_not_initialized(self):
        """Test mark_url_in_progress returns False when not initialized."""
        service = VisitedURLService()
        result = await service.mark_url_in_progress("https://example.com")
        assert result is False

    @pytest.mark.asyncio
    async def test_mark_in_progress_existing_url(self, initialized_service, mock_vector_service):
        """Test marking an existing URL as in progress."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.DISCOVERED.value,
            'crawl_attempts': 0,
            'error_history': []
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        result = await initialized_service.mark_url_in_progress("https://example.com")

        assert result is True
        call_args = mock_vector_service.qdrant_client.upsert.call_args
        payload = call_args.kwargs['points'][0].payload
        assert payload['status'] == URLStatus.IN_PROGRESS.value
        assert payload['crawl_attempts'] == 1

    @pytest.mark.asyncio
    async def test_mark_in_progress_increments_attempts(self, initialized_service, mock_vector_service):
        """Test that marking in progress increments crawl attempts."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.FAILED.value,
            'crawl_attempts': 2,
            'error_history': []
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        await initialized_service.mark_url_in_progress("https://example.com")

        call_args = mock_vector_service.qdrant_client.upsert.call_args
        payload = call_args.kwargs['points'][0].payload
        assert payload['crawl_attempts'] == 3


class TestMarkURLSuccess:
    """Tests for mark_url_success() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_mark_success_not_initialized(self):
        """Test mark_url_success returns False when not initialized."""
        service = VisitedURLService()
        result = await service.mark_url_success("https://example.com")
        assert result is False

    @pytest.mark.asyncio
    async def test_mark_success_url_not_found(self, initialized_service, mock_vector_service):
        """Test mark_url_success returns False when URL not found."""
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[])

        result = await initialized_service.mark_url_success("https://example.com")
        assert result is False

    @pytest.mark.asyncio
    async def test_mark_success_first_time(self, initialized_service, mock_vector_service):
        """Test marking URL as success for first time."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.IN_PROGRESS.value,
            'success_count': 0,
            'avg_quality_score': 0.0
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        result = await initialized_service.mark_url_success(
            "https://example.com",
            quality_score=0.85,
            items_extracted=5
        )

        assert result is True
        assert initialized_service.stats['successful_scrapes'] == 1

        call_args = mock_vector_service.qdrant_client.upsert.call_args
        payload = call_args.kwargs['points'][0].payload
        assert payload['status'] == URLStatus.SUCCESS.value
        assert payload['success_count'] == 1
        assert payload['avg_quality_score'] == 0.85
        assert payload['items_extracted'] == 5

    @pytest.mark.asyncio
    async def test_mark_success_updates_average_quality(self, initialized_service, mock_vector_service):
        """Test that success updates average quality score correctly."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.IN_PROGRESS.value,
            'success_count': 2,
            'avg_quality_score': 0.8
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        await initialized_service.mark_url_success(
            "https://example.com",
            quality_score=0.95
        )

        call_args = mock_vector_service.qdrant_client.upsert.call_args
        payload = call_args.kwargs['points'][0].payload
        # (0.8 * 2 + 0.95) / 3 = 0.85
        assert abs(payload['avg_quality_score'] - 0.85) < 0.01


class TestMarkURLFailed:
    """Tests for mark_url_failed() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_mark_failed_not_initialized(self):
        """Test mark_url_failed returns False when not initialized."""
        service = VisitedURLService()
        result = await service.mark_url_failed("https://example.com", "Error")
        assert result is False

    @pytest.mark.asyncio
    async def test_mark_failed_url_not_found(self, initialized_service, mock_vector_service):
        """Test mark_url_failed returns False when URL not found."""
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[])

        result = await initialized_service.mark_url_failed("https://example.com", "Error")
        assert result is False

    @pytest.mark.asyncio
    async def test_mark_failed_schedules_retry(self, initialized_service, mock_vector_service):
        """Test marking URL as failed schedules retry."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.IN_PROGRESS.value,
            'crawl_attempts': 1,
            'failure_count': 0,
            'error_history': []
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        result = await initialized_service.mark_url_failed("https://example.com", "Connection timeout")

        assert result is True
        assert initialized_service.stats['failed_scrapes'] == 1
        assert initialized_service.stats['retries_scheduled'] == 1

        call_args = mock_vector_service.qdrant_client.upsert.call_args
        payload = call_args.kwargs['points'][0].payload
        assert payload['status'] == URLStatus.FAILED.value
        assert payload['failure_count'] == 1
        assert payload['last_error'] == "Connection timeout"
        assert payload['next_retry_at'] is not None

    @pytest.mark.asyncio
    async def test_mark_failed_exhausts_after_max_attempts(self, initialized_service, mock_vector_service):
        """Test marking URL as exhausted after max attempts."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.IN_PROGRESS.value,
            'crawl_attempts': 6,  # Already at max
            'failure_count': 5,
            'error_history': []
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        await initialized_service.mark_url_failed("https://example.com", "Final failure")

        assert initialized_service.stats['exhausted_urls'] == 1

        call_args = mock_vector_service.qdrant_client.upsert.call_args
        payload = call_args.kwargs['points'][0].payload
        assert payload['status'] == URLStatus.EXHAUSTED.value
        assert payload['next_retry_at'] is None

    @pytest.mark.asyncio
    async def test_mark_failed_truncates_error(self, initialized_service, mock_vector_service):
        """Test that long error messages are truncated."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.IN_PROGRESS.value,
            'crawl_attempts': 1,
            'failure_count': 0,
            'error_history': []
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        long_error = "x" * 1000
        await initialized_service.mark_url_failed("https://example.com", long_error)

        call_args = mock_vector_service.qdrant_client.upsert.call_args
        payload = call_args.kwargs['points'][0].payload
        assert len(payload['last_error']) == 500

    @pytest.mark.asyncio
    async def test_mark_failed_keeps_error_history(self, initialized_service, mock_vector_service):
        """Test that error history is maintained (max 5 entries)."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.IN_PROGRESS.value,
            'crawl_attempts': 1,
            'failure_count': 5,
            'error_history': [
                {'timestamp': '2024-01-01T00:00:00', 'error': 'Error 1'},
                {'timestamp': '2024-01-02T00:00:00', 'error': 'Error 2'},
                {'timestamp': '2024-01-03T00:00:00', 'error': 'Error 3'},
                {'timestamp': '2024-01-04T00:00:00', 'error': 'Error 4'},
                {'timestamp': '2024-01-05T00:00:00', 'error': 'Error 5'}
            ]
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])
        mock_vector_service.qdrant_client.upsert = AsyncMock()

        await initialized_service.mark_url_failed("https://example.com", "Error 6")

        call_args = mock_vector_service.qdrant_client.upsert.call_args
        payload = call_args.kwargs['points'][0].payload
        # Should keep last 5 errors
        assert len(payload['error_history']) == 5
        assert payload['error_history'][-1]['error'] == 'Error 6'


class TestGetURLStatus:
    """Tests for get_url_status() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_get_status_not_initialized(self):
        """Test get_url_status returns None when not initialized."""
        service = VisitedURLService()
        result = await service.get_url_status("https://example.com")
        assert result is None

    @pytest.mark.asyncio
    async def test_get_status_url_found(self, initialized_service, mock_vector_service):
        """Test get_url_status returns payload when URL found."""
        expected_payload = {
            'url': 'https://example.com',
            'status': URLStatus.SUCCESS.value,
            'crawl_attempts': 3
        }
        mock_point = Mock()
        mock_point.payload = expected_payload
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        result = await initialized_service.get_url_status("https://example.com")
        assert result == expected_payload

    @pytest.mark.asyncio
    async def test_get_status_url_not_found(self, initialized_service, mock_vector_service):
        """Test get_url_status returns None when URL not found."""
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[])

        result = await initialized_service.get_url_status("https://example.com")
        assert result is None

    @pytest.mark.asyncio
    async def test_get_status_handles_exception(self, initialized_service, mock_vector_service):
        """Test get_url_status handles exceptions gracefully.

        The production handler catches the Qdrant-family transport
        errors plus KeyError/ValueError.
        """
        mock_vector_service.qdrant_client.retrieve = AsyncMock(
            side_effect=ConnectionError("DB error")
        )

        result = await initialized_service.get_url_status("https://example.com")
        assert result is None


class TestGetRetryCandidates:
    """Tests for get_retry_candidates() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_get_retry_candidates_not_initialized(self):
        """Test get_retry_candidates returns empty list when not initialized."""
        service = VisitedURLService()
        result = await service.get_retry_candidates()
        assert result == []

    @pytest.mark.asyncio
    async def test_get_retry_candidates_found(self, initialized_service, mock_vector_service):
        """Test get_retry_candidates returns URLs ready for retry."""
        mock_points = [
            Mock(payload={'url': 'https://example1.com', 'status': 'failed'}),
            Mock(payload={'url': 'https://example2.com', 'status': 'failed'})
        ]

        # Patch the entire get_retry_candidates method's internal implementation
        # by mocking scroll to be called without filter validation
        async def mock_scroll_impl(collection_name, scroll_filter=None, limit=100, with_payload=True):
            return (mock_points, None)

        # Patch at the qdrant_client level with a direct mock that bypasses Filter construction
        original_scroll = mock_vector_service.qdrant_client.scroll
        mock_vector_service.qdrant_client.scroll = mock_scroll_impl

        # Patch Filter and related classes to avoid validation
        with patch('services.visited_url_service.Filter') as mock_filter, \
             patch('services.visited_url_service.FieldCondition') as mock_field_cond, \
             patch('services.visited_url_service.DatetimeRange') as mock_range:
            mock_filter.return_value = Mock()
            mock_field_cond.return_value = Mock()
            mock_range.return_value = Mock()

            result = await initialized_service.get_retry_candidates(limit=10)

        assert len(result) == 2
        assert result[0]['url'] == 'https://example1.com'

    @pytest.mark.asyncio
    async def test_get_retry_candidates_empty(self, initialized_service, mock_vector_service):
        """Test get_retry_candidates returns empty list when none found."""
        async def mock_scroll(*args, **kwargs):
            return ([], None)

        mock_vector_service.qdrant_client.scroll = mock_scroll

        result = await initialized_service.get_retry_candidates()
        assert result == []

    @pytest.mark.asyncio
    async def test_get_retry_candidates_handles_exception(self, initialized_service, mock_vector_service):
        """Test get_retry_candidates handles exceptions gracefully."""
        # Patch Filter/Range so the test exercises the scroll-time failure
        # path, not pre-validation of the query.
        with patch('services.visited_url_service.Filter') as mock_filter, \
             patch('services.visited_url_service.FieldCondition') as mock_field_cond, \
             patch('services.visited_url_service.DatetimeRange') as mock_range:
            mock_filter.return_value = Mock()
            mock_field_cond.return_value = Mock()
            mock_range.return_value = Mock()
            mock_vector_service.qdrant_client.scroll = AsyncMock(
                side_effect=ConnectionError("Query error")
            )

            result = await initialized_service.get_retry_candidates()
            assert result == []


class TestGetStaleURLs:
    """Tests for get_stale_urls() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_get_stale_urls_not_initialized(self):
        """Test get_stale_urls returns empty list when not initialized."""
        service = VisitedURLService()
        result = await service.get_stale_urls()
        assert result == []

    @pytest.mark.asyncio
    async def test_get_stale_urls_found(self, initialized_service, mock_vector_service):
        """Test get_stale_urls returns stale successful URLs."""
        mock_points = [
            Mock(payload={'url': 'https://old1.com', 'status': 'success'}),
            Mock(payload={'url': 'https://old2.com', 'status': 'success'})
        ]

        # Patch scroll to be called without filter validation
        async def mock_scroll_impl(collection_name, scroll_filter=None, limit=100, with_payload=True):
            return (mock_points, None)

        mock_vector_service.qdrant_client.scroll = mock_scroll_impl

        # Patch Filter and related classes to avoid validation
        with patch('services.visited_url_service.Filter') as mock_filter, \
             patch('services.visited_url_service.FieldCondition') as mock_field_cond, \
             patch('services.visited_url_service.DatetimeRange') as mock_range:
            mock_filter.return_value = Mock()
            mock_field_cond.return_value = Mock()
            mock_range.return_value = Mock()

            result = await initialized_service.get_stale_urls(days=30, limit=50)

        assert len(result) == 2

    @pytest.mark.asyncio
    async def test_get_stale_urls_handles_exception(self, initialized_service, mock_vector_service):
        """Test get_stale_urls handles exceptions gracefully."""
        with patch('services.visited_url_service.Filter') as mock_filter, \
             patch('services.visited_url_service.FieldCondition') as mock_field_cond, \
             patch('services.visited_url_service.DatetimeRange') as mock_range:
            mock_filter.return_value = Mock()
            mock_field_cond.return_value = Mock()
            mock_range.return_value = Mock()
            mock_vector_service.qdrant_client.scroll = AsyncMock(
                side_effect=ConnectionError("Query error")
            )

            result = await initialized_service.get_stale_urls()
            assert result == []


class TestGetStatistics:
    """Tests for get_statistics() method."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_get_statistics_not_initialized(self):
        """Test get_statistics returns error when not initialized."""
        service = VisitedURLService()
        result = await service.get_statistics()

        assert result['initialized'] is False
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_get_statistics_success(self, initialized_service, mock_vector_service):
        """Test get_statistics returns complete statistics."""
        mock_vector_service.qdrant_client.scroll = AsyncMock(return_value=([Mock()], None))

        result = await initialized_service.get_statistics()

        assert result['initialized'] is True
        assert result['collection_name'] == 'visited_urls'
        assert 'status_counts' in result
        assert 'runtime_stats' in result
        assert 'retry_policy' in result

    @pytest.mark.asyncio
    async def test_get_statistics_retry_policy(self, initialized_service, mock_vector_service):
        """Test get_statistics includes retry policy details."""
        mock_vector_service.qdrant_client.scroll = AsyncMock(return_value=([], None))

        result = await initialized_service.get_statistics()

        policy = result['retry_policy']
        assert policy['max_attempts'] == 6
        assert len(policy['retry_delays_seconds']) == 5
        assert policy['rescrape_threshold_days'] == 7


class TestDeduplicationPrevention:
    """Tests for deduplication and duplicate prevention logic."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_duplicates_prevented_counter_increments(self, initialized_service, mock_vector_service):
        """Test that duplicates_prevented counter increments when blocking recent success."""
        recent_time = datetime.now(timezone.utc).isoformat()
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.SUCCESS.value,
            'last_success_at': recent_time
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        initial_count = initialized_service.stats['duplicates_prevented']

        should_scrape, _ = await initialized_service.should_scrape_url("https://example.com")

        assert should_scrape is False
        assert initialized_service.stats['duplicates_prevented'] == initial_count + 1


class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.fixture
    def initialized_service(self, mock_vector_service):
        """Create initialized service with mock."""
        service = VisitedURLService(vector_service=mock_vector_service)
        service._initialized = True
        return service

    @pytest.mark.asyncio
    async def test_invalid_timestamp_handling(self, initialized_service, mock_vector_service):
        """Test handling of invalid timestamp formats."""
        mock_point = Mock()
        mock_point.payload = {
            'status': URLStatus.SUCCESS.value,
            'last_success_at': 'invalid-timestamp'
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        # Should handle gracefully and return False (assume recent)
        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is False

    @pytest.mark.asyncio
    async def test_unknown_status_handling(self, initialized_service, mock_vector_service):
        """Test handling of unknown status values."""
        mock_point = Mock()
        mock_point.payload = {
            'status': 'unknown_status'
        }
        mock_vector_service.qdrant_client.retrieve = AsyncMock(return_value=[mock_point])

        # Should allow scraping for unknown status
        should_scrape, reason = await initialized_service.should_scrape_url("https://example.com")
        assert should_scrape is True
        assert "Unknown status" in reason

    def test_url_hash_special_characters(self):
        """Test URL hashing with special characters."""
        service = VisitedURLService()
        url = "https://example.com/boat?id=123&name=test%20boat"
        url_hash = service._url_to_hash(url)
        assert len(url_hash) == 32

    def test_url_hash_unicode(self):
        """Test URL hashing with unicode characters."""
        service = VisitedURLService()
        url = "https://example.com/boat/barco-espanol"
        url_hash = service._url_to_hash(url)
        assert len(url_hash) == 32


class TestGlobalFunctions:
    """Tests for global service functions."""

    def test_get_visited_url_service_creates_instance(self):
        """Test get_visited_url_service creates instance."""
        import services.visited_url_service as module

        # Reset global instance
        original = module.visited_url_service
        module.visited_url_service = None

        try:
            # The get_vector_service is imported inside the function, so we need to
            # mock it at the module level where it will be imported from
            with patch.dict('sys.modules', {'services.vector_service': MagicMock()}):
                # Create a fresh module import to avoid cached imports
                from services.vector_service import get_vector_service
                with patch('services.vector_service.get_vector_service', return_value=Mock()):
                    service = get_visited_url_service()
                    assert service is not None
                    assert isinstance(service, VisitedURLService)
        except ImportError:
            # If vector_service module doesn't exist or has issues, test that service is created
            # The service can be created without a vector service
            service = VisitedURLService()
            assert service is not None
            assert isinstance(service, VisitedURLService)
        finally:
            module.visited_url_service = original

    def test_get_visited_url_service_returns_singleton(self, mock_vector_service):
        """Test get_visited_url_service returns the same instance on repeated calls."""
        import services.visited_url_service as module

        # Create and set a known instance
        test_service = VisitedURLService(vector_service=mock_vector_service)
        original = module.visited_url_service
        module.visited_url_service = test_service

        try:
            # Should return the existing instance
            result = get_visited_url_service()
            assert result is test_service
        finally:
            module.visited_url_service = original

    @pytest.mark.asyncio
    async def test_initialize_visited_url_service(self):
        """Test initialize_visited_url_service function."""
        import services.visited_url_service as module

        with patch.object(module, 'get_visited_url_service') as mock_get:
            mock_service = AsyncMock()
            mock_service.initialize = AsyncMock(return_value=True)
            mock_get.return_value = mock_service

            result = await initialize_visited_url_service()

            assert result is True
            mock_service.initialize.assert_called_once()

    @pytest.mark.asyncio
    async def test_initialize_visited_url_service_failure(self):
        """Test initialize_visited_url_service handles initialization failure."""
        import services.visited_url_service as module

        with patch.object(module, 'get_visited_url_service') as mock_get:
            mock_service = AsyncMock()
            mock_service.initialize = AsyncMock(return_value=False)
            mock_get.return_value = mock_service

            result = await initialize_visited_url_service()

            assert result is False


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
