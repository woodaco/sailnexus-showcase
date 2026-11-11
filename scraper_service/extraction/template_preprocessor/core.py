"""
Template-based HTML Preprocessor

Uses site templates to preprocess HTML before LLM extraction.
This dramatically reduces HTML size (typically 80-95%) by removing noise elements
and focusing on the main content area.

This module provides utility functions for use by the scraping orchestrator
and listing extractor services.
"""

import logging
from typing import Tuple, List, Optional
from urllib.parse import urlparse

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

# Import templates
from templates.site_templates import (
    SiteTemplate,
    PageType,
    get_template_for_url,
)

from .images import (
    _extract_images_from_containers,
    _extract_images_from_soup,
    _extract_images_generic,
)
from .sanitization import _sanitize_content


def preprocess_html_with_template(
    html: str,
    url: str,
    template: Optional[SiteTemplate] = None
) -> Tuple[str, List[str], float, Optional[SiteTemplate]]:
    """
    Preprocess HTML using site-specific templates.

    This function:
    1. Identifies the site from the URL
    2. Loads the appropriate template
    3. Removes noise elements (ads, navigation, cookie banners, etc.)
    4. Extracts images before cleanup
    5. Returns focused content for LLM processing

    Args:
    html: Raw HTML content
    url: Source URL
    template: Optional pre-loaded template (will auto-detect if not provided)

    Returns:
    Tuple of:
    - cleaned_html: Preprocessed HTML (much smaller)
    - image_urls: List of extracted boat image URLs
    - reduction_pct: Percentage reduction in size
    - template: The template that was used (None if no template found)
    """
    try:
        from bs4 import BeautifulSoup
    except ImportError:
        logger.warning("BeautifulSoup not available, returning full HTML")
        return html, [], 0.0, None

    original_size = len(html)
    if original_size == 0:
        return html, [], 0.0, None

    # Get template if not provided
    if template is None:
        template = get_template_for_url(url)

    if template is None:
        # No template found - apply generic noise removal only
        logger.info(f"No template found for {urlparse(url).netloc}, using generic preprocessing")
        return _generic_preprocess(html, url)

    logger.info(f"Using template '{template.name}' for preprocessing")

    soup = BeautifulSoup(html, 'lxml')

    # STEP 1: Find main content container FIRST
    content = None
    matched_selector = None
    if template.main_container:
        selectors = [s.strip() for s in template.main_container.split(',')]
        for selector in selectors:
            try:
                content = soup.select_one(selector)
                if content:
                    matched_selector = selector
                    logger.debug(f"Found main content via selector: {selector}")
                    break
            except Exception as e:
                logger.debug(f"Container selector '{selector}' failed: {e}")
                continue

    if not content:
        content = soup.body if soup.body else soup
        matched_selector = "body (fallback)"

    # Log content size before cleanup
    content_before = len(str(content))
    logger.debug(f"Main content ({matched_selector}): {content_before:,} chars before cleanup")

    # STEP 2: Remove noise elements WITHIN the content container
    removed_count = 0
    for selector in template.exclude_selectors:
        try:
            for elem in content.select(selector):
                elem.decompose()
                removed_count += 1
        except Exception as e:
            logger.debug(f"Exclude selector '{selector}' failed: {e}")
            continue

    logger.debug(f"Removed {removed_count} noise elements using template selectors")

    # STEP 3: Extract images from CLEANED content (not the full page)
    # If the template has image_container_selectors, use precise targeting.
    # Otherwise, fall back to full-soup extraction on the cleaned content.
    container_selectors = getattr(template, 'image_container_selectors', [])
    if container_selectors:
        # Search the full soup for image containers — they may be outside
        # main_container but are explicitly trusted by the template.
        image_urls = _extract_images_from_containers(soup, url, container_selectors)
        if not image_urls:
            # Fallback: try within the cleaned content
            image_urls = _extract_images_from_soup(content, url, template)
        logger.debug(
            f"Container-based image extraction: {len(image_urls)} images "
            f"from selectors {container_selectors}"
        )
    else:
        # No container selectors — extract from cleaned content (not full page)
        image_urls = _extract_images_from_soup(content, url, template)

    # STEP 4: Sanitize — library-backed Cleaner + data-URI attr scrub.
    # Strips scripts/style/link/meta/embedded/etc. and drops data:
    # URIs from img src/srcset/data-*/etc. See _sanitize_content for
    # the full rule set. Must run AFTER STEP 3 (image extraction) so
    # the separate gallery list is built from originals.
    _sanitize_content(content)

    cleaned_html = str(content)
    reduction_pct = (1 - len(cleaned_html) / original_size) * 100 if original_size > 0 else 0

    logger.info(
        f"Template preprocessing: {original_size:,} -> {len(cleaned_html):,} chars "
        f"({reduction_pct:.1f}% reduction), {len(image_urls)} images extracted"
    )

    return cleaned_html, image_urls, reduction_pct, template


def _generic_preprocess(html: str, url: str) -> Tuple[str, List[str], float, None]:
    """Apply generic preprocessing when no template is available."""
    try:
        from bs4 import BeautifulSoup
    except ImportError:
        return html, [], 0.0, None

    original_size = len(html)
    soup = BeautifulSoup(html, 'lxml')

    # Extract images first
    image_urls = _extract_images_generic(soup, url)

    # Generic noise selectors. <script>, <style>, <iframe>, <noscript> are
    # deliberately NOT listed here — the downstream `_sanitize_content`
    # pass owns those tags (removing script/style/iframe structurally
    # via Cleaner, and killing <noscript> only AFTER extracting any
    # text-bearing fallback content out of it).
    generic_noise = [
        "header", "nav", "footer",
        "[class*='cookie']", "[class*='consent']", "[class*='privacy']",
        "[class*='ad-']", "[class*='advertisement']", "[class*='sponsor']",
        "[class*='modal']", "[class*='popup']", "[class*='overlay']",
        "[class*='nav']", "[class*='menu']",
        "[class*='footer']", "[class*='header']",
        "[class*='sidebar']", "aside",
        "[class*='social']", "[class*='share']",
        "[class*='comment']",
        "[class*='related']", "[class*='recommended']",
    ]

    removed_count = 0
    for selector in generic_noise:
        try:
            for elem in soup.select(selector):
                elem.decompose()
                removed_count += 1
        except Exception as e:
            logger.debug(f"Generic noise selector '{selector}' failed: {e}")
            continue

    # Try to find main content
    content = None
    for selector in ['main', '[role="main"]', '#content', '.content', 'article', '.main']:
        try:
            content = soup.select_one(selector)
            if content:
                break
        except Exception as e:
            logger.debug(f"Main content selector '{selector}' failed: {e}")
            continue

    if not content:
        content = soup.body if soup.body else soup

    # Sanitize — see `_sanitize_content` for the full rule set.
    _sanitize_content(content)

    cleaned_html = str(content)
    reduction_pct = (1 - len(cleaned_html) / original_size) * 100 if original_size > 0 else 0

    logger.info(
        f"Generic preprocessing: {original_size:,} -> {len(cleaned_html):,} chars "
        f"({reduction_pct:.1f}% reduction), {len(image_urls)} images"
    )

    return cleaned_html, image_urls, reduction_pct, None


def get_template_for_site(url: str) -> Optional[SiteTemplate]:
    """Get the template for a URL, if available."""
    return get_template_for_url(url)


def detect_page_type(url: str, template: Optional[SiteTemplate] = None) -> PageType:
    """Detect the type of page from URL patterns."""
    if template is None:
        template = get_template_for_url(url)

    if template:
        return template.detect_page_type(url)

    # Default detection without template
    url_lower = url.lower()
    if any(p in url_lower for p in ['/search', '/boats/', '/listings/', 'page=']):
        return PageType.LISTING
    return PageType.DETAIL


def html_to_markdown(
    html: str,
    preserve_links: bool = True,
    preserve_images: bool = True
) -> str:
    """
    Convert HTML to markdown using standard configuration.

    Single source of truth for HTML-to-markdown conversion.
    Consolidates duplicate code from scraping_orchestrator.py and
    sailboatdata_llm_extractor.py.

    Args:
    html: Raw HTML content to convert
    preserve_links: If True, keep hyperlinks in output (default True)
    preserve_images: If True, keep image references in output (default True)

    Returns:
    Markdown string representation of the HTML content
    """
    try:
        import html2text
        h2t = html2text.HTML2Text()
        h2t.ignore_links = not preserve_links
        h2t.ignore_images = not preserve_images
        h2t.ignore_emphasis = False
        h2t.body_width = 0  # No line wrapping
        return h2t.handle(html)
    except ImportError:
        logger.warning("html2text not available, returning HTML as-is")
        return html
