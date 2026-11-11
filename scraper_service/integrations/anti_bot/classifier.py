"""
Response classifier — the one source of truth for deciding whether an
HTTP response body represents real content, a bot wall, a Cloudflare
challenge, a geo-block, a rate limit, or an error page.

CRITICAL ORDERING FIX (F3 in the audit): Cloudflare structural markers are
checked BEFORE any "positive boat content" heuristic. Cloudflare challenge
pages on boats.com / yachtworld.com render a skeleton with the site's
<title> and meta description in the <head>, which happens to mention
"sailboat"/"yacht"/"marina" — the legacy code short-circuited on those
and classified challenge pages as legitimate, feeding garbage to the
extractor. This module never does that.

The classifier is a pure class: no I/O, no module globals, no state.
It's safe to call from any thread or coroutine.
"""
from __future__ import annotations

import logging
import re
from enum import Enum
from typing import Mapping, Optional

logger = logging.getLogger(__name__)


class ResponseClass(str, Enum):
    """Classification of an HTTP response body.

    Ordered from "definitely good" to "definitely bad". Callers compare
    with `result.classification == ResponseClass.OK` before treating the
    response as real content.
    """
    OK = "ok"
    EMPTY = "empty"
    ERROR_PAGE = "browser_error_page"
    CLOUDFLARE = "cloudflare_challenge"
    BOT_DETECTION = "bot_detection"
    GEO_BLOCK = "geo_block"
    RATE_LIMIT = "rate_limit"


# Detection pattern sets — every pattern here is DEFINITIVE. We never match
# generic words like "protection" or "blocked" because they false-positive
# on legitimate boat pages ("hull protection", "blocked view of marina", ...).

# Cloudflare structural markers — presence is PROOF of a challenge page.
# Checked BEFORE any positive content heuristic.
_CLOUDFLARE_STRUCTURAL_MARKERS = (
    "cdn-cgi/challenge-platform",
    'id="challenge-form"',
    'id="cf-challenge-hcaptcha-wrapper"',
    "_cf_chl_opt",
    "cf-browser-verification",
    'data-ray="',
)

# Cloudflare response headers that indicate a challenge/mitigation.
_CLOUDFLARE_HEADER_VALUES = {
    "cf-mitigated": "challenge",  # cf-mitigated: challenge
}
_CLOUDFLARE_HEADER_KEYS = ("cf-challenge", "cf-chl-bypass", "x-cf-error-codes")

# Cloudflare challenge titles — only meaningful on small pages, but we
# check them anywhere as a secondary signal.
_CLOUDFLARE_TITLE_PATTERNS = (
    "<title>just a moment</title>",
    "<title>attention required</title>",
    "<title>access denied</title>",
    "<title>just a moment...</title>",
)

# Browser/network error pages (Chromium/Firefox unreachable, DNS failure, etc.)
_CHROMIUM_COPYRIGHT = re.compile(r"Copyright 20\d{2} The Chromium Authors")
_BROWSER_ERROR_TEXT = (
    "this site can't be reached",
    "this page can't be loaded",
    "this site can't provide a secure connection",
    "err_connection_refused",
    "err_connection_timed_out",
    "err_name_not_resolved",
    "err_connection_reset",
    "err_ssl_protocol_error",
    "err_cert_authority_invalid",
    "net::err_",
    "dns_probe_finished_nxdomain",
)

# Non-Cloudflare bot walls — full phrases only, no generic words.
_BOT_WALL_PATTERNS = (
    "automated traffic detected",
    "suspicious activity from your network",
    "verify you are human to continue",
    "captcha verification required",
    "bot detected",
    "access has been denied",
    "please complete the security check",
    "perimeterx block",
    "datadome captcha",
    "incapsula incident",
    "are you a human",
    "you have been blocked",
)

# Geo-blocking — full phrases that only appear on regional restriction pages.
_GEO_BLOCK_PATTERNS = (
    "non-us visitor",
    "non us visitor",
    "not available in your region",
    "not available in your country",
    "unavailable in your region",
    "geographic restriction",
    "geo-restricted",
    "this content is not available in your area",
    "please visit our international site",
    "this service is only available in",
    "blocked in your country",
    "visitors from your location",
    "your location does not",
)

# Rate limiting — distinct phrases, unambiguous.
_RATE_LIMIT_PATTERNS = (
    "rate limit exceeded",
    "too many requests from your ip",
    "too many requests",
    "http error 429",
)


class ResponseClassifier:
    """Pure classifier with no state. Construct once, share across calls.

    The order of checks in `classify()` is load-bearing — Cloudflare
    structural markers are checked first so challenge pages never slip
    through even if they mention boat keywords in the <head>.
    """

    def __init__(self, min_body_size: int = 500) -> None:
        """
        Args:
        min_body_size: responses smaller than this are classified as
        EMPTY. Cloudflare challenge pages are typically 5–50 KB
        and the smallest legitimate listing page we care about
        is > 10 KB, so 500 bytes is a comfortable floor for
        "nothing of substance."
        """
        self._min_body_size = min_body_size

    # -- Public API ----------------------------------------------------------

    def classify(
        self,
        html: Optional[str],
        status_code: int = 200,
        headers: Optional[Mapping[str, str]] = None,
    ) -> ResponseClass:
        """Classify an HTTP response body.

        Ordering (first match wins):
        1. EMPTY — body missing or below min_body_size
        2. ERROR_PAGE — browser/DNS/TLS failure page
        3. CLOUDFLARE — structural markers or CF headers (checked BEFORE
        any positive content heuristic)
        4. BOT_DETECTION — non-CF bot wall
        5. GEO_BLOCK — regional restriction page
        6. RATE_LIMIT — 429 or explicit rate-limit text
        7. OK — anything else
        """
        if not html or len(html) < self._min_body_size:
            return ResponseClass.EMPTY

        if self._is_browser_error_page(html):
            return ResponseClass.ERROR_PAGE

        if self._is_cloudflare_challenge(html, headers):
            return ResponseClass.CLOUDFLARE

        lowered = html.lower()

        if self._matches_any(lowered, _BOT_WALL_PATTERNS):
            return ResponseClass.BOT_DETECTION

        if self._matches_any(lowered, _GEO_BLOCK_PATTERNS):
            return ResponseClass.GEO_BLOCK

        if status_code == 429 or self._matches_any(lowered, _RATE_LIMIT_PATTERNS):
            return ResponseClass.RATE_LIMIT

        return ResponseClass.OK

    def is_success(self, cls: ResponseClass) -> bool:
        """True iff the response is real content safe to extract."""
        return cls == ResponseClass.OK

    def is_retryable_with_flaresolverr(self, cls: ResponseClass) -> bool:
        """True iff re-attempting via FlareSolverr might succeed.

        Cloudflare and non-CF bot walls are FlareSolverr's specialty.
        Geo-blocks need a different proxy, not a different solver.
        Rate limits need time, not a different client.
        Error/empty pages are network failures, not solvable by FS.
        """
        return cls in (ResponseClass.CLOUDFLARE, ResponseClass.BOT_DETECTION)

    def is_retryable_with_proxy_rotation(self, cls: ResponseClass) -> bool:
        """True iff rotating to a different proxy might succeed.

        Geo-blocks obviously. Rate limits also (fresh IP = fresh budget).
        Bot walls too (new IP reputation).
        """
        return cls in (
            ResponseClass.GEO_BLOCK,
            ResponseClass.RATE_LIMIT,
            ResponseClass.BOT_DETECTION,
        )

    # -- Internal ------------------------------------------------------------

    def _is_browser_error_page(self, html: str) -> bool:
        if _CHROMIUM_COPYRIGHT.search(html):
            return True
        lowered = html.lower()
        return self._matches_any(lowered, _BROWSER_ERROR_TEXT)

    def _is_cloudflare_challenge(
        self, html: str, headers: Optional[Mapping[str, str]]
    ) -> bool:
        # Header-based detection — most reliable.
        if headers:
            lowered_headers = {k.lower(): (v or "").lower() for k, v in headers.items()}
            for key in _CLOUDFLARE_HEADER_KEYS:
                if key in lowered_headers:
                    return True
            for key, value in _CLOUDFLARE_HEADER_VALUES.items():
                if lowered_headers.get(key, "") == value:
                    return True

        lowered_html = html.lower()

        # Structural markers — definitive.
        for marker in _CLOUDFLARE_STRUCTURAL_MARKERS:
            if marker in lowered_html:
                return True

        # Title patterns — only meaningful on small pages because a large
        # boat listing page will not have "<title>Just a moment</title>".
        if len(html) < 50000:
            for pattern in _CLOUDFLARE_TITLE_PATTERNS:
                if pattern in lowered_html:
                    return True
            # The classic "checking your browser" text with a Cloudflare mention.
            if "checking your browser" in lowered_html and "cloudflare" in lowered_html:
                return True

        return False

    @staticmethod
    def _matches_any(lowered_html: str, patterns: tuple) -> bool:
        return any(p in lowered_html for p in patterns)
