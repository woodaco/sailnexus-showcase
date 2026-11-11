"""
Authentication middleware for Python scraper service
"""
import base64
import logging
import os
import hashlib
import hmac
import time
from typing import Any, Dict, Optional
from fastapi import Request
from starlette.middleware.base import BaseHTTPMiddleware
from starlette.responses import JSONResponse

from constants.config_keys import ConfigKeys
from constants.http_headers import HttpHeaders

# Maximum allowed clock skew between client and server, in seconds.
# Requests with a timestamp older than this are rejected as replay candidates.
MAX_REQUEST_AGE_SECONDS: int = 300

# Header names for HMAC-signed requests.
SIGNATURE_HEADER: str = "X-Signature"
TIMESTAMP_HEADER: str = "X-Timestamp"

# HTTP status codes used by this middleware.
HTTP_BAD_REQUEST: int = 400
HTTP_UNAUTHORIZED: int = 401
HTTP_SERVICE_UNAVAILABLE: int = 503

class APIKeyAuthMiddleware(BaseHTTPMiddleware):
    """
    API Key authentication middleware for securing communication
    between ASP.NET and Python services
    """
    
    def __init__(self, app, api_key: Optional[str] = None):
        super().__init__(app)
        self.api_key = api_key or os.getenv(ConfigKeys.PYTHON_SCRAPER_API_KEY)
        self.logger = logging.getLogger(__name__)

        # Health endpoints must be public for Cloudflare Tunnel / load balancer health checks.
        # Documentation endpoints are public in development only.
        self.public_endpoints = {
            "/health", "/api/v1/health",
        }

        # Only expose OpenAPI docs in non-production environments
        if os.environ.get("ENVIRONMENT", "development").lower() not in ("production", "prod"):
            self.public_endpoints.update({"/docs", "/redoc", "/openapi.json"})

        if not self.api_key:
            self.logger.critical("SECURITY: No API key configured - all non-public endpoints will return 503!")
            # In production, fail fast
            if os.getenv("PRODUCTION", "").lower() == "true":
                raise ValueError(f"API key is required in production - set {ConfigKeys.PYTHON_SCRAPER_API_KEY} environment variable")
        else:
            # Debug: Log API key info on startup (only length, not the actual key)
            self.logger.info(f"API key configured with length: {len(self.api_key)}")
    
    async def dispatch(self, request: Request, call_next):
        # Skip authentication for public endpoints
        if request.url.path in self.public_endpoints:
            return await call_next(request)
        
        # SECURITY: If no API key configured, reject all non-public endpoints
        # This prevents accidental unauthenticated access during misconfiguration
        if not self.api_key:
            self.logger.error(f"API key not configured - rejecting request to {request.url.path}")
            return JSONResponse(
                status_code=HTTP_SERVICE_UNAVAILABLE,
                content={"error": "Service misconfigured", "message": "Authentication not configured - contact administrator"}
            )
        
        # Check for API key in headers
        api_key = request.headers.get(HttpHeaders.API_KEY)
        if not api_key:
            self.logger.warning(f"Missing API key for {request.url.path}")
            return JSONResponse(
                status_code=HTTP_UNAUTHORIZED,
                content={"error": "API key required", "message": "X-API-Key header is required"}
            )
        
        # Validate API key
        if not self._validate_api_key(api_key):
            # Debug: Log what we received vs what we expect (only first/last few chars for security)
            self.logger.warning(f"Invalid API key for {request.url.path}")
            self.logger.warning(f"  Received key length: {len(api_key)}")
            self.logger.warning(f"  Expected key length: {len(self.api_key) if self.api_key else 0}")
            return JSONResponse(
                status_code=HTTP_UNAUTHORIZED,
                content={"error": "Invalid API key", "message": "The provided API key is invalid"}
            )
        
        # Add authentication info to request
        request.state.authenticated = True
        request.state.api_key = api_key
        
        return await call_next(request)
    
    def _validate_api_key(self, provided_key: str) -> bool:
        """Validate the provided API key"""
        return hmac.compare_digest(provided_key, self.api_key)

class SignedRequestAuth:
    """
    HMAC-based request signing for enhanced security
    """
    
    def __init__(self, secret_key: Optional[str] = None):
        self.secret_key = secret_key or os.getenv("REQUEST_SIGNING_SECRET") or os.getenv("PYTHON_SCRAPER_SIGNING_SECRET")
        self.logger = logging.getLogger(__name__)

        if not self.secret_key:
            # Fail loudly in production — silent disable would mean
            # SignedRequestMiddleware accepts every request without a check.
            if os.getenv("PRODUCTION", "").lower() == "true":
                raise ValueError(
                    "REQUEST_SIGNING_SECRET / PYTHON_SCRAPER_SIGNING_SECRET "
                    "must be set in production. Refusing to start with "
                    "request signing disabled."
                )
            self.logger.warning(
                "No signing secret configured — request signing will FAIL "
                "CLOSED (every signed request returns 401). Set "
                "REQUEST_SIGNING_SECRET to enable."
            )
    
    def sign_request(self, method: str, path: str, body: str = "", timestamp: Optional[int] = None) -> str:
        """
        Sign a request with HMAC-SHA256
 
        Args:
        method: HTTP method (GET, POST, etc.)
        path: Request path
        body: Request body (for POST/PUT requests)
        timestamp: Unix timestamp (defaults to current time)
 
        Returns:
        Base64-encoded signature
        """
        if not self.secret_key:
            return ""
        
        if timestamp is None:
            timestamp = int(time.time())
        
        # Create string to sign (canonical format: METHOD\nPATH\nTIMESTAMP\nBODY)
        string_to_sign = f"{method.upper()}\n{path}\n{timestamp}\n{body}"

        # Create HMAC signature
        signature = hmac.new(
            self.secret_key.encode(),
            string_to_sign.encode(),
            hashlib.sha256
        ).digest()

        return base64.b64encode(signature).decode('utf-8')
    
    def verify_request(self, request: Request, signature: str, timestamp: int, body: str = "") -> bool:
        """
        Verify a signed request
 
        Args:
        request: FastAPI request object
        signature: Provided signature
        timestamp: Request timestamp
        body: Request body
 
        Returns:
        True if signature is valid, False otherwise
        """
        if not self.secret_key:
            # Fail closed — without a secret we cannot verify signatures,
            # so every signed request must be rejected. Previous code
            # returned True here, silently bypassing the auth check.
            self.logger.error(
                "verify_request called with no signing secret configured — "
                "rejecting. Set REQUEST_SIGNING_SECRET on the service."
            )
            return False
        
        # Check timestamp (reject stale requests; protects against replay)
        current_time = int(time.time())
        if abs(current_time - timestamp) > MAX_REQUEST_AGE_SECONDS:
            self.logger.warning(f"Request timestamp too old: {timestamp}")
            return False
        
        # Calculate expected signature
        expected_signature = self.sign_request(
            request.method,
            request.url.path,
            body,
            timestamp
        )
        
        # Compare signatures
        return hmac.compare_digest(signature, expected_signature)

class SignedRequestMiddleware(BaseHTTPMiddleware):
    """
    Middleware to verify signed requests
    """
    
    def __init__(self, app, secret_key: Optional[str] = None):
        super().__init__(app)
        self.auth = SignedRequestAuth(secret_key)
        self.logger = logging.getLogger(__name__)
        
        # SECURITY: Only documentation endpoints are public - all other endpoints require signing
        self.public_endpoints = {
            "/docs", "/redoc", "/openapi.json"
        }

    async def dispatch(self, request: Request, call_next):
        # Skip signing verification for public endpoints
        if request.url.path in self.public_endpoints:
            return await call_next(request)
        
        # Get signature and timestamp from headers
        signature = request.headers.get(SIGNATURE_HEADER)
        timestamp_header = request.headers.get(TIMESTAMP_HEADER)

        if not signature or not timestamp_header:
            self.logger.warning(f"Missing signature headers for {request.url.path}")
            return JSONResponse(
                status_code=HTTP_UNAUTHORIZED,
                content={
                    "error": "Signature required",
                    "message": f"{SIGNATURE_HEADER} and {TIMESTAMP_HEADER} headers are required",
                },
            )

        try:
            timestamp = int(timestamp_header)
        except ValueError:
            self.logger.warning(f"Invalid timestamp format: {timestamp_header}")
            return JSONResponse(
                status_code=HTTP_BAD_REQUEST,
                content={"error": "Invalid timestamp", "message": f"{TIMESTAMP_HEADER} must be a valid integer"},
            )
        
        # Read request body for signature verification
        body = ""
        if request.method in ["POST", "PUT", "PATCH"]:
            body_bytes = await request.body()
            body = body_bytes.decode()
            
            # Replace request body for downstream processing
            async def receive():
                return {"type": "http.request", "body": body_bytes, "more_body": False}

            request._receive = receive
        
        # Verify signature
        if not self.auth.verify_request(request, signature, timestamp, body):
            self.logger.warning(f"Invalid signature for {request.url.path}")
            return JSONResponse(
                status_code=HTTP_UNAUTHORIZED,
                content={"error": "Invalid signature", "message": "Request signature verification failed"}
            )
        
        # Add signature verification info to request
        request.state.signature_verified = True
        request.state.request_timestamp = timestamp
        
        return await call_next(request)

# Helper function to get the authenticated status
def get_auth_status(request: Request) -> Dict[str, Any]:
    """Get authentication status from request"""
    return {
        "authenticated": getattr(request.state, "authenticated", False),
        "api_key_present": hasattr(request.state, "api_key"),
        "signature_verified": getattr(request.state, "signature_verified", False),
        "request_timestamp": getattr(request.state, "request_timestamp", None)
    }