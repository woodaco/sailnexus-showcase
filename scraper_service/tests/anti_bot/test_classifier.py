"""
Unit tests for ResponseClassifier.

The single most important test: a Cloudflare challenge page whose <head>
mentions "sailboat"/"yacht"/"marina" MUST classify as CLOUDFLARE, not OK.
This is exactly the false negative the legacy is_cloudflare_protected
exhibited and the reason real challenge HTML was being fed to the
extractor.
"""
import pytest

from integrations.anti_bot.classifier import ResponseClass, ResponseClassifier


@pytest.fixture
def classifier():
    return ResponseClassifier(min_body_size=500)


class TestEmptyAndError:
    def test_none_html_is_empty(self, classifier):
        assert classifier.classify(None) == ResponseClass.EMPTY

    def test_short_html_is_empty(self, classifier):
        assert classifier.classify("<html></html>") == ResponseClass.EMPTY

    def test_chromium_error_page_detected(self, classifier):
        html = (
            "<html><body>This site can't be reached. The webpage at "
            "https://example.com might be temporarily down. "
            "Copyright 2024 The Chromium Authors. All rights reserved. "
            "ERR_CONNECTION_TIMED_OUT</body></html>"
        ) + "x" * 1000
        assert classifier.classify(html) == ResponseClass.ERROR_PAGE

    def test_dns_failure_page(self, classifier):
        html = (
            "<html><body>DNS_PROBE_FINISHED_NXDOMAIN. This webpage is not available. "
            + "x" * 1000
            + "</body></html>"
        )
        assert classifier.classify(html) == ResponseClass.ERROR_PAGE


class TestCloudflareDetection:
    def test_cloudflare_structural_marker_wins_over_boat_keywords(self, classifier):
        """THE regression test — challenge page with boat keywords in head."""
        html = (
            "<html><head><title>YachtWorld — Sailboats & Yachts for Sale | Marina Directory</title>"
            '<meta name="description" content="Browse thousands of sailboat, yacht, and catamaran '
            'listings. Find your next vessel at Marina listings."></head><body>'
            '<div id="challenge-form" class="cf-challenge"></div>'
            '<script src="/cdn-cgi/challenge-platform/h/g/orchestrate/jsch/v1"></script>'
            '<p>ketch sloop cutter schooner sailboat yacht catamaran monohull</p>'
            + "x" * 5000
            + "</body></html>"
        )
        assert classifier.classify(html) == ResponseClass.CLOUDFLARE

    def test_cloudflare_just_a_moment_title(self, classifier):
        html = (
            "<html><head><title>Just a moment</title></head><body>"
            "<p>Please wait while we verify your browser. Cloudflare check in progress.</p>"
            + "x" * 500
            + "</body></html>"
        )
        assert classifier.classify(html) == ResponseClass.CLOUDFLARE

    def test_cloudflare_data_ray_marker(self, classifier):
        html = "<html><body>" + "x" * 5000 + ' data-ray="abc123xyz"' + "x" * 500 + "</body></html>"
        assert classifier.classify(html) == ResponseClass.CLOUDFLARE

    def test_cloudflare_header_detected(self, classifier):
        html = "<html><body>" + "x" * 1000 + "</body></html>"
        headers = {"cf-mitigated": "challenge", "server": "cloudflare"}
        assert classifier.classify(html, status_code=503, headers=headers) == ResponseClass.CLOUDFLARE

    def test_large_legitimate_boat_page_is_ok(self, classifier):
        """276 KB real boat page — no CF markers → OK (avoids false positive)."""
        body = (
            "<html><head><title>2020 Beneteau Oceanis 46.1 for sale</title></head><body>"
            "<h1>Beneteau Oceanis 46.1</h1>"
            "<p>Length overall: 46.7 ft. Beam: 14.7 ft. Draft: 7.4 ft.</p>"
            "<p>Hull material: fiberglass. Keel type: fin. Displacement: 24,000 lbs.</p>"
            "<p>Sail area: 1200 sqft. Engine: Yanmar 57hp. Fuel capacity: 53 gal.</p>"
        )
        body += "x" * 280000  # Pad to ~280KB
        body += "</body></html>"
        assert classifier.classify(body) == ResponseClass.OK


class TestBotDetection:
    def test_automated_traffic_phrase(self, classifier):
        html = (
            "<html><body><h1>Access Denied</h1>"
            "<p>Automated traffic detected from your network. Please verify you are human to continue.</p>"
            + "x" * 600
            + "</body></html>"
        )
        assert classifier.classify(html) == ResponseClass.BOT_DETECTION

    def test_perimeterx_block(self, classifier):
        html = "<html><body>PerimeterX Block reference 12345" + "x" * 1000 + "</body></html>"
        assert classifier.classify(html) == ResponseClass.BOT_DETECTION

    def test_datadome_captcha(self, classifier):
        html = "<html><body>DataDome captcha required to continue." + "x" * 1000 + "</body></html>"
        assert classifier.classify(html) == ResponseClass.BOT_DETECTION


class TestGeoBlocking:
    def test_non_us_visitor_phrase(self, classifier):
        html = (
            "<html><body><h1>Content not available</h1>"
            "<p>We're sorry, this content is not available in your region. "
            "Please visit our international site.</p>"
            + "x" * 600
            + "</body></html>"
        )
        assert classifier.classify(html) == ResponseClass.GEO_BLOCK

    def test_blocked_in_country(self, classifier):
        html = "<html><body>This service is blocked in your country." + "x" * 600 + "</body></html>"
        assert classifier.classify(html) == ResponseClass.GEO_BLOCK


class TestRateLimit:
    def test_429_status_code_wins(self, classifier):
        html = "<html><body>" + "x" * 1000 + "</body></html>"
        assert classifier.classify(html, status_code=429) == ResponseClass.RATE_LIMIT

    def test_rate_limit_phrase(self, classifier):
        html = "<html><body>Rate limit exceeded. Please slow down." + "x" * 600 + "</body></html>"
        assert classifier.classify(html) == ResponseClass.RATE_LIMIT


class TestOk:
    def test_normal_boat_listing(self, classifier):
        html = (
            "<html><head><title>1985 Catalina 30 Sailboat For Sale</title></head>"
            "<body><h1>1985 Catalina 30</h1>"
            "<p>Length: 30 ft. Beam: 10.8 ft. Year: 1985.</p>"
            + "x" * 5000
            + "</body></html>"
        )
        assert classifier.classify(html) == ResponseClass.OK


class TestHelperMethods:
    def test_is_success(self, classifier):
        assert classifier.is_success(ResponseClass.OK)
        assert not classifier.is_success(ResponseClass.CLOUDFLARE)

    def test_flaresolverr_retry_hints(self, classifier):
        # FlareSolverr can beat CF challenges and bot walls
        assert classifier.is_retryable_with_flaresolverr(ResponseClass.CLOUDFLARE)
        assert classifier.is_retryable_with_flaresolverr(ResponseClass.BOT_DETECTION)
        # Geo-blocks and network errors are not FS's problem
        assert not classifier.is_retryable_with_flaresolverr(ResponseClass.GEO_BLOCK)
        assert not classifier.is_retryable_with_flaresolverr(ResponseClass.ERROR_PAGE)

    def test_proxy_rotation_retry_hints(self, classifier):
        assert classifier.is_retryable_with_proxy_rotation(ResponseClass.GEO_BLOCK)
        assert classifier.is_retryable_with_proxy_rotation(ResponseClass.RATE_LIMIT)
        assert classifier.is_retryable_with_proxy_rotation(ResponseClass.BOT_DETECTION)
        assert not classifier.is_retryable_with_proxy_rotation(ResponseClass.OK)
        assert not classifier.is_retryable_with_proxy_rotation(ResponseClass.CLOUDFLARE)
