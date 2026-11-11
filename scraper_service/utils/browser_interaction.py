"""
Phase 2 Browser Interaction — JS content expansion via Crawl4AI.

After AntiBotFetcher fetches a page through FlareSolverr (Phase 1), this module
opens the same URL in Crawl4AI's browser with the FlareSolverr session's cookies
and user-agent, then runs JS interaction scripts to expand hidden content:
clicking Show More buttons, scrolling for lazy loading, expanding accordions,
and waiting for AJAX-loaded content.

This handles sites that require real browser interaction — not just CSS
manipulation — to reveal their full content. The FlareSolverr cookies provide
Cloudflare continuity so the browser isn't challenged again.

Used by both:
 - engines/page_navigator.py (production scraping)
 - tools/capture_fixture.py (fixture capture)

Falls back gracefully to the Phase 1 HTML if Crawl4AI fails.
"""

import logging
from typing import Tuple

logger = logging.getLogger(__name__)

# Default total timeout for the Phase 2 browser interaction (seconds).
_DEFAULT_PHASE2_TIMEOUT_SECONDS = 30.0

# Minimum HTML byte length below which a Phase 2 result is considered
# unusable (likely an error page or stripped shell).
_MIN_USABLE_HTML_BYTES = 500

# Seconds to wait after JS interaction before snapshotting HTML, allowing
# AJAX-loaded content to settle.
_POST_INTERACTION_SETTLE_SECONDS = 5.0

# Milliseconds-per-second multiplier for converting timeout to Crawl4AI's
# millisecond-based page_timeout argument.
_MS_PER_SECOND = 1000


async def expand_page_with_browser(
    url: str,
    fetch_result,
    timeout_seconds: float = _DEFAULT_PHASE2_TIMEOUT_SECONDS,
) -> Tuple[str, bool]:
    """Run Crawl4AI with JS interaction scripts using FlareSolverr session context.

    Opens the URL in a Chromium browser with the FlareSolverr session's cookies
    and user-agent for Cloudflare IP+UA continuity. Runs content expansion JS
    that clicks buttons, scrolls, expands accordions, and waits for async content.

    Args:
    url: The page URL to interact with.
    fetch_result: FetchResult from AntiBotFetcher.fetch() — provides cookies,
    user_agent, and proxy_url for session continuity.
    timeout_seconds: Maximum time for the browser interaction. Default 30s.

    Returns:
    Tuple of (html, success). On success, html is the expanded page content.
    On failure, returns (fetch_result.html, False) — graceful fallback to
    the Phase 1 HTML so the pipeline continues without interruption.
    """
    from crawl4ai import AsyncWebCrawler, BrowserConfig
    from utils.crawl4ai_config_factory import create_crawl4ai_config
    from utils.js_expansion_scripts import get_content_expansion_js

    fallback_html = fetch_result.html

    # Convert FlareSolverr cookies to Playwright storage_state format
    pw_cookies = []
    if fetch_result.cookies:
        pw_cookies = [c.to_playwright() for c in fetch_result.cookies]

    # Build browser config with FlareSolverr session context.
    # Must match UA + proxy so Cloudflare sees IP+UA continuity.
    browser_kwargs = {
        "headless": True,
        "verbose": False,
        "user_agent_mode": "",  # Never randomize — must match FlareSolverr
    }
    if fetch_result.user_agent:
        browser_kwargs["user_agent"] = fetch_result.user_agent
    if fetch_result.proxy_url:
        browser_kwargs["proxy"] = fetch_result.proxy_url
    if pw_cookies:
        browser_kwargs["storage_state"] = {"cookies": pw_cookies, "origins": []}

    browser_config = BrowserConfig(**browser_kwargs)

    # Build crawl config with JS interaction scripts
    crawl_config = create_crawl4ai_config(
        url=url,
        extraction_strategy=None,
        page_timeout=int(timeout_seconds * _MS_PER_SECOND),
        wait_until="domcontentloaded",
        simulate_user=True,
        magic=True,
        override_navigator=True,
        js_code=get_content_expansion_js(),
        delay_before_return_html=_POST_INTERACTION_SETTLE_SECONDS,
        scan_full_page=True,
    )

    try:
        async with AsyncWebCrawler(config=browser_config, verbose=False) as crawler:
            result = await crawler.arun(url, config=crawl_config)

            if result.success and result.html and len(result.html) > _MIN_USABLE_HTML_BYTES:
                phase1_size = len(fallback_html) if fallback_html else 0
                phase2_size = len(result.html)
                logger.info(
                    f"  Phase 2 JS interaction: {phase1_size:,} → {phase2_size:,} bytes "
                    f"({'+' if phase2_size > phase1_size else ''}"
                    f"{phase2_size - phase1_size:,} bytes)"
                )
                return result.html, True

            reason = "no HTML" if not result.html else f"too short ({len(result.html)} bytes)"
            if not result.success:
                reason = getattr(result, "error_message", reason)
            logger.warning(f"  Phase 2 returned unusable HTML: {reason}")
            return fallback_html, False

    except Exception as e:
        logger.warning(f"  Phase 2 browser interaction failed: {e}")
        return fallback_html, False
