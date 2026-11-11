"""
 error handling middleware for the Python scraper service
"""
import asyncio
import logging
import traceback
import uuid
from datetime import datetime, timezone
from typing import Any, Dict, Optional

from fastapi import Request, HTTPException
from fastapi.responses import JSONResponse, Response
from starlette.middleware.base import BaseHTTPMiddleware
from starlette.types import ASGIApp

from utils.logging_setup import log_error_with_context

# HTTP status codes used by error responses
_HTTP_STATUS_TIMEOUT = 504
_HTTP_STATUS_INTERNAL_ERROR = 500

# Threshold above which a repeated (error_type, path) pair is flagged as a pattern
_FREQUENT_ERROR_PATTERN_THRESHOLD = 5

# Length of the short request id derived from a UUID4
_REQUEST_ID_LENGTH = 8


class ErrorHandlingMiddleware(BaseHTTPMiddleware):
    """
    error handling middleware that:
    - Catches all unhandled exceptions
    - Logs errors with context
    - Returns consistent error responses
    - Tracks error patterns
    """

    # Paths that should not be logged (health checks, metrics, etc.)
    # These are called frequently and would spam the logs
    QUIET_PATHS = {
        '/health',
        '/api/v1/health',
        '/health/basic',
        '/api/v1/llm/health',
        '/metrics',
        '/ready',
        '/live',
        '/api/v1/fixtures/status',
        '/api/v1/fixtures/extraction-progress',
        '/api/v1/fixtures/run-history',
        '/api/v1/semantic/health',
    }

    def __init__(self, app: ASGIApp) -> None:
        super().__init__(app)
        self.logger = logging.getLogger(__name__)
        self.error_counts: Dict[str, int] = {}
        self.error_patterns: Dict[str, int] = {}

    async def dispatch(self, request: Request, call_next) -> Response:
        """Handle requests and catch any exceptions"""
        start_time = datetime.now(timezone.utc)
        request_id = self._generate_request_id()
        
        # Add request ID to request state
        request.state.request_id = request_id
        
        try:
            # Skip logging entirely for quiet paths (health checks, etc.) to reduce noise
            is_quiet_path = request.url.path in self.QUIET_PATHS

            if not is_quiet_path:
                # Log incoming request for non-quiet paths (debug level to reduce noise)
                self.logger.debug(
                    f"Incoming request: {request.method} {request.url.path}",
                    extra={
                        "request_id": request_id,
                        "method": request.method,
                        "path": request.url.path,
                        "query_params": dict(request.query_params),
                        "user_agent": request.headers.get("user-agent"),
                        "client_ip": self._get_client_ip(request)
                    }
                )

            # Process request
            response = await call_next(request)

            if not is_quiet_path:
                # Log successful response for non-quiet paths (debug level to reduce noise)
                duration = (datetime.now(timezone.utc) - start_time).total_seconds()
                self.logger.debug(
                    f"Request completed: {request.method} {request.url.path}",
                    extra={
                        "request_id": request_id,
                        "status_code": response.status_code,
                        "duration_seconds": duration,
                        "response_size": response.headers.get("content-length", "unknown")
                    }
                )

            return response
            
        except HTTPException as e:
            # Handle HTTP exceptions (expected errors)
            duration = (datetime.now(timezone.utc) - start_time).total_seconds()
            
            self.logger.warning(
                f"HTTP exception: {e.status_code} - {e.detail}",
                extra={
                    "request_id": request_id,
                    "status_code": e.status_code,
                    "error_detail": e.detail,
                    "duration_seconds": duration,
                    "exception_type": "HTTPException"
                }
            )
            
            return JSONResponse(
                status_code=e.status_code,
                content={
                    "error": "HTTP Error",
                    "message": e.detail,
                    "status_code": e.status_code,
                    "request_id": request_id,
                    "timestamp": datetime.now(timezone.utc).isoformat()
                }
            )
            
        except asyncio.TimeoutError as e:
            # Handle timeout errors
            duration = (datetime.now(timezone.utc) - start_time).total_seconds()
            
            error_context = {
                "request_id": request_id,
                "method": request.method,
                "path": request.url.path,
                "duration_seconds": duration,
                "error_type": "TimeoutError"
            }
            
            log_error_with_context(self.logger, e, error_context)
            self._track_error("TimeoutError", request.url.path)
            
            return JSONResponse(
                status_code=_HTTP_STATUS_TIMEOUT,
                content={
                    "error": "Timeout Error",
                    "message": "Request timed out",
                    "status_code": _HTTP_STATUS_TIMEOUT,
                    "request_id": request_id,
                    "timestamp": datetime.now(timezone.utc).isoformat()
                }
            )
            
        except Exception as e:
            # Handle all other unexpected errors
            duration = (datetime.now(timezone.utc) - start_time).total_seconds()
            
            error_context = {
                "request_id": request_id,
                "method": request.method,
                "path": request.url.path,
                "duration_seconds": duration,
                "error_type": type(e).__name__,
                "traceback": traceback.format_exc()
            }
            
            log_error_with_context(self.logger, e, error_context)
            self._track_error(type(e).__name__, request.url.path)
            
            # Don't expose internal errors in production
            return JSONResponse(
                status_code=_HTTP_STATUS_INTERNAL_ERROR,
                content={
                    "error": "Internal Server Error",
                    "message": "An unexpected error occurred",
                    "status_code": _HTTP_STATUS_INTERNAL_ERROR,
                    "request_id": request_id,
                    "timestamp": datetime.now(timezone.utc).isoformat()
                }
            )
    
    def _generate_request_id(self) -> str:
        """Generate a unique request ID"""
        return str(uuid.uuid4())[:_REQUEST_ID_LENGTH]
    
    def _get_client_ip(self, request: Request) -> str:
        """Get client IP address"""
        forwarded_for = request.headers.get("X-Forwarded-For")
        if forwarded_for:
            return forwarded_for.split(",")[0].strip()
        
        real_ip = request.headers.get("X-Real-IP")
        if real_ip:
            return real_ip
        
        return request.client.host if request.client else "unknown"
    
    def _track_error(self, error_type: str, path: str) -> None:
        """Track error patterns for monitoring"""
        # Track error counts
        if error_type not in self.error_counts:
            self.error_counts[error_type] = 0
        self.error_counts[error_type] += 1
        
        # Track error patterns by path
        pattern_key = f"{error_type}:{path}"
        if pattern_key not in self.error_patterns:
            self.error_patterns[pattern_key] = 0
        self.error_patterns[pattern_key] += 1
        
        # Log pattern if it's becoming frequent
        if self.error_patterns[pattern_key] > _FREQUENT_ERROR_PATTERN_THRESHOLD:
            self.logger.warning(
                f"Frequent error pattern detected: {pattern_key}",
                extra={
                    "error_type": error_type,
                    "path": path,
                    "occurrence_count": self.error_patterns[pattern_key],
                    "error_pattern": True
                }
            )
    
    def get_error_stats(self) -> Dict[str, Any]:
        """Get error statistics for monitoring"""
        return {
            "error_counts": self.error_counts,
            "error_patterns": self.error_patterns,
            "total_errors": sum(self.error_counts.values())
        }

class ScraperErrorHandler:
    """
    Specialized error handler for scraper operations
    """
    
    def __init__(self) -> None:
        self.logger = logging.getLogger(f"{__name__}.ScraperErrorHandler")
        self.scraper_errors: Dict[str, Dict[str, int]] = {}
        self.recovery_strategies = {
            "ConnectionError": self._handle_connection_error,
            "TimeoutError": self._handle_timeout_error,
            "ValidationError": self._handle_validation_error,
            "AuthenticationError": self._handle_auth_error,
            "RateLimitError": self._handle_rate_limit_error,
            "BlockedError": self._handle_blocked_error,
            "ParsingError": self._handle_parsing_error
        }
    
    async def handle_scraper_error(self, error: Exception, context: Dict[str, Any]) -> Optional[Dict[str, Any]]:
        """
        Handle scraper-specific errors with recovery strategies
 
        Args:
        error: The exception that occurred
        context: Additional context (scraper_id, url, etc.)
 
        Returns:
        Recovery action if available, None otherwise
        """
        error_type = type(error).__name__
        scraper_id = context.get("scraper_id")
        
        # Track scraper errors
        if scraper_id:
            if scraper_id not in self.scraper_errors:
                self.scraper_errors[scraper_id] = {}
            
            if error_type not in self.scraper_errors[scraper_id]:
                self.scraper_errors[scraper_id][error_type] = 0
            
            self.scraper_errors[scraper_id][error_type] += 1
        
        # Log the error with context
        log_error_with_context(self.logger, error, context)
        
        # Try recovery strategy
        recovery_func = self.recovery_strategies.get(error_type)
        if recovery_func:
            try:
                return await recovery_func(error, context)
            except Exception as recovery_error:
                self.logger.error(
                    f"Recovery strategy failed for {error_type}",
                    extra={
                        "original_error": str(error),
                        "recovery_error": str(recovery_error),
                        "context": context
                    }
                )
        
        return None
    
    async def _handle_connection_error(self, error: Exception, context: Dict[str, Any]) -> Dict[str, Any]:
        """Handle connection errors"""
        return {
            "action": "retry",
            "delay": 5,
            "max_retries": 3,
            "strategy": "exponential_backoff"
        }
    
    async def _handle_timeout_error(self, error: Exception, context: Dict[str, Any]) -> Dict[str, Any]:
        """Handle timeout errors"""
        return {
            "action": "retry",
            "delay": 10,
            "max_retries": 2,
            "strategy": "increase_timeout"
        }
    
    async def _handle_validation_error(self, error: Exception, context: Dict[str, Any]) -> Dict[str, Any]:
        """Handle validation errors"""
        return {
            "action": "skip",
            "reason": "invalid_data",
            "notify_admin": True
        }
    
    async def _handle_auth_error(self, error: Exception, context: Dict[str, Any]) -> Dict[str, Any]:
        """Handle authentication errors"""
        return {
            "action": "refresh_auth",
            "delay": 30,
            "max_retries": 1
        }
    
    async def _handle_rate_limit_error(self, error: Exception, context: Dict[str, Any]) -> Dict[str, Any]:
        """Handle rate limiting errors"""
        return {
            "action": "backoff",
            "delay": 60,
            "strategy": "exponential_backoff",
            "max_delay": 300
        }
    
    async def _handle_blocked_error(self, error: Exception, context: Dict[str, Any]) -> Dict[str, Any]:
        """Handle blocked/banned errors.

        The `anti_bot_strategy` here is advisory — whichever caller reads
        this handler's output is expected to pass it to
        AntiBotFetcher.fetch(strategy=...). The legacy `use_flaresolverr`
        key was removed; downstream code should consult
        `anti_bot_strategy` instead.
        """
        return {
            "action": "switch_proxy",
            "delay": 120,
            "anti_bot_strategy": "force_flaresolverr",
            "increase_stealth": True,
        }
    
    async def _handle_parsing_error(self, error: Exception, context: Dict[str, Any]) -> Dict[str, Any]:
        """Handle parsing errors"""
        return {
            "action": "fallback_parser",
            "parser": "llm",
            "save_html": True
        }
    
    def get_scraper_error_stats(self) -> Dict[str, Any]:
        """Get error statistics for all scrapers"""
        return {
            "scraper_errors": self.scraper_errors,
            "total_scrapers_with_errors": len(self.scraper_errors),
            "most_common_errors": self._get_most_common_errors()
        }
    
    def _get_most_common_errors(self) -> Dict[str, int]:
        """Get the most common error types across all scrapers"""
        error_totals: Dict[str, int] = {}
        
        for scraper_errors in self.scraper_errors.values():
            for error_type, count in scraper_errors.items():
                if error_type not in error_totals:
                    error_totals[error_type] = 0
                error_totals[error_type] += count
        
        return dict(sorted(error_totals.items(), key=lambda x: x[1], reverse=True))

# Global error handler instance
scraper_error_handler = ScraperErrorHandler()