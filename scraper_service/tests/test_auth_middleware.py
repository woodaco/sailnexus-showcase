"""
tests for middleware/auth.py

Tests cover:
- APIKeyAuthMiddleware: public endpoints, missing key, invalid key, valid key, no config
- SignedRequestAuth: signing, verification, timestamp expiry, no-secret behavior
- SignedRequestMiddleware: public endpoints, missing headers, invalid timestamp, valid/invalid signatures
- get_auth_status helper function
"""

import time
import pytest
from unittest.mock import AsyncMock, Mock, patch

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from middleware.auth import (
    APIKeyAuthMiddleware,
    SignedRequestAuth,
    SignedRequestMiddleware,
    get_auth_status,
)


# Helpers

def _make_request(path="/api/v1/test", method="GET", headers=None, client_host="127.0.0.1"):
    """Create a mock FastAPI Request with state support."""
    req = Mock()
    req.url = Mock()
    req.url.path = path
    req.method = method
    req.headers = headers or {}
    req.client = Mock()
    req.client.host = client_host
    # Use a simple namespace object for state to support setattr
    req.state = type('State', (), {})()
    return req


# APIKeyAuthMiddleware Tests

class TestAPIKeyAuthMiddleware:
    """Tests for the APIKeyAuthMiddleware."""

    @pytest.mark.asyncio
    async def test_public_endpoint_skips_auth(self):
        """Public endpoints (/docs, /redoc, /openapi.json) should bypass auth."""
        app = Mock()
        mw = APIKeyAuthMiddleware(app, api_key="test-key")
        req = _make_request(path="/docs")
        response = Mock()
        call_next = AsyncMock(return_value=response)
        result = await mw.dispatch(req, call_next)
        assert result is response
        call_next.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_redoc_endpoint_skips_auth(self):
        """The /redoc endpoint should bypass authentication."""
        app = Mock()
        mw = APIKeyAuthMiddleware(app, api_key="test-key")
        req = _make_request(path="/redoc")
        response = Mock()
        call_next = AsyncMock(return_value=response)
        result = await mw.dispatch(req, call_next)
        assert result is response

    @pytest.mark.asyncio
    async def test_openapi_endpoint_skips_auth(self):
        """The /openapi.json endpoint should bypass authentication."""
        app = Mock()
        mw = APIKeyAuthMiddleware(app, api_key="test-key")
        req = _make_request(path="/openapi.json")
        response = Mock()
        call_next = AsyncMock(return_value=response)
        result = await mw.dispatch(req, call_next)
        assert result is response

    @pytest.mark.asyncio
    async def test_missing_api_key_returns_401(self):
        """Requests without X-API-Key header should get 401."""
        app = Mock()
        mw = APIKeyAuthMiddleware(app, api_key="test-key")
        req = _make_request(headers={})
        call_next = AsyncMock()
        result = await mw.dispatch(req, call_next)
        assert result.status_code == 401
        call_next.assert_not_awaited()

    @pytest.mark.asyncio
    async def test_invalid_api_key_returns_401(self):
        """Requests with wrong API key should get 401."""
        app = Mock()
        mw = APIKeyAuthMiddleware(app, api_key="correct-key")
        req = _make_request(headers={"X-API-Key": "wrong-key-1234"})
        call_next = AsyncMock()
        result = await mw.dispatch(req, call_next)
        assert result.status_code == 401

    @pytest.mark.asyncio
    async def test_valid_api_key_passes_through(self):
        """Requests with correct API key should pass through."""
        app = Mock()
        mw = APIKeyAuthMiddleware(app, api_key="my-secret-key")
        req = _make_request(headers={"X-API-Key": "my-secret-key"})
        response = Mock()
        call_next = AsyncMock(return_value=response)
        result = await mw.dispatch(req, call_next)
        assert result is response
        assert req.state.authenticated is True
        assert req.state.api_key == "my-secret-key"

    @pytest.mark.asyncio
    async def test_no_api_key_configured_returns_503(self):
        """When no API key is configured, non-public endpoints should get 503."""
        app = Mock()
        # Patch os.getenv so PYTHON_SCRAPER_API_KEY returns None and PRODUCTION returns ""
        with patch.dict(os.environ, {"PYTHON_SCRAPER_API_KEY": "", "PRODUCTION": ""}, clear=False):
            mw = APIKeyAuthMiddleware(app, api_key=None)
            mw.api_key = None  # Force to None (env var might be "")
        req = _make_request(headers={"X-API-Key": "anything"})
        call_next = AsyncMock()
        result = await mw.dispatch(req, call_next)
        assert result.status_code == 503

    def test_validate_api_key_timing_safe(self):
        """API key validation should use timing-safe comparison."""
        app = Mock()
        mw = APIKeyAuthMiddleware(app, api_key="secret123")
        assert mw._validate_api_key("secret123") is True
        assert mw._validate_api_key("secret124") is False
        assert mw._validate_api_key("") is False

    @pytest.mark.asyncio
    async def test_health_endpoint_is_public(self):
        """Health endpoints must be public for Cloudflare Tunnel / load balancer health checks."""
        app = Mock()
        mw = APIKeyAuthMiddleware(app, api_key="key")
        assert "/health" in mw.public_endpoints
        assert "/api/v1/health" in mw.public_endpoints


# SignedRequestAuth Tests

class TestSignedRequestAuth:
    """Tests for the SignedRequestAuth HMAC signing utility."""

    def test_sign_request_deterministic(self):
        """Signing the same request twice should produce the same signature."""
        auth = SignedRequestAuth(secret_key="my-secret")
        sig1 = auth.sign_request("GET", "/api/test", "", 1000000)
        sig2 = auth.sign_request("GET", "/api/test", "", 1000000)
        assert sig1 == sig2

    def test_sign_request_different_method(self):
        """Different methods should produce different signatures."""
        auth = SignedRequestAuth(secret_key="my-secret")
        sig_get = auth.sign_request("GET", "/api/test", "", 1000000)
        sig_post = auth.sign_request("POST", "/api/test", "", 1000000)
        assert sig_get != sig_post

    def test_sign_request_different_path(self):
        """Different paths should produce different signatures."""
        auth = SignedRequestAuth(secret_key="my-secret")
        sig1 = auth.sign_request("GET", "/api/a", "", 1000000)
        sig2 = auth.sign_request("GET", "/api/b", "", 1000000)
        assert sig1 != sig2

    def test_sign_request_different_body(self):
        """Different bodies should produce different signatures."""
        auth = SignedRequestAuth(secret_key="my-secret")
        sig1 = auth.sign_request("POST", "/api/test", '{"a": 1}', 1000000)
        sig2 = auth.sign_request("POST", "/api/test", '{"b": 2}', 1000000)
        assert sig1 != sig2

    def test_sign_request_no_secret_returns_empty(self):
        """Without a secret key, signing should return empty string."""
        auth = SignedRequestAuth(secret_key=None)
        auth.secret_key = None
        result = auth.sign_request("GET", "/api/test")
        assert result == ""

    def test_sign_request_uses_current_time_by_default(self):
        """Without explicit timestamp, current time should be used."""
        auth = SignedRequestAuth(secret_key="secret")
        sig = auth.sign_request("GET", "/test")
        assert isinstance(sig, str)
        # sign_request returns a base64-encoded SHA256 HMAC digest
        # (32 bytes → 44 base64 chars including padding).
        assert len(sig) == 44

    def test_verify_request_valid(self):
        """A correctly signed request should verify successfully."""
        auth = SignedRequestAuth(secret_key="secret")
        ts = int(time.time())
        sig = auth.sign_request("GET", "/api/test", "", ts)
        req = _make_request(path="/api/test", method="GET")
        assert auth.verify_request(req, sig, ts, "") is True

    def test_verify_request_invalid_signature(self):
        """An incorrect signature should fail verification."""
        auth = SignedRequestAuth(secret_key="secret")
        ts = int(time.time())
        req = _make_request(path="/api/test", method="GET")
        assert auth.verify_request(req, "invalid-sig", ts, "") is False

    def test_verify_request_expired_timestamp(self):
        """Requests older than 5 minutes should be rejected."""
        auth = SignedRequestAuth(secret_key="secret")
        old_ts = int(time.time()) - 400  # More than 5 min ago
        sig = auth.sign_request("GET", "/api/test", "", old_ts)
        req = _make_request(path="/api/test", method="GET")
        assert auth.verify_request(req, sig, old_ts, "") is False

    def test_verify_request_future_timestamp_rejected(self):
        """Requests from the far future should also be rejected."""
        auth = SignedRequestAuth(secret_key="secret")
        future_ts = int(time.time()) + 400
        sig = auth.sign_request("GET", "/api/test", "", future_ts)
        req = _make_request(path="/api/test", method="GET")
        assert auth.verify_request(req, sig, future_ts, "") is False

    def test_verify_request_no_secret_fails_closed(self):
        """Without a secret key, verify_request must reject (fail-closed).

        Previously this method silently returned True, which let unsigned
        requests bypass the entire signing layer. The middleware now logs
        and returns False so every signed request is rejected until a
        secret is configured. See middleware/auth.py verify_request.
        """
        auth = SignedRequestAuth(secret_key=None)
        auth.secret_key = None
        req = _make_request()
        assert auth.verify_request(req, "any", 0, "") is False

    def test_verify_request_with_body(self):
        """Signature with body content should verify correctly."""
        auth = SignedRequestAuth(secret_key="secret")
        ts = int(time.time())
        body = '{"data": "value"}'
        sig = auth.sign_request("POST", "/api/test", body, ts)
        req = _make_request(path="/api/test", method="POST")
        assert auth.verify_request(req, sig, ts, body) is True


# SignedRequestMiddleware Tests

class TestSignedRequestMiddleware:
    """Tests for the SignedRequestMiddleware."""

    @pytest.mark.asyncio
    async def test_public_endpoint_skips_signing(self):
        """Public endpoints should bypass signature verification."""
        app = Mock()
        mw = SignedRequestMiddleware(app, secret_key="secret")
        req = _make_request(path="/docs")
        response = Mock()
        call_next = AsyncMock(return_value=response)
        result = await mw.dispatch(req, call_next)
        assert result is response

    @pytest.mark.asyncio
    async def test_missing_signature_headers_returns_401(self):
        """Missing X-Signature or X-Timestamp should return 401."""
        app = Mock()
        mw = SignedRequestMiddleware(app, secret_key="secret")
        req = _make_request(headers={})
        call_next = AsyncMock()
        result = await mw.dispatch(req, call_next)
        assert result.status_code == 401

    @pytest.mark.asyncio
    async def test_invalid_timestamp_format_returns_400(self):
        """Non-integer timestamp should return 400."""
        app = Mock()
        mw = SignedRequestMiddleware(app, secret_key="secret")
        req = _make_request(headers={"X-Signature": "sig", "X-Timestamp": "not-a-number"})
        call_next = AsyncMock()
        result = await mw.dispatch(req, call_next)
        assert result.status_code == 400

    @pytest.mark.asyncio
    async def test_valid_signed_get_request(self):
        """Correctly signed GET request should pass through."""
        secret = "my-signing-secret"
        app = Mock()
        mw = SignedRequestMiddleware(app, secret_key=secret)
        ts = int(time.time())
        auth = SignedRequestAuth(secret_key=secret)
        sig = auth.sign_request("GET", "/api/test", "", ts)
        req = _make_request(
            path="/api/test", method="GET",
            headers={"X-Signature": sig, "X-Timestamp": str(ts)}
        )
        response = Mock()
        call_next = AsyncMock(return_value=response)
        result = await mw.dispatch(req, call_next)
        assert result is response
        assert req.state.signature_verified is True

    @pytest.mark.asyncio
    async def test_invalid_signature_returns_401(self):
        """Incorrectly signed request should return 401."""
        app = Mock()
        mw = SignedRequestMiddleware(app, secret_key="secret")
        ts = int(time.time())
        req = _make_request(
            path="/api/test", method="GET",
            headers={"X-Signature": "bad-signature", "X-Timestamp": str(ts)}
        )
        call_next = AsyncMock()
        result = await mw.dispatch(req, call_next)
        assert result.status_code == 401

    @pytest.mark.asyncio
    async def test_post_request_reads_body_for_signing(self):
        """POST requests should include body in signature verification."""
        secret = "secret"
        app = Mock()
        mw = SignedRequestMiddleware(app, secret_key=secret)
        ts = int(time.time())
        body = '{"key": "value"}'
        auth = SignedRequestAuth(secret_key=secret)
        sig = auth.sign_request("POST", "/api/test", body, ts)
        req = _make_request(
            path="/api/test", method="POST",
            headers={"X-Signature": sig, "X-Timestamp": str(ts)}
        )
        req.body = AsyncMock(return_value=body.encode())
        response = Mock()
        call_next = AsyncMock(return_value=response)
        result = await mw.dispatch(req, call_next)
        assert result is response


# get_auth_status Tests

class TestGetAuthStatus:
    """Tests for the get_auth_status helper function."""

    def test_authenticated_request(self):
        """Authenticated request should show True in status."""
        req = _make_request()
        req.state.authenticated = True
        req.state.api_key = "abc123"
        req.state.signature_verified = True
        req.state.request_timestamp = 1234567890
        status = get_auth_status(req)
        assert status["authenticated"] is True
        assert status["api_key_present"] is True
        assert status["signature_verified"] is True
        assert status["request_timestamp"] == 1234567890

    def test_unauthenticated_request(self):
        """Unauthenticated request should show defaults."""
        req = _make_request()
        # State has no attributes
        req.state = type('State', (), {})()
        status = get_auth_status(req)
        assert status["authenticated"] is False
        assert status["api_key_present"] is False
        assert status["signature_verified"] is False
        assert status["request_timestamp"] is None
