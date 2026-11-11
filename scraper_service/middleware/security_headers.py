"""
Security Headers Middleware for Production Hardening

Implements security headers, input sanitization, and security best practices
for protecting against common web vulnerabilities.
"""

import html
import json
import logging
import re
from typing import Any, Dict, List, Optional
from urllib.parse import quote

from fastapi import Request, Response
from starlette.middleware.base import BaseHTTPMiddleware
from starlette.types import ASGIApp

from config import config
from constants.http_headers import HttpHeaders

logger = logging.getLogger(__name__)

# 10 MiB request-body cap. Inputs to this scraper service are URLs and
# small JSON payloads; anything larger is either an attack or a bug.
MAX_REQUEST_SIZE_BYTES: int = 10 * 1024 * 1024

# HSTS lifetime: one year, the recommended baseline for `preload` eligibility.
HSTS_MAX_AGE_SECONDS: int = 31_536_000

# HTTP statuses returned by this middleware.
HTTP_BAD_REQUEST: int = 400
HTTP_PAYLOAD_TOO_LARGE: int = 413

# Maximum number of characters of a suspicious header value to log.
# Keeps log lines bounded while still giving operators enough context to
# tell what triggered the warning.
SUSPICIOUS_HEADER_LOG_PREVIEW_LEN: int = 100

# Opaque server identifier returned in the ``Server`` response header.
# Avoids leaking the underlying framework / version.
SERVER_HEADER_VALUE: str = "Python-Scraper/2.0"


class SecurityHeadersMiddleware(BaseHTTPMiddleware):
    """Middleware to add security headers and sanitize inputs"""
    
    def __init__(self, app: ASGIApp):
        super().__init__(app)
        
        # Security headers configuration
        self.security_headers = {
            # Prevent clickjacking
            "X-Frame-Options": "DENY",
            
            # Prevent MIME type sniffing
            HttpHeaders.X_CONTENT_TYPE_OPTIONS: "nosniff",
            
            # Enable XSS protection
            "X-XSS-Protection": "1; mode=block",
            
            # Prevent referrer information leakage
            "Referrer-Policy": "strict-origin-when-cross-origin",
            
            # Permissions policy (formerly Feature Policy)
            "Permissions-Policy": "camera=(), microphone=(), geolocation=(), payment=()",
            
            # Content Security Policy
            "Content-Security-Policy": self._build_csp(),
            
            # HSTS (only in production)
            **({"Strict-Transport-Security": f"max-age={HSTS_MAX_AGE_SECONDS}; includeSubDomains; preload"}
               if config.is_production() else {}),
            
            # Remove server information
            "Server": SERVER_HEADER_VALUE
        }
        
        # Dangerous patterns to sanitize
        self.dangerous_patterns = [
            # SQL injection patterns
            r"(\b(SELECT|INSERT|UPDATE|DELETE|DROP|CREATE|ALTER|EXEC|UNION|SCRIPT)\b)",
            
            # XSS patterns
            r"(<script[^>]*>.*?</script>)",
            r"(javascript:)",
            r"(on\w+\s*=)",
            
            # Path traversal
            r"(\.\.[\\/])",
            r"(%2e%2e[%2f%5c])",
            
            # Command injection
            r"(\b(exec|eval|system|shell_exec|passthru)\s*\()",
            r"(\|(?!\|)|\&\&|\|\|)",  # Pipe, &&, || but not semicolons (valid in HTTP headers)

            # NoSQL injection
            r"(\$where|\$ne|\$gt|\$lt|\$regex)",
        ]
        
        self.compiled_patterns = [re.compile(pattern, re.IGNORECASE) for pattern in self.dangerous_patterns]

        # Maximum request size (in bytes)
        self.max_request_size = MAX_REQUEST_SIZE_BYTES
        
    def _build_csp(self) -> str:
        """Build Content Security Policy header"""
        csp_directives = [
            "default-src 'self'",
            "script-src 'self' 'unsafe-inline' 'unsafe-eval'",  # Needed for API docs
            "style-src 'self' 'unsafe-inline'",
            "img-src 'self' data: https:",
            "font-src 'self'",
            "connect-src 'self'",
            "frame-ancestors 'none'",
            "base-uri 'self'",
            "form-action 'self'"
        ]
        
        return "; ".join(csp_directives)
    
    async def dispatch(self, request: Request, call_next):
        """Apply security measures to requests"""
        
        # 1. Check request size
        content_length = request.headers.get("content-length")
        if content_length and int(content_length) > self.max_request_size:
            return Response(
                content="Request too large",
                status_code=HTTP_PAYLOAD_TOO_LARGE,
                headers={HttpHeaders.CONTENT_TYPE: "text/plain"}
            )
        
        # 2. Sanitize request data — reject if dangerous content detected
        rejection = await self._sanitize_request(request)
        if rejection is not None:
            return rejection

        # 3. Process request
        response = await call_next(request)
        
        # 4. Add security headers
        for header_name, header_value in self.security_headers.items():
            response.headers[header_name] = header_value
        
        # 5. Remove sensitive headers
        if "server" in response.headers:
            del response.headers["server"]
        
        return response
    
    async def _sanitize_request(self, request: Request) -> Optional[Response]:
        """Sanitize request data to prevent injection attacks.

        Returns a 400 Response if dangerous content is detected in query
        parameters (ASGI query strings are immutable so they cannot be
        sanitized in-place), or None if the request is safe.
        """
        try:
            # Check query parameters for dangerous content and reject if found
            if request.query_params:
                for key, value in request.query_params.items():
                    if self._contains_dangerous_content(key) or self._contains_dangerous_content(value):
                        logger.warning(f"Rejected request with dangerous query parameters to {request.url.path}")
                        return Response(
                            content="Bad request: dangerous characters in query parameters",
                            status_code=HTTP_BAD_REQUEST,
                            headers={HttpHeaders.CONTENT_TYPE: "text/plain"}
                        )

            # Sanitize path parameters (these are mutable dicts)
            if hasattr(request, 'path_params'):
                for key, value in request.path_params.items():
                    if isinstance(value, str):
                        request.path_params[key] = self._sanitize_string(value)

            # Check headers for suspicious content
            for header_name, header_value in request.headers.items():
                if self._contains_dangerous_content(header_value):
                    logger.warning(
                        f"Suspicious content in header {header_name}: "
                        f"{header_value[:SUSPICIOUS_HEADER_LOG_PREVIEW_LEN]}"
                    )

        except Exception as e:
            logger.error(f"Error sanitizing request: {e}")
        return None
    
    def _sanitize_string(self, value: str) -> str:
        """Sanitize a string value"""
        if not isinstance(value, str):
            return value
        
        # HTML escape
        sanitized = html.escape(value)
        
        # Remove dangerous patterns
        for pattern in self.compiled_patterns:
            sanitized = pattern.sub('', sanitized)
        
        # URL encode special characters
        sanitized = quote(sanitized, safe='/:?#[]@!$&\'()*+,;=')
        
        return sanitized
    
    def _contains_dangerous_content(self, value: str) -> bool:
        """Check if string contains dangerous patterns"""
        if not isinstance(value, str):
            return False
        
        for pattern in self.compiled_patterns:
            if pattern.search(value):
                return True
        
        return False


class InputValidationMiddleware(BaseHTTPMiddleware):
    """Middleware for input validation and sanitization"""
    
    def __init__(self, app: ASGIApp):
        super().__init__(app)
        
        # Validation rules for different endpoints
        self.validation_rules = {
            "/api/v1/scrape": {
                "url": {
                    "required": True,
                    "type": "url",
                    "max_length": 2048
                },
                "scraper_id": {
                    "required": True,
                    "type": "int",
                    "min_value": 1
                }
            },
            "/api/v1/batch": {
                "urls": {
                    "required": True,
                    "type": "list",
                    "max_items": 100,
                    "item_type": "url"
                }
            },
            "/api/v1/semantic": {
                "query": {
                    "required": True,
                    "type": "string",
                    "max_length": 1000,
                    "min_length": 3
                }
            }
        }
        
        # URL validation regex
        self.url_pattern = re.compile(
            r'^https?://'  # http:// or https://
            r'(?:(?:[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?\.)+[A-Z]{2,6}\.?|'  # domain...
            r'localhost|'  # localhost...
            r'\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3})'  # ...or ip
            r'(?::\d+)?'  # optional port
            r'(?:/?|[/?]\S+)$', re.IGNORECASE)
    
    async def dispatch(self, request: Request, call_next):
        """Validate request input"""
        
        # Only validate specific endpoints
        endpoint_rules = self.validation_rules.get(request.url.path)
        if not endpoint_rules:
            return await call_next(request)
        
        # For POST requests, validate JSON body
        if request.method == "POST":
            try:
                body = await request.body()
                if body:
                    try:
                        json_data = json.loads(body)
                        validation_errors = self._validate_data(json_data, endpoint_rules)
                        
                        if validation_errors:
                            return Response(
                                content=json.dumps({
                                    "error": "Validation failed",
                                    "details": validation_errors
                                }),
                                status_code=HTTP_BAD_REQUEST,
                                headers={HttpHeaders.CONTENT_TYPE: "application/json"}
                            )
                        
                        # Replace request body with sanitized version
                        sanitized_data = self._sanitize_data(json_data)
                        sanitized_body = json.dumps(sanitized_data).encode()

                        # Create new request with sanitized body
                        async def receive():
                            return {"type": "http.request", "body": sanitized_body, "more_body": False}

                        request._receive = receive
                        
                    except json.JSONDecodeError:
                        return Response(
                            content="Invalid JSON",
                            status_code=HTTP_BAD_REQUEST,
                            headers={HttpHeaders.CONTENT_TYPE: "text/plain"}
                        )
                        
            except Exception as e:
                logger.error(f"Error validating request: {e}")
        
        return await call_next(request)
    
    def _validate_data(self, data: Dict[str, Any], rules: Dict[str, Dict[str, Any]]) -> List[str]:
        """Validate data against rules"""
        errors = []
        
        for field, rule in rules.items():
            value = data.get(field)
            
            # Check required fields
            if rule.get("required", False) and value is None:
                errors.append(f"Field '{field}' is required")
                continue
            
            if value is None:
                continue
            
            # Type validation
            field_type = rule.get("type")
            if field_type == "url" and not self._is_valid_url(value):
                errors.append(f"Field '{field}' must be a valid URL")
            elif field_type == "int" and not isinstance(value, int):
                errors.append(f"Field '{field}' must be an integer")
            elif field_type == "string" and not isinstance(value, str):
                errors.append(f"Field '{field}' must be a string")
            elif field_type == "list" and not isinstance(value, list):
                errors.append(f"Field '{field}' must be a list")
            
            # Length validation
            if isinstance(value, str):
                max_length = rule.get("max_length")
                min_length = rule.get("min_length")
                
                if max_length and len(value) > max_length:
                    errors.append(f"Field '{field}' exceeds maximum length of {max_length}")
                
                if min_length and len(value) < min_length:
                    errors.append(f"Field '{field}' is below minimum length of {min_length}")
            
            # List validation
            if isinstance(value, list):
                max_items = rule.get("max_items")
                if max_items and len(value) > max_items:
                    errors.append(f"Field '{field}' exceeds maximum items of {max_items}")
                
                item_type = rule.get("item_type")
                if item_type == "url":
                    for i, item in enumerate(value):
                        if not self._is_valid_url(item):
                            errors.append(f"Item {i} in field '{field}' must be a valid URL")
            
            # Range validation for integers
            if isinstance(value, int):
                min_value = rule.get("min_value")
                max_value = rule.get("max_value")
                
                if min_value is not None and value < min_value:
                    errors.append(f"Field '{field}' must be at least {min_value}")
                
                if max_value is not None and value > max_value:
                    errors.append(f"Field '{field}' must be at most {max_value}")
        
        return errors
    
    def _sanitize_data(self, data: Any) -> Any:
        """Recursively sanitize data"""
        if isinstance(data, dict):
            return {key: self._sanitize_data(value) for key, value in data.items()}
        elif isinstance(data, list):
            return [self._sanitize_data(item) for item in data]
        elif isinstance(data, str):
            return html.escape(data).strip()
        else:
            return data
    
    def _is_valid_url(self, url: str) -> bool:
        """Validate URL format"""
        if not isinstance(url, str):
            return False
        
        return bool(self.url_pattern.match(url))


class SecurityMetricsCollector:
    """Collect security-related metrics"""
    
    def __init__(self) -> None:
        self.security_events: Dict[str, int] = {
            'blocked_requests': 0,
            'sanitized_inputs': 0,
            'suspicious_headers': 0,
            'large_requests': 0,
            'invalid_urls': 0
        }
    
    def record_event(self, event_type: str) -> None:
        """Record a security event"""
        if event_type in self.security_events:
            self.security_events[event_type] += 1
    
    def get_metrics(self) -> Dict[str, int]:
        """Get security metrics"""
        return self.security_events.copy()


# Global security metrics collector
security_metrics = SecurityMetricsCollector()


def get_security_metrics() -> Dict[str, int]:
    """Get security metrics"""
    return security_metrics.get_metrics()