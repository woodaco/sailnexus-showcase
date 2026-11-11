"""
tests for utils/error_handling.py

Tests cover:
- ErrorSeverity and ErrorCategory enums
- ErrorDetails dataclass
- ServiceErrorException, RetryableError, FatalError exception hierarchy
- ErrorHandlingService: classify_error, determine_severity, handle_error, statistics
- with_error_handling decorator for async/sync functions
- error_context async context manager
- validate_and_convert utility
- safe_json_loads utility
- Global functions: get_error_statistics, reset_error_history
"""

import json
import pytest
from unittest.mock import AsyncMock, patch

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from utils.error_handling import (
    ErrorSeverity,
    ErrorCategory,
    ServiceErrorException,
    RetryableError,
    FatalError,
    ErrorHandlingService,
    with_error_handling,
    error_context,
    validate_and_convert,
    safe_json_loads,
    error_service,
    get_error_statistics,
    reset_error_history,
)


# Enum Tests

class TestEnums:
    """Tests for ErrorSeverity and ErrorCategory enums."""

    def test_error_severity_values(self):
        """ErrorSeverity should have low, medium, high, critical."""
        assert ErrorSeverity.LOW.value == "low"
        assert ErrorSeverity.MEDIUM.value == "medium"
        assert ErrorSeverity.HIGH.value == "high"
        assert ErrorSeverity.CRITICAL.value == "critical"

    def test_error_category_values(self):
        """ErrorCategory should have all expected categories."""
        categories = [c.value for c in ErrorCategory]
        assert "network" in categories
        assert "parsing" in categories
        assert "validation" in categories
        assert "authentication" in categories
        assert "rate_limit" in categories
        assert "unknown" in categories


# Exception Hierarchy Tests

class TestExceptionHierarchy:
    """Tests for the exception class hierarchy."""

    def test_service_error_exception_attributes(self):
        """ServiceErrorException should carry context and severity."""
        exc = ServiceErrorException(
            "test error",
            severity=ErrorSeverity.HIGH,
            category=ErrorCategory.NETWORK,
            context={"url": "http://example.com"},
            recoverable=True
        )
        assert str(exc) == "test error"
        assert exc.severity == ErrorSeverity.HIGH
        assert exc.category == ErrorCategory.NETWORK
        assert exc.context["url"] == "http://example.com"
        assert exc.recoverable is True
        assert exc.timestamp is not None

    def test_service_error_exception_defaults(self):
        """ServiceErrorException defaults should be medium/unknown."""
        exc = ServiceErrorException("msg")
        assert exc.severity == ErrorSeverity.MEDIUM
        assert exc.category == ErrorCategory.UNKNOWN
        assert exc.context == {}
        assert exc.recoverable is True

    def test_retryable_error_is_service_error(self):
        """RetryableError should be a subclass of ServiceErrorException."""
        exc = RetryableError("retry me")
        assert isinstance(exc, ServiceErrorException)

    def test_fatal_error_is_critical(self):
        """FatalError should always have CRITICAL severity and not recoverable."""
        exc = FatalError("fatal!")
        assert exc.severity == ErrorSeverity.CRITICAL
        assert exc.recoverable is False

    def test_fatal_error_inherits_service_error(self):
        """FatalError should be a subclass of ServiceErrorException."""
        assert issubclass(FatalError, ServiceErrorException)


# ErrorHandlingService Tests

class TestErrorHandlingService:
    """Tests for the centralized ErrorHandlingService."""

    def setup_method(self):
        """Reset error service state before each test."""
        self.service = ErrorHandlingService()

    def test_classify_error_network(self):
        """Network-related errors should be classified as NETWORK."""
        assert self.service.classify_error(ConnectionError("connection refused")) == ErrorCategory.NETWORK
        assert self.service.classify_error(TimeoutError("timeout")) == ErrorCategory.NETWORK

    def test_classify_error_rate_limit(self):
        """Rate limit errors should be classified as RATE_LIMIT."""
        assert self.service.classify_error(Exception("rate limit exceeded")) == ErrorCategory.RATE_LIMIT
        assert self.service.classify_error(Exception("429 too many requests")) == ErrorCategory.RATE_LIMIT

    def test_classify_error_authentication(self):
        """Auth errors should be classified as AUTHENTICATION."""
        assert self.service.classify_error(Exception("unauthorized access")) == ErrorCategory.AUTHENTICATION
        assert self.service.classify_error(Exception("403 forbidden")) == ErrorCategory.AUTHENTICATION

    def test_classify_error_parsing(self):
        """Parsing errors should be classified as PARSING."""
        assert self.service.classify_error(json.JSONDecodeError("bad", "", 0)) == ErrorCategory.PARSING

    def test_classify_error_resource(self):
        """Resource errors should be classified as RESOURCE."""
        assert self.service.classify_error(MemoryError("out of memory")) == ErrorCategory.RESOURCE

    def test_classify_error_configuration(self):
        """Config errors should be classified as CONFIGURATION."""
        assert self.service.classify_error(Exception("config parameter missing")) == ErrorCategory.CONFIGURATION

    def test_classify_error_unknown(self):
        """Unrecognized errors should be classified as UNKNOWN."""
        assert self.service.classify_error(RuntimeError("something weird")) == ErrorCategory.UNKNOWN

    def test_determine_severity_fatal(self):
        """FatalError should always be CRITICAL."""
        exc = FatalError("fatal")
        assert self.service.determine_severity(exc, ErrorCategory.UNKNOWN) == ErrorSeverity.CRITICAL

    def test_determine_severity_auth(self):
        """Authentication errors should be HIGH severity."""
        exc = Exception("auth")
        assert self.service.determine_severity(exc, ErrorCategory.AUTHENTICATION) == ErrorSeverity.HIGH

    def test_determine_severity_network(self):
        """Network errors should be MEDIUM severity."""
        exc = Exception("net")
        assert self.service.determine_severity(exc, ErrorCategory.NETWORK) == ErrorSeverity.MEDIUM

    def test_determine_severity_parsing(self):
        """Parsing errors should be LOW severity."""
        exc = Exception("parse")
        assert self.service.determine_severity(exc, ErrorCategory.PARSING) == ErrorSeverity.LOW

    @pytest.mark.asyncio
    async def test_handle_error_stores_in_history(self):
        """handle_error should add the error to history."""
        error = ValueError("test")
        details = await self.service.handle_error(error, {"key": "val"}, "test_op")
        assert len(self.service.error_history) == 1
        assert details.error_message == "test"
        assert details.context["key"] == "val"

    @pytest.mark.asyncio
    async def test_handle_error_tracks_pattern(self):
        """handle_error should track error patterns."""
        error = ConnectionError("connection timeout")
        await self.service.handle_error(error, {}, "op1")
        assert any("network" in k.lower() for k in self.service.error_patterns)

    @pytest.mark.asyncio
    async def test_handle_error_history_cap(self):
        """Error history should be capped at max_history_size."""
        self.service.max_history_size = 5
        for i in range(10):
            await self.service.handle_error(ValueError(f"err-{i}"), {}, "op")
        assert len(self.service.error_history) == 5

    @pytest.mark.asyncio
    async def test_handle_error_attempts_recovery_for_network(self):
        """Network errors should trigger recovery strategy."""
        error = ConnectionError("network down")
        with patch.object(self.service, '_recover_network_error', new_callable=AsyncMock, return_value=True) as mock_recover:
            details = await self.service.handle_error(error, {}, "op")
        assert details.recovery_attempted is True
        assert details.recovery_successful is True

    @pytest.mark.asyncio
    async def test_handle_error_no_recovery_for_critical(self):
        """CRITICAL errors should not attempt recovery."""
        error = FatalError("fatal crash")
        details = await self.service.handle_error(error, {}, "op")
        assert details.recovery_attempted is False

    def test_get_error_statistics_empty(self):
        """Statistics with no errors should show zeros."""
        stats = self.service.get_error_statistics()
        assert stats["total_errors"] == 0
        assert stats["recovery_success_rate"] == 0

    @pytest.mark.asyncio
    async def test_get_error_statistics_populated(self):
        """Statistics should reflect recorded errors."""
        await self.service.handle_error(ValueError("a"), {}, "op")
        await self.service.handle_error(ConnectionError("b timeout"), {}, "op")
        stats = self.service.get_error_statistics()
        assert stats["total_errors"] == 2
        assert stats["recent_errors_24h"] == 2

    def test_default_recovery_strategies_registered(self):
        """Default recovery strategies should be registered."""
        assert ErrorCategory.NETWORK in self.service.recovery_strategies
        assert ErrorCategory.RATE_LIMIT in self.service.recovery_strategies
        assert ErrorCategory.RESOURCE in self.service.recovery_strategies
        assert ErrorCategory.EXTERNAL_SERVICE in self.service.recovery_strategies


# with_error_handling decorator Tests

class TestWithErrorHandling:
    """Tests for the with_error_handling decorator."""

    def setup_method(self):
        """Reset global error service."""
        reset_error_history()

    @pytest.mark.asyncio
    async def test_async_function_normal(self):
        """Decorated async function should return normally on success."""
        @with_error_handling(operation_name="test_op", max_retries=0)
        async def good_func():
            return 42

        result = await good_func()
        assert result == 42

    @pytest.mark.asyncio
    async def test_async_retries_on_service_error(self):
        """RetryableError should trigger retries."""
        call_count = 0

        @with_error_handling(operation_name="retry_op", max_retries=2, retry_delay=0.01)
        async def flaky_func():
            nonlocal call_count
            call_count += 1
            if call_count < 3:
                raise RetryableError("temp failure")
            return "ok"

        result = await flaky_func()
        assert result == "ok"
        assert call_count == 3

    @pytest.mark.asyncio
    async def test_async_exhausts_retries(self):
        """Should raise after exhausting all retries."""
        @with_error_handling(operation_name="fail_op", max_retries=1, retry_delay=0.01)
        async def always_fails():
            raise RetryableError("always fails")

        with pytest.raises(RetryableError):
            await always_fails()

    @pytest.mark.asyncio
    async def test_unexpected_error_wraps_in_service_error(self):
        """Unexpected errors should be wrapped in ServiceErrorException."""
        @with_error_handling(operation_name="wrap_op", max_retries=0)
        async def unexpected():
            raise RuntimeError("unexpected")

        with pytest.raises(ServiceErrorException, match="Unexpected error"):
            await unexpected()

    def test_sync_function_normal(self):
        """Decorated sync function should return normally on success."""
        @with_error_handling(operation_name="sync_op")
        def good_sync():
            return 100

        result = good_sync()
        assert result == 100

    def test_sync_function_error_wraps(self):
        """Sync function errors should be wrapped in ServiceErrorException."""
        @with_error_handling(operation_name="sync_err")
        def bad_sync():
            raise TypeError("bad type")

        with pytest.raises(ServiceErrorException):
            bad_sync()


# error_context Tests

class TestErrorContext:
    """Tests for the error_context async context manager."""

    def setup_method(self):
        reset_error_history()

    @pytest.mark.asyncio
    async def test_error_context_no_error(self):
        """Context manager should do nothing on success."""
        async with error_context("op_name"):
            pass
        # No errors recorded
        assert len(error_service.error_history) == 0

    @pytest.mark.asyncio
    async def test_error_context_records_and_reraises(self):
        """Context manager should record error and re-raise it."""
        with pytest.raises(ValueError):
            async with error_context("op_name", {"key": "val"}):
                raise ValueError("test error")
        assert len(error_service.error_history) == 1


# validate_and_convert Tests

class TestValidateAndConvert:
    """Tests for the validate_and_convert utility."""

    def test_convert_to_int(self):
        """Should convert string to int."""
        assert validate_and_convert("42", int, "num") == 42

    def test_convert_to_float(self):
        """Should convert string to float."""
        assert validate_and_convert("3.14", float, "pi") == 3.14

    def test_convert_to_str(self):
        """Should convert int to string."""
        assert validate_and_convert(42, str, "val") == "42"

    def test_convert_bool_from_string(self):
        """Should convert various string representations to bool."""
        assert validate_and_convert("true", bool, "flag") is True
        assert validate_and_convert("yes", bool, "flag") is True
        assert validate_and_convert("1", bool, "flag") is True
        assert validate_and_convert("false", bool, "flag") is False
        assert validate_and_convert("no", bool, "flag") is False

    def test_convert_bool_from_bool(self):
        """Should preserve actual booleans."""
        assert validate_and_convert(True, bool, "flag") is True
        assert validate_and_convert(False, bool, "flag") is False

    def test_required_none_raises(self):
        """Required field with None should raise ServiceErrorException."""
        with pytest.raises(ServiceErrorException, match="Required field"):
            validate_and_convert(None, int, "field", required=True)

    def test_optional_none_returns_default(self):
        """Optional field with None should return default."""
        assert validate_and_convert(None, int, "field", default=99, required=True) == 99
        assert validate_and_convert(None, int, "field", required=False) is None

    def test_invalid_conversion_raises(self):
        """Invalid type conversion should raise ServiceErrorException."""
        with pytest.raises(ServiceErrorException, match="Cannot convert"):
            validate_and_convert("not-a-number", int, "num")


# safe_json_loads Tests

class TestSafeJsonLoads:
    """Tests for the safe_json_loads utility."""

    def test_valid_json(self):
        """Valid JSON should parse correctly."""
        result = safe_json_loads('{"key": "value"}')
        assert result == {"key": "value"}

    def test_valid_json_array(self):
        """Valid JSON array should parse correctly."""
        result = safe_json_loads('[1, 2, 3]')
        assert result == [1, 2, 3]

    def test_invalid_json_with_default(self):
        """Invalid JSON with default should return the default."""
        result = safe_json_loads("not json", default={"fallback": True})
        assert result == {"fallback": True}

    def test_invalid_json_no_default_raises(self):
        """Invalid JSON without default should raise ServiceErrorException."""
        with pytest.raises(ServiceErrorException, match="Invalid JSON"):
            safe_json_loads("not json at all {{{")


# Global function tests

class TestGlobalFunctions:
    """Tests for module-level convenience functions."""

    def test_get_error_statistics(self):
        """get_error_statistics should return a dict with expected keys."""
        reset_error_history()
        stats = get_error_statistics()
        assert "total_errors" in stats
        assert "error_patterns" in stats

    def test_reset_error_history(self):
        """reset_error_history should clear all history and patterns."""
        error_service.error_history.append("dummy")
        error_service.error_patterns["test"] = 1
        reset_error_history()
        assert len(error_service.error_history) == 0
        assert len(error_service.error_patterns) == 0
