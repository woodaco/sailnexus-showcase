"""Image extraction helpers for the template preprocessor.

Three modes:
- container-based (templates with image_container_selectors)
- full-page filtered (templates without container selectors)
- generic (no template)
"""

import html
import logging
import re
from typing import List, Optional

from extraction.image_url_optimizer import optimize_image_url

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

# Import templates
from templates.site_templates import SiteTemplate


def _get_best_from_srcset(srcset: str) -> Optional[str]:
    """Get highest resolution URL from srcset attribute.

    Parses srcset entries like '1600w', '800w', '2x' and returns
    the URL with the largest width descriptor (or the last entry).
    """
    if not srcset:
        return None

    best_url = None
    best_width = 0

    for entry in srcset.split(','):
        parts = entry.strip().split()
        if not parts:
            continue

        url = parts[0]
        width = 0

        if len(parts) > 1:
            descriptor = parts[-1]
            if descriptor.endswith('w'):
                try:
                    width = int(descriptor[:-1])
                except ValueError:
                    pass
            elif descriptor.endswith('x'):
                try:
                    # Treat 2x as 2000w equivalent for comparison
                    width = int(float(descriptor[:-1]) * 1000)
                except ValueError:
                    pass

        if width > best_width:
            best_width = width
            best_url = url
        elif not best_url:
            best_url = url

    return best_url


# Module-level image helpers (shared by soup, container, and generic extraction)

# Skip patterns — NOTE: 'ad' removed because it false-positives on domains
# like "sailboatdata.com". Ad detection uses a word-boundary regex instead.
_IMAGE_SKIP_PATTERNS = [
    'logo', 'icon', 'banner', 'social', 'tracking',
    'pixel', 'button', 'badge', 'avatar', 'spinner', 'loading',
    'facebook', 'twitter', 'google', 'analytics', 'gravatar',
    'placeholder', 'blank', 'spacer', 'transparent', '1x1',
    'data:image', '.gif', '.svg',
]

# Word-boundary ad pattern: matches /ads/, /ad/, -ad-, _ad_ etc.
# but NOT "sailboatdata", "upload", "thread", etc.
_AD_PATTERN = re.compile(r'(?:^|[/\-_\.])ads?(?:[/\-_\.]|$)')

# Boat marketplace CDN hostnames used for image sort-priority (CDN images are
# promoted to the front of the list). Intentionally different from the general
# CDN provider substrings in extraction.image_extractor._looks_like_image_url,
# which detect whether a URL looks like an image at all.
_BOAT_CDNS = [
    'images.boattrader.com',
    'images.boatsgroup.com',
    'yachtworld.com/images',
    'sailboatlistings.com',
    'boats.com/images',
    'sailboatdata.com/wp-content',
]


def _get_image_src(img) -> Optional[str]:
    """Get the best image source URL from an <img> tag.

    Checks srcset, data-* high-res attributes, then falls back to src.
    """
    # Try srcset first for highest resolution
    srcset = img.get('data-srcset') or img.get('srcset') or ''
    if srcset:
        best_url = _get_best_from_srcset(srcset)
        if best_url and len(best_url) > 10:
            return best_url

    # Try high-res data attributes
    for attr in ['data-full-src', 'data-hi-res', 'data-large', 'data-zoom',
                 'data-src', 'data-lazy-src', 'data-original']:
        val = img.get(attr)
        if val and not val.startswith('data:') and len(val) > 10:
            return val

    # Fall back to src
    src = img.get('src', '')
    if src and not src.startswith('data:') and len(src) > 10:
        return src

    return None


def _make_absolute(url_str: str, base_url: str) -> str:
    """Make a URL absolute, decoding HTML entities first."""
    url_str = html.unescape(url_str)
    if url_str.startswith('//'):
        return 'https:' + url_str
    if url_str.startswith('/') or not url_str.startswith('http'):
        from urllib.parse import urljoin
        return urljoin(base_url, url_str)
    return url_str


# Container-based image extraction (for templates with image_container_selectors)

def _extract_images_from_containers(
    soup,
    base_url: str,
    container_selectors: List[str],
) -> List[str]:
    """Extract images ONLY from specific CSS containers.

    When a template defines image_container_selectors, this function searches
    only inside those containers for <img> tags. No skip-pattern filtering is
    applied because the containers are already precisely targeted (e.g., the
    boat photo div and sail plan div on sailboatdata.com).

    Args:
    soup: BeautifulSoup-parsed HTML (full page or content section)
    base_url: Base URL for resolving relative image paths
    container_selectors: CSS selectors that contain boat images

    Returns:
    Deduplicated list of absolute image URLs
    """
    images: List[str] = []
    seen: set = set()

    for selector in container_selectors:
        try:
            for container in soup.select(selector):
                for img in container.find_all('img'):
                    src = _get_image_src(img)
                    if not src or src in seen:
                        continue

                    src = _make_absolute(src, base_url)
                    src = optimize_image_url(src)

                    if src not in seen:
                        seen.add(src)
                        images.append(src)
        except Exception as e:
            logger.debug(f"Image container selector '{selector}' failed: {e}")
            continue

    return images


# Full-page image extraction (for templates WITHOUT image_container_selectors)

def _extract_images_from_soup(
    soup,
    base_url: str,
    template: Optional[SiteTemplate]
) -> List[str]:
    """Extract boat images using template-specific patterns.

    Scans all <img> tags, filtering out junk (ads, logos, tracking pixels).
    Use _extract_images_from_containers() instead when the template provides
    image_container_selectors for precision targeting.
    """
    images = []
    seen = set()

    # Find all images
    for img in soup.find_all('img'):
        src = _get_image_src(img)
        if not src or src in seen:
            continue

        src_lower = src.lower()

        # Skip non-boat images
        if any(p in src_lower for p in _IMAGE_SKIP_PATTERNS):
            continue
        # Word-boundary ad check (replaces the old 'ad' substring check)
        if _AD_PATTERN.search(src_lower):
            continue

        # Skip tiny images
        try:
            width = img.get('width', '')
            height = img.get('height', '')
            if width and int(str(width).replace('px', '')) < 50:
                continue
            if height and int(str(height).replace('px', '')) < 50:
                continue
        except (ValueError, TypeError):
            pass

        src = _make_absolute(src, base_url)

        # Optimize CDN URLs for full resolution (strip ?w=175 etc.)
        src = optimize_image_url(src)

        # Prioritize boat CDN images
        is_boat_cdn = any(cdn in src.lower() for cdn in _BOAT_CDNS)

        if is_boat_cdn or len(images) < 30:
            seen.add(src)
            if is_boat_cdn:
                images.insert(0, src)
            else:
                images.append(src)

        if len(images) >= 50:
            break

    return images[:50]


def _extract_images_generic(soup, base_url: str) -> List[str]:
    """Extract images without template guidance."""
    return _extract_images_from_soup(soup, base_url, None)
