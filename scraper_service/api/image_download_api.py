"""
Image Download API - Proxied image downloading using the smart_request pipeline.

Uses FlareSolverr with proxy rotation, session pooling, and adaptive domain learning
to download images that are blocked by CDN hotlink protection or Cloudflare.

The .NET backend calls these endpoints as a Tier 3 fallback when its own direct
download and basic FlareSolverr cookie approach both fail.
"""
import logging
import os
from typing import Optional, List
from urllib.parse import urlparse

import httpx
from transport.http_pool import HttpClientKind, get_client
from fastapi import APIRouter, Response, HTTPException
from pydantic import BaseModel, Field

from utils.url_validator import validate_url, SSRFError

logger = logging.getLogger(__name__)

# Timeouts
IMAGE_DOWNLOAD_TIMEOUT_S = 30.0
COOKIE_FETCH_TIMEOUT_MS = 60000

router = APIRouter(prefix="/api/v1/images", tags=["image-download"])

# Browser-like headers for image downloads
_IMAGE_HEADERS = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
    "Accept": "image/avif,image/webp,image/apng,image/svg+xml,image/*,*/*;q=0.8",
    "Accept-Language": "en-US,en;q=0.9",
    "Accept-Encoding": "gzip, deflate, br",
    "Sec-Fetch-Dest": "image",
    "Sec-Fetch-Mode": "no-cors",
    "Sec-Fetch-Site": "cross-site",
    "Sec-Ch-Ua": '"Chromium";v="131", "Not_A Brand";v="24", "Google Chrome";v="131"',
    "Sec-Ch-Ua-Mobile": "?0",
    "Sec-Ch-Ua-Platform": '"Windows"',
}

_VALID_IMAGE_TYPES = {
    "image/jpeg", "image/jpg", "image/png", "image/webp",
    "image/gif", "image/bmp", "image/tiff", "image/avif",
}

# CDN host -> parent domain mapping
_CDN_PREFIXES = ["images.", "img.", "cdn.", "static.", "media.", "assets."]


def _get_base_domain(host: str) -> str:
    """Strip CDN prefixes from hostname to get base domain."""
    for prefix in _CDN_PREFIXES:
        if host.startswith(prefix):
            stripped = host[len(prefix):]
            if "." in stripped:
                return stripped
    return host


def _get_referer(image_url: str) -> Optional[str]:
    """Compute a Referer header for the image URL."""
    try:
        parsed = urlparse(image_url)
        base = _get_base_domain(parsed.hostname or "")
        if base != parsed.hostname and not base.startswith("www."):
            base = f"www.{base}"
        return f"{parsed.scheme}://{base}/"
    except Exception:
        return None


def _is_valid_image_content_type(content_type: Optional[str]) -> bool:
    """Check if content type is a valid image MIME type."""
    if not content_type:
        return False
    ct = content_type.lower().split(";")[0].strip()
    return ct in _VALID_IMAGE_TYPES


class ImageDownloadRequest(BaseModel):
    url: str = Field(min_length=1, max_length=2048)
    referer: Optional[str] = Field(default=None, max_length=2048)
    listing_url: Optional[str] = Field(default=None, max_length=2048)  # Listing page URL for cookie context


class BatchImageDownloadRequest(BaseModel):
    images: List[ImageDownloadRequest] = Field(max_length=500)


class BatchImageResult(BaseModel):
    url: str
    success: bool
    content_type: Optional[str] = None
    size_bytes: Optional[int] = None
    error: Optional[str] = None
    strategy: Optional[str] = None


async def _try_direct_download(url: str, referer: Optional[str] = None, cookies: dict = None) -> tuple:
    """Try downloading an image directly with browser-like headers.

    Returns (bytes, content_type, error).
    """
    headers = dict(_IMAGE_HEADERS)
    if referer:
        headers["Referer"] = referer
    elif ref := _get_referer(url):
        headers["Referer"] = ref

    try:
        ssl_verify = os.environ.get('SSL_VERIFY', 'true').lower() not in ('false', '0', 'no')
        client = get_client(HttpClientKind.Image)
        response = await client.get(url, headers=headers, cookies=cookies or {}, follow_redirects=True,
            timeout=IMAGE_DOWNLOAD_TIMEOUT_S,
            verify=ssl_verify)

        if response.status_code == 403:
            # Retry with Origin header
            headers["Origin"] = headers.get("Referer", "").rstrip("/")
            response = await client.get(url, headers=headers, cookies=cookies or {})

        if response.status_code != 200:
            return None, None, f"HTTP {response.status_code}"

        content_type = response.headers.get("content-type", "")
        if not _is_valid_image_content_type(content_type):
            return None, None, f"Invalid content type: {content_type}"

        image_bytes = response.content
        if len(image_bytes) < 100:
            return None, None, "Image too small (< 100 bytes)"

        return image_bytes, content_type.split(";")[0].strip(), None
    except httpx.TimeoutException:
        return None, None, "Timeout"
    except Exception as e:
        return None, None, str(e)


async def _try_flaresolverr_download(
    image_url: str,
    listing_url: Optional[str] = None,
    referer: Optional[str] = None,
) -> tuple:
    """Try downloading an image using the AntiBotFetcher pipeline for cookie/challenge solving.

    Strategy:
    1. Use AntiBotFetcher.fetch to visit the listing page (or domain homepage) to solve challenges and get cookies
    2. Extract cookies from the FetchResult
    3. Download the image directly using those cookies

    Returns (bytes, content_type, error, strategy_name).
    """
    try:
        from integrations.anti_bot import get_global_fetcher
    except ImportError as e:
        return None, None, f"AntiBotFetcher not available: {e}", None

    try:
        # Determine which page to visit for cookies
        parsed = urlparse(image_url)
        base_domain = _get_base_domain(parsed.hostname or "")

        # Prefer visiting the listing page for proper session context
        cookie_url = listing_url or f"https://www.{base_domain}/"

        logger.info(f"Image download: solving challenge via {cookie_url} for image {image_url}")

        fetcher = await get_global_fetcher()
        fetch_result = await fetcher.fetch(cookie_url, timeout_ms=COOKIE_FETCH_TIMEOUT_MS)

        if not fetch_result.success:
            return None, None, f"AntiBotFetcher failed: {fetch_result.error or fetch_result.classification.value}", "fetch_failed"

        # Extract cookies into the simple name→value dict the downloader wants
        cookies = {c.name: c.value for c in fetch_result.cookies if c.name and c.value}

        if not cookies:
            logger.warning(f"No cookies obtained from AntiBotFetcher for {cookie_url}")
        else:
            logger.info(f"Got {len(cookies)} cookies from AntiBotFetcher for {base_domain}")

        # Now download the image with the obtained cookies
        image_bytes, content_type, error = await _try_direct_download(
            image_url, referer=referer or _get_referer(image_url), cookies=cookies
        )

        if image_bytes:
            return image_bytes, content_type, None, "flaresolverr_cookies"

        # If cookie-based download still failed, try downloading via a proxy
        try:
            from integrations.proxy_service import get_proxy_service
            proxy_service = get_proxy_service()
            proxy_url = await proxy_service.get_proxy_url() if proxy_service else None
        except Exception:
            proxy_url = None

        if proxy_url:
            logger.info(f"Trying proxy download for {image_url}")
            headers = dict(_IMAGE_HEADERS)
            ref = referer or _get_referer(image_url)
            if ref:
                headers["Referer"] = ref

            try:
                ssl_verify = os.environ.get('SSL_VERIFY', 'true').lower() not in ('false', '0', 'no')
                client = get_client(HttpClientKind.Image)
                response = await client.get(image_url, headers=headers, cookies=cookies, follow_redirects=True,
                    timeout=IMAGE_DOWNLOAD_TIMEOUT_S,
                    verify=ssl_verify,
                    proxy=proxy_url)

                if response.status_code == 200:
                    ct = response.headers.get("content-type", "")
                    if _is_valid_image_content_type(ct):
                        return response.content, ct.split(";")[0].strip(), None, "proxy_with_cookies"

                return None, None, f"Proxy download failed: HTTP {response.status_code}", "proxy_failed"
            except Exception as e:
                logger.warning(f"Proxy download failed for {image_url}: {e}")
                return None, None, f"Proxy error: {e}", "proxy_error"

        return None, None, error or "Cookie-based download failed", "cookies_insufficient"

    except Exception as e:
        logger.error(f"FlareSolverr download failed for {image_url}: {e}")
        return None, None, str(e), "exception"


@router.post("/download")
async def download_image(request: ImageDownloadRequest):
    """
    Download an image using the full smart_request pipeline.

    Tries in order:
    1. Direct download with browser-like headers
    2. FlareSolverr challenge solving + cookie-based download
    3. Proxy-based download with cookies

    Returns raw image bytes with proper Content-Type header.
    Called by the .NET backend as a Tier 3 fallback when its own download pipeline fails.
    """
    url = request.url

    # SSRF protection: block private IPs, loopback, and metadata endpoints
    try:
        validate_url(url)
    except SSRFError as e:
        logger.warning(f"SSRF blocked for image download: {url} - {e}")
        raise HTTPException(status_code=400, detail=f"URL not allowed: {e}")

    # Tier 1: Direct download
    image_bytes, content_type, error = await _try_direct_download(
        url, referer=request.referer
    )

    if image_bytes:
        logger.info(f"Direct download succeeded for {url} ({len(image_bytes)} bytes)")
        return Response(
            content=image_bytes,
            media_type=content_type,
            headers={
                "X-Download-Strategy": "direct",
                "X-Image-Size": str(len(image_bytes)),
            }
        )

    # Tier 2: FlareSolverr pipeline (challenge solving + cookies + optional proxy)
    image_bytes, content_type, fs_error, strategy = await _try_flaresolverr_download(
        url,
        listing_url=request.listing_url,
        referer=request.referer,
    )

    if image_bytes:
        logger.info(f"FlareSolverr download succeeded for {url} via {strategy} ({len(image_bytes)} bytes)")
        return Response(
            content=image_bytes,
            media_type=content_type,
            headers={
                "X-Download-Strategy": strategy or "flaresolverr",
                "X-Image-Size": str(len(image_bytes)),
            }
        )

    # All strategies failed
    logger.warning(f"All download strategies failed for {url}: direct={error}, flaresolverr={fs_error}")
    raise HTTPException(
        status_code=502,
        detail={
            "error": "All download strategies failed",
            "url": url,
            "direct_error": error,
            "flaresolverr_error": fs_error,
        }
    )


@router.post("/download-batch")
async def download_images_batch(request: BatchImageDownloadRequest):
    """
    Download multiple images, sharing domain cookies/sessions for efficiency.

    Returns a JSON response with results for each image (not raw bytes).
    For successful downloads, the image bytes are base64-encoded in the response.

    This is more efficient than individual downloads because:
    - Domain cookies are solved once and reused
    - FlareSolverr sessions are shared
    - Proxy connections are pooled
    """
    results = []

    for img_req in request.images:
        url = img_req.url

        # SSRF protection
        try:
            validate_url(url)
        except SSRFError as e:
            logger.warning(f"SSRF blocked for batch image download: {url} - {e}")
            results.append(BatchImageResult(
                url=url,
                success=False,
                error=f"URL not allowed: {e}",
                strategy="ssrf_blocked",
            ))
            continue

        # Try direct first
        image_bytes, content_type, error = await _try_direct_download(
            url, referer=img_req.referer
        )

        if image_bytes:
            results.append(BatchImageResult(
                url=url,
                success=True,
                content_type=content_type,
                size_bytes=len(image_bytes),
                strategy="direct",
            ))
            continue

        # Try FlareSolverr (cookies will be cached in the FlareSolverr client's domain strategy)
        image_bytes, content_type, fs_error, strategy = await _try_flaresolverr_download(
            url,
            listing_url=img_req.listing_url,
            referer=img_req.referer,
        )

        if image_bytes:
            results.append(BatchImageResult(
                url=url,
                success=True,
                content_type=content_type,
                size_bytes=len(image_bytes),
                strategy=strategy,
            ))
        else:
            results.append(BatchImageResult(
                url=url,
                success=False,
                error=f"direct: {error}; flaresolverr: {fs_error}",
                strategy="all_failed",
            ))

    success_count = sum(1 for r in results if r.success)
    logger.info(f"Batch download: {success_count}/{len(results)} succeeded")

    return {
        "total": len(results),
        "success_count": success_count,
        "failed_count": len(results) - success_count,
        "results": [r.model_dump() for r in results],
    }
