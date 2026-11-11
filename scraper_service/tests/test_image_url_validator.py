"""
Tests for the Image URL Validator module.

These tests verify image URL validation functionality including
HEAD request validation, content-type checking, timeout handling,
async validation operations, URL format validation, and edge cases.
"""

import pytest
import asyncio
import sys
import os
from unittest.mock import Mock, patch, AsyncMock, MagicMock
from typing import List

import httpx

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from services.image_url_validator import (
    ImageUrlValidator,
    ImageUrlValidationResult,
    VALID_IMAGE_CONTENT_TYPES,
    get_image_url_validator
)


# Test Fixtures

@pytest.fixture
def mock_image_processing_config():
    """Create a mock image processing config for testing."""
    mock_config = Mock()
    mock_config.url_validation_timeout = 5
    mock_config.max_concurrent_validation = 10
    mock_config.enable_url_validation = True
    mock_config.allow_download_on_validation_timeout = True
    return mock_config


@pytest.fixture
def validator_with_config(mock_image_processing_config):
    """Create an ImageUrlValidator with mocked config."""
    with patch('services.image_url_validator.get_config', return_value=MagicMock(image_processing=mock_image_processing_config)):
        return ImageUrlValidator()


@pytest.fixture
def validator_disabled(mock_image_processing_config):
    """Create an ImageUrlValidator with validation disabled."""
    mock_config = Mock()
    mock_config.url_validation_timeout = 5
    mock_config.max_concurrent_validation = 10
    mock_config.enable_url_validation = False
    mock_config.allow_download_on_validation_timeout = True
    with patch('services.image_url_validator.get_config', return_value=MagicMock(image_processing=mock_config)):
        return ImageUrlValidator()


@pytest.fixture
def validator_strict_timeout(mock_image_processing_config):
    """Create an ImageUrlValidator that does not allow downloads on timeout."""
    mock_config = Mock()
    mock_config.url_validation_timeout = 5
    mock_config.max_concurrent_validation = 10
    mock_config.enable_url_validation = True
    mock_config.allow_download_on_validation_timeout = False
    with patch('services.image_url_validator.get_config', return_value=MagicMock(image_processing=mock_config)):
        return ImageUrlValidator()


@pytest.fixture
def sample_image_urls() -> List[str]:
    """Provide sample image URLs for testing."""
    return [
        "https://example.com/images/boat1.jpg",
        "https://example.com/images/boat2.png",
        "https://example.com/images/boat3.webp",
        "https://example.com/images/boat4.gif",
    ]


# Test ImageUrlValidationResult

class TestImageUrlValidationResult:
    """Tests for ImageUrlValidationResult dataclass."""

    def test_valid_result_creation(self):
        """Test creating a valid result."""
        result = ImageUrlValidationResult(
            url="https://example.com/image.jpg",
            is_valid=True,
            status_code=200,
            content_type="image/jpeg",
            content_length=12345
        )

        assert result.url == "https://example.com/image.jpg"
        assert result.is_valid is True
        assert result.status_code == 200
        assert result.content_type == "image/jpeg"
        assert result.content_length == 12345
        assert result.error is None
        assert result.timed_out is False

    def test_invalid_result_creation(self):
        """Test creating an invalid result."""
        result = ImageUrlValidationResult(
            url="https://example.com/image.jpg",
            is_valid=False,
            status_code=404,
            error="HTTP 404"
        )

        assert result.is_valid is False
        assert result.status_code == 404
        assert result.error == "HTTP 404"

    def test_timeout_result_creation(self):
        """Test creating a timeout result."""
        result = ImageUrlValidationResult(
            url="https://example.com/image.jpg",
            is_valid=True,  # allow_on_timeout=True
            error="Timeout",
            timed_out=True
        )

        assert result.timed_out is True
        assert result.error == "Timeout"

    def test_repr_valid(self):
        """Test repr for valid result."""
        result = ImageUrlValidationResult(
            url="https://example.com/image.jpg",
            is_valid=True,
            content_type="image/jpeg"
        )
        repr_str = repr(result)
        assert "Valid(" in repr_str
        assert "image/jpeg" in repr_str

    def test_repr_invalid(self):
        """Test repr for invalid result."""
        result = ImageUrlValidationResult(
            url="https://example.com/image.jpg",
            is_valid=False,
            error="HTTP 404"
        )
        repr_str = repr(result)
        assert "Invalid(" in repr_str
        assert "HTTP 404" in repr_str


# Test VALID_IMAGE_CONTENT_TYPES

class TestValidImageContentTypes:
    """Tests for VALID_IMAGE_CONTENT_TYPES set."""

    def test_jpeg_types_included(self):
        """Test JPEG content types are included."""
        assert 'image/jpeg' in VALID_IMAGE_CONTENT_TYPES
        assert 'image/jpg' in VALID_IMAGE_CONTENT_TYPES

    def test_common_types_included(self):
        """Test common image types are included."""
        assert 'image/png' in VALID_IMAGE_CONTENT_TYPES
        assert 'image/gif' in VALID_IMAGE_CONTENT_TYPES
        assert 'image/webp' in VALID_IMAGE_CONTENT_TYPES

    def test_svg_included(self):
        """Test SVG content type is included."""
        assert 'image/svg+xml' in VALID_IMAGE_CONTENT_TYPES

    def test_additional_types_included(self):
        """Test additional image types are included."""
        assert 'image/avif' in VALID_IMAGE_CONTENT_TYPES
        assert 'image/bmp' in VALID_IMAGE_CONTENT_TYPES
        assert 'image/tiff' in VALID_IMAGE_CONTENT_TYPES


# Test ImageUrlValidator Initialization

class TestImageUrlValidatorInit:
    """Tests for ImageUrlValidator initialization."""

    def test_initialization_with_defaults(self, validator_with_config):
        """Test validator initializes with default config values."""
        assert validator_with_config.timeout == 5
        assert validator_with_config.max_concurrent == 10
        assert validator_with_config.enabled is True
        assert validator_with_config.allow_on_timeout is True

    def test_initialization_with_custom_values(self, mock_image_processing_config):
        """Test validator initializes with custom values."""
        with patch('services.image_url_validator.get_config', return_value=MagicMock(image_processing=mock_image_processing_config)):
            validator = ImageUrlValidator(
                timeout=10,
                max_concurrent=5,
                enabled=False,
                allow_on_timeout=False
            )

            assert validator.timeout == 10
            assert validator.max_concurrent == 5
            assert validator.enabled is False
            assert validator.allow_on_timeout is False

    def test_initial_stats_are_zero(self, validator_with_config):
        """Test initial statistics are zero."""
        stats = validator_with_config.get_stats()

        assert stats['validated'] == 0
        assert stats['valid'] == 0
        assert stats['invalid'] == 0
        assert stats['timeouts'] == 0
        assert stats['success_rate'] == 0.0


# Test Statistics Methods

class TestImageUrlValidatorStats:
    """Tests for ImageUrlValidator statistics methods."""

    def test_reset_stats(self, validator_with_config):
        """Test resetting statistics."""
        # Manually set some values
        validator_with_config._validated_count = 10
        validator_with_config._valid_count = 8
        validator_with_config._invalid_count = 1
        validator_with_config._timeout_count = 1

        validator_with_config.reset_stats()

        stats = validator_with_config.get_stats()
        assert stats['validated'] == 0
        assert stats['valid'] == 0
        assert stats['invalid'] == 0
        assert stats['timeouts'] == 0

    def test_success_rate_calculation(self, validator_with_config):
        """Test success rate calculation."""
        validator_with_config._validated_count = 100
        validator_with_config._valid_count = 75

        stats = validator_with_config.get_stats()
        assert stats['success_rate'] == 0.75

    def test_success_rate_avoids_division_by_zero(self, validator_with_config):
        """Test success rate handles zero validations."""
        stats = validator_with_config.get_stats()
        # Should return 0.0 (0 / max(1, 0) = 0 / 1 = 0)
        assert stats['success_rate'] == 0.0


# Test URL Validation - Empty/Invalid URLs

class TestValidateUrlEmptyInvalid:
    """Tests for validating empty and invalid URLs."""

    @pytest.mark.asyncio
    async def test_empty_url_returns_invalid(self, validator_with_config):
        """Test empty URL returns invalid result."""
        result = await validator_with_config.validate_url("")

        assert result.is_valid is False
        assert result.error == "Empty URL"

    @pytest.mark.asyncio
    async def test_whitespace_only_url_returns_invalid(self, validator_with_config):
        """Test whitespace-only URL returns invalid result."""
        result = await validator_with_config.validate_url("   ")

        assert result.is_valid is False
        assert result.error == "Empty URL"

    @pytest.mark.asyncio
    async def test_none_url_returns_invalid(self, validator_with_config):
        """Test None URL returns invalid result."""
        result = await validator_with_config.validate_url(None)

        assert result.is_valid is False
        assert result.error == "Empty URL"


# Test URL Validation - Validation Disabled

class TestValidateUrlDisabled:
    """Tests for URL validation when disabled."""

    @pytest.mark.asyncio
    async def test_disabled_validation_returns_valid(self, validator_disabled):
        """Test disabled validation always returns valid."""
        result = await validator_disabled.validate_url("https://example.com/image.jpg")

        assert result.is_valid is True

    @pytest.mark.asyncio
    async def test_disabled_validation_skips_http_request(self, validator_disabled):
        """Test disabled validation does not make HTTP requests."""
        with patch('httpx.AsyncClient') as mock_client:
            result = await validator_disabled.validate_url("https://example.com/image.jpg")

            assert result.is_valid is True
            mock_client.assert_not_called()


# Test URL Validation - HEAD Request Success

class TestValidateUrlHeadRequest:
    """Tests for HEAD request validation."""

    @pytest.mark.asyncio
    async def test_successful_head_request_with_image_content_type(self, validator_with_config):
        """Test successful HEAD request with image content type."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'image/jpeg',
            'content-length': '12345'
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.jpg")

            assert result.is_valid is True
            assert result.status_code == 200
            assert result.content_type == "image/jpeg"
            assert result.content_length == 12345

    @pytest.mark.asyncio
    async def test_successful_head_request_with_charset_in_content_type(self, validator_with_config):
        """Test HEAD request with charset in content-type is handled correctly."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'image/png; charset=utf-8',
            'content-length': '5000'
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.png")

            assert result.is_valid is True
            assert result.content_type == "image/png; charset=utf-8"

    @pytest.mark.asyncio
    async def test_successful_head_request_with_unknown_image_type(self, validator_with_config):
        """Test HEAD request with unknown image type (image/x-custom) is valid."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'image/x-custom-format',
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.custom")

            # Should be valid since it starts with 'image/'
            assert result.is_valid is True

    @pytest.mark.asyncio
    async def test_successful_head_request_with_empty_content_type(self, validator_with_config):
        """Test HEAD request with empty content-type allows download."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': '',
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.jpg")

            # Should be valid since empty content-type allows download
            assert result.is_valid is True


# Test URL Validation - Content Type Checking

class TestValidateUrlContentType:
    """Tests for content-type validation."""

    @pytest.mark.asyncio
    async def test_non_image_content_type_returns_invalid(self, validator_with_config):
        """Test non-image content type returns invalid."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'text/html',
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/page.html")

            assert result.is_valid is False
            assert "Not an image" in result.error

    @pytest.mark.asyncio
    async def test_application_json_content_type_returns_invalid(self, validator_with_config):
        """Test application/json content type returns invalid."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'application/json',
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://api.example.com/data")

            assert result.is_valid is False
            assert "Not an image" in result.error


# Test URL Validation - HTTP Status Codes

class TestValidateUrlStatusCodes:
    """Tests for HTTP status code handling."""

    @pytest.mark.asyncio
    async def test_404_status_returns_invalid(self, validator_with_config):
        """Test 404 status returns invalid."""
        mock_response = Mock()
        mock_response.status_code = 404
        mock_response.headers = {}

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/notfound.jpg")

            assert result.is_valid is False
            assert result.status_code == 404
            assert "HTTP 404" in result.error

    @pytest.mark.asyncio
    async def test_500_status_returns_invalid(self, validator_with_config):
        """Test 500 status returns invalid."""
        mock_response = Mock()
        mock_response.status_code = 500
        mock_response.headers = {}

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/error.jpg")

            assert result.is_valid is False
            assert result.status_code == 500
            assert "HTTP 500" in result.error

    @pytest.mark.asyncio
    async def test_403_forbidden_returns_invalid(self, validator_with_config):
        """Test 403 forbidden status returns invalid."""
        mock_response = Mock()
        mock_response.status_code = 403
        mock_response.headers = {}

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/forbidden.jpg")

            assert result.is_valid is False
            assert result.status_code == 403


# Test URL Validation - Timeout Handling

class TestValidateUrlTimeout:
    """Tests for timeout handling."""

    @pytest.mark.asyncio
    async def test_timeout_with_allow_on_timeout_true(self, validator_with_config):
        """Test timeout returns valid when allow_on_timeout is True."""
        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(side_effect=httpx.TimeoutException("Timeout"))
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/slow.jpg")

            assert result.is_valid is True  # allow_on_timeout=True
            assert result.timed_out is True
            assert result.error == "Timeout"

    @pytest.mark.asyncio
    async def test_timeout_with_allow_on_timeout_false(self, validator_strict_timeout):
        """Test timeout returns invalid when allow_on_timeout is False."""
        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(side_effect=httpx.TimeoutException("Timeout"))
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_strict_timeout.validate_url("https://example.com/slow.jpg")

            assert result.is_valid is False  # allow_on_timeout=False
            assert result.timed_out is True
            assert result.error == "Timeout"

    @pytest.mark.asyncio
    async def test_timeout_increments_timeout_count(self, validator_with_config):
        """Test timeout increments timeout counter."""
        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(side_effect=httpx.TimeoutException("Timeout"))
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            initial_timeouts = validator_with_config._timeout_count
            await validator_with_config.validate_url("https://example.com/slow.jpg")

            assert validator_with_config._timeout_count == initial_timeouts + 1


# Test URL Validation - Network Errors

class TestValidateUrlNetworkErrors:
    """Tests for network error handling."""

    @pytest.mark.asyncio
    async def test_connection_error_returns_invalid(self, validator_with_config):
        """Test connection error returns invalid."""
        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(side_effect=httpx.ConnectError("Connection refused"))
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.jpg")

            assert result.is_valid is False
            assert "Request error: ConnectError" in result.error

    @pytest.mark.asyncio
    async def test_dns_error_returns_invalid(self, validator_with_config):
        """Test DNS resolution error returns invalid."""
        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            # DNS errors are typically wrapped in ConnectError
            mock_client.head = AsyncMock(side_effect=httpx.ConnectError("Name resolution failed"))
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://nonexistent.invalid/image.jpg")

            assert result.is_valid is False
            assert "Request error" in result.error

    @pytest.mark.asyncio
    async def test_unexpected_exception_returns_invalid(self, validator_with_config):
        """Test unexpected exception returns invalid."""
        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(side_effect=Exception("Unexpected error"))
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.jpg")

            assert result.is_valid is False
            assert "Error:" in result.error


# Test Batch Validation

class TestValidateBatch:
    """Tests for batch URL validation."""

    @pytest.mark.asyncio
    async def test_empty_batch_returns_empty_list(self, validator_with_config):
        """Test empty batch returns empty list."""
        results = await validator_with_config.validate_batch([])

        assert results == []

    @pytest.mark.asyncio
    async def test_batch_validation_disabled_returns_all_valid(self, validator_disabled, sample_image_urls):
        """Test batch validation when disabled returns all valid."""
        results = await validator_disabled.validate_batch(sample_image_urls)

        assert len(results) == len(sample_image_urls)
        assert all(r.is_valid for r in results)

    @pytest.mark.asyncio
    async def test_batch_validation_processes_all_urls(self, validator_with_config, sample_image_urls):
        """Test batch validation processes all URLs."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'image/jpeg',
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            results = await validator_with_config.validate_batch(sample_image_urls)

            assert len(results) == len(sample_image_urls)

    @pytest.mark.asyncio
    async def test_batch_validation_return_only_valid(self, validator_with_config):
        """Test batch validation with return_only_valid filter."""
        urls = [
            "https://example.com/valid.jpg",
            "https://example.com/invalid.html",
        ]

        call_count = 0

        async def mock_head(url, **kwargs):
            nonlocal call_count
            call_count += 1
            mock_response = Mock()
            if "valid.jpg" in url:
                mock_response.status_code = 200
                mock_response.headers = {'content-type': 'image/jpeg'}
            else:
                mock_response.status_code = 200
                mock_response.headers = {'content-type': 'text/html'}
            return mock_response

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = mock_head
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            results = await validator_with_config.validate_batch(urls, return_only_valid=True)

            assert len(results) == 1
            assert results[0].is_valid is True


# Test Filter Valid URLs

class TestFilterValidUrls:
    """Tests for filter_valid_urls method."""

    @pytest.mark.asyncio
    async def test_filter_valid_urls_returns_only_valid(self, validator_with_config):
        """Test filter_valid_urls returns only valid URLs."""
        urls = [
            "https://example.com/valid1.jpg",
            "https://example.com/valid2.png",
            "https://example.com/invalid.html",
        ]

        async def mock_head(url, **kwargs):
            mock_response = Mock()
            if url.endswith('.html'):
                mock_response.status_code = 200
                mock_response.headers = {'content-type': 'text/html'}
            else:
                mock_response.status_code = 200
                mock_response.headers = {'content-type': 'image/jpeg'}
            return mock_response

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = mock_head
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            valid_urls = await validator_with_config.filter_valid_urls(urls)

            assert len(valid_urls) == 2
            assert "https://example.com/valid1.jpg" in valid_urls
            assert "https://example.com/valid2.png" in valid_urls
            assert "https://example.com/invalid.html" not in valid_urls

    @pytest.mark.asyncio
    async def test_filter_valid_urls_empty_list(self, validator_with_config):
        """Test filter_valid_urls with empty list."""
        valid_urls = await validator_with_config.filter_valid_urls([])

        assert valid_urls == []


# Test Concurrency Control

class TestConcurrencyControl:
    """Tests for concurrency control with semaphore."""

    @pytest.mark.asyncio
    async def test_semaphore_limits_concurrent_requests(self, mock_image_processing_config):
        """Test semaphore limits concurrent requests."""
        mock_config = Mock()
        mock_config.url_validation_timeout = 5
        mock_config.max_concurrent_validation = 2  # Limit to 2 concurrent
        mock_config.enable_url_validation = True
        mock_config.allow_download_on_validation_timeout = True

        with patch('services.image_url_validator.get_config', return_value=MagicMock(image_processing=mock_config)):
            validator = ImageUrlValidator()

        urls = [f"https://example.com/image{i}.jpg" for i in range(5)]
        active_requests = []
        max_active = 0

        async def mock_head(url):
            nonlocal max_active
            active_requests.append(url)
            max_active = max(max_active, len(active_requests))
            await asyncio.sleep(0.01)  # Simulate network delay
            active_requests.remove(url)
            mock_response = Mock()
            mock_response.status_code = 200
            mock_response.headers = {'content-type': 'image/jpeg'}
            return mock_response

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = mock_head
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            await validator.validate_batch(urls)

            # Due to the semaphore, max_active should not exceed max_concurrent_validation
            assert max_active <= 2


# Test Factory Function

class TestGetImageUrlValidator:
    """Tests for get_image_url_validator factory function."""

    def test_factory_returns_validator_instance(self, mock_image_processing_config):
        """Test factory function returns ImageUrlValidator instance."""
        with patch('services.image_url_validator.get_config', return_value=MagicMock(image_processing=mock_image_processing_config)):
            validator = get_image_url_validator()

            assert isinstance(validator, ImageUrlValidator)


# Test Content Length Parsing

class TestContentLengthParsing:
    """Tests for content-length header parsing."""

    @pytest.mark.asyncio
    async def test_valid_content_length_parsed(self, validator_with_config):
        """Test valid content-length is parsed correctly."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'image/jpeg',
            'content-length': '54321'
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.jpg")

            assert result.content_length == 54321

    @pytest.mark.asyncio
    async def test_invalid_content_length_handled(self, validator_with_config):
        """Test invalid content-length is handled gracefully."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'image/jpeg',
            'content-length': 'not-a-number'
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.jpg")

            assert result.is_valid is True
            assert result.content_length is None

    @pytest.mark.asyncio
    async def test_missing_content_length_handled(self, validator_with_config):
        """Test missing content-length is handled gracefully."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {
            'content-type': 'image/jpeg',
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            result = await validator_with_config.validate_url("https://example.com/image.jpg")

            assert result.is_valid is True
            assert result.content_length is None


# Test Statistics Updates

class TestStatisticsUpdates:
    """Tests for statistics updates during validation."""

    @pytest.mark.asyncio
    async def test_valid_url_increments_valid_count(self, validator_with_config):
        """Test valid URL increments valid counter."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {'content-type': 'image/jpeg'}

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            initial_valid = validator_with_config._valid_count
            await validator_with_config.validate_url("https://example.com/image.jpg")

            assert validator_with_config._valid_count == initial_valid + 1

    @pytest.mark.asyncio
    async def test_invalid_url_increments_invalid_count(self, validator_with_config):
        """Test invalid URL increments invalid counter."""
        mock_response = Mock()
        mock_response.status_code = 404
        mock_response.headers = {}

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            initial_invalid = validator_with_config._invalid_count
            await validator_with_config.validate_url("https://example.com/notfound.jpg")

            assert validator_with_config._invalid_count == initial_invalid + 1

    @pytest.mark.asyncio
    async def test_validated_count_always_increments(self, validator_with_config):
        """Test validated count increments for all validations."""
        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.headers = {'content-type': 'image/jpeg'}

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.head = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=None)
            mock_client_class.return_value = mock_client

            initial_validated = validator_with_config._validated_count
            await validator_with_config.validate_url("https://example.com/image.jpg")

            assert validator_with_config._validated_count == initial_validated + 1


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
