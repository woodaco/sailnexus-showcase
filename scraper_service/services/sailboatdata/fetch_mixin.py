"""Search-query building and HTTP/JS fetch strategies (Crawl4AI / FlareSolverr).

Auto-extracted from sailboatdata_navigator.py during the navigator split.
Behavior unchanged. State (self.* attributes) lives on SailboatDataNavigator.
"""

import asyncio
from typing import Optional

import structlog

logger = structlog.get_logger(__name__)
from integrations.anti_bot import ResponseClass


def _is_cloudflare_challenge(html):
    """Resolve through services.sailboatdata_navigator so mock.patch on that
    module's symbol propagates to mixin call sites."""
    from services import sailboatdata_navigator as _so
    return _so._is_cloudflare_challenge(html)


def __getattr__(name):
    # Forward attribute lookup to services.sailboatdata_navigator so
    # mock.patch('services.sailboatdata_navigator.NAME', ...) reaches
    # mixin call sites (config, _is_cloudflare_challenge, ...).
    if name in ('config', '_is_cloudflare_challenge'):
        from services import sailboatdata_navigator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class FetchMixin:
    def _build_search_query(self, make: str, model: str, year: Optional[int] = None) -> str:
        """
        Build search query for sailboatdata.com.

        CRITICAL: Sailboatdata.com search doesn't handle multi-word queries.
        "Lagoon 42" returns 0 results, but "Lagoon" returns 28 boats including Lagoon 42.
        Search by make only - model matching happens in _calculate_confidence().

        Args:
        make: Boat manufacturer (e.g., "Lagoon")
        model: Boat model (e.g., "42") - NOT used in search, only for confidence
        year: Optional year - NOT used in search, only for confidence

        Returns:
        Search query string (just the make)
        """
        query = make.strip()
        logger.debug(f"Search query for make='{make}', model='{model}' => '{query}' (make-only search)")
        return query

    async def _fetch_page(
        self, url: str, wait_for_selector: Optional[str] = None
    ) -> Optional[str]:
        """
        Fetch a page, choosing the best strategy based on content type.

        For pages that require JavaScript rendering (search pages with Algolia):
        - Primary: Crawl4AI with wait_for_selector (executes JS, waits for dynamic content)
        - Fallback: FlareSolverr (executes some JS but can't wait for selectors)

        For server-rendered pages (boat detail pages):
        - Primary: FlareSolverr (handles Cloudflare protection)
        - Fallback: Crawl4AI (may work if Cloudflare protection is light)

        Args:
        url: The URL to fetch
        wait_for_selector: CSS selector to wait for. When set, Crawl4AI is preferred
        (it uses a real browser that executes JS and can wait for
        dynamic content like Algolia search results).
        """
        if wait_for_selector:
            return await self._fetch_page_js_rendered(url, wait_for_selector)
        else:
            return await self._fetch_page_static(url)

    async def _fetch_page_js_rendered(
        self, url: str, wait_for_selector: str
    ) -> Optional[str]:
        """
        Fetch a page that requires JavaScript rendering (e.g., Algolia search results).

        Uses Crawl4AI as primary because it runs a real browser (Playwright) that executes
        JavaScript. Algolia's client-side JS populates the search results table, and
        wait_for_selector ensures we wait until the content is rendered.

        Falls back to FlareSolverr if Crawl4AI fails.
        """
        try:
            # PRIMARY: Crawl4AI with selector wait (JS execution + dynamic content wait)
            if self._crawl4ai_engine is not None:
                try:
                    logger.info(
                        f"Fetching with Crawl4AI (wait_for_selector='{wait_for_selector}'): {url}"
                    )
                    html = await self._crawl4ai_engine.fetch_html(
                        url, wait_for_selector=wait_for_selector
                    )

                    if html:
                        if _is_cloudflare_challenge(html):
                            logger.warning(
                                f"Crawl4AI returned Cloudflare challenge for {url}, "
                                f"falling back to FlareSolverr"
                            )
                        else:
                            logger.info(
                                f"Crawl4AI fetch successful: {len(html):,} chars from {url}"
                            )
                            return html

                except Exception as e:
                    logger.warning(f"Crawl4AI error for {url}: {e}")
            else:
                logger.warning("Crawl4AI engine not initialized, skipping JS-rendered fetch")

            # FALLBACK: FlareSolverr (can't wait for selectors but does execute some JS)
            html = await self._fetch_with_flaresolverr(url)
            if html:
                # Warn if the table is likely empty (FlareSolverr can't wait for Algolia)
                from bs4 import BeautifulSoup as BS
                soup = BS(html, 'lxml')
                table = soup.find('table')
                if table and not table.find('tbody', recursive=True):
                    logger.warning(
                        f"FlareSolverr returned HTML but search table may be empty "
                        f"(Algolia JS may not have executed) for {url}"
                    )
                elif table:
                    tbody = table.find('tbody')
                    if tbody and not tbody.find('tr'):
                        logger.warning(
                            f"FlareSolverr returned HTML but search table tbody is empty "
                            f"(Algolia JS likely did not execute) for {url}"
                        )
                return html

            return None

        except Exception as e:
            logger.error(f"Failed to fetch JS-rendered page {url}: {e}")
            return None

    async def _fetch_page_static(self, url: str) -> Optional[str]:
        """
        Fetch a server-rendered page (e.g., boat detail pages).

        Uses FlareSolverr as primary for Cloudflare bypass. Falls back to Crawl4AI.
        """
        try:
            # PRIMARY: FlareSolverr (handles Cloudflare protection)
            html = await self._fetch_with_flaresolverr(url)
            if html:
                return html

            # FALLBACK: Crawl4AI (may work if Cloudflare protection is light)
            if self._crawl4ai_engine is None:
                logger.error("Crawl4AI engine not initialized and FlareSolverr failed")
                return None

            logger.info(f"Falling back to Crawl4AI for {url}")
            html = await self._crawl4ai_engine.fetch_html(url)

            if html:
                if _is_cloudflare_challenge(html):
                    logger.error(
                        f"Crawl4AI returned Cloudflare challenge for {url} - "
                        f"page not accessible"
                    )
                    return None
                logger.info(f"Crawl4AI fetch successful: {len(html):,} chars from {url}")

            return html

        except Exception as e:
            logger.error(f"Failed to fetch page {url}: {e}")
            return None

    async def _fetch_with_flaresolverr(self, url: str) -> Optional[str]:
        """Fetch a page via AntiBotFetcher, forcing the FlareSolverr path
        because SailboatData consistently requires it. Returns HTML or None."""
        try:
            from config.service_timeouts import get_service_timeouts
            from integrations.anti_bot import get_global_fetcher, FetchStrategy

            timeouts = get_service_timeouts()
            fetch_cap_seconds = timeouts.fetch_outer_cap_seconds
            # FlareSolverr inner deadline is 75% of the outer wait_for cap so
            # the asyncio wrapper can observe its own timeout rather than the
            # blocking FlareSolverr roundtrip.
            inner_timeout_ms = int(fetch_cap_seconds * 1000 * 0.75)

            logger.info(f"Fetching via AntiBotFetcher (FORCE_FLARESOLVERR): {url}")

            fetcher = await get_global_fetcher()
            result = await asyncio.wait_for(
                fetcher.fetch(
                    url,
                    strategy=FetchStrategy.FORCE_FLARESOLVERR,
                    timeout_ms=inner_timeout_ms,
                ),
                timeout=fetch_cap_seconds,
            )

            if result.success and result.html:
                # Store session cookies/UA for CSS inlining in DOM captures
                self._last_flare_cookies = [c.to_flaresolverr() for c in result.cookies]
                self._last_flare_user_agent = result.user_agent or ""

                logger.info(
                    f"AntiBotFetcher[{result.strategy_used}] fetch successful: {len(result.html):,} chars from {url}"
                )
                return result.html

            if result.classification == ResponseClass.CLOUDFLARE:
                logger.warning(f"AntiBotFetcher returned Cloudflare challenge for {url}")
            else:
                logger.warning(
                    f"AntiBotFetcher failed for {url}: "
                    f"classification={result.classification.value} error={result.error}"
                )
            return None

        except asyncio.TimeoutError:
            logger.warning(
                f"AntiBotFetcher timed out after {fetch_cap_seconds:.0f}s for {url}"
            )
            return None
        except Exception as e:
            logger.warning(f"AntiBotFetcher error for {url}: {e}")
            return None
