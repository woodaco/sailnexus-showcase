"""
Robots.txt Service - implementation for respecting robots.txt directives.

This service fetches, parses, caches, and enforces robots.txt rules for web scraping.
Uses Python's urllib.robotparser with async HTTP fetching for efficient operation.

Features:
- Per-domain robots.txt caching with configurable TTL
- Async fetching using httpx
- Support for crawl-delay directives
- User-agent specific rule matching
- Integration with scraper service configuration
"""

import asyncio
import logging
from typing import Dict, Optional, Tuple
from urllib.parse import urlparse, urljoin
from urllib.robotparser import RobotFileParser
from datetime import datetime, timedelta, timezone
from dataclasses import dataclass, field
import httpx
from transport.http_pool import HttpClientKind, get_client

logger = logging.getLogger(__name__)


@dataclass
class RobotsTxtEntry:
    """Cached robots.txt entry for a domain"""
    parser: RobotFileParser
    fetched_at: datetime
    crawl_delay: Optional[float] = None
    fetch_error: Optional[str] = None
    is_allowed_default: bool = True  # Default behavior if robots.txt fetch fails


@dataclass
class RobotsTxtCheckResult:
    """Result of checking a URL against robots.txt"""
    is_allowed: bool
    crawl_delay: Optional[float] = None
    reason: str = ""
    domain: str = ""
    checked_at: datetime = field(default_factory=datetime.utcnow)


class RobotsTxtService:
    """
    Service for fetching, parsing, and enforcing robots.txt rules.

    This service:
    - Fetches robots.txt files from target domains
    - Caches parsed rules with configurable TTL
    - Provides URL validation against robots.txt rules
    - Supports crawl-delay directives
    - Integrates with scraper configuration settings
    """

    # Default cache TTL: 1 hour
    DEFAULT_CACHE_TTL_SECONDS = 3600

    # Default timeout for fetching robots.txt
    DEFAULT_FETCH_TIMEOUT_SECONDS = 10

    # Default user agent for robots.txt requests
    DEFAULT_USER_AGENT = "SailNexus-Bot/1.0"

    def __init__(
        self,
        cache_ttl_seconds: int = DEFAULT_CACHE_TTL_SECONDS,
        fetch_timeout_seconds: int = DEFAULT_FETCH_TIMEOUT_SECONDS,
        user_agent: str = None
    ):
        """
        Initialize the robots.txt service.

        Args:
        cache_ttl_seconds: How long to cache robots.txt entries
        fetch_timeout_seconds: Timeout for fetching robots.txt files
        user_agent: User agent string for robots.txt matching
        """
        self._cache: Dict[str, RobotsTxtEntry] = {}
        self._cache_ttl = timedelta(seconds=cache_ttl_seconds)
        self._fetch_timeout = fetch_timeout_seconds
        self._user_agent = user_agent or self.DEFAULT_USER_AGENT
        self._fetch_locks: Dict[str, asyncio.Lock] = {}
        self._global_lock = asyncio.Lock()

        # Statistics
        self._stats = {
            'cache_hits': 0,
            'cache_misses': 0,
            'fetch_successes': 0,
            'fetch_failures': 0,
            'urls_allowed': 0,
            'urls_blocked': 0,
        }

        logger.info(f"RobotsTxtService initialized with TTL={cache_ttl_seconds}s, user_agent={self._user_agent}")

    def _get_domain(self, url: str) -> str:
        """Extract domain from URL for caching purposes"""
        parsed = urlparse(url)
        return f"{parsed.scheme}://{parsed.netloc}"

    def _get_robots_url(self, url: str) -> str:
        """Get the robots.txt URL for a given URL"""
        domain = self._get_domain(url)
        return urljoin(domain, "/robots.txt")

    async def _get_fetch_lock(self, domain: str) -> asyncio.Lock:
        """Get or create a lock for fetching a specific domain's robots.txt"""
        async with self._global_lock:
            if domain not in self._fetch_locks:
                self._fetch_locks[domain] = asyncio.Lock()
            return self._fetch_locks[domain]

    def _is_cache_valid(self, entry: RobotsTxtEntry) -> bool:
        """Check if a cached entry is still valid"""
        return datetime.now(timezone.utc) - entry.fetched_at < self._cache_ttl

    async def _fetch_robots_txt(self, domain: str) -> RobotsTxtEntry:
        """
        Fetch and parse robots.txt for a domain.

        Args:
        domain: The domain to fetch robots.txt from (e.g., "https://example.com")

        Returns:
        RobotsTxtEntry with parsed rules or error info
        """
        robots_url = urljoin(domain, "/robots.txt")
        parser = RobotFileParser()
        parser.set_url(robots_url)

        try:
            client = get_client(HttpClientKind.Discovery)
            response = await client.get(robots_url, timeout=self._fetch_timeout, follow_redirects=True)

            if response.status_code == 200:
                # Parse the robots.txt content
                content = response.text
                lines = content.split('\n')
                parser.parse(lines)

                # Extract crawl-delay if present
                crawl_delay = parser.crawl_delay(self._user_agent)

                self._stats['fetch_successes'] += 1
                logger.info(f"Successfully fetched robots.txt from {domain}, crawl_delay={crawl_delay}")

                return RobotsTxtEntry(
                    parser=parser,
                    fetched_at=datetime.now(timezone.utc),
                    crawl_delay=crawl_delay,
                    is_allowed_default=True
                )

            elif response.status_code == 404:
                # No robots.txt means everything is allowed
                logger.info(f"No robots.txt found at {domain} (404), allowing all URLs")
                self._stats['fetch_successes'] += 1

                # Create an empty parser that allows everything
                return RobotsTxtEntry(
                    parser=parser,
                    fetched_at=datetime.now(timezone.utc),
                    is_allowed_default=True
                )

            elif response.status_code in (401, 403):
                # Access denied to robots.txt - be conservative, allow everything
                logger.warning(f"Access denied to robots.txt at {domain} ({response.status_code}), allowing all URLs")
                self._stats['fetch_failures'] += 1

                return RobotsTxtEntry(
                    parser=parser,
                    fetched_at=datetime.now(timezone.utc),
                    fetch_error=f"HTTP {response.status_code}",
                    is_allowed_default=True
                )

            else:
                # Other errors - log and allow by default
                logger.warning(f"Unexpected response fetching robots.txt from {domain}: {response.status_code}")
                self._stats['fetch_failures'] += 1

                return RobotsTxtEntry(
                    parser=parser,
                    fetched_at=datetime.now(timezone.utc),
                    fetch_error=f"HTTP {response.status_code}",
                    is_allowed_default=True
                )

        except httpx.TimeoutException:
            logger.warning(f"Timeout fetching robots.txt from {domain}")
            self._stats['fetch_failures'] += 1

            return RobotsTxtEntry(
                parser=parser,
                fetched_at=datetime.now(timezone.utc),
                fetch_error="Timeout",
                is_allowed_default=True
            )

        except Exception as e:
            logger.error(f"Error fetching robots.txt from {domain}: {e}")
            self._stats['fetch_failures'] += 1

            return RobotsTxtEntry(
                parser=parser,
                fetched_at=datetime.now(timezone.utc),
                fetch_error=str(e),
                is_allowed_default=True
            )

    async def get_robots_txt(self, url: str, force_refresh: bool = False) -> RobotsTxtEntry:
        """
        Get the robots.txt entry for a URL's domain.

        Uses caching to avoid repeated fetches. Thread-safe.

        Args:
        url: Any URL on the domain
        force_refresh: If True, bypass cache and fetch fresh

        Returns:
        RobotsTxtEntry with parsed rules
        """
        domain = self._get_domain(url)

        # Check cache first (unless force refresh)
        if not force_refresh and domain in self._cache:
            entry = self._cache[domain]
            if self._is_cache_valid(entry):
                self._stats['cache_hits'] += 1
                return entry

        self._stats['cache_misses'] += 1

        # Fetch with lock to prevent duplicate fetches
        lock = await self._get_fetch_lock(domain)
        async with lock:
            # Double-check cache after acquiring lock
            if not force_refresh and domain in self._cache:
                entry = self._cache[domain]
                if self._is_cache_valid(entry):
                    return entry

            # Fetch and cache
            entry = await self._fetch_robots_txt(domain)
            self._cache[domain] = entry
            return entry

    async def is_url_allowed(self, url: str, user_agent: str = None) -> RobotsTxtCheckResult:
        """
        Check if a URL is allowed to be crawled according to robots.txt.

        Args:
        url: The URL to check
        user_agent: Optional user agent (uses default if not provided)

        Returns:
        RobotsTxtCheckResult with the decision and details
        """
        domain = self._get_domain(url)
        ua = user_agent or self._user_agent

        try:
            entry = await self.get_robots_txt(url)

            if entry.fetch_error:
                # If we couldn't fetch robots.txt, use default behavior
                is_allowed = entry.is_allowed_default
                reason = f"robots.txt fetch error ({entry.fetch_error}), using default: {'allow' if is_allowed else 'disallow'}"
            else:
                # Check the URL against parsed rules
                is_allowed = entry.parser.can_fetch(ua, url)
                reason = "allowed by robots.txt" if is_allowed else "disallowed by robots.txt"

            # Update stats
            if is_allowed:
                self._stats['urls_allowed'] += 1
            else:
                self._stats['urls_blocked'] += 1

            return RobotsTxtCheckResult(
                is_allowed=is_allowed,
                crawl_delay=entry.crawl_delay,
                reason=reason,
                domain=domain
            )

        except Exception as e:
            logger.error(f"Error checking robots.txt for {url}: {e}")
            # On error, allow by default but log the issue
            self._stats['urls_allowed'] += 1
            return RobotsTxtCheckResult(
                is_allowed=True,
                reason=f"robots.txt check error: {e}",
                domain=domain
            )

    async def filter_allowed_urls(
        self,
        urls: list,
        user_agent: str = None
    ) -> Tuple[list, list]:
        """
        Filter a list of URLs, separating allowed from disallowed.

        Args:
        urls: List of URLs to check
        user_agent: Optional user agent

        Returns:
        Tuple of (allowed_urls, blocked_urls)
        """
        allowed = []
        blocked = []

        # Group URLs by domain to minimize robots.txt fetches
        domain_urls: Dict[str, list] = {}
        for url in urls:
            domain = self._get_domain(url)
            if domain not in domain_urls:
                domain_urls[domain] = []
            domain_urls[domain].append(url)

        # Pre-fetch all robots.txt files in parallel
        await asyncio.gather(*[
            self.get_robots_txt(domain)
            for domain in domain_urls.keys()
        ])

        # Now check each URL (cache is warm)
        for url in urls:
            result = await self.is_url_allowed(url, user_agent)
            if result.is_allowed:
                allowed.append(url)
            else:
                blocked.append(url)
                logger.debug(f"URL blocked by robots.txt: {url}")

        if blocked:
            logger.info(f"Robots.txt filtering: {len(allowed)} allowed, {len(blocked)} blocked")

        return allowed, blocked

    async def get_crawl_delay(self, url: str, user_agent: str = None) -> Optional[float]:
        """
        Get the crawl delay for a URL's domain.

        Args:
        url: Any URL on the domain
        user_agent: Optional user agent

        Returns:
        Crawl delay in seconds, or None if not specified
        """
        entry = await self.get_robots_txt(url)

        if entry.fetch_error:
            return None

        ua = user_agent or self._user_agent
        return entry.parser.crawl_delay(ua)

    def get_stats(self) -> Dict:
        """Get service statistics"""
        return {
            **self._stats,
            'cached_domains': len(self._cache),
            'cache_ttl_seconds': self._cache_ttl.total_seconds(),
            'user_agent': self._user_agent
        }

    def clear_cache(self, domain: str = None):
        """
        Clear the cache.

        Args:
        domain: If provided, only clear cache for this domain.
        If None, clear all cached entries.
        """
        if domain:
            if domain in self._cache:
                del self._cache[domain]
            self._fetch_locks.pop(domain, None)
            logger.info(f"Cleared robots.txt cache for {domain}")
        else:
            self._cache.clear()
            self._fetch_locks.clear()
            logger.info("Cleared all robots.txt cache")

    def set_user_agent(self, user_agent: str):
        """Update the user agent used for robots.txt matching"""
        self._user_agent = user_agent
        logger.info(f"Updated robots.txt user agent to: {user_agent}")


# Singleton instance
_robots_txt_service: Optional[RobotsTxtService] = None


def get_robots_txt_service() -> RobotsTxtService:
    """Get the singleton robots.txt service instance"""
    global _robots_txt_service
    if _robots_txt_service is None:
        _robots_txt_service = RobotsTxtService()
    return _robots_txt_service


async def initialize_robots_txt_service(
    user_agent: str = None,
    cache_ttl_seconds: int = RobotsTxtService.DEFAULT_CACHE_TTL_SECONDS
) -> RobotsTxtService:
    """
    Initialize the robots.txt service with custom settings.

    Should be called during service startup if custom configuration is needed.

    Args:
    user_agent: User agent string for robots.txt matching
    cache_ttl_seconds: Cache TTL in seconds

    Returns:
    The initialized service instance
    """
    global _robots_txt_service
    _robots_txt_service = RobotsTxtService(
        user_agent=user_agent,
        cache_ttl_seconds=cache_ttl_seconds
    )
    return _robots_txt_service
