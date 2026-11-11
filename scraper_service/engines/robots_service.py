"""
Robots Service - robots.txt checking and crawl delay.

Extracted from ScrapingOrchestrator to handle:
- Checking if URLs are allowed by robots.txt
- Getting crawl delays for domains
- Initialization of the robots.txt service from config
"""

from typing import Optional

import structlog

logger = structlog.get_logger(__name__)
try:
    from services.robots_txt_service import (
        RobotsTxtService,
        get_robots_txt_service,
        initialize_robots_txt_service
    )
    ROBOTS_TXT_AVAILABLE = True
except ImportError:
    ROBOTS_TXT_AVAILABLE = False
    logger.warning("robots_txt_service not available - robots.txt enforcement disabled")


class RobotsService:
    """
    Wraps the lower-level RobotsTxtService to provide a simple interface
    for the orchestrator to check URL permissions and crawl delays.
    """

    def __init__(self, respect_robots_txt: bool = True):
        """
        Args:
        respect_robots_txt: Whether to enforce robots.txt rules.
        Defaults to True for ethical scraping.
        """
        self._respect_robots_txt = respect_robots_txt
        self._robots_txt_service: Optional[RobotsTxtService] = None

    @property
    def respect_robots_txt(self) -> bool:
        return self._respect_robots_txt

    @respect_robots_txt.setter
    def respect_robots_txt(self, value: bool) -> None:
        self._respect_robots_txt = value

    @property
    def service(self) -> Optional[RobotsTxtService]:
        """Get the underlying robots.txt service instance."""
        if not ROBOTS_TXT_AVAILABLE:
            return None
        if self._robots_txt_service is None and self._respect_robots_txt:
            self._robots_txt_service = get_robots_txt_service()
        return self._robots_txt_service

    async def initialize(self) -> dict:
        """
        Initialize the robots.txt service based on scraper config.

        Returns:
        dict with 'robots_txt' key indicating success/failure.
        """
        status = {}
        if not ROBOTS_TXT_AVAILABLE:
            logger.warning("robots.txt service not available")
            status['robots_txt'] = False
            return status

        try:
            from config import get_config
            scraper_config = None
            user_agent = None
            try:
                scraper_config = get_config().scraper_service
                self._respect_robots_txt = scraper_config.respect_robots_txt
                user_agent = getattr(scraper_config, 'user_agent', None)
            except Exception as config_error:
                logger.warning(
                    f"Could not load scraper config for robots.txt: {config_error} "
                    "- DEFAULTING TO RESPECT robots.txt"
                )
                self._respect_robots_txt = True

            if self._respect_robots_txt:
                if user_agent:
                    await initialize_robots_txt_service(user_agent=user_agent)
                else:
                    await initialize_robots_txt_service(
                        user_agent='SailNexus/1.0 (Sailboat Marketplace Aggregator)'
                    )
                self._robots_txt_service = get_robots_txt_service()
                logger.info("[OK] robots.txt service initialized - will respect robots.txt directives")
                status['robots_txt'] = True
            else:
                logger.info("robots.txt respect is DISABLED in scraper configuration")
                status['robots_txt'] = False

        except Exception as e:
            logger.error(f"[FAIL] robots.txt service initialization error: {e}")
            # Even on error, try to enable with defaults
            try:
                self._respect_robots_txt = True
                await initialize_robots_txt_service(
                    user_agent='SailNexus/1.0 (Sailboat Marketplace Aggregator)'
                )
                self._robots_txt_service = get_robots_txt_service()
                logger.info("[OK] robots.txt service initialized with defaults after config error")
                status['robots_txt'] = True
            except Exception as fallback_error:
                logger.error(f"[FAIL] robots.txt fallback initialization also failed: {fallback_error}")
                status['robots_txt'] = False

        return status

    async def is_url_allowed(self, url: str) -> bool:
        """
        Check if a URL is allowed by robots.txt.

        Returns:
        True if allowed (or robots.txt not enabled), False if blocked.
        """
        if not self._respect_robots_txt or not self.service:
            return True

        try:
            result = await self.service.is_url_allowed(url)
            if not result.is_allowed:
                logger.info(f"URL blocked by robots.txt: {url} - {result.reason}")
            return result.is_allowed
        except Exception as e:
            logger.warning(f"Error checking robots.txt for {url}: {e}")
            return True  # Allow on error to be conservative

    async def get_crawl_delay(self, url: str) -> Optional[float]:
        """
        Get crawl delay from robots.txt for a URL's domain.

        Returns:
        Crawl delay in seconds, or None if not specified/enabled.
        """
        if not self._respect_robots_txt or not self.service:
            return None

        try:
            return await self.service.get_crawl_delay(url)
        except Exception as e:
            logger.warning(f"Error getting crawl delay for {url}: {e}")
            return None

    def configure_url_discovery(self, url_discovery) -> None:
        """Configure URL discovery service to respect robots.txt."""
        if self._respect_robots_txt and url_discovery:
            url_discovery.set_respect_robots_txt(True)
            logger.info("[OK] URL discovery service configured to respect robots.txt")
