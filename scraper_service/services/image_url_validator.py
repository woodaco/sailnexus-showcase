"""
Image URL accessibility validation with HEAD requests.

This module provides efficient validation of image URLs before download,
helping avoid wasted bandwidth and time on broken or inaccessible images.

Features:
- Async validation with semaphore-controlled concurrency
- HEAD request validation (lightweight, no body download)
- Content-Type verification for images
- Configurable timeout and concurrency limits
- Graceful handling of validation failures
"""
import asyncio
import logging
import os
from dataclasses import dataclass
from typing import List, Optional, Set

import httpx
from transport.http_pool import HttpClientKind, get_client

from config import get_config

logger = logging.getLogger(__name__)


@dataclass
class ImageUrlValidationResult:
    """Result of validating an image URL."""
    url: str
    is_valid: bool
    status_code: Optional[int] = None
    content_type: Optional[str] = None
    content_length: Optional[int] = None
    error: Optional[str] = None
    timed_out: bool = False

    def __repr__(self) -> str:
        if self.is_valid:
            return f"Valid({self.url[:50]}..., {self.content_type})"
        return f"Invalid({self.url[:50]}..., error={self.error})"


# Valid image content types
VALID_IMAGE_CONTENT_TYPES: Set[str] = {
    'image/jpeg',
    'image/jpg',
    'image/png',
    'image/gif',
    'image/webp',
    'image/avif',
    'image/svg+xml',
    'image/bmp',
    'image/tiff',
}


class ImageUrlValidator:
    """
    Validates image URLs for accessibility before downloading.

    Uses HEAD requests to efficiently check if URLs are valid images
    without downloading the full content.
    """

    def __init__(
        self,
        timeout: Optional[int] = None,
        max_concurrent: Optional[int] = None,
        enabled: Optional[bool] = None,
        allow_on_timeout: Optional[bool] = None
    ):
        """
        Initialize the image URL validator.

        Args:
        timeout: Request timeout in seconds (from config if None)
        max_concurrent: Maximum concurrent validation requests (from config if None)
        enabled: Whether validation is enabled (from config if None)
        allow_on_timeout: Whether to allow download when validation times out (from config if None)
        """
        # Load config values
        config = get_config().image_processing

        self.timeout = timeout if timeout is not None else config.url_validation_timeout
        self.max_concurrent = max_concurrent if max_concurrent is not None else config.max_concurrent_validation
        self.enabled = enabled if enabled is not None else config.enable_url_validation
        self.allow_on_timeout = allow_on_timeout if allow_on_timeout is not None else config.allow_download_on_validation_timeout

        # Semaphore for controlling concurrency
        self._semaphore = asyncio.Semaphore(self.max_concurrent)

        # Tracking
        self._validated_count = 0
        self._valid_count = 0
        self._invalid_count = 0
        self._timeout_count = 0

        logger.debug(
            f"ImageUrlValidator initialized: enabled={self.enabled}, "
            f"timeout={self.timeout}s, max_concurrent={self.max_concurrent}"
        )

    def reset_stats(self):
        """Reset validation statistics."""
        self._validated_count = 0
        self._valid_count = 0
        self._invalid_count = 0
        self._timeout_count = 0

    def get_stats(self) -> dict:
        """Get validation statistics."""
        return {
            'validated': self._validated_count,
            'valid': self._valid_count,
            'invalid': self._invalid_count,
            'timeouts': self._timeout_count,
            'success_rate': self._valid_count / max(1, self._validated_count)
        }

    async def validate_url(self, url: str) -> ImageUrlValidationResult:
        """
        Validate a single image URL.

        Args:
        url: The image URL to validate

        Returns:
        ImageUrlValidationResult with validation status
        """
        # If validation is disabled, return as valid
        if not self.enabled:
            return ImageUrlValidationResult(url=url, is_valid=True)

        if not url or not url.strip():
            return ImageUrlValidationResult(
                url=url,
                is_valid=False,
                error="Empty URL"
            )

        async with self._semaphore:
            self._validated_count += 1

            try:
                timeout = httpx.Timeout(
                    connect=2.0,
                    read=self.timeout,
                    write=2.0,
                    pool=2.0
                )

                ssl_verify = os.environ.get('SSL_VERIFY', 'true').lower() not in ('false', '0', 'no')
                client = get_client(HttpClientKind.Image)
                # Use HEAD request for efficiency
                response = await client.head(url, timeout=timeout,
                    follow_redirects=True,
                    verify=ssl_verify)

                # Check status code
                if response.status_code != 200:
                    self._invalid_count += 1
                    return ImageUrlValidationResult(
                        url=url,
                        is_valid=False,
                        status_code=response.status_code,
                        error=f"HTTP {response.status_code}"
                    )

                # Check content type
                content_type = response.headers.get("content-type", "").lower()
                # Extract base content type (remove charset, etc.)
                base_content_type = content_type.split(';')[0].strip()

                # Some servers don't return proper content-type for images
                # In that case, allow the download to proceed
                is_image = (
                    base_content_type in VALID_IMAGE_CONTENT_TYPES or
                    base_content_type.startswith('image/') or
                    not base_content_type  # Empty content-type, allow download
                )

                if not is_image:
                    self._invalid_count += 1
                    return ImageUrlValidationResult(
                        url=url,
                        is_valid=False,
                        status_code=response.status_code,
                        content_type=content_type,
                        error=f"Not an image: {content_type}"
                    )

                # Get content length if available
                content_length = None
                if 'content-length' in response.headers:
                    try:
                        content_length = int(response.headers['content-length'])
                    except ValueError:
                        pass

                self._valid_count += 1
                return ImageUrlValidationResult(
                    url=url,
                    is_valid=True,
                    status_code=response.status_code,
                    content_type=content_type,
                    content_length=content_length
                )
            except httpx.TimeoutException:
                self._timeout_count += 1
                # Return based on allow_on_timeout setting
                return ImageUrlValidationResult(
                    url=url,
                    is_valid=self.allow_on_timeout,
                    error="Timeout",
                    timed_out=True
                )

            except httpx.RequestError as e:
                self._invalid_count += 1
                return ImageUrlValidationResult(
                    url=url,
                    is_valid=False,
                    error=f"Request error: {type(e).__name__}"
                )

            except Exception as e:
                self._invalid_count += 1
                logger.warning(f"Unexpected error validating URL {url[:50]}: {e}")
                return ImageUrlValidationResult(
                    url=url,
                    is_valid=False,
                    error=f"Error: {str(e)[:50]}"
                )

    async def validate_batch(
        self,
        urls: List[str],
        return_only_valid: bool = False
    ) -> List[ImageUrlValidationResult]:
        """
        Validate multiple image URLs concurrently.

        Args:
        urls: List of URLs to validate
        return_only_valid: If True, only return results for valid URLs

        Returns:
        List of ImageUrlValidationResult objects
        """
        if not urls:
            return []

        # If validation is disabled, return all as valid
        if not self.enabled:
            return [ImageUrlValidationResult(url=url, is_valid=True) for url in urls]

        # Create tasks for all URLs
        tasks = [self.validate_url(url) for url in urls]

        # Execute concurrently
        results = await asyncio.gather(*tasks)

        # Log summary
        valid_count = sum(1 for r in results if r.is_valid)
        logger.info(
            f"Image URL validation: {valid_count}/{len(results)} valid "
            f"({len(results) - valid_count} invalid/timeout)"
        )

        if return_only_valid:
            return [r for r in results if r.is_valid]

        return results

    async def filter_valid_urls(self, urls: List[str]) -> List[str]:
        """
        Filter a list of URLs, returning only valid ones.

        Args:
        urls: List of URLs to validate and filter

        Returns:
        List of valid URLs only
        """
        results = await self.validate_batch(urls, return_only_valid=True)
        return [r.url for r in results]


def get_image_url_validator() -> ImageUrlValidator:
    """
    Factory function to get an ImageUrlValidator instance.

    Returns:
    ImageUrlValidator configured from database settings
    """
    return ImageUrlValidator()
