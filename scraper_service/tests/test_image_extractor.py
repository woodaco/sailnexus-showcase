"""
Tests for the Listing Image Extractor module.

These tests verify image extraction functionality including:
- Gallery detection algorithms
- URL extraction from various HTML patterns
- Image validation (size, format, exclusion patterns)
- Duplicate image filtering
- Edge cases: no images, broken URLs, lazy-loaded images
"""

import pytest
import json
import sys
import os
from unittest.mock import MagicMock, AsyncMock

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.image_extractor import (
    ListingImage,
    ImageExtractionResult,
    ListingImageExtractor,
    extract_listing_images,
)


# Test Fixtures

@pytest.fixture
def extractor():
    """Create ListingImageExtractor instance."""
    return ListingImageExtractor()


@pytest.fixture
def base_url():
    """Provide a base URL for testing."""
    return "https://example.com/boats/listing/12345"


@pytest.fixture
def html_with_gallery():
    """HTML with a standard gallery container."""
    return '''
    <!DOCTYPE html>
    <html>
    <head>
        <title>2005 Catalina 34 For Sale</title>
    </head>
    <body>
        <div class="gallery">
            <img src="https://example.com/photos/boat1.jpg" alt="Main view" width="800" height="600" />
            <img src="https://example.com/photos/boat2.jpg" alt="Interior" width="800" height="600" />
            <img src="https://example.com/photos/boat3.jpg" alt="Cockpit" width="800" height="600" />
        </div>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_lazy_loading():
    """HTML with lazy-loaded images."""
    return '''
    <!DOCTYPE html>
    <html>
    <body>
        <div class="boat-photos">
            <img data-src="https://example.com/boats/img1.jpg" src="placeholder.gif" width="400" height="300" />
            <img data-lazy-src="https://example.com/boats/img2.jpg" src="loading.gif" width="400" height="300" />
            <img data-original="https://example.com/boats/img3.jpg" src="blur.jpg" width="400" height="300" />
        </div>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_srcset():
    """HTML with srcset attributes for responsive images."""
    return '''
    <!DOCTYPE html>
    <html>
    <body>
        <div class="photos">
            <img srcset="https://example.com/boats/small.jpg 400w, https://example.com/boats/medium.jpg 800w, https://example.com/boats/large.jpg 1200w"
                 src="https://example.com/boats/small.jpg" width="800" height="600" />
        </div>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_background_images():
    """HTML with CSS background images."""
    return '''
    <!DOCTYPE html>
    <html>
    <body>
        <div class="listing-photos">
            <div class="photo-slide" style="background-image: url('https://example.com/gallery/photo1.jpg')"></div>
            <div class="photo-slide" style="background: url(https://example.com/gallery/photo2.jpg) center center"></div>
        </div>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_excluded_sections():
    """HTML with sections that should be excluded (related listings, ads, etc.)."""
    return '''
    <!DOCTYPE html>
    <html>
    <body>
        <div class="gallery">
            <img src="https://example.com/listing/main-boat.jpg" width="800" height="600" />
        </div>
        <div class="related">
            <img src="https://example.com/related/other-boat1.jpg" />
            <img src="https://example.com/related/other-boat2.jpg" />
        </div>
        <div class="advertisement">
            <img src="https://ads.example.com/banner.jpg" />
        </div>
        <footer>
            <img src="https://example.com/logo.png" />
        </footer>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_jsonld():
    """HTML with JSON-LD structured data containing images."""
    return '''
    <!DOCTYPE html>
    <html>
    <head>
        <script type="application/ld+json">
        {
            "@context": "https://schema.org",
            "@type": "Product",
            "name": "2005 Catalina 34",
            "image": [
                "https://example.com/structured/image1.jpg",
                "https://example.com/structured/image2.jpg"
            ]
        }
        </script>
    </head>
    <body>
        <div class="content">No gallery here</div>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_og_image():
    """HTML with OpenGraph meta tags."""
    return '''
    <!DOCTYPE html>
    <html>
    <head>
        <meta property="og:image" content="https://example.com/og/main-image.jpg" />
        <meta name="twitter:image" content="https://example.com/twitter/card-image.jpg" />
    </head>
    <body>
        <div class="content">Minimal content</div>
    </body>
    </html>
    '''


@pytest.fixture
def html_no_images():
    """HTML with no images at all."""
    return '''
    <!DOCTYPE html>
    <html>
    <body>
        <div class="content">
            <h1>Boat Listing</h1>
            <p>This listing has no images.</p>
        </div>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_small_images():
    """HTML with images that are too small (icons, buttons)."""
    return '''
    <!DOCTYPE html>
    <html>
    <body>
        <div class="gallery">
            <img src="https://example.com/icons/heart.png" width="24" height="24" />
            <img src="https://example.com/icons/share.png" width="32" height="32" />
            <img src="https://example.com/buttons/buy-now.gif" width="100" height="30" />
        </div>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_data_attributes():
    """HTML with various data attributes for gallery images."""
    return '''
    <!DOCTYPE html>
    <html>
    <body>
        <div class="photo-gallery">
            <a href="https://example.com/full/image1.jpg" data-fancybox="gallery">
                <img src="https://example.com/thumbs/image1-thumb.jpg" width="200" height="150" />
            </a>
            <div data-image="https://example.com/gallery/image2.jpg"></div>
            <div data-large="https://example.com/hires/image3.jpg"></div>
        </div>
    </body>
    </html>
    '''


# Tests for ListingImage Dataclass

class TestListingImage:
    """Tests for ListingImage dataclass."""

    def test_listing_image_creation(self):
        """Test creating a ListingImage with default values."""
        img = ListingImage(url="https://example.com/boat.jpg")

        assert img.url == "https://example.com/boat.jpg"
        assert img.is_primary is False
        assert img.display_order == 0
        assert img.alt_text == ""
        assert img.source_type == "gallery"

    def test_listing_image_with_all_attributes(self):
        """Test creating a ListingImage with all attributes."""
        img = ListingImage(
            url="https://example.com/main-boat.jpg",
            is_primary=True,
            display_order=1,
            alt_text="Main view of sailboat",
            source_type="hero"
        )

        assert img.url == "https://example.com/main-boat.jpg"
        assert img.is_primary is True
        assert img.display_order == 1
        assert img.alt_text == "Main view of sailboat"
        assert img.source_type == "hero"


# Tests for ImageExtractionResult Dataclass

class TestImageExtractionResult:
    """Tests for ImageExtractionResult dataclass."""

    def test_default_result(self):
        """Test default ImageExtractionResult values."""
        result = ImageExtractionResult()

        assert result.main_image is None
        assert result.images == []
        assert result.image_count == 0
        assert result.gallery_found is False
        assert result.extraction_method == "none"

    def test_result_with_images(self):
        """Test ImageExtractionResult with images."""
        result = ImageExtractionResult(
            main_image="https://example.com/main.jpg",
            images=["https://example.com/main.jpg", "https://example.com/second.jpg"],
            image_count=2,
            gallery_found=True,
            extraction_method="gallery_container"
        )

        assert result.main_image == "https://example.com/main.jpg"
        assert len(result.images) == 2
        assert result.gallery_found is True

    def test_to_dict_method(self):
        """Test ImageExtractionResult.to_dict() method."""
        result = ImageExtractionResult(
            main_image="https://example.com/main.jpg",
            images=["https://example.com/main.jpg", "https://example.com/second.jpg"],
            gallery_found=True,
            extraction_method="gallery_container"
        )

        d = result.to_dict()

        assert d['main_image'] == "https://example.com/main.jpg"
        assert d['main_image_url'] == "https://example.com/main.jpg"
        assert d['images'] == ["https://example.com/main.jpg", "https://example.com/second.jpg"]
        assert d['image_count'] == 2
        assert d['gallery_found'] is True
        assert d['extraction_method'] == "gallery_container"


# Tests for Gallery Detection

class TestGalleryDetection:
    """Tests for gallery container detection."""

    def test_find_gallery_by_class(self, extractor, base_url, html_with_gallery):
        """Test finding gallery by CSS class."""
        result = extractor.extract_listing_images(html_with_gallery, base_url)

        assert result.gallery_found is True
        assert result.extraction_method == "gallery_container"
        assert len(result.images) == 3

    def test_find_photos_container(self, extractor, base_url):
        """Test finding container with 'photos' class."""
        html = '''
        <html><body>
            <div class="boat-photos">
                <img src="https://example.com/boats/photo1.jpg" width="600" height="400" />
                <img src="https://example.com/boats/photo2.jpg" width="600" height="400" />
            </div>
        </body></html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert result.gallery_found is True
        assert len(result.images) >= 2

    def test_find_carousel_container(self, extractor, base_url):
        """Test finding carousel/slider container."""
        html = '''
        <html><body>
            <div class="carousel">
                <img src="https://example.com/slides/slide1.jpg" width="800" height="600" />
                <img src="https://example.com/slides/slide2.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert result.gallery_found is True
        assert len(result.images) >= 2

    def test_find_lightbox_container(self, extractor, base_url):
        """Test finding lightbox gallery container."""
        html = '''
        <html><body>
            <div data-fancybox="gallery">
                <img src="https://example.com/lightbox/img1.jpg" width="800" height="600" />
                <img src="https://example.com/lightbox/img2.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should find exactly 2 images from the lightbox container
        assert len(result.images) == 2, f"Expected 2 lightbox images, got {len(result.images)}"
        assert any("img1.jpg" in url for url in result.images), "Expected img1.jpg in results"
        assert any("img2.jpg" in url for url in result.images), "Expected img2.jpg in results"

    def test_no_gallery_falls_back_to_other_methods(self, extractor, base_url, html_with_og_image):
        """Test fallback when no gallery is found."""
        result = extractor.extract_listing_images(html_with_og_image, base_url)

        assert result.gallery_found is False
        # Should fall back to OG image
        assert result.main_image is not None


# Tests for URL Extraction Patterns

class TestURLExtraction:
    """Tests for URL extraction from various HTML patterns."""

    def test_extract_from_img_src(self, extractor, base_url, html_with_gallery):
        """Test extracting URLs from img src attributes."""
        result = extractor.extract_listing_images(html_with_gallery, base_url)

        assert "https://example.com/photos/boat1.jpg" in result.images
        assert "https://example.com/photos/boat2.jpg" in result.images
        assert "https://example.com/photos/boat3.jpg" in result.images

    def test_extract_from_data_src(self, extractor, base_url, html_with_lazy_loading):
        """Test extracting URLs from data-src (lazy loading)."""
        result = extractor.extract_listing_images(html_with_lazy_loading, base_url)

        # Should find at least the data-src images
        assert any("img1.jpg" in url for url in result.images)
        assert any("img2.jpg" in url for url in result.images)
        assert any("img3.jpg" in url for url in result.images)

    def test_extract_from_srcset(self, extractor, base_url, html_with_srcset):
        """Test extracting highest resolution URL from srcset."""
        result = extractor.extract_listing_images(html_with_srcset, base_url)

        # Should extract the largest image from srcset (1200w)
        assert any("large.jpg" in url for url in result.images)

    def test_extract_from_background_images(self, extractor, base_url, html_with_background_images):
        """Test extracting URLs from CSS background-image."""
        result = extractor.extract_listing_images(html_with_background_images, base_url)

        assert any("photo1.jpg" in url for url in result.images)
        assert any("photo2.jpg" in url for url in result.images)

    def test_extract_from_data_attributes(self, extractor, base_url, html_with_data_attributes):
        """Test extracting URLs from various data-* attributes."""
        result = extractor.extract_listing_images(html_with_data_attributes, base_url)

        # Should find images from data attributes: data-fancybox href, data-image, data-large
        # Verify we got at least the expected images (full size preferred over thumbnails)
        found_image1 = any("image1.jpg" in url for url in result.images)
        found_thumb1 = any("image1-thumb.jpg" in url for url in result.images)
        found_image2 = any("image2.jpg" in url for url in result.images)
        found_image3 = any("image3.jpg" in url for url in result.images)

        # Either full-size image1 or thumbnail should be found
        assert found_image1 or found_thumb1, f"Expected image1.jpg or image1-thumb.jpg in {result.images}"
        assert found_image2, f"Expected image2.jpg from data-image attribute in {result.images}"
        assert found_image3, f"Expected image3.jpg from data-large attribute in {result.images}"

        # Verify we have at least 3 distinct images extracted
        assert len(result.images) >= 3, f"Expected at least 3 images from data attributes, got {len(result.images)}"

    def test_extract_from_jsonld(self, extractor, base_url, html_with_jsonld):
        """Test extracting images from JSON-LD structured data."""
        result = extractor.extract_listing_images(html_with_jsonld, base_url)

        assert result.extraction_method == "json_ld"
        assert any("structured/image1.jpg" in url for url in result.images)
        assert any("structured/image2.jpg" in url for url in result.images)

    def test_extract_from_og_image(self, extractor, base_url, html_with_og_image):
        """Test extracting OpenGraph image."""
        result = extractor.extract_listing_images(html_with_og_image, base_url)

        assert result.main_image is not None
        assert "og/main-image.jpg" in result.main_image

    def test_relative_url_resolution(self, extractor, base_url):
        """Test that relative URLs are resolved to absolute."""
        html = '''
        <html><body>
            <div class="gallery">
                <img src="/photos/boat1.jpg" width="800" height="600" />
                <img src="../shared/boat2.jpg" width="800" height="600" />
                <img src="boat3.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # All URLs should be absolute
        for url in result.images:
            assert url.startswith("http://") or url.startswith("https://")

    def test_protocol_relative_url(self, extractor, base_url):
        """Test that protocol-relative URLs are resolved."""
        html = '''
        <html><body>
            <div class="gallery">
                <img src="//cdn.example.com/photos/boat.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 1
        # Should have https:// prefix from base URL
        assert result.images[0].startswith("https://")


# Tests for Image Validation

class TestImageValidation:
    """Tests for image URL validation."""

    def test_exclude_logo_images(self, extractor):
        """Test that logo images are excluded."""
        assert extractor._is_valid_listing_image("https://example.com/logo.png") is False
        assert extractor._is_valid_listing_image("https://example.com/images/logo-main.jpg") is False

    def test_exclude_icon_images(self, extractor):
        """Test that icon images are excluded."""
        assert extractor._is_valid_listing_image("https://example.com/icons/heart.png") is False
        assert extractor._is_valid_listing_image("https://example.com/icon-share.svg") is False

    def test_exclude_social_media_images(self, extractor):
        """Test that social media images are excluded."""
        assert extractor._is_valid_listing_image("https://example.com/social/facebook.png") is False
        assert extractor._is_valid_listing_image("https://example.com/share/twitter-icon.png") is False

    def test_exclude_ad_images(self, extractor):
        """Test that advertisement images are excluded."""
        # Patterns match /ad/ and /ads/ in the path, /banner/ patterns
        assert extractor._is_valid_listing_image("https://example.com/ad/promo.png") is False
        assert extractor._is_valid_listing_image("https://example.com/ads/campaign.jpg") is False
        assert extractor._is_valid_listing_image("https://example.com/banner/ad-unit.jpg") is False
        assert extractor._is_valid_listing_image("https://example.com/sponsor/logo.png") is False

    def test_exclude_tracking_pixels(self, extractor):
        """Test that tracking pixels are excluded."""
        assert extractor._is_valid_listing_image("https://example.com/pixel.gif") is False
        assert extractor._is_valid_listing_image("https://example.com/tracking/1x1.png") is False
        assert extractor._is_valid_listing_image("https://example.com/beacon.gif") is False

    def test_exclude_placeholder_images(self, extractor):
        """Test that placeholder images are excluded."""
        assert extractor._is_valid_listing_image("https://example.com/placeholder.jpg") is False
        assert extractor._is_valid_listing_image("https://example.com/no-image.png") is False

    def test_valid_listing_image_patterns(self, extractor):
        """Test that valid listing images are accepted."""
        # Images with listing-like patterns should pass
        assert extractor._is_valid_listing_image("https://example.com/photos/boat123.jpg") is True
        assert extractor._is_valid_listing_image("https://example.com/listings/12345/image1.jpg") is True
        assert extractor._is_valid_listing_image("https://example.com/boats/sailboat-exterior.jpg") is True

    def test_image_dimension_validation(self, extractor):
        """Test that small images are filtered by dimensions."""
        from bs4 import BeautifulSoup

        # Small image should be rejected
        small_html = '<img src="https://example.com/photos/tiny.jpg" width="50" height="50" />'
        small_soup = BeautifulSoup(small_html, 'html.parser')
        small_img = small_soup.find('img')

        assert extractor._is_valid_listing_image(
            "https://example.com/photos/tiny.jpg",
            small_img
        ) is False

        # Large image should be accepted
        large_html = '<img src="https://example.com/photos/large.jpg" width="800" height="600" />'
        large_soup = BeautifulSoup(large_html, 'html.parser')
        large_img = large_soup.find('img')

        assert extractor._is_valid_listing_image(
            "https://example.com/photos/large.jpg",
            large_img
        ) is True

    def test_image_format_validation(self, extractor):
        """Test image URL format validation."""
        # Valid image extensions
        assert extractor._looks_like_image_url("https://example.com/boat.jpg") is True
        assert extractor._looks_like_image_url("https://example.com/boat.jpeg") is True
        assert extractor._looks_like_image_url("https://example.com/boat.png") is True
        assert extractor._looks_like_image_url("https://example.com/boat.webp") is True
        assert extractor._looks_like_image_url("https://example.com/boat.gif") is True

        # Invalid extensions
        assert extractor._looks_like_image_url("https://example.com/file.pdf") is False
        assert extractor._looks_like_image_url("https://example.com/script.js") is False

    def test_cdn_url_validation(self, extractor):
        """Test that CDN URLs are recognized as valid images."""
        assert extractor._looks_like_image_url("https://res.cloudinary.com/demo/image.jpg") is True
        assert extractor._looks_like_image_url("https://images.imgix.net/boat.jpg") is True
        assert extractor._looks_like_image_url("https://d1234.cloudfront.net/photos/boat.jpg") is True


# Tests for Duplicate Filtering

class TestDuplicateFiltering:
    """Tests for duplicate image URL filtering."""

    def test_deduplicate_identical_urls(self, extractor):
        """Test that identical URLs are deduplicated."""
        urls = [
            "https://example.com/boat1.jpg",
            "https://example.com/boat1.jpg",
            "https://example.com/boat2.jpg",
            "https://example.com/boat1.jpg",
        ]

        result = extractor._deduplicate_preserve_order(urls)

        assert len(result) == 2
        assert result[0] == "https://example.com/boat1.jpg"
        assert result[1] == "https://example.com/boat2.jpg"

    def test_deduplicate_case_insensitive(self, extractor):
        """Test that deduplication is case-insensitive."""
        urls = [
            "https://example.com/Boat.JPG",
            "https://example.com/boat.jpg",
            "https://EXAMPLE.COM/BOAT.JPG",
        ]

        result = extractor._deduplicate_preserve_order(urls)

        assert len(result) == 1

    def test_deduplicate_trailing_slash(self, extractor):
        """Test that trailing slashes don't prevent deduplication."""
        urls = [
            "https://example.com/boat.jpg",
            "https://example.com/boat.jpg/",
        ]

        result = extractor._deduplicate_preserve_order(urls)

        assert len(result) == 1

    def test_preserve_order_during_deduplication(self, extractor):
        """Test that original order is preserved during deduplication."""
        urls = [
            "https://example.com/first.jpg",
            "https://example.com/second.jpg",
            "https://example.com/first.jpg",
            "https://example.com/third.jpg",
            "https://example.com/second.jpg",
        ]

        result = extractor._deduplicate_preserve_order(urls)

        assert result == [
            "https://example.com/first.jpg",
            "https://example.com/second.jpg",
            "https://example.com/third.jpg",
        ]


# Tests for Edge Cases

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    def test_no_images_in_html(self, extractor, base_url, html_no_images):
        """Test handling HTML with no images."""
        result = extractor.extract_listing_images(html_no_images, base_url)

        assert result.main_image is None
        assert result.images == []
        assert result.image_count == 0
        assert result.gallery_found is False

    def test_only_small_images(self, extractor, base_url, html_with_small_images):
        """Test handling HTML with only small/icon images."""
        result = extractor.extract_listing_images(html_with_small_images, base_url)

        # Should filter out all small images
        assert len(result.images) == 0

    def test_empty_html(self, extractor, base_url):
        """Test handling empty HTML."""
        result = extractor.extract_listing_images("", base_url)

        assert result.main_image is None
        assert result.images == []

    def test_malformed_html(self, extractor, base_url):
        """Test handling malformed HTML."""
        malformed = '''
        <html>
            <div class="gallery"
                <img src="https://example.com/boat.jpg" width="800" height="600">
            </div
        </html>
        '''
        # Should not raise exception
        result = extractor.extract_listing_images(malformed, base_url)

        assert isinstance(result, ImageExtractionResult)

    def test_data_uri_images_excluded(self, extractor, base_url):
        """Test that data: URI images are excluded."""
        html = '''
        <html><body>
            <div class="gallery">
                <img src="data:image/png;base64,iVBORw0KGgo..." width="800" height="600" />
                <img src="https://example.com/real-boat.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should only have the real image, not the data URI
        assert len(result.images) == 1
        assert "real-boat.jpg" in result.images[0]

    def test_javascript_uri_excluded(self, extractor, base_url):
        """Test that javascript: URIs are excluded."""
        html = '''
        <html><body>
            <div class="gallery">
                <img src="javascript:void(0)" />
                <img src="https://example.com/boat.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) == 1
        assert "boat.jpg" in result.images[0]

    def test_empty_src_handling(self, extractor, base_url):
        """Test handling images with empty src."""
        html = '''
        <html><body>
            <div class="gallery">
                <img src="" />
                <img src="#" />
                <img src="about:blank" />
                <img src="https://example.com/boat.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) == 1

    def test_max_images_limit(self, extractor, base_url):
        """Test that MAX_IMAGES limit is respected."""
        # Create HTML with more images than MAX_IMAGES
        images_html = "\n".join([
            f'<img src="https://example.com/photos/img{i}.jpg" width="800" height="600" />'
            for i in range(50)
        ])
        html = f'''
        <html><body>
            <div class="gallery">
                {images_html}
            </div>
        </body></html>
        '''

        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) <= extractor.MAX_IMAGES

    def test_excluded_sections_removed(self, extractor, base_url, html_with_excluded_sections):
        """Test that images from excluded sections are not extracted."""
        result = extractor.extract_listing_images(html_with_excluded_sections, base_url)

        # Should only have the main gallery image
        assert len(result.images) == 1
        assert "main-boat.jpg" in result.images[0]

        # Should NOT have related, ad, or footer images
        for url in result.images:
            assert "related" not in url
            assert "ads.example.com" not in url
            assert "logo" not in url


# Tests for Srcset Parsing

class TestSrcsetParsing:
    """Tests for srcset attribute parsing."""

    def test_get_best_from_srcset_with_widths(self, extractor):
        """Test extracting highest resolution from srcset with width descriptors."""
        srcset = "small.jpg 400w, medium.jpg 800w, large.jpg 1200w"
        result = extractor._get_best_from_srcset(srcset)

        assert result == "large.jpg"

    def test_get_best_from_srcset_without_widths(self, extractor):
        """Test extracting from srcset without width descriptors."""
        srcset = "image1.jpg, image2.jpg 2x, image3.jpg 3x"
        result = extractor._get_best_from_srcset(srcset)

        # Should return the first URL when no width descriptors
        assert result == "image1.jpg"

    def test_get_best_from_srcset_empty(self, extractor):
        """Test handling empty srcset."""
        assert extractor._get_best_from_srcset("") is None
        assert extractor._get_best_from_srcset(None) is None

    def test_get_best_from_srcset_single_entry(self, extractor):
        """Test srcset with single entry."""
        srcset = "single-image.jpg 800w"
        result = extractor._get_best_from_srcset(srcset)

        assert result == "single-image.jpg"


# Tests for URL Resolution

class TestURLResolution:
    """Tests for URL resolution functionality."""

    def test_resolve_absolute_url(self, extractor):
        """Test that absolute URLs are returned unchanged."""
        base = "https://example.com/boats/listing"
        url = "https://other.com/image.jpg"

        result = extractor._resolve_url(url, base)

        assert result == "https://other.com/image.jpg"

    def test_resolve_relative_url(self, extractor):
        """Test resolving relative URL."""
        base = "https://example.com/boats/listing/123"
        url = "../images/boat.jpg"

        result = extractor._resolve_url(url, base)

        assert "example.com" in result
        assert result.startswith("https://")

    def test_resolve_protocol_relative(self, extractor):
        """Test resolving protocol-relative URL."""
        base = "https://example.com/boats/listing"
        url = "//cdn.example.com/image.jpg"

        result = extractor._resolve_url(url, base)

        assert result == "https://cdn.example.com/image.jpg"

    def test_resolve_removes_fragment(self, extractor):
        """Test that URL fragments are removed."""
        base = "https://example.com/boats/listing"
        url = "image.jpg#anchor"

        result = extractor._resolve_url(url, base)

        assert "#" not in result

    def test_resolve_invalid_scheme(self, extractor):
        """Test handling invalid URL schemes."""
        base = "https://example.com/boats"

        assert extractor._resolve_url("ftp://example.com/image.jpg", base) is None
        assert extractor._resolve_url("file:///image.jpg", base) is None

    def test_resolve_empty_url(self, extractor):
        """Test handling empty URL."""
        base = "https://example.com/boats"

        assert extractor._resolve_url("", base) is None
        assert extractor._resolve_url(None, base) is None
        assert extractor._resolve_url("#", base) is None


# Tests for Helper Methods

class TestHelperMethods:
    """Tests for helper methods."""

    def test_parse_int_valid(self, extractor):
        """Test parsing valid integer strings."""
        assert extractor._parse_int("800") == 800
        assert extractor._parse_int("600px") == 600
        assert extractor._parse_int(" 400 ") == 400

    def test_parse_int_invalid(self, extractor):
        """Test parsing invalid values."""
        assert extractor._parse_int("") is None
        assert extractor._parse_int(None) is None
        assert extractor._parse_int("abc") is None
        assert extractor._parse_int("12.5") is None

    def test_get_element_context(self, extractor):
        """Test extracting context from element."""
        from bs4 import BeautifulSoup

        html = '''
        <div class="boat-gallery" id="main-photos">
            <img src="boat.jpg" alt="Exterior view" class="primary-image" />
        </div>
        '''
        soup = BeautifulSoup(html, 'html.parser')
        img = soup.find('img')

        context = extractor._get_element_context(img)

        assert "primary-image" in context
        assert "exterior view" in context
        assert "boat-gallery" in context


# Tests for Module-Level Functions

class TestModuleFunctions:
    """Tests for module-level convenience functions."""

    def test_extract_listing_images_function(self, base_url, html_with_gallery):
        """Test the module-level extract_listing_images function."""
        result = extract_listing_images(html_with_gallery, base_url)

        assert isinstance(result, dict)
        assert 'main_image' in result
        assert 'images' in result
        assert 'image_count' in result
        assert 'gallery_found' in result
        assert 'extraction_method' in result

    def test_extract_listing_images_returns_dict(self, base_url, html_no_images):
        """Test that extract_listing_images returns dict even with no images."""
        result = extract_listing_images(html_no_images, base_url)

        assert isinstance(result, dict)
        assert result['images'] == []
        assert result['main_image'] is None


# Tests for JSON-LD Extraction

class TestJsonLDExtraction:
    """Tests for JSON-LD structured data extraction."""

    def test_extract_images_from_dict_simple(self, extractor):
        """Test extracting images from simple dict."""
        data = {"image": "https://example.com/boat.jpg"}
        result = extractor._extract_images_from_dict(data)

        assert "https://example.com/boat.jpg" in result

    def test_extract_images_from_dict_list(self, extractor):
        """Test extracting images from dict with list."""
        data = {
            "images": [
                "https://example.com/img1.jpg",
                "https://example.com/img2.jpg"
            ]
        }
        result = extractor._extract_images_from_dict(data)

        assert len(result) >= 2
        assert "https://example.com/img1.jpg" in result
        assert "https://example.com/img2.jpg" in result

    def test_extract_images_from_nested_dict(self, extractor):
        """Test extracting images from nested structure."""
        data = {
            "product": {
                "image": {
                    "url": "https://example.com/product.jpg"
                }
            }
        }
        result = extractor._extract_images_from_dict(data)

        assert "https://example.com/product.jpg" in result

    def test_extract_images_depth_limit(self, extractor):
        """Test that depth limit prevents infinite recursion."""
        # Create deeply nested structure
        data = {"level": {"level": {"level": {"level": {"level": {"level": {
            "image": "https://example.com/deep.jpg"
        }}}}}}}

        # Should not raise exception and should return empty due to depth limit
        result = extractor._extract_images_from_dict(data)
        assert isinstance(result, list)


# Tests for LLM Image Extraction Strategy

class TestLLMImageExtraction:
    """Tests for extract_listing_images_with_llm method."""

    @pytest.mark.asyncio
    async def test_llm_strategy_json_ld_first(self, extractor):
        """Test that JSON-LD is tried first in LLM strategy."""
        html = '''
        <html>
        <head>
            <script type="application/ld+json">
            {
                "@context": "https://schema.org",
                "@type": "Product",
                "name": "Catalina 27",
                "image": [
                    "https://example.com/boats/main.jpg",
                    "https://example.com/boats/interior.jpg"
                ]
            }
            </script>
        </head>
        <body></body>
        </html>
        '''
        result = await extractor.extract_listing_images_with_llm(html)

        assert result.extraction_method == "json_ld"
        assert len(result.images) == 2
        assert result.main_image == "https://example.com/boats/main.jpg"
        assert "json_ld" in result.strategies_tried
        assert result.extraction_attempted is True

    @pytest.mark.asyncio
    async def test_llm_strategy_without_processor_skips_llm(self, extractor):
        """Test that LLM step is skipped when no processor is provided."""
        html = '''
        <html><body>
            <div class="gallery">
                <img src="https://example.com/photos/boat1.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = await extractor.extract_listing_images_with_llm(html, llm_processor=None)

        # Should skip LLM and fall through to CSS fallback
        assert "llm_analysis" not in result.strategies_tried
        assert result.extraction_method == "css_selector_fallback"
        assert len(result.images) == 1

    @pytest.mark.asyncio
    async def test_llm_strategy_with_processor(self, extractor):
        """Test LLM strategy when processor returns valid images."""
        mock_processor = AsyncMock()

        # Mock LLM response
        mock_result = MagicMock()
        mock_result.extracted_data = {
            "images": [
                "https://example.com/boats/photo1.jpg",
                "https://example.com/boats/photo2.jpg"
            ],
            "main_image": "https://example.com/boats/photo1.jpg"
        }
        mock_processor.comprehensive_analysis = AsyncMock(return_value=mock_result)

        html = "<html><body>Some boat content with images</body></html>"
        result = await extractor.extract_listing_images_with_llm(html, llm_processor=mock_processor)

        assert result.extraction_method == "llm_analysis"
        assert len(result.images) == 2
        assert "llm_analysis" in result.strategies_tried

    @pytest.mark.asyncio
    async def test_llm_strategy_processor_failure_falls_back(self, extractor):
        """Test that LLM failure falls back to CSS selectors."""
        mock_processor = AsyncMock()
        mock_processor.comprehensive_analysis = AsyncMock(
            side_effect=Exception("LLM service unavailable")
        )

        html = '''
        <html><body>
            <div class="gallery">
                <img src="https://example.com/photos/boat.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = await extractor.extract_listing_images_with_llm(html, llm_processor=mock_processor)

        assert result.extraction_method == "css_selector_fallback"
        assert len(result.images) == 1
        assert result.error is None  # Error cleared since fallback succeeded

    @pytest.mark.asyncio
    async def test_llm_strategy_processor_empty_response(self, extractor):
        """Test LLM strategy when processor returns empty data."""
        mock_processor = AsyncMock()
        mock_result = MagicMock()
        mock_result.extracted_data = {}  # Empty data
        mock_processor.comprehensive_analysis = AsyncMock(return_value=mock_result)

        html = '''
        <html><body>
            <div class="gallery">
                <img src="https://example.com/boats/boat.jpg" width="800" height="600" />
            </div>
        </body></html>
        '''
        result = await extractor.extract_listing_images_with_llm(html, llm_processor=mock_processor)

        # Should fall through to CSS fallback
        assert result.extraction_method == "css_selector_fallback"

    @pytest.mark.asyncio
    async def test_llm_strategy_all_strategies_fail(self, extractor):
        """Test behavior when all strategies fail."""
        mock_processor = AsyncMock()
        mock_processor.comprehensive_analysis = AsyncMock(
            side_effect=Exception("LLM failed")
        )

        # HTML with no images at all
        html = "<html><body><p>No images here</p></body></html>"
        result = await extractor.extract_listing_images_with_llm(html, llm_processor=mock_processor)

        assert len(result.images) == 0
        assert result.extraction_attempted is True
        assert len(result.strategies_tried) >= 2  # json_ld, llm_analysis, css_selector_fallback

    @pytest.mark.asyncio
    async def test_llm_strategy_tracks_all_strategies(self, extractor):
        """Test that all tried strategies are tracked."""
        mock_processor = AsyncMock()
        mock_result = MagicMock()
        mock_result.extracted_data = None
        mock_processor.comprehensive_analysis = AsyncMock(return_value=mock_result)

        html = "<html><body><p>No images</p></body></html>"
        result = await extractor.extract_listing_images_with_llm(html, llm_processor=mock_processor)

        assert "json_ld" in result.strategies_tried
        assert "llm_analysis" in result.strategies_tried
        assert "css_selector_fallback" in result.strategies_tried


# Tests for _extract_images_from_llm_response

class TestExtractImagesFromLLMResponse:
    """Tests for parsing LLM JSON responses to extract image URLs."""

    def test_valid_json_with_images(self, extractor):
        """Test parsing a well-formed LLM JSON response."""
        response = json.dumps({
            "images": [
                "https://example.com/boat1.jpg",
                "https://example.com/boat2.jpg"
            ],
            "main_image": "https://example.com/boat1.jpg"
        })

        result = extractor._extract_images_from_llm_response(response)

        assert len(result) == 2
        assert "https://example.com/boat1.jpg" in result
        assert "https://example.com/boat2.jpg" in result

    def test_main_image_prepended_if_not_in_list(self, extractor):
        """Test that main_image is prepended if not already in images list."""
        response = json.dumps({
            "images": [
                "https://example.com/boat2.jpg"
            ],
            "main_image": "https://example.com/boat1.jpg"
        })

        result = extractor._extract_images_from_llm_response(response)

        assert result[0] == "https://example.com/boat1.jpg"
        assert len(result) == 2

    def test_filters_non_image_urls(self, extractor):
        """Test that non-image URLs are filtered out."""
        response = json.dumps({
            "images": [
                "https://example.com/boat.jpg",
                "https://example.com/page.html",
                "https://example.com/style.css",
                "https://example.com/interior.png"
            ],
            "main_image": "https://example.com/boat.jpg"
        })

        result = extractor._extract_images_from_llm_response(response)

        # Only .jpg and .png URLs should remain
        assert len(result) == 2
        assert "https://example.com/boat.jpg" in result
        assert "https://example.com/interior.png" in result

    def test_handles_malformed_json(self, extractor):
        """Test graceful handling of malformed JSON."""
        malformed = '{"images": ["https://example.com/boat.jpg"'  # Missing closing

        result = extractor._extract_images_from_llm_response(malformed)

        # Should still try to extract URLs from raw text
        assert isinstance(result, list)

    def test_handles_empty_response(self, extractor):
        """Test handling of empty response."""
        result = extractor._extract_images_from_llm_response("")

        assert result == []

    def test_extracts_urls_from_raw_text_fallback(self, extractor):
        """Test URL extraction from raw text when JSON parsing fails."""
        raw_text = """
        Here are the boat photos I found:
        - https://example.com/boats/photo1.jpg
        - https://example.com/boats/photo2.png
        And some text after
        """

        result = extractor._extract_images_from_llm_response(raw_text)

        assert len(result) >= 2
        assert any("photo1.jpg" in url for url in result)
        assert any("photo2.png" in url for url in result)

    def test_filters_excluded_urls(self, extractor):
        """Test that excluded URLs (logos, tracking, etc.) are filtered."""
        response = json.dumps({
            "images": [
                "https://example.com/photos/boat.jpg",
                "https://example.com/logo.png",
                "https://example.com/tracking/pixel.gif",
                "https://example.com/gallery/interior.jpg"
            ],
            "main_image": "https://example.com/photos/boat.jpg"
        })

        result = extractor._extract_images_from_llm_response(response)

        # Logo and tracking pixel should be filtered out
        for url in result:
            assert "logo" not in url.lower()
            assert "tracking" not in url.lower()
            assert "pixel" not in url.lower()

    def test_respects_max_images_limit(self, extractor):
        """Test that MAX_IMAGES limit is enforced."""
        urls = [f"https://example.com/photos/boat{i}.jpg" for i in range(50)]
        response = json.dumps({"images": urls, "main_image": urls[0]})

        result = extractor._extract_images_from_llm_response(response)

        assert len(result) <= extractor.MAX_IMAGES

    def test_handles_non_string_values(self, extractor):
        """Test handling of non-string values in the images list."""
        response = json.dumps({
            "images": [
                "https://example.com/boat.jpg",
                123,
                None,
                {"url": "https://example.com/other.jpg"},
                "https://example.com/interior.png"
            ],
            "main_image": "https://example.com/boat.jpg"
        })

        result = extractor._extract_images_from_llm_response(response)

        # Should only include valid string URLs
        for url in result:
            assert isinstance(url, str)


# Tests for Updated URL Filter Patterns

class TestUpdatedURLFilters:
    """Tests for the updated EXCLUDE_URL_PATTERNS (1x1 fix)."""

    def test_1x1_tracking_pixel_excluded(self, extractor):
        """Test that tracking pixel patterns like /1x1. are excluded."""
        assert extractor._is_valid_listing_image(
            "https://example.com/tracking/1x1.gif"
        ) is False

    def test_1x1_in_path_excluded(self, extractor):
        """Test that 1x1 in path segment is excluded."""
        assert extractor._is_valid_listing_image(
            "https://example.com/images/1x1-pixel.png"
        ) is False

    def test_legitimate_url_with_1x1_substring_not_excluded(self, extractor):
        """Test that URLs containing '1x1' as part of a larger token are not excluded."""
        # e.g. a listing ID like "boat-21x10" should NOT be excluded
        assert extractor._is_valid_listing_image(
            "https://example.com/listings/21x10/photo.jpg"
        ) is True

    def test_legitimate_url_with_1x1_in_filename_not_excluded(self, extractor):
        """Test that filenames containing '1x1' as part of larger text pass."""
        # "img_11x12.jpg" should NOT be excluded
        assert extractor._is_valid_listing_image(
            "https://example.com/photos/img_11x12.jpg"
        ) is True


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
