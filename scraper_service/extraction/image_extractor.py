"""
Listing Image Extractor - Extract ONLY boat listing images from HTML

This module extracts images that belong to the ACTUAL BOAT LISTING being scraped,
NOT random page elements like:
- Logos, icons, navigation images
- Advertisements
- Broker/dealer photos
- "Related listings" or "Similar boats" thumbnails
- Social media icons
- Background decorations

The extractor:
1. Finds the listing image gallery/container on the page
2. Extracts images ONLY from that container
3. Validates each image is actually a listing photo
4. Returns properly formatted data for the backend

The JSON-LD / OpenGraph and the LLM-first strategy implementations have
been split out into the ``extraction.image_extractor_parts`` sub-package
and composed back onto the main class via mixins. The public API
(``ListingImageExtractor``, ``ImageExtractionResult``, ``ListingImage``,
``extract_listing_images``, ``extract_listing_images_with_validation``)
is unchanged.
"""

import html as html_module
import re
import logging
from typing import Dict, List, Optional
from urllib.parse import urljoin, urlparse, urlunparse
from bs4 import BeautifulSoup, Tag
from dataclasses import dataclass, field

from extraction.image_url_optimizer import optimize_image_url
from extraction.image_extractor_parts import StructuredDataMixin, LLMStrategyMixin

logger = logging.getLogger(__name__)


@dataclass
class ListingImage:
    """Represents an extracted listing image"""
    url: str
    is_primary: bool = False
    display_order: int = 0
    alt_text: str = ""
    source_type: str = "gallery"  # gallery, hero, og:image, json-ld


@dataclass
class ImageExtractionResult:
    """Result of listing image extraction"""
    main_image: Optional[str] = None
    images: List[str] = field(default_factory=list)
    image_count: int = 0
    gallery_found: bool = False
    extraction_method: str = "none"
    error: Optional[str] = None
    extraction_attempted: bool = False
    strategies_tried: List[str] = field(default_factory=list)

    def to_dict(self) -> Dict:
        return {
            'main_image': self.main_image,
            'main_image_url': self.main_image,
            'images': self.images,
            'image_count': len(self.images),
            'gallery_found': self.gallery_found,
            'extraction_method': self.extraction_method,
            'error': self.error,
            'extraction_attempted': self.extraction_attempted,
            'strategies_tried': self.strategies_tried,
        }


class ListingImageExtractor(StructuredDataMixin, LLMStrategyMixin):
    """
    Extracts ONLY listing-specific boat images from HTML.

    This is designed for boat marketplace sites like:
    - sailboatlistings.com
    - yachtworld.com
    - boattrader.com
    - boats.com
    """

    # Selectors to find the listing image gallery (priority order)
    # Consolidated to structural/generic patterns (removed domain-specific CSS classes)
    GALLERY_SELECTORS = [
        # Generic gallery patterns (structural)
        '.gallery', '#gallery', '[class*="gallery"]', '[id*="gallery"]',
        '.carousel', '.slider', '.slideshow',
        '.photos', '.images', '.pictures',
        '[class*="photo"]', '[class*="image"]',

        # Data attribute galleries
        '[data-gallery]', '[data-fancybox]', '[data-lightbox]',

        # Structural container patterns
        '[role="img"]', '.image-container',

        # Detail page containers (broader fallback)
        '.listing-detail', '.listing-content',

        # Main content (last resort)
        'main article', 'article', '.main-content', '#main-content',
    ]

    # Selectors for sections to EXCLUDE (related listings, ads, etc.)
    EXCLUDE_CONTAINER_SELECTORS = [
        '.related', '.similar', '.recommended', '.featured',
        '[class*="related"]', '[class*="similar"]', '[class*="recommended"]',
        '.sidebar', 'aside', '.advertisement', '.ad-container',
        '.dealer-inventory', '.broker-listings', '.other-boats',
        'footer', 'header', 'nav', '.navigation',
        '.social', '.share', '.comments', '.reviews',
    ]

    # URL patterns that indicate NON-listing images
    EXCLUDE_URL_PATTERNS = [
        r'/logo', r'/icon', r'/badge', r'/button',
        r'/social/', r'/share/', r'/facebook', r'/twitter', r'/instagram',
        r'/ad/', r'/ads/', r'/banner/', r'/sponsor',
        r'/avatar/', r'/profile/', r'/user/',
        r'/placeholder', r'/default', r'/no-image',
        r'pixel', r'tracking', r'beacon', r'spacer', r'blank',
        r'[/\-_]1x1[/\-_.]', r'transparent\.',
        r'/assets/icons/', r'/images/icons/', r'/img/ui/',
    ]

    # URL patterns that indicate LISTING images (positive signals)
    LISTING_URL_PATTERNS = [
        r'/photos/', r'/images/', r'/pics/', r'/pictures/',
        r'/boats?/', r'/vessels?/', r'/yachts?/', r'/sailboats?/',
        r'/listings?/', r'/inventory/',
        r'/gallery/', r'/media/',
        r'\d{4,}',  # Listing IDs are usually numeric
    ]

    # Minimum dimensions for listing photos (filter out thumbnails/icons)
    MIN_WIDTH = 200
    MIN_HEIGHT = 150

    # Maximum images to extract per listing
    MAX_IMAGES = 30

    def __init__(self):
        self._exclude_patterns = [re.compile(p, re.IGNORECASE) for p in self.EXCLUDE_URL_PATTERNS]
        self._listing_patterns = [re.compile(p, re.IGNORECASE) for p in self.LISTING_URL_PATTERNS]

    def extract_listing_images(self, html: str, page_url: str) -> ImageExtractionResult:
        """
        Extract listing images from HTML.

        Args:
        html: Raw HTML content of the listing page
        page_url: URL of the listing page

        Returns:
        ImageExtractionResult with main_image and images list
        """
        result = ImageExtractionResult()
        result.extraction_attempted = True

        try:
            soup = BeautifulSoup(html, 'html.parser')

            # Remove excluded sections first
            self._remove_excluded_sections(soup)

            # Strategy 1: Find dedicated gallery container
            result.strategies_tried.append("gallery_container")
            gallery = self._find_gallery_container(soup)
            if gallery:
                images = self._extract_from_container(gallery, page_url)
                if images:
                    result.gallery_found = True
                    result.extraction_method = "gallery_container"
                    result.images = images
                    result.main_image = images[0] if images else None
                    logger.info(f"Found gallery with {len(images)} images")

            # Strategy 2: Extract from JSON-LD structured data
            if not result.images:
                result.strategies_tried.append("json_ld")
                jsonld_images = self._extract_from_jsonld(soup, page_url)
                if jsonld_images:
                    result.extraction_method = "json_ld"
                    result.images = jsonld_images
                    result.main_image = jsonld_images[0] if jsonld_images else None
                    logger.info(f"Found {len(jsonld_images)} images from JSON-LD")

            # Strategy 3: Extract from OpenGraph/meta tags
            if not result.main_image:
                result.strategies_tried.append("og_image")
                og_image = self._extract_og_image(soup, page_url)
                if og_image:
                    if not result.images:
                        result.images = [og_image]
                    result.main_image = og_image
                    result.extraction_method = result.extraction_method or "og_image"
                    logger.info(f"Found OG image: {og_image[:50]}...")

            # Strategy 4: Find images in main content area with strict filtering
            if not result.images:
                result.strategies_tried.append("main_content")
                main_content = soup.select_one('main, article, .content, .listing, .boat-detail')
                if main_content:
                    images = self._extract_from_container(main_content, page_url, strict=True)
                    if images:
                        result.extraction_method = "main_content"
                        result.images = images
                        result.main_image = images[0] if images else None
                        logger.info(f"Found {len(images)} images from main content")

            # Ensure main_image is in images list
            if result.main_image and result.main_image not in result.images:
                result.images.insert(0, result.main_image)

            # Deduplicate while preserving order
            result.images = self._deduplicate_preserve_order(result.images)

            # Limit to max images
            result.images = result.images[:self.MAX_IMAGES]
            result.image_count = len(result.images)

            if result.images:
                logger.info(f"Extracted {len(result.images)} listing images from {page_url}")
            else:
                logger.warning(f"No listing images found on {page_url}")

        except Exception as e:
            logger.error(f"Image extraction failed for {page_url}: {e}")
            result.error = str(e)

        return result

    def _remove_excluded_sections(self, soup: BeautifulSoup):
        """Remove sections that shouldn't be searched for listing images"""
        for selector in self.EXCLUDE_CONTAINER_SELECTORS:
            try:
                for elem in soup.select(selector):
                    elem.decompose()
            except Exception as e:  # Intentional: invalid CSS selector should not abort extraction
                logger.debug(f"Skipping invalid exclude selector '{selector}': {e}")

    def _find_gallery_container(self, soup: BeautifulSoup) -> Optional[Tag]:
        """Find the listing image gallery container"""
        for selector in self.GALLERY_SELECTORS:
            try:
                containers = soup.select(selector)
                for container in containers:
                    # Check container has actual images
                    img_count = len(container.find_all('img'))
                    # Also check for background images and data attributes
                    bg_count = len(container.find_all(style=re.compile(r'background.*url', re.I)))
                    data_count = len(container.find_all(attrs={'data-src': True}))

                    total = img_count + bg_count + data_count
                    if total >= 1:  # At least 1 image
                        logger.debug(f"Found gallery container: {selector} with {total} potential images")
                        return container
            except Exception as e:
                logger.debug(f"Selector {selector} failed: {e}")
                continue
        return None

    def _extract_from_container(self, container: Tag, page_url: str, strict: bool = False) -> List[str]:
        """Extract image URLs from a container element"""
        images = []
        seen = set()

        # 1. Standard img tags
        for img in container.find_all('img'):
            url = self._get_image_url(img, page_url)
            if url and url not in seen and self._is_valid_listing_image(url, img, strict):
                seen.add(url)
                images.append(url)

        # 2. Elements with data-src (lazy loading)
        for elem in container.find_all(attrs={'data-src': True}):
            if elem.name == 'img':
                continue  # Already processed
            url = self._resolve_url(elem.get('data-src'), page_url)
            if url and url not in seen and self._is_valid_listing_image(url, elem, strict):
                seen.add(url)
                images.append(url)

        # 3. Background images in style attributes
        for elem in container.find_all(style=re.compile(r'background', re.I)):
            style = elem.get('style', '')
            match = re.search(r'url\(["\']?([^"\')\s]+)["\']?\)', style)
            if match:
                url = self._resolve_url(match.group(1), page_url)
                if url and url not in seen and self._is_valid_listing_image(url, elem, strict):
                    seen.add(url)
                    images.append(url)

        # 4. Links to full-size images (common in galleries)
        for a in container.find_all('a', href=True):
            href = a.get('href', '')
            if self._looks_like_image_url(href):
                url = self._resolve_url(href, page_url)
                if url and url not in seen and self._is_valid_listing_image(url, a, strict):
                    seen.add(url)
                    images.append(url)

        # 5. Data attributes used by galleries
        data_attrs = ['data-image', 'data-full', 'data-large', 'data-zoom',
                      'data-gallery-src', 'data-lightbox-src', 'data-fancybox-src']
        for attr in data_attrs:
            for elem in container.find_all(attrs={attr: True}):
                url = self._resolve_url(elem.get(attr), page_url)
                if url and url not in seen and self._is_valid_listing_image(url, elem, strict):
                    seen.add(url)
                    images.append(url)

        return images

    def _get_image_url(self, img: Tag, page_url: str) -> Optional[str]:
        """Get the best URL from an img tag"""
        # Priority: srcset (highest res) > data-src > src

        # Try srcset first for highest resolution
        srcset = img.get('srcset') or img.get('data-srcset')
        if srcset:
            best_url = self._get_best_from_srcset(srcset)
            if best_url:
                return self._resolve_url(best_url, page_url)

        # Try data-src (lazy loading)
        for attr in ['data-src', 'data-lazy-src', 'data-original', 'data-full-src', 'data-hi-res']:
            url = img.get(attr)
            if url and not url.startswith('data:'):
                return self._resolve_url(url, page_url)

        # Fall back to src
        src = img.get('src')
        if src and not src.startswith('data:'):
            return self._resolve_url(src, page_url)

        return None

    def _get_best_from_srcset(self, srcset: str) -> Optional[str]:
        """Get highest resolution URL from srcset"""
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

            if width > best_width:
                best_width = width
                best_url = url
            elif not best_url:
                best_url = url

        return best_url

    def _is_valid_listing_image(self, url: str, element: Tag = None, strict: bool = False) -> bool:
        """Check if URL is a valid listing image (not icon, logo, ad, etc.)"""
        if not url:
            return False

        url_lower = url.lower()

        # Check exclusion patterns
        for pattern in self._exclude_patterns:
            if pattern.search(url_lower):
                logger.debug(f"Excluded by pattern: {url[:60]}")
                return False

        # Must look like an image URL
        if not self._looks_like_image_url(url):
            return False

        # In strict mode, require positive signals
        if strict:
            has_listing_signal = any(p.search(url_lower) for p in self._listing_patterns)
            if not has_listing_signal:
                # Check element context
                if element:
                    context = self._get_element_context(element)
                    if not any(word in context for word in ['boat', 'photo', 'gallery', 'image', 'listing']):
                        logger.debug(f"No listing signal (strict): {url[:60]}")
                        return False

        # Check dimensions if available
        if element and element.name == 'img':
            width = self._parse_int(element.get('width'))
            height = self._parse_int(element.get('height'))

            if width and width < self.MIN_WIDTH:
                logger.debug(f"Too small (width {width}): {url[:60]}")
                return False
            if height and height < self.MIN_HEIGHT:
                logger.debug(f"Too small (height {height}): {url[:60]}")
                return False

        return True

    def _looks_like_image_url(self, url: str) -> bool:
        """Check if URL appears to be an image"""
        if not url:
            return False

        url_lower = url.lower()
        parsed = urlparse(url_lower)
        path = parsed.path

        # Check extension
        image_exts = {'.jpg', '.jpeg', '.png', '.webp', '.gif', '.avif'}
        if any(path.endswith(ext) for ext in image_exts):
            return True

        # General CDN provider substrings for "does this look like an image URL?"
        # detection. Intentionally different from _BOAT_CDNS in
        # extraction.template_preprocessor.images, which lists boat marketplace
        # hostnames used for image sort-priority.
        image_cdns = ['cloudinary', 'imgix', 'cloudfront', 'imagekit', 'fastly', 'akamai']
        if any(cdn in url_lower for cdn in image_cdns):
            return True

        # Check query params for image indicators
        if '?' in url:
            if any(param in url_lower for param in ['format=', 'type=image', 'img=', 'image=']):
                return True

        return False

    def _get_element_context(self, element: Tag) -> str:
        """Get context string from element and parents"""
        context_parts = []

        # Element's own attributes
        context_parts.append(element.get('class', []))
        context_parts.append(element.get('id', ''))
        context_parts.append(element.get('alt', ''))

        # Parent attributes
        for parent in element.parents:
            if parent.name in ['html', 'body', '[document]']:
                break
            context_parts.append(parent.get('class', []))
            context_parts.append(parent.get('id', ''))

        # Flatten and join
        flat = []
        for part in context_parts:
            if isinstance(part, list):
                flat.extend(part)
            elif part:
                flat.append(part)

        return ' '.join(str(p).lower() for p in flat)

    def _resolve_url(self, url: str, base_url: str) -> Optional[str]:
        """Resolve relative URL to absolute"""
        if not url:
            return None

        url = url.strip()
        # Decode HTML entities (e.g. &amp; -> &) that may be in scraped src attributes
        url = html_module.unescape(url)

        if url.startswith('data:') or url.startswith('javascript:'):
            return None

        if url in ['#', '', 'about:blank']:
            return None

        try:
            if url.startswith('//'):
                parsed_base = urlparse(base_url)
                url = f"{parsed_base.scheme}:{url}"

            resolved = urljoin(base_url, url)

            parsed = urlparse(resolved)
            if parsed.scheme not in ('http', 'https'):
                return None

            # Clean URL (remove fragment)
            clean = urlunparse((parsed.scheme, parsed.netloc, parsed.path,
                               parsed.params, parsed.query, ''))
            # Optimize CDN URLs for full resolution (strip ?w=175 etc.)
            return optimize_image_url(clean)

        except (ValueError, AttributeError) as e:
            logger.debug(f"Failed to resolve image URL '{url}': {e}")
            return None

    def _deduplicate_preserve_order(self, urls: List[str]) -> List[str]:
        """Remove duplicates while preserving order"""
        seen = set()
        result = []
        for url in urls:
            # Normalize for comparison
            normalized = url.lower().rstrip('/')
            if normalized not in seen:
                seen.add(normalized)
                result.append(url)
        return result

    def _parse_int(self, value) -> Optional[int]:
        """Parse integer from string or return None"""
        if not value:
            return None
        try:
            return int(str(value).replace('px', '').strip())
        except (ValueError, TypeError):
            return None


# Singleton instance for easy import
_extractor = ListingImageExtractor()


def extract_listing_images(html: str, page_url: str) -> Dict:
    """
    Extract listing images from HTML.

    This is the main function to call from other modules.

    Args:
    html: Raw HTML content
    page_url: URL of the page

    Returns:
    Dict with 'main_image', 'images', and metadata
    """
    result = _extractor.extract_listing_images(html, page_url)
    return result.to_dict()


async def extract_listing_images_with_validation(
    html: str,
    page_url: str,
    validate: bool = True
) -> Dict:
    """
    Extract listing images from HTML with optional URL validation.

    This async version validates image URLs are accessible before returning.
    Use this when you want to filter out broken image URLs.

    Args:
    html: Raw HTML content
    page_url: URL of the page
    validate: Whether to validate URLs (default True)

    Returns:
    Dict with 'main_image', 'images', and metadata
    """
    # First, extract images synchronously
    result = _extractor.extract_listing_images(html, page_url)

    # If validation is requested and we have images, validate them
    if validate and result.images:
        try:
            from services.image_url_validator import get_image_url_validator

            validator = get_image_url_validator()
            if validator.enabled:
                # Validate all extracted URLs
                validation_results = await validator.validate_batch(result.images)

                # Filter to only valid URLs
                valid_urls = [r.url for r in validation_results if r.is_valid]

                if valid_urls:
                    original_count = len(result.images)
                    result.images = valid_urls
                    result.main_image = valid_urls[0] if valid_urls else None
                    result.image_count = len(valid_urls)

                    if original_count != len(valid_urls):
                        logger.info(
                            f"Image validation: {len(valid_urls)}/{original_count} URLs valid"
                        )
                else:
                    logger.warning(f"All {len(result.images)} image URLs failed validation")
                    result.images = []
                    result.main_image = None
                    result.image_count = 0

        except ImportError:
            logger.debug("Image URL validator not available, skipping validation")
        except Exception as e:
            logger.warning(f"Image URL validation failed: {e}")
    # Continue with unvalidated URLs on error

    return result.to_dict()
