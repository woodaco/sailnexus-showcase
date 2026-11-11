from __future__ import annotations

import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from integrations.anti_bot.classifier import ResponseClass, ResponseClassifier


@pytest.fixture
def clf():
    return ResponseClassifier()


def _cf_challenge_with_boat_keywords() -> str:
    return (
        '<!DOCTYPE html><html><head>'
        '<title>Just a Moment</title>'
        '<meta name="description" content="sailboats yachts marina boats for sale">'
        '</head><body>'
        '<div id="challenge-form"><script src="/cdn-cgi/challenge-platform/h/b/"></script></div>'
        '</body></html>'
    ) + ("X" * 2000)


def _real_boat_page() -> str:
    return (
        '<html><head>'
        '<title>2013 Beneteau Oceanis 45 for Sale</title>'
        '</head><body>'
        '<main><h1>2013 Beneteau Oceanis 45</h1>'
        '<p>Location: Newport, RI. Price: $289,000.</p>'
        '<p>This yacht has diesel auxiliary, sloop rig, fiberglass hull.</p>'
        '</main></body></html>'
    ) + ("X" * 10000)


def test_cloudflare_challenge_with_boat_keywords_classifies_as_cloudflare(clf):
    result = clf.classify(_cf_challenge_with_boat_keywords(), status_code=403)
    assert result == ResponseClass.CLOUDFLARE


def test_cloudflare_header_hint_alone_is_decisive(clf):
    html = _real_boat_page()
    result = clf.classify(html, status_code=200, headers={"cf-mitigated": "challenge"})
    assert result == ResponseClass.CLOUDFLARE


def test_cloudflare_cf_ray_header_triggers_detection(clf):
    html = _real_boat_page()
    result = clf.classify(html, status_code=200, headers={"cf-chl-bypass": "1"})
    assert result == ResponseClass.CLOUDFLARE


def test_positive_content_without_cf_markers_classifies_ok(clf):
    result = clf.classify(_real_boat_page(), status_code=200)
    assert result == ResponseClass.OK


def test_empty_response_classifies_empty(clf):
    assert clf.classify("", status_code=200) == ResponseClass.EMPTY
    assert clf.classify(None, status_code=200) == ResponseClass.EMPTY
    assert clf.classify("<html></html>", status_code=200) == ResponseClass.EMPTY


def test_chromium_error_page_classifies_error(clf):
    html = (
        "<html><body>This site can't be reached. "
        "ERR_CONNECTION_REFUSED. Copyright 2026 The Chromium Authors."
        "</body></html>"
    ) + "X" * 1000
    assert clf.classify(html, status_code=200) == ResponseClass.ERROR_PAGE


def test_dns_error_classifies_error(clf):
    html = "<html><body>DNS_PROBE_FINISHED_NXDOMAIN</body></html>" + "X" * 1000
    assert clf.classify(html, status_code=200) == ResponseClass.ERROR_PAGE


def test_bot_wall_classifies_bot_detection(clf):
    html = "<html><body>automated traffic detected" + "X" * 1000 + "</body></html>"
    assert clf.classify(html, status_code=403) == ResponseClass.BOT_DETECTION


def test_geo_block_classifies_geo(clf):
    html = "<html><body>This content is not available in your area" + "X" * 1000 + "</body></html>"
    assert clf.classify(html, status_code=451) == ResponseClass.GEO_BLOCK


def test_status_429_alone_classifies_rate_limit(clf):
    html = _real_boat_page()
    assert clf.classify(html, status_code=429) == ResponseClass.RATE_LIMIT


def test_explicit_rate_limit_text_classifies_rate_limit(clf):
    html = "<html><body>too many requests from your ip" + "X" * 1000 + "</body></html>"
    assert clf.classify(html, status_code=200) == ResponseClass.RATE_LIMIT


def test_retryable_with_flaresolverr_only_for_cf_and_bot(clf):
    assert clf.is_retryable_with_flaresolverr(ResponseClass.CLOUDFLARE)
    assert clf.is_retryable_with_flaresolverr(ResponseClass.BOT_DETECTION)
    assert not clf.is_retryable_with_flaresolverr(ResponseClass.GEO_BLOCK)
    assert not clf.is_retryable_with_flaresolverr(ResponseClass.RATE_LIMIT)
    assert not clf.is_retryable_with_flaresolverr(ResponseClass.ERROR_PAGE)
    assert not clf.is_retryable_with_flaresolverr(ResponseClass.EMPTY)


def test_retryable_with_proxy_rotation_excludes_cloudflare(clf):
    assert not clf.is_retryable_with_proxy_rotation(ResponseClass.CLOUDFLARE)
    assert clf.is_retryable_with_proxy_rotation(ResponseClass.GEO_BLOCK)
    assert clf.is_retryable_with_proxy_rotation(ResponseClass.RATE_LIMIT)
    assert clf.is_retryable_with_proxy_rotation(ResponseClass.BOT_DETECTION)


def test_is_success_only_for_ok(clf):
    assert clf.is_success(ResponseClass.OK) is True
    for cls in [c for c in ResponseClass if c != ResponseClass.OK]:
        assert clf.is_success(cls) is False, f"{cls} should not be success"


def test_just_a_moment_title_on_big_page_is_still_flagged_by_structural(clf):
    html = (
        '<html><head><title>Just a moment</title></head><body>'
        '<script src="/cdn-cgi/challenge-platform/orchestrate/chl_page/v1"></script>'
        + ("<p>padding</p>" * 10000)
        + '</body></html>'
    )
    assert clf.classify(html, status_code=200) == ResponseClass.CLOUDFLARE
