"""
tests for middleware/security_headers.py

Tests cover:
- SecurityHeadersMiddleware: header injection, request size checks, sanitization
- InputValidationMiddleware: validation rules, URL validation, data sanitization
- SecurityMetricsCollector: event recording and metric retrieval
- _sanitize_string and _contains_dangerous_content helpers
"""

import pytest
from unittest.mock import AsyncMock, Mock

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from middleware.security_headers import (
    SecurityHeadersMiddleware,
    InputValidationMiddleware,
    SecurityMetricsCollector,
    get_security_metrics,
)


# Helpers

def _make_request(path="/api/v1/test", method="GET", headers=None, query_params=None):
    """Create a mock FastAPI Request."""
    req = Mock()
    req.url = Mock()
    req.url.path = path
    req.method = method
    req.headers = headers or {}
    req.query_params = query_params or {}
    req.path_params = {}
    req.client = Mock()
    req.client.host = "127.0.0.1"
    req.state = Mock(spec=[])
    return req


# SecurityHeadersMiddleware Tests

class TestSecurityHeadersMiddleware:
    """Tests for the SecurityHeadersMiddleware."""

    @pytest.mark.asyncio
    async def test_security_headers_added_to_response(self):
        """Response should contain standard security headers."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request()
        response = Mock(headers={})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        assert "X-Frame-Options" in resp.headers
        assert resp.headers["X-Frame-Options"] == "DENY"
        assert "X-Content-Type-Options" in resp.headers
        assert resp.headers["X-Content-Type-Options"] == "nosniff"

    @pytest.mark.asyncio
    async def test_xss_protection_header(self):
        """X-XSS-Protection header should be present."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request()
        response = Mock(headers={})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        assert resp.headers["X-XSS-Protection"] == "1; mode=block"

    @pytest.mark.asyncio
    async def test_referrer_policy_header(self):
        """Referrer-Policy header should be present and correct."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request()
        response = Mock(headers={})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        assert resp.headers["Referrer-Policy"] == "strict-origin-when-cross-origin"

    @pytest.mark.asyncio
    async def test_permissions_policy_header(self):
        """Permissions-Policy header should disable dangerous features."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request()
        response = Mock(headers={})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        assert "camera=()" in resp.headers["Permissions-Policy"]

    @pytest.mark.asyncio
    async def test_content_security_policy_header(self):
        """CSP header should be present with default-src."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request()
        response = Mock(headers={})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        assert "default-src 'self'" in resp.headers["Content-Security-Policy"]

    @pytest.mark.asyncio
    async def test_server_header_overridden(self):
        """Server header should be overridden to our custom value."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request()
        response = Mock(headers={"server": "nginx"})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        assert resp.headers["Server"] == "Python-Scraper/2.0"

    @pytest.mark.asyncio
    async def test_request_too_large_returns_413(self):
        """Requests exceeding max_request_size should be rejected with 413."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request(headers={"content-length": str(11 * 1024 * 1024)})
        call_next = AsyncMock()
        resp = await mw.dispatch(req, call_next)
        assert resp.status_code == 413
        call_next.assert_not_awaited()

    @pytest.mark.asyncio
    async def test_request_at_limit_passes(self):
        """Requests exactly at max_request_size should be allowed."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request(headers={"content-length": str(10 * 1024 * 1024)})
        response = Mock(headers={})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        call_next.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_request_without_content_length_passes(self):
        """Requests without content-length should pass through."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        req = _make_request()
        response = Mock(headers={})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        call_next.assert_awaited_once()

    def test_build_csp(self):
        """CSP should contain all required directives."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        csp = mw._build_csp()
        assert "default-src 'self'" in csp
        assert "script-src" in csp
        assert "frame-ancestors 'none'" in csp

    def test_sanitize_string_html_escape(self):
        """HTML entities should be escaped."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        result = mw._sanitize_string("<b>bold</b>")
        assert "<" not in result or "&lt;" in result

    def test_sanitize_string_removes_sql_injection(self):
        """SQL injection patterns should be stripped."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        result = mw._sanitize_string("'; DROP TABLE users; --")
        assert "DROP" not in result

    def test_sanitize_string_removes_script_tag(self):
        """Script tags should be removed."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        result = mw._sanitize_string("<script>alert('xss')</script>")
        assert "<script>" not in result

    def test_sanitize_string_removes_path_traversal(self):
        """Path traversal patterns should be removed."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        result = mw._sanitize_string("../../etc/passwd")
        assert "../" not in result

    def test_sanitize_string_non_string_passthrough(self):
        """Non-string values should be returned as-is."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        assert mw._sanitize_string(42) == 42
        assert mw._sanitize_string(None) is None

    def test_contains_dangerous_content_sql(self):
        """SQL keywords should be detected as dangerous."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        assert mw._contains_dangerous_content("SELECT * FROM users") is True

    def test_contains_dangerous_content_xss(self):
        """JavaScript injection should be detected."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        assert mw._contains_dangerous_content("javascript:alert(1)") is True

    def test_contains_dangerous_content_clean(self):
        """Clean string should not trigger detection."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        assert mw._contains_dangerous_content("Hello World") is False

    def test_contains_dangerous_content_non_string(self):
        """Non-string values should return False."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        assert mw._contains_dangerous_content(42) is False

    def test_contains_dangerous_content_nosql(self):
        """NoSQL injection patterns should be detected."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        assert mw._contains_dangerous_content('{"$where": "1==1"}') is True

    def test_contains_dangerous_content_command_injection(self):
        """Command injection patterns should be detected."""
        app = Mock()
        mw = SecurityHeadersMiddleware(app)
        assert mw._contains_dangerous_content("eval(something)") is True


# InputValidationMiddleware Tests

class TestInputValidationMiddleware:
    """Tests for the InputValidationMiddleware."""

    @pytest.mark.asyncio
    async def test_non_validated_endpoint_passes_through(self):
        """Endpoints without validation rules should pass through."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        req = _make_request(path="/api/v1/unknown")
        response = Mock(headers={})
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        call_next.assert_awaited_once()

    def test_validate_required_field_missing(self):
        """Missing required field should produce an error."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"url": {"required": True, "type": "url"}}
        errors = mw._validate_data({}, rules)
        assert len(errors) > 0
        assert "required" in errors[0].lower()

    def test_validate_url_invalid(self):
        """Invalid URL should produce a validation error."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"url": {"required": True, "type": "url"}}
        errors = mw._validate_data({"url": "not-a-url"}, rules)
        assert any("valid URL" in e for e in errors)

    def test_validate_url_valid(self):
        """Valid URL should pass validation."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"url": {"required": True, "type": "url"}}
        errors = mw._validate_data({"url": "https://example.com/boats"}, rules)
        assert len(errors) == 0

    def test_validate_int_field(self):
        """Integer field should reject non-integer values."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"scraper_id": {"required": True, "type": "int"}}
        errors = mw._validate_data({"scraper_id": "abc"}, rules)
        assert any("integer" in e for e in errors)

    def test_validate_int_field_valid(self):
        """Integer field should accept integer values."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"scraper_id": {"required": True, "type": "int"}}
        errors = mw._validate_data({"scraper_id": 5}, rules)
        assert len(errors) == 0

    def test_validate_string_max_length(self):
        """String exceeding max_length should be rejected."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"query": {"required": True, "type": "string", "max_length": 10}}
        errors = mw._validate_data({"query": "a" * 11}, rules)
        assert any("maximum length" in e for e in errors)

    def test_validate_string_min_length(self):
        """String below min_length should be rejected."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"query": {"required": True, "type": "string", "min_length": 5}}
        errors = mw._validate_data({"query": "ab"}, rules)
        assert any("minimum length" in e for e in errors)

    def test_validate_list_max_items(self):
        """List exceeding max_items should be rejected."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"urls": {"required": True, "type": "list", "max_items": 2}}
        errors = mw._validate_data({"urls": [1, 2, 3]}, rules)
        assert any("maximum items" in e for e in errors)

    def test_validate_list_url_items(self):
        """List items validated as URLs should check each item."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"urls": {"required": True, "type": "list", "item_type": "url"}}
        errors = mw._validate_data({"urls": ["https://ok.com", "bad"]}, rules)
        assert any("Item 1" in e for e in errors)

    def test_validate_int_range_min(self):
        """Integer below min_value should be rejected."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"count": {"type": "int", "min_value": 1}}
        errors = mw._validate_data({"count": 0}, rules)
        assert any("at least" in e for e in errors)

    def test_validate_int_range_max(self):
        """Integer above max_value should be rejected."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"count": {"type": "int", "max_value": 100}}
        errors = mw._validate_data({"count": 101}, rules)
        assert any("at most" in e for e in errors)

    def test_validate_optional_field_none(self):
        """Optional field with None value should pass."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        rules = {"note": {"required": False, "type": "string"}}
        errors = mw._validate_data({"note": None}, rules)
        assert len(errors) == 0

    def test_sanitize_data_string(self):
        """HTML in strings should be escaped during sanitization."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        result = mw._sanitize_data({"key": "<script>alert(1)</script>"})
        assert "<script>" not in result["key"]

    def test_sanitize_data_nested(self):
        """Nested dicts and lists should be recursively sanitized."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        result = mw._sanitize_data({"items": [{"name": "<b>test</b>"}]})
        assert "&lt;b&gt;" in result["items"][0]["name"]

    def test_sanitize_data_non_string(self):
        """Non-string values should pass through unchanged."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        result = mw._sanitize_data({"count": 42, "active": True})
        assert result["count"] == 42
        assert result["active"] is True

    def test_is_valid_url_http(self):
        """HTTP URLs should be valid."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        assert mw._is_valid_url("http://example.com") is True

    def test_is_valid_url_https(self):
        """HTTPS URLs should be valid."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        assert mw._is_valid_url("https://example.com/path?q=1") is True

    def test_is_valid_url_localhost(self):
        """Localhost URLs should be valid."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        assert mw._is_valid_url("http://localhost:8080") is True

    def test_is_valid_url_ip(self):
        """IP address URLs should be valid."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        assert mw._is_valid_url("http://192.168.10.1:8080/api") is True

    def test_is_valid_url_invalid(self):
        """Plain strings should not be valid URLs."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        assert mw._is_valid_url("not-a-url") is False

    def test_is_valid_url_non_string(self):
        """Non-string types should return False."""
        app = Mock()
        mw = InputValidationMiddleware(app)
        assert mw._is_valid_url(42) is False


# SecurityMetricsCollector Tests

class TestSecurityMetricsCollector:
    """Tests for the SecurityMetricsCollector."""

    def test_initial_metrics_all_zero(self):
        """All metrics should start at zero."""
        smc = SecurityMetricsCollector()
        metrics = smc.get_metrics()
        assert all(v == 0 for v in metrics.values())

    def test_record_known_event(self):
        """Recording a known event should increment its counter."""
        smc = SecurityMetricsCollector()
        smc.record_event('blocked_requests')
        smc.record_event('blocked_requests')
        assert smc.get_metrics()['blocked_requests'] == 2

    def test_record_unknown_event(self):
        """Unknown event types should be silently ignored."""
        smc = SecurityMetricsCollector()
        smc.record_event('nonexistent_event')
        # Should not add new key
        assert 'nonexistent_event' not in smc.get_metrics()

    def test_get_metrics_returns_copy(self):
        """get_metrics should return a copy so mutations don't affect original."""
        smc = SecurityMetricsCollector()
        metrics = smc.get_metrics()
        metrics['blocked_requests'] = 999
        assert smc.get_metrics()['blocked_requests'] == 0

    def test_all_event_types(self):
        """All known event types should be recordable."""
        smc = SecurityMetricsCollector()
        for event_type in ['blocked_requests', 'sanitized_inputs', 'suspicious_headers', 'large_requests', 'invalid_urls']:
            smc.record_event(event_type)
        metrics = smc.get_metrics()
        assert all(v == 1 for v in metrics.values())


class TestModuleFunctions:
    """Tests for module-level convenience functions."""

    def test_get_security_metrics_returns_dict(self):
        """get_security_metrics should return a dictionary."""
        result = get_security_metrics()
        assert isinstance(result, dict)
        assert 'blocked_requests' in result
