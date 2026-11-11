"""
Web Search Tool for LLM Tool Calling

Provides web search capabilities using SearXNG (self-hosted metasearch engine).
SearXNG provides a clean JSON API with aggregated results from multiple search engines.

Default SearXNG instance: set SEARXNG_BASE_URL (placeholder http://searxng.example.internal:8568/)
(Also used by OpenWebUI for LLM searching)
"""

import asyncio
import logging
import os
import re
from dataclasses import dataclass
from typing import List, Optional
from datetime import datetime

import httpx
from transport.http_pool import HttpClientKind, get_client
from bs4 import BeautifulSoup

logger = logging.getLogger(__name__)

# Default SearXNG base URL - can be overridden via config or env var
DEFAULT_SEARXNG_URL = "http://searxng.example.internal:8568"


@dataclass
class SearchResult:
    """A single search result"""
    title: str
    url: str
    snippet: str
    source: str
    relevance_score: float = 1.0


@dataclass
class WebSearchResponse:
    """Response from a web search"""
    success: bool
    query: str
    results: List[SearchResult]
    total_results: int
    search_time_ms: float
    error_message: Optional[str] = None


class WebSearchTool:
    """
    Web search tool using SearXNG JSON API.

    SearXNG is a self-hosted metasearch engine that aggregates results from
    multiple search engines. It provides a clean JSON API at /search?format=json.

    No API key required. Uses the same SearXNG instance as OpenWebUI.

    Configuration is loaded from the database via ToolCallingConfig,
    with fallback to SEARXNG_BASE_URL environment variable.
    """

    DEFAULT_USER_AGENT = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"

    def __init__(self):
        self._config = None
        self._last_request_time = 0

    def _get_config(self):
        """Get the tool calling configuration (refreshed from singleton)"""
        # Always get fresh reference — ToolCallingConfig handles its own caching
        from .definitions import get_tool_config
        self._config = get_tool_config()
        return self._config

    @property
    def searxng_base_url(self) -> str:
        """Get SearXNG base URL from config, env var, or default"""
        config = self._get_config()
        if config and config.searxng_base_url:
            return config.searxng_base_url.rstrip('/')
        env_url = os.environ.get('SEARXNG_BASE_URL', '')
        if env_url:
            return env_url.rstrip('/')
        return DEFAULT_SEARXNG_URL

    @property
    def timeout(self) -> httpx.Timeout:
        """Get timeout from configuration"""
        config = self._get_config()
        timeout_seconds = config.timeout if config else 30.0
        return httpx.Timeout(connect=10.0, read=timeout_seconds, write=10.0, pool=10.0)

    @property
    def headers(self) -> dict:
        """Get headers for SearXNG requests"""
        config = self._get_config()
        user_agent = (config.user_agent if config and config.user_agent else self.DEFAULT_USER_AGENT)
        return {
            "User-Agent": user_agent,
            "Accept": "application/json",
            "Accept-Language": "en-US,en;q=0.9",
        }

    @property
    def _min_request_interval(self) -> float:
        """Get rate limit interval from configuration"""
        config = self._get_config()
        if config:
            return config.rate_limit_delay_ms / 1000.0  # Convert ms to seconds
        return 1.0  # Default 1 second

    @property
    def _max_results(self) -> int:
        """Get max results per tool from configuration"""
        config = self._get_config()
        return config.max_results_per_tool if config else 5

    @property
    def _fetch_page_content_enabled(self) -> bool:
        """Check if page content fetching is enabled"""
        config = self._get_config()
        return config.fetch_page_content if config else False

    @property
    def _max_page_content_length(self) -> int:
        """Get max page content length from configuration"""
        config = self._get_config()
        return config.max_page_content_length if config else 5000

    async def search(
        self,
        query: str,
        num_results: int = 5,
        site_filter: Optional[str] = None
    ) -> WebSearchResponse:
        """
        Search the web using SearXNG.

        Args:
        query: Search query string
        num_results: Number of results to return (max 10)
        site_filter: Optional site filter (e.g., 'cruisersforum.com')

        Returns:
        WebSearchResponse with search results
        """
        start_time = datetime.now()
        num_results = min(max(1, num_results), 10)

        try:
            # Add site filter if specified
            search_query = query
            if site_filter:
                search_query = f"site:{site_filter} {query}"

            # Rate limiting
            await self._rate_limit()

            # Perform search via SearXNG
            results = await self._searxng_search(search_query, num_results)

            search_time = (datetime.now() - start_time).total_seconds() * 1000

            return WebSearchResponse(
                success=True,
                query=query,
                results=results,
                total_results=len(results),
                search_time_ms=search_time
            )

        except Exception as e:
            logger.error(f"Web search failed for '{query}': {e}")
            search_time = (datetime.now() - start_time).total_seconds() * 1000
            return WebSearchResponse(
                success=False,
                query=query,
                results=[],
                total_results=0,
                search_time_ms=search_time,
                error_message=str(e)
            )

    async def _rate_limit(self):
        """Ensure minimum time between requests"""
        import time
        current_time = time.time()
        elapsed = current_time - self._last_request_time
        if elapsed < self._min_request_interval:
            await asyncio.sleep(self._min_request_interval - elapsed)
        self._last_request_time = time.time()

    async def _searxng_search(self, query: str, num_results: int) -> List[SearchResult]:
        """
        Perform search via SearXNG JSON API.

        SearXNG provides a /search endpoint with format=json that returns
        structured results from multiple search engines.
        """
        results = []
        search_url = f"{self.searxng_base_url}/search"

        params = {
            "q": query,
            "format": "json",
            "language": "en",
            "safesearch": "0",
            "categories": "general",
        }

        client = get_client(HttpClientKind.Tool)
        response = await client.get(
            search_url,
            headers=self.headers,
            params=params, timeout=self.timeout, follow_redirects=True)

        if response.status_code != 200:
            logger.warning(f"SearXNG returned status {response.status_code} from {self.searxng_base_url}")
            return results

        data = response.json()
        searxng_results = data.get("results", [])

        for i, result in enumerate(searxng_results[:num_results]):
            try:
                title = result.get("title", "").strip()
                url = result.get("url", "").strip()
                snippet = result.get("content", "").strip()
                engine = result.get("engine", "searxng")

                # Skip empty or invalid results
                if not title or not url:
                    continue

                # SearXNG provides a score field we can use for relevance
                searxng_score = result.get("score", 0.0)
                # Normalize: combine SearXNG score with position decay
                relevance = max(0.1, 1.0 - (i * 0.08))
                if searxng_score > 0:
                    relevance = min(1.0, relevance + (searxng_score * 0.1))

                results.append(SearchResult(
                    title=title,
                    url=url,
                    snippet=snippet[:500] if snippet else "",
                    source=engine,
                    relevance_score=relevance
                ))

            except Exception as e:
                logger.debug(f"Error parsing SearXNG result: {e}")
                continue

        logger.info(f"SearXNG search for '{query}' returned {len(results)} results via {self.searxng_base_url}")
        return results

    async def search_with_context(
        self,
        boat_make: str,
        boat_model: str,
        context: str,
        num_results: int = 5
    ) -> WebSearchResponse:
        """
        Search with boat context automatically added.

        Args:
        boat_make: Boat manufacturer
        boat_model: Boat model
        context: Additional search context
        num_results: Number of results

        Returns:
        WebSearchResponse
        """
        query = f"{boat_make} {boat_model} {context} sailboat"
        return await self.search(query, num_results)

    async def fetch_page_content(self, url: str, max_length: Optional[int] = None) -> Optional[str]:
        """
        Fetch and extract main content from a URL.

        Args:
        url: URL to fetch
        max_length: Maximum content length to return

        Returns:
        Extracted text content or None if failed
        """
        # Use configurable max_length if not provided
        if max_length is None:
            max_length = self._max_page_content_length

        try:
            await self._rate_limit()

            client = get_client(HttpClientKind.Tool)
            response = await client.get(url, headers={
                "User-Agent": self.DEFAULT_USER_AGENT,
                "Accept": "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8",
            }, timeout=self.timeout, follow_redirects=True)

            if response.status_code != 200:
                return None

            soup = BeautifulSoup(response.text, 'lxml')

            # Remove script, style, and navigation elements
            for tag in soup(['script', 'style', 'nav', 'header', 'footer', 'aside']):
                tag.decompose()

            # Try to find main content
            main_content = (
                soup.find('main') or
                soup.find('article') or
                soup.find('div', class_=re.compile(r'content|post|article|body', re.I)) or
                soup.find('body')
            )

            if main_content:
                text = main_content.get_text(separator=' ', strip=True)
                # Clean up whitespace
                text = re.sub(r'\s+', ' ', text)
                return text[:max_length]

            return None

        except Exception as e:
            logger.error(f"Failed to fetch page content from {url}: {e}")
            return None

    async def health_check(self) -> bool:
        """Quick check if SearXNG is reachable.

        Tries the /healthz endpoint first, falls back to a lightweight
        search request if /healthz is not available.
        """
        try:
            client = get_client(HttpClientKind.Tool)
            # Try /healthz first (common health endpoint)
            try:
                resp = await client.get(
                    f"{self.searxng_base_url}/healthz",
                    timeout=httpx.Timeout(
                        connect=5.0, read=5.0, write=5.0, pool=5.0,
                    ),
                )
                if resp.status_code == 200:
                    return True
            except Exception as hz_exc:
                logger.debug("searxng /healthz probe failed; falling back to /search: %s", hz_exc)

            # Fall back to a simple search request
            resp = await client.get(
                f"{self.searxng_base_url}/search",
                params={"q": "test", "format": "json"},
                headers=self.headers
            )
            return resp.status_code == 200
        except Exception:
            return False


# Global instance
_web_search_tool: Optional[WebSearchTool] = None


def get_web_search_tool() -> WebSearchTool:
    """Get the global web search tool instance"""
    global _web_search_tool
    if _web_search_tool is None:
        _web_search_tool = WebSearchTool()
    return _web_search_tool
