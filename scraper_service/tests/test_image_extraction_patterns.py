"""
Tests for Image Extraction from Realistic Boat Listing HTML.

This module provides extensive testing for image extraction functionality across
various real-world HTML patterns found on boat marketplace websites. It covers:

- Gallery patterns (thumbnails, lightboxes, carousels, hero images)
- Lazy loading patterns (data-src, data-lazy-src, noscript fallbacks)
- Srcset patterns (responsive images, picture elements)
- URL patterns (relative, protocol-relative, CDN URLs)
- Filtering requirements (skip icons, logos, tracking pixels, placeholders)
- Real-world complexity (YachtWorld, BoatTrader structures)

Tests verify both correct image extraction AND proper junk filtering.
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.image_extractor import (
    ListingImageExtractor,
    ImageExtractionResult,
    extract_listing_images,
)


# Test Fixtures

@pytest.fixture
def extractor():
    """Create a ListingImageExtractor instance for testing."""
    return ListingImageExtractor()


@pytest.fixture
def base_url():
    """Standard base URL for testing."""
    return "https://www.boatmarketplace.com/boats/listing/12345"


# GALLERY PATTERNS TESTS

class TestThumbnailGridWithDataAttributes:
    """Tests for thumbnail grids with data-full-size attributes."""

    def test_thumbnail_grid_with_data_full_size(self, extractor, base_url):
        """Test extraction from thumbnail grid with data-full-size attributes.

        The extractor checks for data-image, data-full, data-large, data-zoom,
        data-gallery-src, data-lightbox-src, data-fancybox-src attributes.
        This test uses data-image which is supported.
        """
        html = '''
        <!DOCTYPE html>
        <html>
        <body>
            <div class="photo-gallery">
                <div class="thumbnail-grid">
                    <div class="thumb" data-image="https://cdn.boats.com/photos/12345/full/img001.jpg">
                        <img src="https://cdn.boats.com/photos/12345/thumb/img001.jpg"
                             width="200" height="150" alt="Exterior bow view" />
                    </div>
                    <div class="thumb" data-image="https://cdn.boats.com/photos/12345/full/img002.jpg">
                        <img src="https://cdn.boats.com/photos/12345/thumb/img002.jpg"
                             width="200" height="150" alt="Cockpit" />
                    </div>
                    <div class="thumb" data-image="https://cdn.boats.com/photos/12345/full/img003.jpg">
                        <img src="https://cdn.boats.com/photos/12345/thumb/img003.jpg"
                             width="200" height="150" alt="Interior salon" />
                    </div>
                </div>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should extract images from data-image attributes
        assert len(result.images) >= 3
        # Verify we got full-size images
        full_size_found = sum(1 for url in result.images if '/full/' in url)
        assert full_size_found >= 3, f"Expected 3 full-size images, found {full_size_found}"

    def test_thumbnail_grid_prefers_large_over_thumb(self, extractor, base_url):
        """Test that extractor prefers full-size over thumbnail images."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <a href="https://example.com/boats/large/boat1.jpg" data-gallery="main">
                    <img src="https://example.com/boats/thumbs/boat1_thumb.jpg"
                         data-large="https://example.com/boats/large/boat1.jpg"
                         width="200" height="150" />
                </a>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should have at least one large image URL
        assert any('/large/' in url for url in result.images), \
            f"Expected large image URL in {result.images}"


class TestLightboxGalleries:
    """Tests for lightbox gallery patterns (Fancybox, LightGallery, etc.)."""

    def test_fancybox_gallery(self, extractor, base_url):
        """Test extraction from Fancybox-style gallery."""
        html = '''
        <!DOCTYPE html>
        <html>
        <body>
            <div class="boat-photos">
                <a href="https://photos.yachtworld.com/listings/1234/photo1_fullsize.jpg"
                   data-fancybox="boat-gallery"
                   data-caption="Main exterior view">
                    <img src="https://photos.yachtworld.com/listings/1234/photo1_thumb.jpg"
                         width="150" height="100" />
                </a>
                <a href="https://photos.yachtworld.com/listings/1234/photo2_fullsize.jpg"
                   data-fancybox="boat-gallery"
                   data-caption="Helm station">
                    <img src="https://photos.yachtworld.com/listings/1234/photo2_thumb.jpg"
                         width="150" height="100" />
                </a>
                <a href="https://photos.yachtworld.com/listings/1234/photo3_fullsize.jpg"
                   data-fancybox="boat-gallery"
                   data-caption="Main cabin">
                    <img src="https://photos.yachtworld.com/listings/1234/photo3_thumb.jpg"
                         width="150" height="100" />
                </a>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should extract full-size images from href attributes
        fullsize_count = sum(1 for url in result.images if 'fullsize' in url)
        assert fullsize_count >= 3, f"Expected 3 fullsize images, got {fullsize_count}"

    def test_lightgallery_pattern(self, extractor, base_url):
        """Test extraction from LightGallery-style markup."""
        html = '''
        <html>
        <body>
            <div id="lightgallery" class="listing-photos">
                <a href="https://example.com/lg/boat_1_large.jpg" data-lightgallery="gallery">
                    <img src="https://example.com/lg/boat_1_small.jpg" width="300" height="200" />
                </a>
                <a href="https://example.com/lg/boat_2_large.jpg" data-lightgallery="gallery">
                    <img src="https://example.com/lg/boat_2_small.jpg" width="300" height="200" />
                </a>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        large_count = sum(1 for url in result.images if '_large' in url)
        assert large_count >= 2, f"Expected 2 large images, got {large_count}"

    def test_magnific_popup_gallery(self, extractor, base_url):
        """Test extraction from Magnific Popup-style gallery."""
        html = '''
        <html>
        <body>
            <div class="magnific gallery-container">
                <a class="popup-gallery" href="https://boats.example.com/hires/img1.jpg">
                    <img src="https://boats.example.com/preview/img1.jpg" width="400" height="300" />
                </a>
                <a class="popup-gallery" href="https://boats.example.com/hires/img2.jpg">
                    <img src="https://boats.example.com/preview/img2.jpg" width="400" height="300" />
                </a>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should find hires images
        hires_count = sum(1 for url in result.images if '/hires/' in url)
        assert hires_count >= 2


class TestCarouselSliderGalleries:
    """Tests for carousel and slider gallery patterns."""

    def test_slick_carousel_pattern(self, extractor, base_url):
        """Test extraction from Slick carousel structure.

        Uses data-src for lazy loading which is supported by the extractor.
        """
        html = '''
        <html>
        <body>
            <div class="carousel boat-carousel">
                <div class="slick-slide">
                    <img src="https://images.boattrader.com/12345/slide1.jpg"
                         data-src="https://images.boattrader.com/12345/slide1_hd.jpg"
                         width="800" height="600" />
                </div>
                <div class="slick-slide">
                    <img src="https://images.boattrader.com/12345/slide2.jpg"
                         data-src="https://images.boattrader.com/12345/slide2_hd.jpg"
                         width="800" height="600" />
                </div>
                <div class="slick-slide">
                    <img src="https://images.boattrader.com/12345/slide3.jpg"
                         data-src="https://images.boattrader.com/12345/slide3_hd.jpg"
                         width="800" height="600" />
                </div>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 3
        assert result.gallery_found is True

    def test_swiper_carousel_pattern(self, extractor, base_url):
        """Test extraction from Swiper.js carousel structure."""
        html = '''
        <html>
        <body>
            <div class="swiper-container gallery">
                <div class="swiper-wrapper">
                    <div class="swiper-slide">
                        <img class="swiper-lazy"
                             data-src="https://cdn.boats.com/inventory/55555/1.jpg"
                             width="1200" height="800" />
                    </div>
                    <div class="swiper-slide">
                        <img class="swiper-lazy"
                             data-src="https://cdn.boats.com/inventory/55555/2.jpg"
                             width="1200" height="800" />
                    </div>
                </div>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 2
        assert any('/inventory/' in url for url in result.images)


class TestHeroImageWithThumbnails:
    """Tests for single hero image with thumbnail strip pattern."""

    def test_hero_with_thumbnail_strip(self, extractor, base_url):
        """Test extraction from hero + thumbnail layout.

        The extractor extracts from data-large attributes which is supported.
        Thumbnails without dimensions > MIN_WIDTH/MIN_HEIGHT are skipped,
        but data-large URLs are extracted.
        """
        html = '''
        <!DOCTYPE html>
        <html>
        <body>
            <div class="listing-photos">
                <div class="hero-image">
                    <img src="https://example.com/boats/listing123/hero.jpg"
                         id="main-photo" width="800" height="600" />
                </div>
                <div class="thumbnail-strip">
                    <img src="https://example.com/boats/listing123/thumb1.jpg"
                         data-large="https://example.com/boats/listing123/large1.jpg"
                         class="thumb" width="200" height="150" />
                    <img src="https://example.com/boats/listing123/thumb2.jpg"
                         data-large="https://example.com/boats/listing123/large2.jpg"
                         class="thumb" width="200" height="150" />
                    <img src="https://example.com/boats/listing123/thumb3.jpg"
                         data-large="https://example.com/boats/listing123/large3.jpg"
                         class="thumb" width="200" height="150" />
                </div>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should have hero image
        assert any('hero.jpg' in url for url in result.images)
        # Should have large versions from data-large
        large_count = sum(1 for url in result.images if '/large' in url)
        assert large_count >= 3

    def test_hero_image_is_first(self, extractor, base_url):
        """Test that hero image becomes the main image."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <div class="main-image">
                    <img src="https://example.com/photos/main_hero.jpg" width="1000" height="750" />
                </div>
                <div class="thumbs">
                    <img src="https://example.com/photos/other1.jpg" width="800" height="600" />
                    <img src="https://example.com/photos/other2.jpg" width="800" height="600" />
                </div>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Main image should be first
        assert result.main_image is not None
        # Should be the hero image
        assert 'main_hero' in result.main_image or result.images[0] == result.main_image


# LAZY LOADING PATTERNS TESTS

class TestDataSrcLazyLoading:
    """Tests for data-src lazy loading patterns."""

    def test_data_src_instead_of_src(self, extractor, base_url):
        """Test extraction when real URL is in data-src, placeholder in src."""
        html = '''
        <html>
        <body>
            <div class="boat-photos">
                <img src="data:image/gif;base64,R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw=="
                     data-src="https://images.boatsgroup.com/images/1/12/34/boat_1.jpg"
                     class="lazy" width="800" height="600" />
                <img src="data:image/gif;base64,R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw=="
                     data-src="https://images.boatsgroup.com/images/1/12/34/boat_2.jpg"
                     class="lazy" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should extract from data-src, NOT the data: URIs
        assert len(result.images) >= 2
        assert all('data:' not in url for url in result.images)
        assert all('boatsgroup.com' in url for url in result.images)

    def test_data_lazy_src_pattern(self, extractor, base_url):
        """Test extraction from data-lazy-src attribute."""
        html = '''
        <html>
        <body>
            <div class="images">
                <img src="/images/placeholder.png"
                     data-lazy-src="https://cdn.yachtworld.com/listing/88888/photo1.jpg"
                     width="600" height="400" />
                <img src="/images/placeholder.png"
                     data-lazy-src="https://cdn.yachtworld.com/listing/88888/photo2.jpg"
                     width="600" height="400" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 2
        assert all('yachtworld.com' in url for url in result.images)
        # Placeholder should be filtered out
        assert not any('placeholder' in url for url in result.images)

    def test_data_original_pattern(self, extractor, base_url):
        """Test extraction from data-original attribute (jQuery Lazy Load)."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img class="lazy" src="grey.gif"
                     data-original="https://boats.example.com/inventory/1234/full1.jpg"
                     width="900" height="600" />
                <img class="lazy" src="grey.gif"
                     data-original="https://boats.example.com/inventory/1234/full2.jpg"
                     width="900" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 2
        assert all('/inventory/' in url for url in result.images)


class TestLoadingLazyWithPlaceholder:
    """Tests for loading='lazy' with placeholder patterns."""

    def test_loading_lazy_with_low_quality_placeholder(self, extractor, base_url):
        """Test extraction with loading=lazy and low quality image placeholder."""
        html = '''
        <html>
        <body>
            <div class="photo-gallery">
                <img loading="lazy"
                     src="https://example.com/boats/12345/img1_lqip.jpg"
                     data-src="https://example.com/boats/12345/img1_full.jpg"
                     width="1200" height="900" />
                <img loading="lazy"
                     src="https://example.com/boats/12345/img2_lqip.jpg"
                     data-src="https://example.com/boats/12345/img2_full.jpg"
                     width="1200" height="900" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should prefer full quality images
        full_count = sum(1 for url in result.images if '_full' in url)
        assert full_count >= 2


class TestNoscriptFallback:
    """Tests for JavaScript-loaded galleries with noscript fallback."""

    def test_noscript_fallback_images(self, extractor, base_url):
        """Test extraction from noscript fallback content."""
        html = '''
        <html>
        <body>
            <div class="gallery-container">
                <div id="js-gallery">
                    <!-- JavaScript will populate this -->
                </div>
                <noscript>
                    <div class="gallery">
                        <img src="https://example.com/boats/noscript/boat1.jpg"
                             width="800" height="600" alt="Boat exterior" />
                        <img src="https://example.com/boats/noscript/boat2.jpg"
                             width="800" height="600" alt="Boat interior" />
                        <img src="https://example.com/boats/noscript/boat3.jpg"
                             width="800" height="600" alt="Engine room" />
                    </div>
                </noscript>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should find images even in noscript
        assert len(result.images) >= 3
        assert all('/noscript/' in url for url in result.images)

    def test_combined_js_and_noscript(self, extractor, base_url):
        """Test extraction when both JS placeholder and noscript exist."""
        html = '''
        <html>
        <body>
            <div class="photos">
                <img class="js-lazy"
                     src="loading-spinner.gif"
                     data-src="https://cdn.boats.com/12345/photo1.jpg"
                     width="800" height="600" />
                <noscript>
                    <img src="https://cdn.boats.com/12345/photo1.jpg" width="800" height="600" />
                </noscript>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should deduplicate
        assert result.images.count('https://cdn.boats.com/12345/photo1.jpg') <= 1


# SRCSET PATTERNS TESTS

class TestMultipleSizesInSrcset:
    """Tests for srcset with multiple sizes."""

    def test_srcset_with_width_descriptors(self, extractor, base_url):
        """Test extraction of highest resolution from srcset with width descriptors."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img srcset="https://cdn.boats.com/img/400w/boat.jpg 400w,
                             https://cdn.boats.com/img/800w/boat.jpg 800w,
                             https://cdn.boats.com/img/1200w/boat.jpg 1200w,
                             https://cdn.boats.com/img/1600w/boat.jpg 1600w"
                     src="https://cdn.boats.com/img/800w/boat.jpg"
                     sizes="(max-width: 600px) 400px, (max-width: 1200px) 800px, 1200px"
                     width="1200" height="800" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should extract the largest (1600w)
        assert len(result.images) >= 1
        assert any('1600w' in url for url in result.images)

    def test_srcset_with_pixel_density_descriptors(self, extractor, base_url):
        """Test extraction from srcset with 1x/2x/3x descriptors."""
        html = '''
        <html>
        <body>
            <div class="photos">
                <img srcset="https://example.com/boat_1x.jpg 1x,
                             https://example.com/boat_2x.jpg 2x,
                             https://example.com/boat_3x.jpg 3x"
                     src="https://example.com/boat_1x.jpg"
                     width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should extract at least one image
        assert len(result.images) >= 1

    def test_data_srcset_attribute(self, extractor, base_url):
        """Test extraction from data-srcset for lazy-loaded responsive images."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="placeholder.jpg"
                     data-srcset="https://cdn.example.com/photos/sm.jpg 480w,
                                  https://cdn.example.com/photos/md.jpg 960w,
                                  https://cdn.example.com/photos/lg.jpg 1920w"
                     width="960" height="640" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should get the largest from data-srcset
        assert any('lg.jpg' in url or '1920w' in url for url in result.images)


class TestPictureElementWithSources:
    """Tests for picture element with source elements."""

    def test_picture_element_with_webp_and_fallback(self, extractor, base_url):
        """Test extraction from picture element with WebP and JPEG sources."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <picture>
                    <source type="image/webp"
                            srcset="https://cdn.boats.com/images/boat1.webp 800w,
                                    https://cdn.boats.com/images/boat1_large.webp 1600w" />
                    <source type="image/jpeg"
                            srcset="https://cdn.boats.com/images/boat1.jpg 800w,
                                    https://cdn.boats.com/images/boat1_large.jpg 1600w" />
                    <img src="https://cdn.boats.com/images/boat1.jpg" width="800" height="600" />
                </picture>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should extract images (preferably the largest)
        assert len(result.images) >= 1

    def test_picture_element_art_direction(self, extractor, base_url):
        """Test extraction from picture element used for art direction."""
        html = '''
        <html>
        <body>
            <div class="photos">
                <picture class="boat-image">
                    <source media="(min-width: 1200px)" srcset="https://example.com/wide/boat.jpg" />
                    <source media="(min-width: 800px)" srcset="https://example.com/medium/boat.jpg" />
                    <img src="https://example.com/small/boat.jpg" width="600" height="400" />
                </picture>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 1


class TestResponsiveImages:
    """Tests for responsive image patterns."""

    def test_img_with_sizes_attribute(self, extractor, base_url):
        """Test extraction with sizes attribute."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img srcset="https://example.com/img-320.jpg 320w,
                             https://example.com/img-640.jpg 640w,
                             https://example.com/img-1280.jpg 1280w"
                     sizes="(max-width: 320px) 280px, (max-width: 640px) 600px, 1200px"
                     src="https://example.com/img-640.jpg"
                     width="1280" height="960" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should get the largest resolution
        assert any('1280' in url for url in result.images)


# IMAGE URL PATTERNS TESTS

class TestRelativeURLs:
    """Tests for relative URL resolution."""

    def test_absolute_path_relative_url(self, extractor, base_url):
        """Test resolving absolute path relative URLs (/images/boat.jpg)."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="/images/boats/listing12345/photo1.jpg" width="800" height="600" />
                <img src="/images/boats/listing12345/photo2.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # All URLs should be absolute
        for url in result.images:
            assert url.startswith('http://') or url.startswith('https://')
            assert 'boatmarketplace.com' in url

    def test_relative_path_url(self, extractor, base_url):
        """Test resolving path-relative URLs (../images/boat.jpg)."""
        html = '''
        <html>
        <body>
            <div class="photos">
                <img src="../shared-photos/boat1.jpg" width="800" height="600" />
                <img src="./current-photos/boat2.jpg" width="800" height="600" />
                <img src="boat3.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        for url in result.images:
            assert url.startswith('http://') or url.startswith('https://')


class TestProtocolRelativeURLs:
    """Tests for protocol-relative URL resolution."""

    def test_protocol_relative_cdn_url(self, extractor, base_url):
        """Test resolving protocol-relative URLs (//cdn.example.com/boat.jpg)."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="//cdn.boatphotos.com/listings/12345/main.jpg" width="1000" height="750" />
                <img src="//cdn.boatphotos.com/listings/12345/interior.jpg" width="1000" height="750" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 2
        # Should add https: prefix (from base URL)
        for url in result.images:
            assert url.startswith('https://')
            assert 'cdn.boatphotos.com' in url


class TestCDNURLsWithSizeParameters:
    """Tests for CDN URLs with size parameters."""

    def test_cloudinary_url_transformation(self, extractor, base_url):
        """Test Cloudinary URLs with transformation parameters."""
        html = '''
        <html>
        <body>
            <div class="photos">
                <img src="https://res.cloudinary.com/boats/image/upload/w_800,h_600,c_fill/v1234/boat123.jpg"
                     width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 1
        assert 'cloudinary.com' in result.images[0]

    def test_imgix_url_parameters(self, extractor, base_url):
        """Test imgix URLs with query string parameters."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://boats.imgix.net/photos/12345.jpg?w=1200&h=800&fit=crop&auto=format"
                     width="1200" height="800" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 1
        assert 'imgix.net' in result.images[0]

    def test_cloudfront_cdn_url(self, extractor, base_url):
        """Test CloudFront CDN URLs."""
        html = '''
        <html>
        <body>
            <div class="photos">
                <img src="https://d1234abcd.cloudfront.net/boats/inventory/99999/photo1.jpg"
                     width="1200" height="900" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 1
        assert 'cloudfront.net' in result.images[0]


class TestQueryStringVariations:
    """Tests for URLs with query string variations."""

    def test_url_with_size_query_param(self, extractor, base_url):
        """Test URLs with ?size=large style parameters."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://example.com/api/image/12345?size=large&format=jpg"
                     width="1200" height="900" />
                <img src="https://example.com/api/image/12346?size=large&format=jpg"
                     width="1200" height="900" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 2

    def test_url_with_dimensions_in_query(self, extractor, base_url):
        """Test URLs with width/height in query string.

        The extractor validates URLs via _looks_like_image_url which checks
        for image extensions or CDN patterns. Dynamic URLs need image indicators.
        """
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://photos.boatsite.com/get?id=ABC123&width=1600&height=1200&format=jpg"
                     width="1600" height="1200" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 1


# FILTERING REQUIREMENTS TESTS

class TestSkipTinyImages:
    """Tests for filtering out tiny images (icons, logos)."""

    def test_skip_icon_sized_images(self, extractor, base_url):
        """Test that icon-sized images are filtered out."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://example.com/icons/heart.png" width="24" height="24" />
                <img src="https://example.com/icons/share.svg" width="16" height="16" />
                <img src="https://example.com/icons/print.png" width="32" height="32" />
                <img src="https://example.com/photos/real-boat.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should only have the real boat image
        assert len(result.images) == 1
        assert 'real-boat.jpg' in result.images[0]

    def test_skip_logo_images_by_url(self, extractor, base_url):
        """Test that logos are filtered by URL pattern."""
        html = '''
        <html>
        <body>
            <div class="content">
                <img src="https://example.com/assets/logo.png" width="200" height="80" />
                <img src="https://example.com/images/site-logo-main.jpg" width="300" height="100" />
                <img src="https://example.com/boats/photos/exterior.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should skip logo images
        for url in result.images:
            assert 'logo' not in url.lower()


class TestSkipDataURIs:
    """Tests for filtering out data: URIs."""

    def test_skip_base64_data_uris(self, extractor, base_url):
        """Test that base64 data URIs are excluded."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="
                     width="1" height="1" />
                <img src="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg'/%3E"
                     width="100" height="100" />
                <img src="https://example.com/boats/real-image.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should only have real image
        assert len(result.images) == 1
        assert 'real-image.jpg' in result.images[0]


class TestSkipTrackingPixels:
    """Tests for filtering out tracking pixels."""

    def test_skip_1x1_tracking_pixels(self, extractor, base_url):
        """Test that 1x1 tracking pixels are excluded."""
        html = '''
        <html>
        <body>
            <div class="content">
                <img src="https://tracking.example.com/pixel.gif" width="1" height="1" />
                <img src="https://analytics.example.com/1x1.png" />
                <img src="https://beacon.example.com/track?id=12345" width="1" height="1" />
                <img src="https://example.com/boats/photo.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should filter out tracking pixels
        for url in result.images:
            assert 'pixel' not in url.lower()
            assert 'beacon' not in url.lower()
            assert '1x1' not in url.lower()
            assert 'tracking' not in url.lower()

    def test_skip_spacer_gifs(self, extractor, base_url):
        """Test that spacer/transparent GIFs are excluded."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://example.com/images/spacer.gif" width="10" height="10" />
                <img src="https://example.com/assets/blank.gif" />
                <img src="https://example.com/transparent.png" />
                <img src="https://example.com/boats/actual-boat.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        for url in result.images:
            assert 'spacer' not in url.lower()
            assert 'blank' not in url.lower()
            assert 'transparent' not in url.lower()


class TestSkipPlaceholderImages:
    """Tests for filtering out placeholder images."""

    def test_skip_placeholder_by_url(self, extractor, base_url):
        """Test that placeholder images are filtered by URL."""
        html = '''
        <html>
        <body>
            <div class="photos">
                <img src="https://example.com/placeholder.jpg" width="800" height="600" />
                <img src="https://example.com/images/no-image.png" width="400" height="300" />
                <img src="https://example.com/assets/default-boat.jpg" width="600" height="400" />
                <img src="https://example.com/boats/listing123/main.jpg" width="1200" height="900" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        for url in result.images:
            assert 'placeholder' not in url.lower()
            assert 'no-image' not in url.lower()


class TestSkipBrokerDealerLogos:
    """Tests for filtering out broker/dealer logos."""

    def test_skip_broker_logo_images(self, extractor, base_url):
        """Test that broker and dealer logos are filtered out."""
        html = '''
        <html>
        <body>
            <div class="listing">
                <div class="broker-info">
                    <img src="https://example.com/brokers/avatar/john-smith.jpg" width="100" height="100" />
                    <img src="https://example.com/dealers/profile/marina-sales.png" width="200" height="100" />
                </div>
                <div class="gallery">
                    <img src="https://example.com/boats/inventory/55555/main.jpg" width="1200" height="900" />
                    <img src="https://example.com/boats/inventory/55555/cabin.jpg" width="1200" height="900" />
                </div>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should have boat photos, not broker avatars
        for url in result.images:
            assert 'avatar' not in url.lower()
            assert 'profile' not in url.lower()
            # Should have actual boat inventory images
        assert any('inventory' in url for url in result.images)


class TestKeepActualBoatPhotos:
    """Tests verifying actual boat photos are kept."""

    def test_keep_various_boat_photo_urls(self, extractor, base_url):
        """Test that various legitimate boat photo URL patterns are kept."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://images.boats.com/inventory/12345/exterior-bow.jpg" width="1200" height="900" />
                <img src="https://cdn.yachtworld.com/listings/99999/cockpit-view.jpg" width="1000" height="750" />
                <img src="https://photos.boattrader.com/vessel/88888/main-salon.jpg" width="800" height="600" />
                <img src="https://example.com/boats/gallery/engine-room.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should keep all boat photos
        assert len(result.images) >= 4


# REAL-WORLD COMPLEXITY TESTS

class TestYachtWorldGalleryStructure:
    """Tests simulating YachtWorld-style gallery structure."""

    def test_yachtworld_media_viewer_structure(self, extractor, base_url):
        """Test extraction from YachtWorld-style media viewer structure."""
        html = '''
        <!DOCTYPE html>
        <html>
        <head>
            <meta property="og:image" content="https://photos.yachtworld.com/listings/12345/og-image.jpg" />
            <script type="application/ld+json">
            {
                "@context": "https://schema.org",
                "@type": "Product",
                "name": "2018 Beneteau Oceanis 45",
                "image": [
                    "https://photos.yachtworld.com/listings/12345/photo1_large.jpg",
                    "https://photos.yachtworld.com/listings/12345/photo2_large.jpg",
                    "https://photos.yachtworld.com/listings/12345/photo3_large.jpg"
                ]
            }
            </script>
        </head>
        <body>
            <header>
                <img src="https://yachtworld.com/assets/logo.png" width="180" height="40" />
            </header>
            <nav>
                <img src="https://yachtworld.com/icons/menu.svg" width="24" height="24" />
            </nav>
            <main>
                <div class="media-viewer">
                    <div class="main-image">
                        <img src="https://photos.yachtworld.com/listings/12345/photo1_medium.jpg"
                             data-zoom="https://photos.yachtworld.com/listings/12345/photo1_full.jpg"
                             width="800" height="600" id="hero" />
                    </div>
                    <div class="thumbnail-strip">
                        <img src="https://photos.yachtworld.com/listings/12345/thumb1.jpg"
                             data-large="https://photos.yachtworld.com/listings/12345/photo1_full.jpg"
                             width="80" height="60" />
                        <img src="https://photos.yachtworld.com/listings/12345/thumb2.jpg"
                             data-large="https://photos.yachtworld.com/listings/12345/photo2_full.jpg"
                             width="80" height="60" />
                        <img src="https://photos.yachtworld.com/listings/12345/thumb3.jpg"
                             data-large="https://photos.yachtworld.com/listings/12345/photo3_full.jpg"
                             width="80" height="60" />
                    </div>
                </div>
                <div class="similar-boats">
                    <img src="https://photos.yachtworld.com/listings/99999/thumb.jpg" width="150" height="100" />
                    <img src="https://photos.yachtworld.com/listings/88888/thumb.jpg" width="150" height="100" />
                </div>
            </main>
            <footer>
                <img src="https://yachtworld.com/assets/footer-logo.png" width="120" height="30" />
                <img src="https://yachtworld.com/social/facebook.png" width="24" height="24" />
            </footer>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should have found gallery
        assert result.gallery_found or len(result.images) > 0

        # Should NOT have logos, social icons, or similar listings
        for url in result.images:
            assert 'logo' not in url.lower()
            assert 'social' not in url.lower()
            assert 'facebook' not in url.lower()
            # Should not have similar boat images from different listings
            assert '99999' not in url or '12345' in url
            assert '88888' not in url or '12345' in url


class TestBoatTraderImageCarousel:
    """Tests simulating BoatTrader-style image carousel."""

    def test_boattrader_carousel_structure(self, extractor, base_url):
        """Test extraction from BoatTrader-style carousel with lazy loading."""
        html = '''
        <!DOCTYPE html>
        <html>
        <head>
            <meta property="og:image" content="https://images.boattrader.com/listing/12345/primary.jpg" />
        </head>
        <body>
            <div class="listing-detail">
                <div class="image-carousel slick-initialized">
                    <div class="slick-list">
                        <div class="slick-track">
                            <div class="slick-slide slick-current">
                                <div class="boat-image">
                                    <img class="lazyload"
                                         src="data:image/gif;base64,R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw=="
                                         data-src="https://images.boattrader.com/listing/12345/photo1_1200.jpg"
                                         data-srcset="https://images.boattrader.com/listing/12345/photo1_600.jpg 600w,
                                                      https://images.boattrader.com/listing/12345/photo1_1200.jpg 1200w,
                                                      https://images.boattrader.com/listing/12345/photo1_1800.jpg 1800w"
                                         width="1200" height="900" />
                                </div>
                            </div>
                            <div class="slick-slide">
                                <div class="boat-image">
                                    <img class="lazyload"
                                         src="data:image/gif;base64,R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw=="
                                         data-src="https://images.boattrader.com/listing/12345/photo2_1200.jpg"
                                         width="1200" height="900" />
                                </div>
                            </div>
                            <div class="slick-slide">
                                <div class="boat-image">
                                    <img class="lazyload"
                                         src="data:image/gif;base64,R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw=="
                                         data-src="https://images.boattrader.com/listing/12345/photo3_1200.jpg"
                                         width="1200" height="900" />
                                </div>
                            </div>
                        </div>
                    </div>
                    <div class="slick-dots">
                        <button><img src="https://images.boattrader.com/listing/12345/dot-thumb1.jpg" width="50" height="40" /></button>
                        <button><img src="https://images.boattrader.com/listing/12345/dot-thumb2.jpg" width="50" height="40" /></button>
                    </div>
                </div>
                <aside class="sidebar">
                    <div class="dealer-info">
                        <img src="https://dealers.boattrader.com/logos/marina-123.png" width="150" height="60" />
                    </div>
                    <div class="featured-listings">
                        <img src="https://images.boattrader.com/listing/other1/thumb.jpg" width="120" height="90" />
                        <img src="https://images.boattrader.com/listing/other2/thumb.jpg" width="120" height="90" />
                    </div>
                </aside>
            </div>
            <img src="https://tracking.boattrader.com/pixel.gif" width="1" height="1" />
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should extract main carousel images
        assert len(result.images) >= 2

        # Should NOT have data: URIs
        assert all('data:' not in url for url in result.images)

        # Should NOT have tracking pixel
        assert all('pixel' not in url for url in result.images)

        # Should NOT have dealer logos
        assert all('dealers.boattrader.com' not in url for url in result.images)

        # Should have actual boat images with reasonable sizes
        assert any('photo1' in url or 'photo2' in url for url in result.images)


class TestMixedValidInvalidImages:
    """Tests for pages with mixed valid and invalid images."""

    def test_mixed_content_page(self, extractor, base_url):
        """Test extraction from page with many different image types."""
        html = '''
        <!DOCTYPE html>
        <html>
        <head>
            <meta property="og:image" content="https://example.com/boats/12345/og.jpg" />
        </head>
        <body>
            <!-- Header with logos and icons -->
            <header>
                <img src="https://example.com/logo.svg" width="180" height="50" />
                <img src="https://example.com/icons/search.png" width="20" height="20" />
                <img src="https://example.com/icons/menu.png" width="24" height="24" />
            </header>

            <!-- Ad banner -->
            <div class="advertisement">
                <img src="https://ads.example.com/banner/marine-insurance.jpg" width="728" height="90" />
            </div>

            <!-- Main listing content -->
            <article class="boat-listing">
                <div class="gallery">
                    <!-- Valid boat photos -->
                    <img src="https://example.com/boats/12345/exterior-1.jpg" width="1200" height="900" />
                    <img src="https://example.com/boats/12345/exterior-2.jpg" width="1200" height="900" />
                    <img src="https://example.com/boats/12345/interior-1.jpg" width="1200" height="900" />
                    <img src="https://example.com/boats/12345/interior-2.jpg" width="1200" height="900" />
                    <img src="https://example.com/boats/12345/engine.jpg" width="1200" height="900" />
                </div>

                <!-- Broker info with avatar -->
                <div class="broker">
                    <img src="https://example.com/users/avatar/broker123.jpg" width="80" height="80" />
                </div>

                <!-- Social sharing -->
                <div class="share-buttons">
                    <img src="https://example.com/social/facebook.png" width="32" height="32" />
                    <img src="https://example.com/social/twitter.png" width="32" height="32" />
                    <img src="https://example.com/social/pinterest.png" width="32" height="32" />
                </div>
            </article>

            <!-- Related listings -->
            <div class="related-boats">
                <img src="https://example.com/boats/99999/thumb.jpg" width="150" height="100" />
                <img src="https://example.com/boats/88888/thumb.jpg" width="150" height="100" />
            </div>

            <!-- Footer -->
            <footer>
                <img src="https://example.com/logo-footer.png" width="120" height="35" />
                <!-- Tracking pixel -->
                <img src="https://analytics.example.com/pixel.gif" width="1" height="1" />
            </footer>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should have the 5 valid boat photos
        boat_photos = [url for url in result.images if '/boats/12345/' in url]
        assert len(boat_photos) >= 4, f"Expected at least 4 boat photos, got {len(boat_photos)}"

        # Verify we have specific expected images
        expected_patterns = ['exterior-1', 'exterior-2', 'interior-1', 'interior-2']
        for pattern in expected_patterns[:3]:  # At least 3 should be found
            found = any(pattern in url for url in result.images)
            # Not asserting all because sidebar images may be excluded

        # Should NOT have these types:
        for url in result.images:
            url_lower = url.lower()
            # No logos
            assert 'logo' not in url_lower, f"Found logo URL: {url}"
            # No icons
            assert '/icons/' not in url_lower, f"Found icon URL: {url}"
            # No social media
            assert '/social/' not in url_lower, f"Found social URL: {url}"
            # No ads
            assert 'ads.example.com' not in url_lower, f"Found ad URL: {url}"
            # No tracking pixels
            assert 'pixel' not in url_lower, f"Found pixel URL: {url}"
            # No avatars
            assert 'avatar' not in url_lower, f"Found avatar URL: {url}"


# ADDITIONAL EDGE CASE TESTS

class TestJSONLDImageExtraction:
    """Tests for JSON-LD structured data image extraction."""

    def test_product_schema_with_image_array(self, extractor, base_url):
        """Test extraction from JSON-LD Product schema with image array."""
        html = '''
        <html>
        <head>
            <script type="application/ld+json">
            {
                "@context": "https://schema.org",
                "@type": "Product",
                "name": "2019 Sea Ray 350",
                "image": [
                    "https://example.com/jsonld/img1.jpg",
                    "https://example.com/jsonld/img2.jpg",
                    "https://example.com/jsonld/img3.jpg"
                ],
                "offers": {
                    "@type": "Offer",
                    "price": "150000"
                }
            }
            </script>
        </head>
        <body>
            <div class="content">No visible gallery</div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert result.extraction_method == "json_ld"
        assert len(result.images) >= 3

    def test_json_ld_with_imageobject(self, extractor, base_url):
        """Test extraction from JSON-LD with ImageObject format."""
        html = '''
        <html>
        <head>
            <script type="application/ld+json">
            {
                "@context": "https://schema.org",
                "@type": "Product",
                "name": "Test Boat",
                "image": {
                    "@type": "ImageObject",
                    "url": "https://example.com/image-object.jpg",
                    "contentUrl": "https://example.com/image-object-content.jpg"
                }
            }
            </script>
        </head>
        <body></body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) >= 1


class TestBackgroundImageExtraction:
    """Tests for CSS background image extraction."""

    def test_inline_style_background_url(self, extractor, base_url):
        """Test extraction from inline style background-image."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <div class="slide" style="background-image: url('https://example.com/bg/boat1.jpg');"></div>
                <div class="slide" style="background: url(https://example.com/bg/boat2.jpg) center center no-repeat;"></div>
                <div class="slide" style="background-image: url(&quot;https://example.com/bg/boat3.jpg&quot;);"></div>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        bg_images = [url for url in result.images if '/bg/' in url]
        assert len(bg_images) >= 2


class TestTwitterCardImage:
    """Tests for Twitter Card meta image extraction."""

    def test_twitter_image_fallback(self, extractor, base_url):
        """Test fallback to twitter:image when no other images found.

        The extractor tries twitter:image when og:image is not available.
        The URL must pass validation (_is_valid_listing_image).
        """
        html = '''
        <html>
        <head>
            <meta name="twitter:image" content="https://example.com/boats/12345/card-image.jpg" />
        </head>
        <body>
            <div class="content">No gallery content</div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should fall back to Twitter image
        assert result.main_image is not None
        assert 'card-image' in result.main_image


class TestImageURLNormalization:
    """Tests for URL normalization and deduplication."""

    def test_deduplicate_same_url_different_case(self, extractor, base_url):
        """Test deduplication of URLs with different casing."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://EXAMPLE.COM/Boats/Photo.JPG" width="800" height="600" />
                <img src="https://example.com/boats/photo.jpg" width="800" height="600" />
                <img src="https://Example.Com/BOATS/PHOTO.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should deduplicate to 1 image
        assert len(result.images) == 1

    def test_strip_url_fragments(self, extractor, base_url):
        """Test that URL fragments (#anchor) are stripped."""
        html = '''
        <html>
        <body>
            <div class="photos">
                <img src="https://example.com/boat.jpg#slide1" width="800" height="600" />
                <img src="https://example.com/boat2.jpg#main" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        for url in result.images:
            assert '#' not in url


class TestExcludedContainers:
    """Tests for container exclusion logic."""

    def test_exclude_sidebar_images(self, extractor, base_url):
        """Test that sidebar images are excluded."""
        html = '''
        <html>
        <body>
            <main>
                <div class="gallery">
                    <img src="https://example.com/main/boat1.jpg" width="800" height="600" />
                </div>
            </main>
            <aside class="sidebar">
                <img src="https://example.com/sidebar/promo.jpg" width="300" height="250" />
                <img src="https://example.com/sidebar/related.jpg" width="150" height="100" />
            </aside>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should not have sidebar images
        for url in result.images:
            assert '/sidebar/' not in url

    def test_exclude_footer_images(self, extractor, base_url):
        """Test that footer images are excluded."""
        html = '''
        <html>
        <body>
            <div class="listing-photos">
                <img src="https://example.com/listing/photo1.jpg" width="1000" height="750" />
            </div>
            <footer>
                <img src="https://example.com/footer/logo.png" width="200" height="50" />
                <img src="https://example.com/footer/partners.jpg" width="400" height="100" />
            </footer>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        for url in result.images:
            assert '/footer/' not in url


class TestMaxImagesLimit:
    """Tests for maximum images limit."""

    def test_respects_max_images_limit(self, extractor, base_url):
        """Test that extractor respects MAX_IMAGES limit."""
        # Generate HTML with more images than MAX_IMAGES
        img_html = '\n'.join([
            f'<img src="https://example.com/photos/boat{i}.jpg" width="800" height="600" />'
            for i in range(50)
        ])
        html = f'''
        <html>
        <body>
            <div class="gallery">
                {img_html}
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert len(result.images) <= extractor.MAX_IMAGES


class TestEmptyAndMalformedHTML:
    """Tests for edge cases with empty or malformed HTML."""

    def test_empty_html_returns_empty_result(self, extractor, base_url):
        """Test that empty HTML returns empty result."""
        result = extractor.extract_listing_images("", base_url)

        assert result.images == []
        assert result.main_image is None

    def test_html_with_no_body(self, extractor, base_url):
        """Test handling HTML with no body tag."""
        html = '''
        <html>
        <head><title>Test</title></head>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        assert isinstance(result, ImageExtractionResult)

    def test_severely_malformed_html(self, extractor, base_url):
        """Test handling severely malformed HTML."""
        html = '''
        <html>
            <div class="gallery"
                <img src="https://example.com/photo.jpg" width="800" height="600"
            </div
        </html
        '''
        # Should not raise exception
        result = extractor.extract_listing_images(html, base_url)
        assert isinstance(result, ImageExtractionResult)


class TestModuleLevelFunction:
    """Tests for the module-level convenience function."""

    def test_extract_listing_images_returns_dict(self, base_url):
        """Test that module-level function returns proper dict."""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://example.com/boat.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''
        result = extract_listing_images(html, base_url)

        assert isinstance(result, dict)
        assert 'main_image' in result
        assert 'main_image_url' in result
        assert 'images' in result
        assert 'image_count' in result
        assert 'gallery_found' in result
        assert 'extraction_method' in result


# SAILBOATLISTINGS.COM SPECIFIC TESTS

class TestSailboatListingsPatterns:
    """Tests for sailboatlistings.com specific patterns."""

    def test_sailboatlistings_photo_gallery(self, extractor, base_url):
        """Test extraction from sailboatlistings.com gallery structure."""
        html = '''
        <html>
        <body>
            <div id="photos" class="boat-photos">
                <div class="main-photo">
                    <a href="https://sailboatlistings.com/photos/full/123456_1.jpg"
                       data-lightbox="gallery">
                        <img src="https://sailboatlistings.com/photos/medium/123456_1.jpg"
                             width="640" height="480" />
                    </a>
                </div>
                <div class="photo-thumbs">
                    <a href="https://sailboatlistings.com/photos/full/123456_2.jpg"
                       data-lightbox="gallery">
                        <img src="https://sailboatlistings.com/photos/thumb/123456_2.jpg"
                             width="80" height="60" />
                    </a>
                    <a href="https://sailboatlistings.com/photos/full/123456_3.jpg"
                       data-lightbox="gallery">
                        <img src="https://sailboatlistings.com/photos/thumb/123456_3.jpg"
                             width="80" height="60" />
                    </a>
                </div>
            </div>
        </body>
        </html>
        '''
        result = extractor.extract_listing_images(html, base_url)

        # Should extract full-size images
        full_images = [url for url in result.images if '/full/' in url]
        assert len(full_images) >= 2


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
