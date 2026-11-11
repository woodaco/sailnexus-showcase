"""
 Error Handling Framework for Python Scraper Service

This module provides error handling, recovery mechanisms, and operational resilience
for the scraper service.
"""

import asyncio
import functools
import logging
import traceback
import time
from datetime import datetime, timedelta, timezone
from enum import Enum
from typing import Any, Callable, Dict, List, Optional, Type
from dataclasses import dataclass, field
from contextlib import asynccontextmanager
import json

from extraction.json_repair import parse_llm_json

logger = logging.getLogger(__name__)

# Recovery / retry tuning constants (seconds)
_NETWORK_RECOVERY_MAX_DELAY = 30
_RATE_LIMIT_BASE_DELAY = 60
_RATE_LIMIT_MAX_DELAY = 3600  # 1 hour
_RESOURCE_RECOVERY_DELAY = 5
_EXTERNAL_SERVICE_BASE_DELAY = 10
_EXTERNAL_SERVICE_MAX_DELAY = 300  # 5 minutes

# Error history bookkeeping
_DEFAULT_ERROR_HISTORY_SIZE = 1000
_RECENT_ERROR_WINDOW_HOURS = 24

# Field-value truncation in error context (avoid logging unbounded strings)
_ERROR_CONTEXT_VALUE_MAX_LEN = 100


class ErrorSeverity(Enum):
    """Error severity levels"""
    LOW = "low"
    MEDIUM = "medium"
    HIGH = "high"
    CRITICAL = "critical"


class ErrorCategory(Enum):
    """Error categories for classification"""
    NETWORK = "network"
    PARSING = "parsing"
    VALIDATION = "validation"
    AUTHENTICATION = "authentication"
    RATE_LIMIT = "rate_limit"
    RESOURCE = "resource"
    CONFIGURATION = "configuration"
    EXTERNAL_SERVICE = "external_service"
    DATA_QUALITY = "data_quality"
    BUSINESS_LOGIC = "business_logic"
    SYSTEM = "system"
    UNKNOWN = "unknown"


@dataclass
class ErrorDetails:
    """Detailed error information"""
    error_id: str
    timestamp: datetime
    error_type: str
    error_message: str
    severity: ErrorSeverity
    category: ErrorCategory
    context: Dict[str, Any] = field(default_factory=dict)
    stack_trace: Optional[str] = None
    recovery_attempted: bool = False
    recovery_successful: bool = False
    recovery_details: Optional[str] = None
    retry_count: int = 0
    max_retries: int = 3


class ServiceErrorException(Exception):
    """Base exception for service errors with enhanced context"""
    
    def __init__(
        self, 
        message: str, 
        severity: ErrorSeverity = ErrorSeverity.MEDIUM,
        category: ErrorCategory = ErrorCategory.UNKNOWN,
        context: Dict[str, Any] = None,
        recoverable: bool = True,
        original_exception: Exception = None
    ):
        super().__init__(message)
        self.severity = severity
        self.category = category
        self.context = context or {}
        self.recoverable = recoverable
        self.original_exception = original_exception
        self.timestamp = datetime.now(timezone.utc)


class RetryableError(ServiceErrorException):
    """Exception that indicates an operation can be retried"""
    pass


class FatalError(ServiceErrorException):
    """Exception that indicates a fatal error that cannot be recovered"""
    
    def __init__(self, *args, **kwargs):
        kwargs['recoverable'] = False
        kwargs['severity'] = ErrorSeverity.CRITICAL
        super().__init__(*args, **kwargs)


class ErrorHandlingService:
    """Centralized error handling and recovery service"""
    
    def __init__(self):
        self.error_history: List[ErrorDetails] = []
        self.max_history_size = _DEFAULT_ERROR_HISTORY_SIZE
        self.error_patterns: Dict[str, int] = {}
        self.recovery_strategies: Dict[ErrorCategory, Callable] = {}

        # Register default recovery strategies
        self._register_default_recovery_strategies()
    
    def _register_default_recovery_strategies(self):
        """Register default recovery strategies for common error categories"""
        self.recovery_strategies[ErrorCategory.NETWORK] = self._recover_network_error
        self.recovery_strategies[ErrorCategory.RATE_LIMIT] = self._recover_rate_limit_error
        self.recovery_strategies[ErrorCategory.RESOURCE] = self._recover_resource_error
        self.recovery_strategies[ErrorCategory.EXTERNAL_SERVICE] = self._recover_external_service_error
    
    async def _recover_network_error(self, error_details: ErrorDetails) -> bool:
        """Recovery strategy for network errors"""
        try:
            # Wait for network connectivity
            await asyncio.sleep(min(2 ** error_details.retry_count, _NETWORK_RECOVERY_MAX_DELAY))
            return True
        except Exception as e:
            logger.error(f"Network recovery failed: {e}")
            return False
    
    async def _recover_rate_limit_error(self, error_details: ErrorDetails) -> bool:
        """Recovery strategy for rate limit errors"""
        try:
            # Exponential backoff for rate limits
            delay = min(_RATE_LIMIT_BASE_DELAY * (2 ** error_details.retry_count), _RATE_LIMIT_MAX_DELAY)
            logger.info(f"Rate limit recovery: waiting {delay} seconds")
            await asyncio.sleep(delay)
            return True
        except Exception as e:
            logger.error(f"Rate limit recovery failed: {e}")
            return False
    
    async def _recover_resource_error(self, error_details: ErrorDetails) -> bool:
        """Recovery strategy for resource errors"""
        try:
            # Clear caches and free resources
            import gc
            gc.collect()
            await asyncio.sleep(_RESOURCE_RECOVERY_DELAY)
            return True
        except Exception as e:
            logger.error(f"Resource recovery failed: {e}")
            return False
    
    async def _recover_external_service_error(self, error_details: ErrorDetails) -> bool:
        """Recovery strategy for external service errors"""
        try:
            # Check service availability and wait
            await asyncio.sleep(min(_EXTERNAL_SERVICE_BASE_DELAY * (2 ** error_details.retry_count), _EXTERNAL_SERVICE_MAX_DELAY))
            return True
        except Exception as e:
            logger.error(f"External service recovery failed: {e}")
            return False
    
    def classify_error(self, error: Exception) -> ErrorCategory:
        """Classify an error into a category"""
        error_message = str(error).lower()
        error_type = type(error).__name__.lower()
        
        # Network errors
        if any(keyword in error_message for keyword in ['connection', 'timeout', 'network', 'dns']):
            return ErrorCategory.NETWORK
        
        # Rate limit errors
        if any(keyword in error_message for keyword in ['rate limit', 'too many requests', '429']):
            return ErrorCategory.RATE_LIMIT
        
        # Authentication errors
        if any(keyword in error_message for keyword in ['unauthorized', 'authentication', 'forbidden', '401', '403']):
            return ErrorCategory.AUTHENTICATION
        
        # Parsing errors
        if any(keyword in error_type for keyword in ['json', 'parse', 'decode', 'syntax']):
            return ErrorCategory.PARSING
        
        # Validation errors
        if any(keyword in error_type for keyword in ['validation', 'schema', 'field']):
            return ErrorCategory.VALIDATION
        
        # Resource errors
        if any(keyword in error_message for keyword in ['memory', 'disk', 'resource', 'limit']):
            return ErrorCategory.RESOURCE
        
        # Configuration errors
        if any(keyword in error_message for keyword in ['config', 'setting', 'parameter']):
            return ErrorCategory.CONFIGURATION
        
        return ErrorCategory.UNKNOWN
    
    def determine_severity(self, error: Exception, category: ErrorCategory) -> ErrorSeverity:
        """Determine error severity based on type and category"""
        if isinstance(error, FatalError):
            return ErrorSeverity.CRITICAL
        
        if category in [ErrorCategory.AUTHENTICATION, ErrorCategory.CONFIGURATION]:
            return ErrorSeverity.HIGH
        
        if category in [ErrorCategory.NETWORK, ErrorCategory.EXTERNAL_SERVICE]:
            return ErrorSeverity.MEDIUM
        
        if category in [ErrorCategory.PARSING, ErrorCategory.VALIDATION]:
            return ErrorSeverity.LOW
        
        return ErrorSeverity.MEDIUM
    
    async def handle_error(
        self, 
        error: Exception, 
        context: Dict[str, Any] = None,
        operation_name: str = "unknown_operation"
    ) -> ErrorDetails:
        """Handle an error with automatic classification and recovery"""
        error_id = f"{operation_name}_{int(time.time())}"
        category = self.classify_error(error)
        severity = self.determine_severity(error, category)
        
        error_details = ErrorDetails(
            error_id=error_id,
            timestamp=datetime.now(timezone.utc),
            error_type=type(error).__name__,
            error_message=str(error),
            severity=severity,
            category=category,
            context=context or {},
            stack_trace=traceback.format_exc()
        )
        
        # Track error patterns
        error_pattern = f"{category.value}:{type(error).__name__}"
        self.error_patterns[error_pattern] = self.error_patterns.get(error_pattern, 0) + 1
        
        # Attempt recovery if applicable
        if category in self.recovery_strategies and severity != ErrorSeverity.CRITICAL:
            try:
                error_details.recovery_attempted = True
                recovery_success = await self.recovery_strategies[category](error_details)
                error_details.recovery_successful = recovery_success
                
                if recovery_success:
                    error_details.recovery_details = f"Automatic recovery successful using {category.value} strategy"
                    logger.info(f"Error recovered automatically: {error_id}")
                else:
                    error_details.recovery_details = f"Automatic recovery failed using {category.value} strategy"
                    logger.warning(f"Error recovery failed: {error_id}")
                    
            except Exception as recovery_error:
                error_details.recovery_details = f"Recovery attempt failed: {recovery_error}"
                logger.error(f"Error during recovery: {recovery_error}")
        
        # Store error details
        self.error_history.append(error_details)
        if len(self.error_history) > self.max_history_size:
            self.error_history.pop(0)
        
        # Log error with context
        self._log_error(error_details)
        
        return error_details
    
    def _log_error(self, error_details: ErrorDetails):
        """Log error with appropriate level and context"""
        log_context = {
            "error_id": error_details.error_id,
            "category": error_details.category.value,
            "severity": error_details.severity.value,
            "recovery_attempted": error_details.recovery_attempted,
            "recovery_successful": error_details.recovery_successful,
            **error_details.context
        }
        
        if error_details.severity == ErrorSeverity.CRITICAL:
            logger.critical(f"CRITICAL ERROR: {error_details.error_message}", extra=log_context)
        elif error_details.severity == ErrorSeverity.HIGH:
            logger.error(f"HIGH SEVERITY: {error_details.error_message}", extra=log_context)
        elif error_details.severity == ErrorSeverity.MEDIUM:
            logger.warning(f"MEDIUM SEVERITY: {error_details.error_message}", extra=log_context)
        else:
            logger.info(f"LOW SEVERITY: {error_details.error_message}", extra=log_context)
    
    def get_error_statistics(self) -> Dict[str, Any]:
        """Get error statistics"""
        recent_errors = [e for e in self.error_history if e.timestamp > datetime.now(timezone.utc) - timedelta(hours=_RECENT_ERROR_WINDOW_HOURS)]
        
        stats = {
            "total_errors": len(self.error_history),
            "recent_errors_24h": len(recent_errors),
            "error_patterns": dict(self.error_patterns),
            "severity_breakdown": {},
            "category_breakdown": {},
            "recovery_success_rate": 0
        }
        
        if self.error_history:
            # Severity breakdown
            for severity in ErrorSeverity:
                count = sum(1 for e in self.error_history if e.severity == severity)
                stats["severity_breakdown"][severity.value] = count
            
            # Category breakdown
            for category in ErrorCategory:
                count = sum(1 for e in self.error_history if e.category == category)
                stats["category_breakdown"][category.value] = count
            
            # Recovery success rate
            recovery_attempted = sum(1 for e in self.error_history if e.recovery_attempted)
            recovery_successful = sum(1 for e in self.error_history if e.recovery_successful)
            
            if recovery_attempted > 0:
                stats["recovery_success_rate"] = recovery_successful / recovery_attempted
        
        return stats


# Global error handling service instance
error_service = ErrorHandlingService()


def with_error_handling(
    operation_name: str = None,
    max_retries: int = 3,
    retry_delay: float = 1.0,
    exponential_backoff: bool = True,
    capture_context: bool = True
):
    """Decorator for automatic error handling and retry logic"""
    
    def decorator(func: Callable) -> Callable:
        op_name = operation_name or func.__name__
        
        @functools.wraps(func)
        async def async_wrapper(*args, **kwargs):
            retry_count = 0
            context = {}
            
            if capture_context:
                context = {
                    "function": func.__name__,
                    "args_count": len(args),
                    "kwargs_keys": list(kwargs.keys()) if kwargs else []
                }
            
            while retry_count <= max_retries:
                try:
                    if asyncio.iscoroutinefunction(func):
                        return await func(*args, **kwargs)
                    else:
                        return func(*args, **kwargs)
                        
                except (RetryableError, ServiceErrorException) as e:
                    if retry_count >= max_retries:
                        await error_service.handle_error(e, context, op_name)
                        raise
                    
                    # Calculate delay with exponential backoff
                    delay = retry_delay
                    if exponential_backoff:
                        delay *= (2 ** retry_count)
                    
                    logger.warning(
                        f"Retrying {op_name} (attempt {retry_count + 1}/{max_retries + 1}) after {delay}s delay: {e}"
                    )
                    
                    await asyncio.sleep(delay)
                    retry_count += 1
                    
                except Exception as e:
                    # Handle unexpected errors
                    await error_service.handle_error(e, context, op_name)
                    raise ServiceErrorException(
                        f"Unexpected error in {op_name}: {e}",
                        severity=ErrorSeverity.HIGH,
                        category=ErrorCategory.SYSTEM,
                        original_exception=e
                    )
        
        @functools.wraps(func)
        def sync_wrapper(*args, **kwargs):
            # For sync functions, we can't use async error handling
            try:
                return func(*args, **kwargs)
            except Exception as e:
                # Log the error synchronously
                logger.error(f"Error in {op_name}: {e}", exc_info=True)
                raise ServiceErrorException(
                    f"Error in {op_name}: {e}",
                    severity=ErrorSeverity.MEDIUM,
                    category=error_service.classify_error(e),
                    original_exception=e
                )
        
        return async_wrapper if asyncio.iscoroutinefunction(func) else sync_wrapper
    
    return decorator


@asynccontextmanager
async def error_context(operation_name: str, context: Dict[str, Any] = None):
    """Context manager for error handling"""
    try:
        yield
    except Exception as e:
        await error_service.handle_error(e, context, operation_name)
        raise


def validate_and_convert(
    value: Any, 
    target_type: Type, 
    field_name: str = "value",
    default: Any = None,
    required: bool = True
) -> Any:
    """Validate and convert a value with error handling"""
    
    if value is None:
        if required and default is None:
            raise ServiceErrorException(
                f"Required field '{field_name}' is missing",
                severity=ErrorSeverity.MEDIUM,
                category=ErrorCategory.VALIDATION,
                context={"field_name": field_name, "target_type": target_type.__name__}
            )
        return default
    
    try:
        if target_type == bool:
            if isinstance(value, bool):
                return value
            if isinstance(value, str):
                return value.lower() in ('true', '1', 'yes', 'on')
            return bool(value)
        
        elif target_type in (int, float):
            return target_type(value)
        
        elif target_type == str:
            return str(value)
        
        elif target_type == dict:
            if isinstance(value, str):
                result = parse_llm_json(value)
                if result.success:
                    return result.data
                raise json.JSONDecodeError(result.original_error or "Failed to parse JSON", value, 0)
            return dict(value)

        elif target_type == list:
            if isinstance(value, str):
                result = parse_llm_json(value)
                if result.success:
                    return result.data
                raise json.JSONDecodeError(result.original_error or "Failed to parse JSON", value, 0)
            return list(value)
        
        else:
            return target_type(value)
            
    except (ValueError, TypeError, json.JSONDecodeError) as e:
        raise ServiceErrorException(
            f"Cannot convert '{field_name}' to {target_type.__name__}: {e}",
            severity=ErrorSeverity.MEDIUM,
            category=ErrorCategory.VALIDATION,
            context={
                "field_name": field_name,
                "value": str(value)[:_ERROR_CONTEXT_VALUE_MAX_LEN],  # Truncate for logging
                "target_type": target_type.__name__,
                "original_error": str(e)
            },
            original_exception=e
        )


def safe_json_loads(data: str, default: Any = None) -> Any:
    """Safely parse JSON with error handling, using LLM JSON repair"""
    try:
        result = parse_llm_json(data)
        if result.success:
            return result.data
        # If parse_llm_json failed, raise an error with the original error message
        raise json.JSONDecodeError(result.original_error or "Failed to parse JSON", data, 0)
    except (json.JSONDecodeError, TypeError) as e:
        logger.warning(f"JSON parsing failed: {e}")
        if default is not None:
            return default
        raise ServiceErrorException(
            f"Invalid JSON data: {e}",
            severity=ErrorSeverity.LOW,
            category=ErrorCategory.PARSING,
            original_exception=e
        )


def get_error_statistics() -> Dict[str, Any]:
    """Get global error statistics"""
    return error_service.get_error_statistics()


def reset_error_history():
    """Reset error history (useful for testing)"""
    error_service.error_history.clear()
    error_service.error_patterns.clear()