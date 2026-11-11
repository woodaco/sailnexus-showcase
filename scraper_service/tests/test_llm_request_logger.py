"""
Tests for the LLM Request Logger module.

These tests verify the request logging functionality including
request tracking, ID generation, log formatting, async logging operations,
circuit breaker behavior, and edge cases like concurrent requests and large payloads.
"""

import pytest
import asyncio
import sys
import os
from unittest.mock import AsyncMock, MagicMock
from datetime import datetime, timedelta, timezone

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from integrations.llm_request_logger import (
    LlmRequestLogger,
    LlmRequestLogEntry,
    BackendState,
    generate_request_id
)


class TestBackendState:
    """Tests for BackendState enum."""

    def test_all_states_exist(self):
        """Test that all expected backend states exist."""
        expected_states = ["UNKNOWN", "AVAILABLE", "UNAVAILABLE"]

        for state in expected_states:
            assert hasattr(BackendState, state)

    def test_state_values(self):
        """Test backend state string values."""
        assert BackendState.UNKNOWN.value == "unknown"
        assert BackendState.AVAILABLE.value == "available"
        assert BackendState.UNAVAILABLE.value == "unavailable"


class TestLlmRequestLogEntry:
    """Tests for LlmRequestLogEntry dataclass."""

    def test_default_values(self):
        """Test default values for log entry."""
        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate"
        )

        assert entry.request_id == "test-123"
        assert entry.server_id == 1
        assert entry.success is False
        assert entry.retry_attempt == 1
        assert entry.tried_servers == []
        assert entry.prompt is None
        assert entry.response is None

    def test_optional_fields(self):
        """Test optional fields can be set."""
        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate",
            prompt="Test prompt",
            system_prompt="You are a helpful assistant",
            temperature=0.7,
            top_k=40,
            top_p=0.9,
            max_tokens=2048,
            response="Generated response",
            prompt_tokens=50,
            completion_tokens=100,
            queue_wait_ms=100.5,
            generation_ms=500.0,
            total_duration_ms=600.5,
            success=True
        )

        assert entry.prompt == "Test prompt"
        assert entry.system_prompt == "You are a helpful assistant"
        assert entry.temperature == 0.7
        assert entry.top_k == 40
        assert entry.top_p == 0.9
        assert entry.max_tokens == 2048
        assert entry.response == "Generated response"
        assert entry.prompt_tokens == 50
        assert entry.completion_tokens == 100
        assert entry.queue_wait_ms == 100.5
        assert entry.generation_ms == 500.0
        assert entry.total_duration_ms == 600.5
        assert entry.success is True

    def test_timeout_diagnostics_fields(self):
        """Test timeout diagnostic fields."""
        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate",
            timeout_phase="connect",
            elapsed_before_timeout_ms=5000.0,
            configured_timeout_ms=30000.0,
            model_loading_status="loading",
            server_state='{"models": []}',
            prompt_size_chars=1000,
            error_details="Connection timeout after 5 seconds"
        )

        assert entry.timeout_phase == "connect"
        assert entry.elapsed_before_timeout_ms == 5000.0
        assert entry.configured_timeout_ms == 30000.0
        assert entry.model_loading_status == "loading"
        assert entry.server_state == '{"models": []}'
        assert entry.prompt_size_chars == 1000
        assert entry.error_details == "Connection timeout after 5 seconds"

    def test_to_dict_basic(self):
        """Test to_dict serialization."""
        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate",
            success=True
        )

        result = entry.to_dict()

        assert result["requestId"] == "test-123"
        assert result["serverId"] == 1
        assert result["serverUrl"] == "http://localhost:1234"
        assert result["serverName"] == "test-server"
        assert result["model"] == "llama3"
        assert result["operationType"] == "generate"
        assert result["success"] is True

    def test_to_dict_camel_case_conversion(self):
        """Test that to_dict converts to camelCase for JSON API."""
        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate",
            prompt_tokens=50,
            completion_tokens=100,
            queue_wait_ms=100.0,
            generation_ms=500.0,
            total_duration_ms=600.0,
            llm_total_duration_ns=600000000,
            error_message="Test error",
            error_code="TIMEOUT",
            retry_attempt=2,
            tried_servers=["server1", "server2"],
            context_window_size=4096
        )

        result = entry.to_dict()

        # Verify camelCase keys
        assert "promptTokens" in result
        assert "completionTokens" in result
        assert "queueWaitMs" in result
        assert "generationMs" in result
        assert "totalDurationMs" in result
        assert "llmTotalDurationNs" in result
        assert "errorMessage" in result
        assert "errorCode" in result
        assert "retryAttempt" in result
        assert "triedServers" in result
        assert "contextWindowSize" in result

    def test_to_dict_timestamp_serialization(self):
        """Test timestamp is serialized as ISO format."""
        fixed_time = datetime(2024, 1, 15, 12, 30, 45)
        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate",
            timestamp=fixed_time
        )

        result = entry.to_dict()

        assert result["timestamp"] == "2024-01-15T12:30:45"

    def test_to_dict_timeout_diagnostics(self):
        """Test timeout diagnostics are included in to_dict."""
        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate",
            timeout_phase="read",
            elapsed_before_timeout_ms=25000.0,
            configured_timeout_ms=30000.0,
            model_loading_status="loaded",
            server_state='{"status": "running"}',
            prompt_size_chars=5000,
            error_details="Read timeout"
        )

        result = entry.to_dict()

        assert result["timeoutPhase"] == "read"
        assert result["elapsedBeforeTimeoutMs"] == 25000.0
        assert result["configuredTimeoutMs"] == 30000.0
        assert result["modelLoadingStatus"] == "loaded"
        assert result["serverState"] == '{"status": "running"}'
        assert result["promptSizeChars"] == 5000
        assert result["errorDetails"] == "Read timeout"


class TestGenerateRequestId:
    """Tests for generate_request_id function."""

    def test_returns_string(self):
        """Test that generate_request_id returns a string."""
        request_id = generate_request_id()
        assert isinstance(request_id, str)

    def test_returns_valid_uuid(self):
        """Test that generate_request_id returns a valid UUID."""
        import uuid

        request_id = generate_request_id()

        # Should not raise ValueError if valid UUID
        parsed = uuid.UUID(request_id)
        assert str(parsed) == request_id

    def test_generates_unique_ids(self):
        """Test that generate_request_id generates unique IDs."""
        ids = [generate_request_id() for _ in range(100)]
        unique_ids = set(ids)

        assert len(unique_ids) == 100

    def test_concurrent_generation(self):
        """Test ID generation under concurrent conditions."""
        import threading

        ids = []
        lock = threading.Lock()

        def generate_ids():
            for _ in range(100):
                new_id = generate_request_id()
                with lock:
                    ids.append(new_id)

        threads = [threading.Thread(target=generate_ids) for _ in range(10)]

        for t in threads:
            t.start()
        for t in threads:
            t.join()

        # Should have 1000 unique IDs
        assert len(ids) == 1000
        assert len(set(ids)) == 1000


class TestLlmRequestLoggerInit:
    """Tests for LlmRequestLogger initialization."""

    def test_default_initialization(self, mock_aspnet_client):
        """Test default initialization parameters."""
        logger = LlmRequestLogger(mock_aspnet_client)

        assert logger._batch_size == 50
        assert logger._base_flush_interval == 10.0
        assert logger._max_buffer_size == 1000
        assert logger._enabled is True
        assert logger._running is False
        assert logger._buffer == []

    def test_custom_initialization(self, mock_aspnet_client):
        """Test custom initialization parameters."""
        logger = LlmRequestLogger(
            mock_aspnet_client,
            batch_size=100,
            flush_interval_seconds=30.0,
            max_buffer_size=500,
            enabled=False
        )

        assert logger._batch_size == 100
        assert logger._base_flush_interval == 30.0
        assert logger._max_buffer_size == 500
        assert logger._enabled is False

    def test_initial_state(self, mock_aspnet_client):
        """Test initial state values."""
        logger = LlmRequestLogger(mock_aspnet_client)

        assert logger._backend_state == BackendState.UNKNOWN
        assert logger._consecutive_failures == 0
        assert logger._circuit_open_since is None
        assert logger._total_logged == 0
        assert logger._total_sent == 0
        assert logger._total_dropped == 0
        assert logger._flush_errors == 0
        assert logger._successful_flushes == 0

    def test_circuit_breaker_constants(self, mock_aspnet_client):
        """Test circuit breaker constants are set correctly."""
        logger = LlmRequestLogger(mock_aspnet_client)

        assert logger.CIRCUIT_BREAKER_THRESHOLD == 3
        assert logger.CIRCUIT_BREAKER_RESET_TIMEOUT == 60.0
        assert logger.MAX_BACKOFF_INTERVAL == 300.0
        assert logger.BACKOFF_MULTIPLIER == 2.0


class TestLlmRequestLoggerProperties:
    """Tests for LlmRequestLogger properties."""

    def test_enabled_property(self, mock_aspnet_client):
        """Test enabled property getter and setter."""
        logger = LlmRequestLogger(mock_aspnet_client, enabled=True)

        assert logger.enabled is True

        logger.enabled = False
        assert logger.enabled is False

        logger.enabled = True
        assert logger.enabled is True

    def test_buffer_size_property(self, mock_aspnet_client):
        """Test buffer_size property."""
        logger = LlmRequestLogger(mock_aspnet_client)

        assert logger.buffer_size == 0

        # Manually add to buffer to test property
        logger._buffer.append(MagicMock())
        logger._buffer.append(MagicMock())

        assert logger.buffer_size == 2

    def test_backend_available_when_unknown(self, mock_aspnet_client):
        """Test backend_available returns True when state is UNKNOWN."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.UNKNOWN

        assert logger.backend_available is True

    def test_backend_available_when_available(self, mock_aspnet_client):
        """Test backend_available returns True when state is AVAILABLE."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.AVAILABLE

        assert logger.backend_available is True

    def test_backend_available_when_unavailable_recent(self, mock_aspnet_client):
        """Test backend_available returns False when recently unavailable."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.UNAVAILABLE
        logger._circuit_open_since = datetime.now(timezone.utc)

        assert logger.backend_available is False

    def test_backend_available_when_unavailable_timeout_elapsed(self, mock_aspnet_client):
        """Test backend_available returns True after timeout elapsed."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.UNAVAILABLE
        # Set circuit open time to beyond the reset timeout
        logger._circuit_open_since = datetime.now(timezone.utc) - timedelta(seconds=61)

        assert logger.backend_available is True

    def test_stats_property(self, mock_aspnet_client):
        """Test stats property returns correct statistics."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._total_logged = 100
        logger._total_sent = 90
        logger._total_dropped = 5
        logger._flush_errors = 2
        logger._successful_flushes = 10
        logger._backend_state = BackendState.AVAILABLE
        logger._consecutive_failures = 0
        logger._current_flush_interval = 10.0

        stats = logger.stats

        assert stats["enabled"] is True
        assert stats["running"] is False
        assert stats["buffer_size"] == 0
        assert stats["total_logged"] == 100
        assert stats["total_sent"] == 90
        assert stats["total_dropped"] == 5
        assert stats["flush_errors"] == 2
        assert stats["successful_flushes"] == 10
        assert stats["backend_state"] == "available"
        assert stats["consecutive_failures"] == 0
        assert stats["current_flush_interval"] == 10.0


class TestLlmRequestLoggerStateManagement:
    """Tests for LlmRequestLogger state management."""

    def test_set_backend_state_to_available(self, mock_aspnet_client):
        """Test setting backend state to available."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.UNAVAILABLE
        logger._circuit_open_since = datetime.now(timezone.utc)
        logger._current_flush_interval = 60.0

        logger._set_backend_state(BackendState.AVAILABLE)

        assert logger._backend_state == BackendState.AVAILABLE
        assert logger._circuit_open_since is None
        assert logger._current_flush_interval == logger._base_flush_interval

    def test_set_backend_state_to_unavailable(self, mock_aspnet_client):
        """Test setting backend state to unavailable."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.AVAILABLE
        logger._consecutive_failures = 3

        logger._set_backend_state(BackendState.UNAVAILABLE)

        assert logger._backend_state == BackendState.UNAVAILABLE
        assert logger._circuit_open_since is not None

    def test_set_backend_state_no_change(self, mock_aspnet_client):
        """Test that setting same state does nothing."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.AVAILABLE
        original_time = logger._last_state_change

        logger._set_backend_state(BackendState.AVAILABLE)

        assert logger._last_state_change == original_time

    def test_record_success(self, mock_aspnet_client):
        """Test recording a successful flush."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._consecutive_failures = 5
        logger._backend_state = BackendState.UNAVAILABLE

        logger._record_success()

        assert logger._consecutive_failures == 0
        assert logger._successful_flushes == 1
        assert logger._backend_state == BackendState.AVAILABLE

    def test_record_failure_below_threshold(self, mock_aspnet_client):
        """Test recording failure below circuit breaker threshold."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.AVAILABLE

        logger._record_failure()
        logger._record_failure()

        assert logger._consecutive_failures == 2
        assert logger._flush_errors == 2
        assert logger._backend_state == BackendState.AVAILABLE

    def test_record_failure_at_threshold(self, mock_aspnet_client):
        """Test recording failure at circuit breaker threshold."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.AVAILABLE
        logger._consecutive_failures = 2

        logger._record_failure()

        assert logger._consecutive_failures == 3
        assert logger._backend_state == BackendState.UNAVAILABLE

    def test_record_failure_exponential_backoff(self, mock_aspnet_client):
        """Test exponential backoff on failures."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._backend_state = BackendState.AVAILABLE
        logger._current_flush_interval = 10.0

        # Trigger circuit breaker (3 failures)
        for _ in range(3):
            logger._record_failure()

        # First backoff: 10.0 * 2.0 = 20.0
        assert logger._current_flush_interval == 20.0
        assert logger._backend_state == BackendState.UNAVAILABLE

        # Reset state to simulate recovery attempt
        logger._backend_state = BackendState.AVAILABLE
        logger._consecutive_failures = 0

        # Trigger circuit breaker again (3 more failures)
        for _ in range(3):
            logger._record_failure()

        # Second backoff: 20.0 * 2.0 = 40.0
        assert logger._current_flush_interval == 40.0

    def test_backoff_respects_maximum(self, mock_aspnet_client):
        """Test backoff does not exceed maximum."""
        logger = LlmRequestLogger(mock_aspnet_client)
        logger._current_flush_interval = 200.0
        logger._consecutive_failures = 2

        logger._record_failure()

        assert logger._current_flush_interval == 300.0  # MAX_BACKOFF_INTERVAL


class TestLlmRequestLoggerLogging:
    """Tests for LlmRequestLogger logging operations."""

    @pytest.mark.asyncio
    async def test_log_request_when_disabled(self, mock_aspnet_client):
        """Test log_request does nothing when disabled."""
        logger = LlmRequestLogger(mock_aspnet_client, enabled=False)

        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate"
        )

        await logger.log_request(entry)

        assert logger.buffer_size == 0
        assert logger._total_logged == 0

    @pytest.mark.asyncio
    async def test_log_request_adds_to_buffer(self, mock_aspnet_client):
        """Test log_request adds entry to buffer."""
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        entry = LlmRequestLogEntry(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            server_name="test-server",
            model="llama3",
            operation_type="generate"
        )

        await logger.log_request(entry)

        assert logger.buffer_size == 1
        assert logger._total_logged == 1

    @pytest.mark.asyncio
    async def test_log_request_auto_flush_at_batch_size(self, mock_aspnet_client):
        """Test log_request auto-flushes when batch size is reached."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=5)

        for i in range(5):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            await logger.log_request(entry)

        # Buffer should be empty after auto-flush
        assert logger.buffer_size == 0
        assert logger._total_sent == 5
        mock_aspnet_client.post_llm_request_logs.assert_called_once()

    @pytest.mark.asyncio
    async def test_log_request_buffer_overflow(self, mock_aspnet_client):
        """Test buffer overflow handling."""
        logger = LlmRequestLogger(
            mock_aspnet_client,
            batch_size=1000,  # High batch size so auto-flush doesn't trigger
            max_buffer_size=10
        )
        # Make backend unavailable to prevent flush
        logger._backend_state = BackendState.UNAVAILABLE
        logger._circuit_open_since = datetime.now(timezone.utc)

        # Add more entries than max_buffer_size
        for i in range(15):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            await logger.log_request(entry)

        # Buffer should be trimmed to max_buffer_size
        assert logger.buffer_size == 10
        assert logger._total_dropped == 5

    @pytest.mark.asyncio
    async def test_log_request_simple(self, mock_aspnet_client):
        """Test log_request_simple convenience method."""
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        await logger.log_request_simple(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            model="llama3",
            operation_type="generate",
            prompt="Test prompt",
            response="Test response",
            prompt_tokens=50,
            completion_tokens=100,
            success=True,
            temperature=0.7,
            server_name="test-server"
        )

        assert logger.buffer_size == 1

        entry = logger._buffer[0]
        assert entry.request_id == "test-123"
        assert entry.prompt == "Test prompt"
        assert entry.response == "Test response"
        assert entry.prompt_tokens == 50
        assert entry.completion_tokens == 100
        assert entry.success is True
        assert entry.temperature == 0.7

    @pytest.mark.asyncio
    async def test_log_request_simple_with_timeout_diagnostics(self, mock_aspnet_client):
        """Test log_request_simple with timeout diagnostics."""
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        await logger.log_request_simple(
            request_id="test-123",
            server_id=1,
            server_url="http://localhost:1234",
            model="llama3",
            operation_type="generate",
            success=False,
            error_message="Timeout",
            timeout_phase="read",
            elapsed_before_timeout_ms=25000.0,
            configured_timeout_ms=30000.0,
            model_loading_status="loaded",
            server_state='{"status": "busy"}',
            prompt_size_chars=5000,
            error_details="Read timeout while waiting for response"
        )

        entry = logger._buffer[0]
        assert entry.timeout_phase == "read"
        assert entry.elapsed_before_timeout_ms == 25000.0
        assert entry.configured_timeout_ms == 30000.0
        assert entry.error_details == "Read timeout while waiting for response"


class TestLlmRequestLoggerFlush:
    """Tests for LlmRequestLogger flush operations."""

    @pytest.mark.asyncio
    async def test_flush_empty_buffer(self, mock_aspnet_client):
        """Test flush with empty buffer."""
        logger = LlmRequestLogger(mock_aspnet_client)

        count = await logger.flush()

        assert count == 0
        mock_aspnet_client.post_llm_request_logs.assert_not_called()

    @pytest.mark.asyncio
    async def test_flush_success(self, mock_aspnet_client):
        """Test successful flush."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        # Add some entries
        for i in range(5):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            logger._buffer.append(entry)
            logger._total_logged += 1

        count = await logger.flush()

        assert count == 5
        assert logger.buffer_size == 0
        assert logger._total_sent == 5
        assert logger._backend_state == BackendState.AVAILABLE

    @pytest.mark.asyncio
    async def test_flush_failure_returns_logs_to_buffer(self, mock_aspnet_client):
        """Test that failed flush returns logs to buffer."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=False)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        # Add some entries
        for i in range(5):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            logger._buffer.append(entry)

        count = await logger.flush()

        assert count == 0
        assert logger.buffer_size == 5  # Logs returned to buffer
        assert logger._consecutive_failures == 1

    @pytest.mark.asyncio
    async def test_flush_exception_returns_logs_to_buffer(self, mock_aspnet_client):
        """Test that exception during flush returns logs to buffer."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(side_effect=Exception("Connection error"))
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        # Add some entries
        for i in range(5):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            logger._buffer.append(entry)

        count = await logger.flush()

        assert count == 0
        assert logger.buffer_size == 5
        assert logger._consecutive_failures == 1

    @pytest.mark.asyncio
    async def test_flush_skipped_when_circuit_open(self, mock_aspnet_client):
        """Test flush is skipped when circuit breaker is open."""
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)
        logger._backend_state = BackendState.UNAVAILABLE
        logger._circuit_open_since = datetime.now(timezone.utc)

        # Add some entries
        for i in range(5):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            logger._buffer.append(entry)

        count = await logger.flush()

        assert count == 0
        assert logger.buffer_size == 5  # Logs remain in buffer
        mock_aspnet_client.post_llm_request_logs.assert_not_called()

    @pytest.mark.asyncio
    async def test_flush_trims_buffer_on_failure(self, mock_aspnet_client):
        """Test buffer is trimmed on flush failure when over max size."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=False)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100, max_buffer_size=10)

        # Add more entries than max_buffer_size
        for i in range(15):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            logger._buffer.append(entry)

        count = await logger.flush()

        assert count == 0
        assert logger.buffer_size == 10  # Trimmed to max_buffer_size


class TestLlmRequestLoggerFlushLoop:
    """Tests for LlmRequestLogger flush loop operations."""

    @pytest.mark.asyncio
    async def test_start_flush_loop(self, mock_aspnet_client):
        """Test starting the flush loop."""
        logger = LlmRequestLogger(mock_aspnet_client, flush_interval_seconds=0.1)

        await logger.start_flush_loop()

        assert logger._running is True
        assert logger._flush_task is not None

        # Clean up
        await logger.stop_flush_loop()

    @pytest.mark.asyncio
    async def test_start_flush_loop_already_running(self, mock_aspnet_client):
        """Test starting flush loop when already running."""
        logger = LlmRequestLogger(mock_aspnet_client, flush_interval_seconds=0.1)
        logger._running = True

        await logger.start_flush_loop()

        # Should not create another task
        assert logger._flush_task is None

    @pytest.mark.asyncio
    async def test_stop_flush_loop(self, mock_aspnet_client):
        """Test stopping the flush loop."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, flush_interval_seconds=0.1)

        await logger.start_flush_loop()
        await logger.stop_flush_loop()

        assert logger._running is False
        assert logger._flush_task is None

    @pytest.mark.asyncio
    async def test_stop_flush_loop_flushes_remaining(self, mock_aspnet_client):
        """Test stop_flush_loop flushes remaining logs."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, flush_interval_seconds=10.0)

        await logger.start_flush_loop()

        # Add some entries
        for i in range(5):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            logger._buffer.append(entry)

        await logger.stop_flush_loop()

        # Should have flushed remaining logs
        assert logger.buffer_size == 0
        mock_aspnet_client.post_llm_request_logs.assert_called()

    @pytest.mark.asyncio
    async def test_flush_loop_periodic_flush(self, mock_aspnet_client):
        """Test flush loop performs periodic flushes."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, flush_interval_seconds=0.05, batch_size=100)

        await logger.start_flush_loop()

        # Add some entries
        for i in range(3):
            entry = LlmRequestLogEntry(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                server_name="test-server",
                model="llama3",
                operation_type="generate"
            )
            logger._buffer.append(entry)

        # Wait for periodic flush
        await asyncio.sleep(0.2)

        # Should have flushed
        assert logger.buffer_size == 0

        await logger.stop_flush_loop()


class TestLlmRequestLoggerConcurrency:
    """Tests for LlmRequestLogger concurrent operations."""

    @pytest.mark.asyncio
    async def test_concurrent_log_requests(self, mock_aspnet_client):
        """Test concurrent log request operations."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=1000)

        async def log_entries(start_idx: int, count: int):
            for i in range(count):
                await logger.log_request_simple(
                    request_id=f"test-{start_idx}-{i}",
                    server_id=1,
                    server_url="http://localhost:1234",
                    model="llama3",
                    operation_type="generate"
                )

        # Run multiple concurrent logging tasks
        tasks = [
            log_entries(0, 50),
            log_entries(100, 50),
            log_entries(200, 50),
            log_entries(300, 50),
        ]

        await asyncio.gather(*tasks)

        assert logger._total_logged == 200
        assert logger.buffer_size == 200

    @pytest.mark.asyncio
    async def test_concurrent_flush_and_log(self, mock_aspnet_client):
        """Test concurrent flush and log operations."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=1000)

        async def log_entries():
            for i in range(100):
                await logger.log_request_simple(
                    request_id=f"test-{i}",
                    server_id=1,
                    server_url="http://localhost:1234",
                    model="llama3",
                    operation_type="generate"
                )
                if i % 20 == 0:
                    await asyncio.sleep(0.01)

        async def periodic_flush():
            for _ in range(5):
                await asyncio.sleep(0.02)
                await logger.flush()

        await asyncio.gather(log_entries(), periodic_flush())

        # All entries should be logged
        assert logger._total_logged == 100
        # Some may be sent, some may be in buffer
        assert logger._total_sent + logger.buffer_size == 100


class TestLlmRequestLoggerLargePayloads:
    """Tests for LlmRequestLogger with large payloads."""

    @pytest.mark.asyncio
    async def test_large_prompt_logging(self, mock_aspnet_client):
        """Test logging with large prompt."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        large_prompt = "x" * 100000  # 100KB prompt

        await logger.log_request_simple(
            request_id="test-large",
            server_id=1,
            server_url="http://localhost:1234",
            model="llama3",
            operation_type="generate",
            prompt=large_prompt,
            prompt_size_chars=len(large_prompt)
        )

        assert logger.buffer_size == 1
        assert logger._buffer[0].prompt == large_prompt
        assert logger._buffer[0].prompt_size_chars == 100000

    @pytest.mark.asyncio
    async def test_large_response_logging(self, mock_aspnet_client):
        """Test logging with large response."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        large_response = "y" * 50000  # 50KB response

        await logger.log_request_simple(
            request_id="test-large",
            server_id=1,
            server_url="http://localhost:1234",
            model="llama3",
            operation_type="generate",
            response=large_response
        )

        assert logger.buffer_size == 1
        assert logger._buffer[0].response == large_response

    @pytest.mark.asyncio
    async def test_batch_large_payloads(self, mock_aspnet_client):
        """Test batching multiple large payloads."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=10)

        for i in range(10):
            large_prompt = f"prompt-{i}-" + "x" * 10000

            await logger.log_request_simple(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                model="llama3",
                operation_type="generate",
                prompt=large_prompt
            )

        # Should have auto-flushed at batch size
        assert logger.buffer_size == 0
        assert logger._total_sent == 10

        # Verify the call was made with all entries
        call_args = mock_aspnet_client.post_llm_request_logs.call_args
        assert len(call_args[0][0]) == 10


class TestLlmRequestLoggerErrorHandling:
    """Tests for LlmRequestLogger error handling."""

    @pytest.mark.asyncio
    async def test_log_error_entry(self, mock_aspnet_client):
        """Test logging an error entry."""
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        await logger.log_request_simple(
            request_id="test-error",
            server_id=1,
            server_url="http://localhost:1234",
            model="llama3",
            operation_type="generate",
            success=False,
            error_message="Connection refused",
            error_code="CONNECTION_ERROR"
        )

        entry = logger._buffer[0]
        assert entry.success is False
        assert entry.error_message == "Connection refused"
        assert entry.error_code == "CONNECTION_ERROR"

    @pytest.mark.asyncio
    async def test_log_retry_entry(self, mock_aspnet_client):
        """Test logging a retry entry."""
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=100)

        await logger.log_request_simple(
            request_id="test-retry",
            server_id=2,
            server_url="http://localhost:11435",
            model="llama3",
            operation_type="generate",
            retry_attempt=3,
            tried_servers=["server1", "server2", "server3"],
            success=True
        )

        entry = logger._buffer[0]
        assert entry.retry_attempt == 3
        assert entry.tried_servers == ["server1", "server2", "server3"]

    @pytest.mark.asyncio
    async def test_multiple_flush_failures_open_circuit(self, mock_aspnet_client):
        """Test multiple flush failures open circuit breaker."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=False)
        logger = LlmRequestLogger(mock_aspnet_client, batch_size=1)

        # Each log will trigger flush attempt due to batch_size=1
        for i in range(3):
            await logger.log_request_simple(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                model="llama3",
                operation_type="generate"
            )

        assert logger._consecutive_failures >= 3
        assert logger._backend_state == BackendState.UNAVAILABLE


class TestLlmRequestLoggerIntegration:
    """Integration tests for LlmRequestLogger."""

    @pytest.mark.asyncio
    async def test_full_lifecycle(self, mock_aspnet_client):
        """Test full logger lifecycle."""
        mock_aspnet_client.post_llm_request_logs = AsyncMock(return_value=True)
        logger = LlmRequestLogger(
            mock_aspnet_client,
            batch_size=5,
            flush_interval_seconds=0.1
        )

        # Start flush loop
        await logger.start_flush_loop()

        # Log some entries
        for i in range(12):
            await logger.log_request_simple(
                request_id=generate_request_id(),
                server_id=1,
                server_url="http://localhost:1234",
                model="llama3",
                operation_type="generate",
                prompt=f"Test prompt {i}",
                response=f"Test response {i}",
                prompt_tokens=50,
                completion_tokens=100,
                success=True
            )

        # Wait for flush
        await asyncio.sleep(0.2)

        # Stop flush loop
        await logger.stop_flush_loop()

        # Verify all entries were sent
        assert logger._total_logged == 12
        assert logger._total_sent == 12
        assert logger.buffer_size == 0

    @pytest.mark.asyncio
    async def test_recovery_from_backend_failure(self, mock_aspnet_client):
        """Test recovery from backend failure."""
        call_count = [0]

        async def mock_post(logs):
            call_count[0] += 1
            if call_count[0] <= 3:
                return False
            return True

        mock_aspnet_client.post_llm_request_logs = mock_post

        logger = LlmRequestLogger(mock_aspnet_client, batch_size=1)

        # First three attempts will fail
        for i in range(3):
            await logger.log_request_simple(
                request_id=f"test-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                model="llama3",
                operation_type="generate"
            )

        assert logger._backend_state == BackendState.UNAVAILABLE

        # Simulate circuit breaker timeout
        logger._circuit_open_since = datetime.now(timezone.utc) - timedelta(seconds=61)

        # Add more entries
        for i in range(5):
            await logger.log_request_simple(
                request_id=f"test-recover-{i}",
                server_id=1,
                server_url="http://localhost:1234",
                model="llama3",
                operation_type="generate"
            )

        # Should have recovered
        assert logger._successful_flushes > 0


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
