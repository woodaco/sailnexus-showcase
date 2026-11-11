"""
Image URL Optimizer - Upgrade CDN image URLs to full resolution

Many boat marketplace CDNs serve resized/thumbnail images via URL parameters.
This module detects those patterns and upgrades URLs to request the highest
available resolution, so we store full-quality images locally.

Supported CDNs:
- images.boattrader.com (?w=175 → ?w=1600)
- images.boatsgroup.com / yachtworld.com (?w=200 → ?w=1600)
- Generic ?w=, ?width=, ?h=, ?height=, ?resize= patterns
"""

import logging
import re
from urllib.parse import urlparse, parse_qs, urlencode, urlunparse

logger = logging.getLogger(__name__)

# Target width for full-resolution images (most boat listing photos are <= 1600px)
FULL_RES_WIDTH = 1600

# Width threshold below which a generic URL is considered a thumbnail
# and worth rewriting to FULL_RES_WIDTH.
SMALL_RESIZE_WIDTH_THRESHOLD = 800

# Explicit size-param values that indicate a thumbnail/small variant.
THUMBNAIL_SIZE_VALUES = frozenset({'thumb', 'thumbnail', 'small', 'xs', 'icon'})

# CDN hosts that use query-param-based resizing
RESIZE_PARAM_HOSTS = {
    'images.boattrader.com',
    'images.boatsgroup.com',
    'img.boatsgroup.com',
    'images.yachtworld.com',
    'img.yachtworld.com',
    'images.boats.com',
}

# Query parameter names that control image width (to be upgraded)
WIDTH_PARAMS = {'w', 'width', 'maxwidth', 'max-width'}

# Query parameter names that control image height (to be removed for aspect ratio)
HEIGHT_PARAMS = {'h', 'height', 'maxheight', 'max-height'}

# Query parameter names that force thumbnail/small sizes (to be removed)
SIZE_PARAMS = {'size', 'resize', 'thumb', 'thumbnail'}

# Filename suffixes indicating thumbnail versions (try to get larger versions)
THUMBNAIL_SUFFIXES = re.compile(
    r'(_thumb|_tn|_SMALL|_small|_xs|_icon)\.(jpg|jpeg|png|webp|gif|avif)$',
    re.IGNORECASE
)


def optimize_image_url(url: str) -> str:
    """
    Optimize an image URL to request the highest available resolution.

    This rewrites CDN resize parameters to request full-resolution images
    instead of thumbnails/small versions.

    Args:
    url: Original image URL (may have thumbnail resize params)

    Returns:
    Optimized URL requesting full resolution
    """
    if not url:
        return url

    try:
        parsed = urlparse(url)
        host = parsed.hostname or ''
        host_lower = host.lower()

        # Strategy 1: Known boat CDN hosts - upgrade width params
        if host_lower in RESIZE_PARAM_HOSTS:
            return _optimize_cdn_url(parsed)

        # Strategy 2: Generic resize parameter detection
        if parsed.query:
            params = parse_qs(parsed.query, keep_blank_values=True)

            # Check for common width/resize params with small values
            has_small_resize = False
            for key in params:
                if key.lower() in WIDTH_PARAMS:
                    try:
                        val = int(params[key][0])
                        if val < SMALL_RESIZE_WIDTH_THRESHOLD:
                            has_small_resize = True
                            break
                    except (ValueError, IndexError):
                        pass

            if has_small_resize:
                return _optimize_generic_url(parsed, params)

        return url

    except Exception as e:
        logger.debug(f"URL optimization failed for {url[:80]}: {e}")
        return url


def _rebuild_url(parsed, params: dict) -> str:
    """Rebuild a URL from a parsed result and a (possibly multi-value) params dict."""
    flat_params = {k: (v[0] if len(v) == 1 else v) for k, v in params.items()}
    new_query = urlencode(flat_params, doseq=True)
    return urlunparse((
        parsed.scheme, parsed.netloc, parsed.path,
        parsed.params, new_query, parsed.fragment
    ))


def _upgrade_width_params(params: dict) -> bool:
    """Upgrade any width-controlling params to FULL_RES_WIDTH. Returns True if changed."""
    modified = False
    for key in list(params.keys()):
        if key.lower() in WIDTH_PARAMS:
            try:
                current_width = int(params[key][0])
                if current_width < FULL_RES_WIDTH:
                    params[key] = [str(FULL_RES_WIDTH)]
                    modified = True
                    logger.debug(
                        f"URL upgraded: {key}={current_width} -> {key}={FULL_RES_WIDTH}"
                    )
            except (ValueError, IndexError):
                pass
    return modified


def _strip_height_params(params: dict) -> bool:
    """Remove height-controlling params to preserve aspect ratio. Returns True if changed."""
    modified = False
    for key in list(params.keys()):
        if key.lower() in HEIGHT_PARAMS:
            del params[key]
            modified = True
    return modified


def _optimize_cdn_url(parsed) -> str:
    """Optimize a known boat CDN URL by upgrading width params."""
    params = parse_qs(parsed.query, keep_blank_values=True)
    modified = _upgrade_width_params(params)
    modified = _strip_height_params(params) or modified

    # Remove explicit size params that force thumbnails
    for key in list(params.keys()):
        if key.lower() in SIZE_PARAMS:
            val = params[key][0].lower() if params[key] else ''
            if val in THUMBNAIL_SIZE_VALUES:
                del params[key]
                modified = True

    if modified:
        return _rebuild_url(parsed, params)
    return parsed.geturl()


def _optimize_generic_url(parsed, params: dict) -> str:
    """Optimize a generic URL with detected resize parameters."""
    modified = _upgrade_width_params(params)
    modified = _strip_height_params(params) or modified

    if modified:
        return _rebuild_url(parsed, params)
    return parsed.geturl()


def optimize_image_urls(urls: list) -> list:
    """
    Optimize a list of image URLs for full resolution.

    Args:
    urls: List of image URL strings

    Returns:
    List of optimized URL strings
    """
    return [optimize_image_url(url) for url in urls if url]
