"""Cancellation + robots.txt helpers for URLDiscoveryService."""

from typing import List, Optional

import structlog

logger = structlog.get_logger(__name__)
# Import centralized cancellation registry for checking run cancellations
try:
    from services.cancellation_registry import is_run_cancelled
    CANCELLATION_REGISTRY_AVAILABLE = True
except ImportError:
    CANCELLATION_REGISTRY_AVAILABLE = False
    logger.warning("cancellation_registry not available for URL discovery")

# Import robots.txt service for respecting robots.txt directives
try:
    from services.robots_txt_service import get_robots_txt_service, RobotsTxtService  # noqa: F401
    ROBOTS_TXT_AVAILABLE = True
except ImportError:
    ROBOTS_TXT_AVAILABLE = False
    logger.warning("robots_txt_service not available - robots.txt filtering disabled")


class URLDiscoveryCancelledException(Exception):
    """Raised when URL discovery is cancelled"""
    def __init__(self, message: str, run_id: int = None):
        super().__init__(message)
        self.run_id = run_id


class RobotsMixin:
    def set_run_id(self, run_id: Optional[int]) -> None:
        """
        Set the current run ID for cancellation tracking.

        Args:
        run_id: The scraper run ID, or None to disable cancellation checking
        """
        self._current_run_id = run_id

    async def _check_cancellation(self) -> bool:
        """
        Check if the current run has been cancelled.

        Returns:
        True if cancelled, False otherwise

        Raises:
        URLDiscoveryCancelledException if cancelled
        """
        if not self._current_run_id or not CANCELLATION_REGISTRY_AVAILABLE:
            return False

        try:
            if await is_run_cancelled(self._current_run_id):
                logger.info(f"🛑 URL discovery cancelled for run {self._current_run_id}")
                raise URLDiscoveryCancelledException(
                    f"Run {self._current_run_id} cancelled during URL discovery",
                    run_id=self._current_run_id
                )
        except URLDiscoveryCancelledException:
            raise
        except Exception as e:
            logger.debug(f"Error checking cancellation: {e}")

        return False

    async def _is_url_allowed_by_robots_txt(self, url: str) -> bool:
        """
        Check if a URL is allowed by robots.txt.

        Args:
        url: The URL to check

        Returns:
        True if URL is allowed, False if blocked by robots.txt
        """
        if not self._respect_robots_txt or not self._robots_txt_service:
            return True

        try:
            result = await self._robots_txt_service.is_url_allowed(url)
            if not result.is_allowed:
                logger.debug(f"URL blocked by robots.txt: {url} - {result.reason}")
                self.discovery_metrics['urls_blocked_by_robots_txt'] += 1
            return result.is_allowed
        except Exception as e:
            logger.warning(f"Error checking robots.txt for {url}: {e}")
            # On error, allow the URL to be conservative
            return True

    async def _filter_urls_by_robots_txt(self, urls: List[str]) -> List[str]:
        """
        Filter a list of URLs based on robots.txt rules.

        Args:
        urls: List of URLs to filter

        Returns:
        List of allowed URLs
        """
        if not self._respect_robots_txt or not self._robots_txt_service:
            return urls

        try:
            allowed_urls, blocked_urls = await self._robots_txt_service.filter_allowed_urls(urls)
            if blocked_urls:
                logger.info(f"robots.txt filtering: {len(blocked_urls)} URLs blocked, {len(allowed_urls)} allowed")
                self.discovery_metrics['urls_blocked_by_robots_txt'] += len(blocked_urls)
            return allowed_urls
        except Exception as e:
            logger.warning(f"Error filtering URLs by robots.txt: {e}")
            # On error, return all URLs to be conservative
            return urls

    async def get_crawl_delay_for_domain(self, url: str) -> Optional[float]:
        """
        Get the crawl-delay directive from robots.txt for a URL's domain.

        Args:
        url: Any URL on the domain

        Returns:
        Crawl delay in seconds, or None if not specified
        """
        if not self._respect_robots_txt or not self._robots_txt_service:
            return None

        try:
            return await self._robots_txt_service.get_crawl_delay(url)
        except Exception as e:
            logger.warning(f"Error getting crawl delay for {url}: {e}")
            return None

    def set_respect_robots_txt(self, respect: bool):
        """
        Enable or disable robots.txt respect at runtime.

        Args:
        respect: Whether to respect robots.txt
        """
        self._respect_robots_txt = respect
        if respect and ROBOTS_TXT_AVAILABLE and not self._robots_txt_service:
            self._robots_txt_service = get_robots_txt_service()
            logger.info("robots.txt filtering enabled")
        elif not respect:
            logger.info("robots.txt filtering disabled")
