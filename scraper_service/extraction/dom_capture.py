"""
DOM Capture - Captures complete DOM state for interactive replay.
Enables visual debugging by saving full HTML + element positions.
"""

import base64
import contextvars
import gzip
import logging
import re
import time
from dataclasses import dataclass, field
from typing import Any, Dict, List, Optional
from urllib.parse import urljoin

import httpx
from bs4 import BeautifulSoup

from .element_tracker import ElementTracker, TrackedElement, get_element_tracker

logger = logging.getLogger(__name__)

# Regex to match url(...) references in CSS (handles quoted and unquoted)
_CSS_URL_RE = re.compile(
    r"""url\(\s*(['"]?)(.+?)\1\s*\)""",
    re.IGNORECASE,
)

# Regex to match @import url(...) or @import "..." rules
_CSS_IMPORT_RE = re.compile(
    r"""@import\s+(?:url\(\s*(['"]?)(.+?)\1\s*\)|(['"])(.+?)\3)\s*;""",
    re.IGNORECASE,
)


def _resolve_css_urls(css_content: str, css_url: str) -> str:
    """
    Rewrite relative url() references inside CSS to absolute URLs.

    Args:
    css_content: Raw CSS text
    css_url: The absolute URL of the CSS file (used as base for resolving)

    Returns:
    CSS with relative url() paths resolved to absolute
    """
    def _replace_url(match: re.Match) -> str:
        quote = match.group(1)
        raw_url = match.group(2)
        # Skip data URIs, absolute URLs, and fragment-only references
        if raw_url.startswith(('data:', 'http://', 'https://', '//', '#')):
            return match.group(0)
        resolved = urljoin(css_url, raw_url)
        return f"url({quote}{resolved}{quote})"

    return _CSS_URL_RE.sub(_replace_url, css_content)


def _flaresolverr_cookies_to_dict(cookies: List[Dict[str, Any]], domain: str) -> Dict[str, str]:
    """
    Convert FlareSolverr cookie list to a dict for httpx, filtering by domain.

    FlareSolverr returns cookies as:
    [{"name": "cf_clearance", "value": "abc", "domain": ".example.com",...}]

    Args:
    cookies: FlareSolverr cookie list
    domain: Target domain to filter cookies for

    Returns:
    Dict of cookie name -> value
    """
    result = {}
    for c in cookies:
        cookie_domain = c.get("domain", "")
        # Match exact domain or wildcard (.example.com matches example.com)
        if cookie_domain and (
            domain == cookie_domain
            or domain.endswith(cookie_domain)
            or cookie_domain.lstrip(".") in domain
        ):
            name = c.get("name", "")
            value = c.get("value", "")
            if name and value:
                result[name] = value
    return result


def _fetch_css(url: str, timeout: float, client: httpx.Client) -> Optional[str]:
    """Fetch a single CSS file, returning its content or None on failure."""
    try:
        resp = client.get(url, timeout=timeout, follow_redirects=True)
        resp.raise_for_status()
        return resp.text
    except Exception as exc:
        logger.warning(f"Failed to fetch CSS {url}: {exc}")
        return None


def _inline_imports(css_content: str, css_url: str, timeout: float, client: httpx.Client) -> str:
    """
    Inline @import rules in CSS content (one level deep).

    Replaces @import url("...") / @import "..." with the fetched CSS content.
    """
    def _replace_import(match: re.Match) -> str:
        # Group 2 is from url(...) form, group 4 is from bare string form
        import_path = match.group(2) or match.group(4)
        if not import_path:
            return match.group(0)
        import_url = urljoin(css_url, import_path)
        imported_css = _fetch_css(import_url, timeout, client)
        if imported_css is None:
            return match.group(0)  # Keep original on failure
        # Resolve url() references in imported CSS relative to its own URL
        imported_css = _resolve_css_urls(imported_css, import_url)
        return imported_css

    return _CSS_IMPORT_RE.sub(_replace_import, css_content)


_MAX_STYLESHEETS = 10  # Cap the number of external stylesheets to fetch
_PER_STYLESHEET_TIMEOUT = 2.0  # Max seconds per stylesheet fetch


def inline_external_css(
    html: str,
    source_url: Optional[str] = None,
    timeout: float = 2.0,
    cookies: Optional[List[Dict[str, Any]]] = None,
    user_agent: Optional[str] = None,
) -> str:
    """
    Inline external stylesheets into the HTML document.

    Finds all <link rel="stylesheet"> tags, fetches the CSS content, and
    replaces the <link> with an inline <style> block. This makes the HTML
    self-contained so it renders correctly in sandboxed iframes.

    When cookies from FlareSolverr are provided, they are included in the
    CSS fetch requests so that Cloudflare-protected sites don't block them.

    NOTE: This function is synchronous and uses httpx.Client for HTTP calls.
    When called from an async context, callers should wrap it in
    asyncio.to_thread() to avoid blocking the event loop.

    Args:
    html: Full HTML document string
    source_url: The URL the HTML was fetched from (used to resolve relative hrefs)
    timeout: Timeout in seconds for each CSS fetch request (default 2s)
    cookies: Optional FlareSolverr cookie list for Cloudflare bypass
    user_agent: Optional User-Agent string from the scraping session

    Returns:
    Modified HTML with external CSS inlined. On any error, returns original HTML.
    """
    if not html:
        return html

    try:
        soup = BeautifulSoup(html, 'html.parser')
    except Exception as exc:
        logger.warning(f"Failed to parse HTML for CSS inlining: {exc}")
        return html

    # Determine base URL: prefer <base href="...">, fall back to source_url
    base_url = source_url
    base_tag = soup.find('base', href=True)
    if base_tag:
        base_url = base_tag['href']

    # Find all stylesheet links
    link_tags = soup.find_all('link', rel=lambda v: v and 'stylesheet' in (
        v if isinstance(v, list) else [v]
    ))

    if not link_tags:
        return html  # Nothing to inline

    # Cap the number of stylesheets to prevent excessive blocking
    if len(link_tags) > _MAX_STYLESHEETS:
        logger.warning(
            f"Found {len(link_tags)} stylesheets, capping at {_MAX_STYLESHEETS}"
        )
        link_tags = link_tags[:_MAX_STYLESHEETS]

    # Build httpx client with proper headers and cookies for Cloudflare bypass
    headers = {
        "Accept": "text/css,*/*;q=0.1",
        "Accept-Language": "en-US,en;q=0.9",
    }
    if user_agent:
        headers["User-Agent"] = user_agent
    else:
        headers["User-Agent"] = (
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/131.0.0.0 Safari/537.36"
        )
    if base_url:
        headers["Referer"] = base_url

    # Convert FlareSolverr cookies to httpx format
    httpx_cookies = None
    if cookies and base_url:
        try:
            from urllib.parse import urlparse
            domain = urlparse(base_url).hostname or ""
            httpx_cookies = _flaresolverr_cookies_to_dict(cookies, domain)
            if httpx_cookies:
                logger.debug(f"CSS fetch using {len(httpx_cookies)} session cookie(s) for {domain}")
        except Exception as exc:
            logger.warning(f"Failed to convert FlareSolverr cookies for CSS fetch: {exc}")

    replaced_count = 0
    per_sheet_timeout = min(timeout, _PER_STYLESHEET_TIMEOUT)
    # Explicit connect/read/write/pool — never let httpx default to None.
    _client_timeout = httpx.Timeout(
        connect=min(5.0, per_sheet_timeout),
        read=per_sheet_timeout,
        write=min(5.0, per_sheet_timeout),
        pool=min(5.0, per_sheet_timeout),
    )
    with httpx.Client(
        headers=headers,
        cookies=httpx_cookies,
        timeout=_client_timeout,
    ) as client:
        for link in link_tags:
            href = link.get('href')
            if not href:
                continue

            # Resolve relative URL
            if href.startswith(('http://', 'https://', '//')):
                css_url = href if not href.startswith('//') else 'https:' + href
            elif base_url:
                css_url = urljoin(base_url, href)
            else:
                # No base URL and relative href - can't resolve
                logger.debug(f"Skipping relative CSS href with no base URL: {href}")
                continue

            try:
                css_content = _fetch_css(css_url, per_sheet_timeout, client)
                if css_content is None:
                    continue  # Leave original <link> in place

                # Inline @import rules (one level deep)
                css_content = _inline_imports(css_content, css_url, per_sheet_timeout, client)

                # Resolve relative url() references to absolute
                css_content = _resolve_css_urls(css_content, css_url)

                # Replace <link> with <style>
                style_tag = soup.new_tag('style')
                style_tag.string = css_content
                link.replace_with(style_tag)
                replaced_count += 1
            except Exception as exc:
                logger.warning(f"Failed to inline CSS from {css_url}: {exc}")
                continue

    if replaced_count > 0:
        logger.info(f"Inlined {replaced_count} external CSS file(s)")
        return str(soup)

    return html


@dataclass
class DomCapture:
    """
    Captures complete DOM state for visual replay in the frontend.
    Stores compressed HTML, screenshots, and element mappings.
    """
    capture_id: Optional[int] = None
    extraction_capture_id: Optional[int] = None

    # Full page capture
    full_html: str = ""
    computed_styles: Optional[str] = None
    viewport_width: int = 1920
    viewport_height: int = 1080
    scroll_position: Dict[str, int] = field(default_factory=lambda: {"x": 0, "y": 0})

    # Screenshots
    screenshot_base64: Optional[str] = None
    thumbnail_base64: Optional[str] = None

    # Compression info
    compression_type: str = "gzip"
    original_size: int = 0
    compressed_size: int = 0

    # Metadata
    page_title: Optional[str] = None
    user_agent: Optional[str] = None
    captured_at: Optional[str] = None

    # Element tracking
    element_tracker: ElementTracker = field(default_factory=get_element_tracker)
    _start_time: Optional[float] = None
    _is_compressed: bool = False
    _compressed_html_base64: Optional[str] = None

    def start_capture(
        self,
        html: str,
        page_title: Optional[str] = None,
        user_agent: Optional[str] = None,
        viewport_width: int = 1920,
        viewport_height: int = 1080,
        source_url: Optional[str] = None,
        cookies: Optional[List[Dict[str, Any]]] = None,
    ) -> None:
        """
        Start a new DOM capture with the given HTML.

        Args:
        html: Full HTML document
        page_title: Page title
        user_agent: Browser user agent
        viewport_width: Viewport width
        viewport_height: Viewport height
        source_url: Original page URL for resolving relative CSS paths
        cookies: Optional FlareSolverr cookies for Cloudflare bypass during CSS fetch
        """
        self._start_time = time.time()
        self.full_html = inline_external_css(
            html, source_url=source_url, cookies=cookies, user_agent=user_agent,
        )
        self.page_title = page_title
        self.user_agent = user_agent
        self.viewport_width = viewport_width
        self.viewport_height = viewport_height
        self.original_size = len(html.encode('utf-8'))

        # Initialize element tracker with HTML
        self.element_tracker = ElementTracker()
        self.element_tracker.set_html(html)

        logger.info(f"Started DOM capture: {self.original_size} bytes, title={page_title}")

    def set_screenshot(self, screenshot_bytes: bytes, is_thumbnail: bool = False) -> None:
        """
        Set screenshot from bytes.

        Args:
        screenshot_bytes: PNG screenshot data
        is_thumbnail: Whether this is a thumbnail (smaller version)
        """
        encoded = base64.b64encode(screenshot_bytes).decode('utf-8')
        if is_thumbnail:
            self.thumbnail_base64 = encoded
        else:
            self.screenshot_base64 = encoded

    def track_extraction(
        self,
        extracted_data: Dict[str, Any],
        stage: str,
        step_number: int,
        confidence_map: Optional[Dict[str, float]] = None
    ) -> List[TrackedElement]:
        """
        Track extracted data by finding source elements in the DOM.

        Args:
        extracted_data: Dictionary of field_name -> value
        stage: Pipeline stage name
        step_number: Step number in pipeline
        confidence_map: Optional dict of field_name -> confidence

        Returns:
        List of tracked elements
        """
        return self.element_tracker.track_elements_from_extracted_data(
            extracted_data=extracted_data,
            stage=stage,
            step_number=step_number,
            confidence_map=confidence_map
        )

    def compress_html(self, use_annotated: bool = True) -> str:
        """
        Compress HTML using gzip and return base64 encoded string.

        NOTE: original_size is set during start_capture() from the raw pre-processing
        HTML and is NOT overwritten here. compressed_size reflects the post-annotation,
        post-compression size.

        Args:
        use_annotated: If True, use HTML with injected data-sdfi-field attributes
        for frontend highlighting. If False, use original HTML.

        Returns:
        Base64 encoded gzip compressed HTML
        """
        # Return cached result if already compressed
        if self._is_compressed and self._compressed_html_base64 is not None:
            return self._compressed_html_base64

        if not self.full_html:
            return ""

        # Scrape-time annotation is a best-effort bonus: the .NET
        # HtmlAnnotator re-annotates on every viewer load using the same
        # normalisation rules, so a miss here is not a blocker.
        html_to_compress = self.full_html
        if use_annotated and self.element_tracker.elements:
            try:
                annotated = self.element_tracker.get_annotated_html()
                if annotated:
                    html_to_compress = annotated
                    logger.info("Using annotated HTML with data-sdfi-field attributes (server will re-annotate on retrieval)")
            except Exception as e:
                logger.warning(f"Scrape-time annotation failed, relying on server-side re-annotation: {e}")

        html_bytes = html_to_compress.encode('utf-8')
        # Don't overwrite original_size - it was set in start_capture from raw HTML
        annotated_size = len(html_bytes)

        compressed = gzip.compress(html_bytes, compresslevel=6)
        self.compressed_size = len(compressed)
        self.compression_type = "gzip"

        encoded = base64.b64encode(compressed).decode('utf-8')
        self._compressed_html_base64 = encoded
        self._is_compressed = True

        compression_ratio = (1 - self.compressed_size / annotated_size) * 100 if annotated_size > 0 else 0
        logger.info(
            f"Compressed HTML: {annotated_size} -> {self.compressed_size} bytes "
            f"({compression_ratio:.1f}% reduction)"
        )

        return encoded

    def to_api_payload(self) -> Dict[str, Any]:
        """
        Convert to API payload for ASP.NET submission.

        Returns:
        Dictionary with snake_case keys for report_dom_capture()
        """
        import datetime
        import json

        compressed_html = self.compress_html()

        return {
            "extraction_capture_id": self.extraction_capture_id,
            "full_html_base64": compressed_html,
            "computed_styles_base64": self._compress_if_present(self.computed_styles),
            "viewport_width": self.viewport_width,
            "viewport_height": self.viewport_height,
            "scroll_position_json": json.dumps(self.scroll_position),  # Use json.dumps for valid JSON
            "screenshot_base64": self.screenshot_base64,
            "thumbnail_base64": self.thumbnail_base64,
            "compression_type": self.compression_type,
            "original_size": self.original_size,
            "compressed_size": self.compressed_size,
            "page_title": self.page_title,
            "user_agent": self.user_agent,
            "captured_at": self.captured_at or datetime.datetime.now(datetime.timezone.utc).isoformat(),
            "extracted_elements": self.element_tracker.get_all_elements()
        }

    def _compress_if_present(self, content: Optional[str]) -> Optional[str]:
        """Compress content if present."""
        if not content:
            return None

        content_bytes = content.encode('utf-8')
        compressed = gzip.compress(content_bytes, compresslevel=6)
        return base64.b64encode(compressed).decode('utf-8')

    def get_flagged_elements(self) -> List[TrackedElement]:
        """Get elements that need moderator review."""
        return self.element_tracker.get_flagged_elements()

    def get_element_count(self) -> int:
        """Get count of tracked elements."""
        return len(self.element_tracker.elements)


# Task-local DOM capture instance (safe for concurrent async tasks)
_dom_capture_var: contextvars.ContextVar[Optional[DomCapture]] = contextvars.ContextVar(
    'dom_capture', default=None
)


def get_dom_capture() -> DomCapture:
    """Get the task-local DOM capture instance."""
    capture = _dom_capture_var.get()
    if capture is None:
        capture = DomCapture()
        _dom_capture_var.set(capture)
    return capture


def reset_dom_capture() -> None:
    """Reset the task-local DOM capture."""
    _dom_capture_var.set(DomCapture())


async def capture_page_state(
    page,  # Playwright page object
    extraction_capture_id: int,
    take_screenshot: bool = True
) -> DomCapture:
    """
    Capture complete page state from a Playwright page.

    Args:
    page: Playwright page object
    extraction_capture_id: ID of the extraction capture this belongs to
    take_screenshot: Whether to capture screenshot

    Returns:
    DomCapture with full page state
    """
    capture = DomCapture()
    capture.extraction_capture_id = extraction_capture_id

    try:
        # Get HTML
        html = await page.content()

        # Get page info
        title = await page.title()
        viewport = page.viewport_size or {"width": 1920, "height": 1080}

        # Start capture
        capture.start_capture(
            html=html,
            page_title=title,
            viewport_width=viewport.get("width", 1920),
            viewport_height=viewport.get("height", 1080)
        )

        # Get scroll position
        scroll_pos = await page.evaluate("() => ({ x: window.scrollX, y: window.scrollY })")
        capture.scroll_position = scroll_pos

        # Take screenshot
        if take_screenshot:
            try:
                screenshot_bytes = await page.screenshot(full_page=True, type="png")
                capture.set_screenshot(screenshot_bytes)

                # Create thumbnail (smaller viewport screenshot)
                thumb_bytes = await page.screenshot(full_page=False, type="png")
                capture.set_screenshot(thumb_bytes, is_thumbnail=True)
            except Exception as e:
                logger.warning(f"Failed to capture screenshot: {e}")

        logger.info(
            f"Captured page state: {capture.original_size} bytes HTML, "
            f"title='{title}', viewport={viewport}"
        )

    except Exception as e:
        logger.error(f"Failed to capture page state: {e}")

    return capture


async def capture_html_state(
    html: str,
    extraction_capture_id: int,
    page_title: Optional[str] = None,
    screenshot_base64: Optional[str] = None,
    source_url: Optional[str] = None,
    cookies: Optional[List[Dict[str, Any]]] = None,
    user_agent: Optional[str] = None,
) -> DomCapture:
    """
    Capture DOM state from HTML string.

    Runs the synchronous CSS inlining (which makes blocking HTTP calls)
    in a thread via asyncio.to_thread() so the event loop is not blocked.

    Args:
    html: Full HTML document
    extraction_capture_id: ID of the extraction capture
    page_title: Optional page title
    screenshot_base64: Optional pre-captured screenshot
    source_url: Original page URL for resolving relative CSS paths
    cookies: Optional FlareSolverr cookies for Cloudflare bypass during CSS fetch
    user_agent: Optional User-Agent string from the scraping session

    Returns:
    DomCapture with HTML state
    """
    import asyncio

    capture = DomCapture()
    capture.extraction_capture_id = extraction_capture_id

    # Run the synchronous start_capture (which calls inline_external_css with
    # blocking HTTP requests) in a worker thread to avoid blocking the event loop.
    await asyncio.to_thread(
        capture.start_capture,
        html=html,
        page_title=page_title,
        source_url=source_url,
        cookies=cookies,
        user_agent=user_agent,
    )

    if screenshot_base64:
        capture.screenshot_base64 = screenshot_base64

    return capture
