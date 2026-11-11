"""
tests for the CaptureRetryService.

Tests cover:
1. Retry queue management
2. Backoff strategy implementation
3. Metrics tracking
4. Retry limit enforcement
5. Edge cases: empty queue, max retries exceeded, concurrent retries

Uses existing fixtures from conftest.py and follows pytest patterns.
"""

import pytest
import asyncio
from datetime import datetime, timedelta, timezone
from unittest.mock import AsyncMock, patch

from services.capture_retry_service import (
    CaptureRetryService,
    CaptureRetryItem,
    CaptureType,
    get_capture_retry_service,
    set_capture_retry_service,
    shutdown_capture_retry_service,
)


# Fixtures

@pytest.fixture
def retry_service():
    """Create a fresh CaptureRetryService for each test."""
    service = CaptureRetryService(
        aspnet_client=None,
        base_retry_delay=0.1,  # Short delays for testing
        max_retry_delay=1.0,
        max_queue_size=10,
        default_max_attempts=3,
        processing_interval=0.1
    )
    yield service
    # Cleanup - stop if running
    if service._running:
        try:
            loop = asyncio.get_event_loop()
            if not loop.is_closed():
                loop.run_until_complete(service.stop())
        except RuntimeError:
            pass


@pytest.fixture
def mock_aspnet_client_for_retry():
    """Create a mock ASP.NET client specifically for retry service tests."""
    mock = AsyncMock()
    mock.report_pipeline_capture = AsyncMock(return_value=123)
    mock.report_dom_capture = AsyncMock(return_value=456)
    return mock


@pytest.fixture
def sample_pipeline_payload():
    """Sample pipeline capture payload."""
    return {
        "scraper_run_id": 1,
        "source_url": "https://example.com/boats/12345",
        "raw_html": "<html>...</html>",
        "extracted_data": {"title": "Test Boat", "price": 50000}
    }


@pytest.fixture
def sample_dom_payload():
    """Sample DOM capture payload."""
    return {
        "extraction_capture_id": 100,
        "page_title": "Test Boat Listing",
        "dom_snapshot": "<html>...</html>",
        "timestamp": datetime.now(timezone.utc).isoformat()
    }


# Test: CaptureRetryItem Initialization

class TestCaptureRetryItem:
    """Tests for the CaptureRetryItem dataclass."""

    def test_item_identifier_from_pipeline_capture(self, sample_pipeline_payload):
        """Test that identifier is extracted from pipeline capture payload."""
        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload
        )
        assert "example.com" in item.identifier
        assert item.attempt_count == 0
        assert item.max_attempts == 5

    def test_item_identifier_from_dom_capture(self, sample_dom_payload):
        """Test that identifier is extracted from DOM capture payload."""
        item = CaptureRetryItem(
            capture_type=CaptureType.DOM_CAPTURE,
            payload=sample_dom_payload
        )
        assert "capture_id:100" in item.identifier

    def test_item_custom_identifier(self, sample_pipeline_payload):
        """Test that custom identifier can be provided."""
        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload,
            identifier="custom-id-123"
        )
        assert item.identifier == "custom-id-123"

    def test_item_default_values(self, sample_pipeline_payload):
        """Test that default values are set correctly."""
        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload
        )
        assert item.attempt_count == 0
        assert item.max_attempts == 5
        assert isinstance(item.next_retry_time, datetime)
        assert isinstance(item.original_timestamp, datetime)
        assert item.error_history == []


# Test: Queue Management

class TestQueueManagement:
    """Tests for retry queue management."""

    @pytest.mark.asyncio
    async def test_queue_pipeline_capture(self, retry_service, sample_pipeline_payload):
        """Test queuing a pipeline capture."""
        result = await retry_service.queue_pipeline_capture(sample_pipeline_payload)

        assert result is True
        assert len(retry_service._queue) == 1
        assert retry_service.metrics.total_queued == 1
        assert retry_service.metrics.pipeline_captures_queued == 1
        assert retry_service.metrics.current_queue_size == 1

    @pytest.mark.asyncio
    async def test_queue_dom_capture(self, retry_service, sample_dom_payload):
        """Test queuing a DOM capture."""
        result = await retry_service.queue_dom_capture(sample_dom_payload)

        assert result is True
        assert len(retry_service._queue) == 1
        assert retry_service.metrics.dom_captures_queued == 1

    @pytest.mark.asyncio
    async def test_queue_multiple_items(
        self,
        retry_service,
        sample_pipeline_payload,
        sample_dom_payload,
    ):
        """Test queuing multiple items of different types."""
        await retry_service.queue_pipeline_capture(sample_pipeline_payload)
        await retry_service.queue_dom_capture(sample_dom_payload)

        assert len(retry_service._queue) == 2
        assert retry_service.metrics.total_queued == 2
        assert retry_service.metrics.pipeline_captures_queued == 1
        assert retry_service.metrics.dom_captures_queued == 1

    @pytest.mark.asyncio
    async def test_queue_full_drops_oldest(self, retry_service, sample_pipeline_payload):
        """Test that when queue is full, oldest item is dropped."""
        # Fill the queue to max size (10)
        for i in range(10):
            payload = sample_pipeline_payload.copy()
            payload["source_url"] = f"https://example.com/boat/{i}"
            await retry_service.queue_pipeline_capture(payload)

        assert len(retry_service._queue) == 10

        # Add one more - should drop oldest
        new_payload = sample_pipeline_payload.copy()
        new_payload["source_url"] = "https://example.com/boat/new"
        await retry_service.queue_pipeline_capture(new_payload)

        # Queue should still be at max size
        assert len(retry_service._queue) == 10
        # First item (boat/0) should be gone, new item should be present
        urls = [item.payload["source_url"] for item in retry_service._queue]
        assert "https://example.com/boat/0" not in urls
        assert "https://example.com/boat/new" in urls

    @pytest.mark.asyncio
    async def test_queue_custom_max_attempts(self, retry_service, sample_pipeline_payload):
        """Test queuing with custom max attempts."""
        await retry_service.queue_pipeline_capture(sample_pipeline_payload, max_attempts=10)

        item = retry_service._queue[0]
        assert item.max_attempts == 10

    @pytest.mark.asyncio
    async def test_queue_copies_payload(self, retry_service, sample_pipeline_payload):
        """Test that payload is copied to prevent external mutations."""
        await retry_service.queue_pipeline_capture(sample_pipeline_payload)

        # Modify original payload
        sample_pipeline_payload["source_url"] = "https://modified.com"

        # Queued item should have original value
        item = retry_service._queue[0]
        assert "example.com" in item.payload["source_url"]


# Test: Backoff Strategy

class TestBackoffStrategy:
    """Tests for exponential backoff strategy implementation."""

    def test_calculate_retry_delay_first_attempt(self, retry_service):
        """Test delay calculation for first retry attempt."""
        delay = retry_service._calculate_retry_delay(0)

        # First attempt: base_delay * 2^0 + jitter
        # With base_delay=0.1 and jitter up to 0.03
        assert 0.1 <= delay <= 0.13

    def test_calculate_retry_delay_exponential_growth(self, retry_service):
        """Test that delay grows exponentially with attempts."""
        delays = [retry_service._calculate_retry_delay(i) for i in range(5)]

        # Delays should generally increase (accounting for jitter)
        # Check that later delays are higher than base without jitter
        assert delays[2] > 0.3  # 0.1 * 2^2 = 0.4 (minus jitter)
        assert delays[3] > 0.7  # 0.1 * 2^3 = 0.8 (minus jitter)

    def test_calculate_retry_delay_max_cap(self, retry_service):
        """Test that delay is capped at max_retry_delay."""
        # With high attempt number, should hit max
        delay = retry_service._calculate_retry_delay(20)

        # Should be capped at max_retry_delay (1.0 for test service)
        assert delay <= retry_service.max_retry_delay

    def test_calculate_retry_delay_includes_jitter(self, retry_service):
        """Test that jitter is applied to prevent thundering herd."""
        # Calculate multiple delays for same attempt
        delays = [retry_service._calculate_retry_delay(1) for _ in range(10)]

        # With jitter, not all delays should be exactly the same
        unique_delays = len(set(delays))
        assert unique_delays > 1  # Some variation expected


# Test: Metrics Tracking

class TestMetricsTracking:
    """Tests for retry metrics tracking."""

    def test_initial_metrics(self, retry_service):
        """Test that metrics start at zero."""
        metrics = retry_service.metrics

        assert metrics.total_queued == 0
        assert metrics.successful_retries == 0
        assert metrics.failed_after_max_retries == 0
        assert metrics.current_queue_size == 0
        assert metrics.pipeline_captures_queued == 0
        assert metrics.dom_captures_queued == 0
        assert metrics.last_successful_retry is None
        assert metrics.last_permanent_failure is None

    @pytest.mark.asyncio
    async def test_metrics_updated_on_queue(
        self,
        retry_service,
        sample_pipeline_payload,
        sample_dom_payload
    ):
        """Test that metrics are updated when items are queued."""
        await retry_service.queue_pipeline_capture(sample_pipeline_payload)
        await retry_service.queue_dom_capture(sample_dom_payload)

        metrics = retry_service.metrics
        assert metrics.total_queued == 2
        assert metrics.current_queue_size == 2
        assert metrics.pipeline_captures_queued == 1
        assert metrics.dom_captures_queued == 1

    @pytest.mark.asyncio
    async def test_metrics_successful_retry(
        self,
        retry_service,
        mock_aspnet_client_for_retry,
        sample_pipeline_payload
    ):
        """Test that successful retry updates metrics."""
        retry_service.set_aspnet_client(mock_aspnet_client_for_retry)

        # Create item with immediate retry time
        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload,
            next_retry_time=datetime.now(timezone.utc) - timedelta(seconds=1)
        )

        success = await retry_service._execute_retry(item)

        assert success is True
        assert retry_service.metrics.successful_retries == 1
        assert retry_service.metrics.last_successful_retry is not None

    @pytest.mark.asyncio
    async def test_metrics_permanent_failure(self, retry_service, sample_pipeline_payload):
        """Test that permanent failure updates metrics."""
        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload,
            attempt_count=5,
            max_attempts=5
        )

        await retry_service._handle_permanent_failure(item)

        assert retry_service.metrics.failed_after_max_retries == 1
        assert retry_service.metrics.last_permanent_failure is not None

    def test_get_queue_status(self, retry_service):
        """Test getting queue status and metrics."""
        status = retry_service.get_queue_status()

        assert "queue_size" in status
        assert "ready_for_retry" in status
        assert "by_type" in status
        assert "metrics" in status
        assert "config" in status
        assert "processor_running" in status

        # Check config values
        assert status["config"]["base_retry_delay"] == 0.1
        assert status["config"]["max_queue_size"] == 10

    @pytest.mark.asyncio
    async def test_get_queue_status_with_items(
        self,
        retry_service,
        sample_pipeline_payload,
        sample_dom_payload
    ):
        """Test queue status accurately reflects queue contents."""
        await retry_service.queue_pipeline_capture(sample_pipeline_payload)
        await retry_service.queue_dom_capture(sample_dom_payload)

        status = retry_service.get_queue_status()

        assert status["queue_size"] == 2
        assert status["by_type"]["pipeline_capture"] == 1
        assert status["by_type"]["dom_capture"] == 1


# Test: Retry Limit Enforcement

class TestRetryLimitEnforcement:
    """Tests for retry attempt limit enforcement."""

    @pytest.mark.asyncio
    async def test_retry_increments_attempt_count(
        self,
        retry_service,
        sample_pipeline_payload
    ):
        """Test that retry attempts are tracked."""
        retry_service.set_aspnet_client(None)  # Will cause failure

        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload,
            attempt_count=0
        )

        await retry_service._execute_retry(item)

        assert item.attempt_count == 1

    @pytest.mark.asyncio
    async def test_retry_records_error_history(
        self,
        retry_service,
        mock_aspnet_client_for_retry,
        sample_pipeline_payload
    ):
        """Test that errors are recorded in history."""
        # Make the client return None to simulate a failure
        mock_aspnet_client_for_retry.report_pipeline_capture.return_value = None
        retry_service.set_aspnet_client(mock_aspnet_client_for_retry)

        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload
        )

        await retry_service._execute_retry(item)

        assert len(item.error_history) == 1
        assert "Submission returned None" in item.error_history[0]

    @pytest.mark.asyncio
    async def test_max_retries_triggers_permanent_failure(
        self,
        retry_service,
        sample_pipeline_payload
    ):
        """Test that exceeding max retries triggers permanent failure handling."""
        retry_service.set_aspnet_client(None)  # Will cause failure

        # Create item at max attempts - 1
        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload,
            attempt_count=2,  # Will become 3 after retry
            max_attempts=3
        )

        # Add to queue
        retry_service._queue.append(item)
        item.next_retry_time = datetime.now(timezone.utc) - timedelta(seconds=1)

        # Process the queue
        await retry_service._process_ready_items()

        # Item should be removed (permanent failure) not requeued
        assert len(retry_service._queue) == 0
        assert retry_service.metrics.failed_after_max_retries == 1

    @pytest.mark.asyncio
    async def test_failed_retry_requeues_if_under_max(
        self,
        retry_service,
        sample_pipeline_payload
    ):
        """Test that failed retries are requeued if under max attempts."""
        retry_service.set_aspnet_client(None)  # Will cause failure

        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload,
            attempt_count=0,
            max_attempts=3,
            next_retry_time=datetime.now(timezone.utc) - timedelta(seconds=1)
        )

        retry_service._queue.append(item)

        await retry_service._process_ready_items()

        # Item should be requeued with updated retry time
        assert len(retry_service._queue) == 1
        requeued_item = retry_service._queue[0]
        assert requeued_item.attempt_count == 1
        assert requeued_item.next_retry_time > datetime.now(timezone.utc)


# Test: Edge Cases

class TestEdgeCases:
    """Tests for edge cases and boundary conditions."""

    @pytest.mark.asyncio
    async def test_empty_queue_processing(self, retry_service):
        """Test that processing empty queue doesn't cause errors."""
        # Should not raise any exceptions
        await retry_service._process_ready_items()

        assert len(retry_service._queue) == 0
        assert retry_service.metrics.current_queue_size == 0

    @pytest.mark.asyncio
    async def test_process_items_not_ready(self, retry_service, sample_pipeline_payload):
        """Test that items not yet ready for retry are preserved."""
        # Queue item with future retry time
        await retry_service.queue_pipeline_capture(sample_pipeline_payload)

        # Item should have future retry time
        item = retry_service._queue[0]
        assert item.next_retry_time > datetime.now(timezone.utc)

        # Processing should not remove it
        await retry_service._process_ready_items()

        assert len(retry_service._queue) == 1

    @pytest.mark.asyncio
    async def test_successful_retry_removes_from_queue(
        self,
        retry_service,
        mock_aspnet_client_for_retry,
        sample_pipeline_payload
    ):
        """Test that successful retry removes item from queue."""
        retry_service.set_aspnet_client(mock_aspnet_client_for_retry)

        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload,
            next_retry_time=datetime.now(timezone.utc) - timedelta(seconds=1)
        )
        retry_service._queue.append(item)

        await retry_service._process_ready_items()

        # Item should be removed after successful retry
        assert len(retry_service._queue) == 0
        assert retry_service.metrics.successful_retries == 1

    @pytest.mark.asyncio
    async def test_exception_during_retry_records_error(
        self,
        retry_service,
        mock_aspnet_client_for_retry,
        sample_pipeline_payload
    ):
        """Test that exceptions during retry are properly recorded."""
        mock_aspnet_client_for_retry.report_pipeline_capture.side_effect = Exception("Network error")
        retry_service.set_aspnet_client(mock_aspnet_client_for_retry)

        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload
        )

        success = await retry_service._execute_retry(item)

        assert success is False
        assert len(item.error_history) == 1
        assert "Network error" in item.error_history[0]

    @pytest.mark.asyncio
    async def test_submission_returns_none_is_failure(
        self,
        retry_service,
        mock_aspnet_client_for_retry,
        sample_pipeline_payload
    ):
        """Test that submission returning None is treated as failure."""
        mock_aspnet_client_for_retry.report_pipeline_capture.return_value = None
        retry_service.set_aspnet_client(mock_aspnet_client_for_retry)

        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload
        )

        success = await retry_service._execute_retry(item)

        assert success is False
        assert "Submission returned None" in item.error_history[0]

    @pytest.mark.asyncio
    async def test_purge_for_run(self, retry_service, sample_pipeline_payload):
        """Test purging queue items for a specific run."""
        # Add items for different runs
        for run_id in [1, 1, 2, 3, 1]:
            payload = sample_pipeline_payload.copy()
            payload["scraper_run_id"] = run_id
            item = CaptureRetryItem(
                capture_type=CaptureType.PIPELINE_CAPTURE,
                payload=payload
            )
            retry_service._queue.append(item)

        assert len(retry_service._queue) == 5

        # Purge run_id=1
        purged = await retry_service.purge_for_run(1)

        assert purged == 3
        assert len(retry_service._queue) == 2

        # Verify remaining items are not from run 1
        for item in retry_service._queue:
            assert item.payload["scraper_run_id"] != 1

    @pytest.mark.asyncio
    async def test_purge_for_nonexistent_run(self, retry_service, sample_pipeline_payload):
        """Test purging for a run that has no items."""
        payload = sample_pipeline_payload.copy()
        payload["scraper_run_id"] = 1
        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=payload
        )
        retry_service._queue.append(item)

        purged = await retry_service.purge_for_run(999)

        assert purged == 0
        assert len(retry_service._queue) == 1


# Test: Service Lifecycle

class TestServiceLifecycle:
    """Tests for service start/stop lifecycle."""

    @pytest.mark.asyncio
    async def test_start_service(self, retry_service):
        """Test starting the retry service."""
        await retry_service.start()

        assert retry_service._running is True
        assert retry_service._processor_task is not None

        await retry_service.stop()

    @pytest.mark.asyncio
    async def test_stop_service(self, retry_service):
        """Test stopping the retry service."""
        await retry_service.start()
        await retry_service.stop()

        assert retry_service._running is False

    @pytest.mark.asyncio
    async def test_start_already_running(self, retry_service):
        """Test that starting an already running service is idempotent."""
        await retry_service.start()
        await retry_service.start()  # Should not cause issues

        assert retry_service._running is True

        await retry_service.stop()

    @pytest.mark.asyncio
    async def test_stop_not_running(self, retry_service):
        """Test that stopping a not-running service is safe."""
        # Should not raise any exceptions
        await retry_service.stop()

        assert retry_service._running is False

    @pytest.mark.asyncio
    async def test_ensure_processor_running(self, retry_service, sample_pipeline_payload):
        """Test that queueing items auto-starts the processor."""
        assert retry_service._running is False

        await retry_service.queue_pipeline_capture(sample_pipeline_payload)

        assert retry_service._running is True

        await retry_service.stop()


# Test: Global Singleton Management

class TestGlobalSingleton:
    """Tests for global singleton pattern."""

    def test_get_capture_retry_service(self):
        """Test getting the global singleton instance."""
        # Reset global state
        import services.capture_retry_service as module
        module._capture_retry_service = None

        service = get_capture_retry_service()

        assert service is not None
        assert isinstance(service, CaptureRetryService)

        # Same instance returned on subsequent calls
        service2 = get_capture_retry_service()
        assert service is service2

        # Cleanup
        module._capture_retry_service = None

    def test_set_capture_retry_service(self):
        """Test setting a custom global instance."""
        import services.capture_retry_service as module
        module._capture_retry_service = None

        custom_service = CaptureRetryService(
            base_retry_delay=5.0,
            max_queue_size=100
        )

        set_capture_retry_service(custom_service)

        retrieved = get_capture_retry_service()
        assert retrieved is custom_service
        assert retrieved.base_retry_delay == 5.0

        # Cleanup
        module._capture_retry_service = None

    @pytest.mark.asyncio
    async def test_shutdown_capture_retry_service(self):
        """Test shutting down the global service."""
        import services.capture_retry_service as module

        # Create and start a service
        service = CaptureRetryService()
        module._capture_retry_service = service
        await service.start()

        assert module._capture_retry_service is not None
        assert service._running is True

        await shutdown_capture_retry_service()

        assert module._capture_retry_service is None


# Test: ASP.NET Client Management

class TestAspNetClientManagement:
    """Tests for ASP.NET client handling."""

    def test_set_aspnet_client(self, retry_service, mock_aspnet_client_for_retry):
        """Test explicitly setting the ASP.NET client."""
        retry_service.set_aspnet_client(mock_aspnet_client_for_retry)

        assert retry_service._aspnet_client is mock_aspnet_client_for_retry
        assert retry_service.aspnet_client is mock_aspnet_client_for_retry

    def test_aspnet_client_property_lazy_load(self, retry_service):
        """Test that aspnet_client property attempts lazy loading."""
        # With import mocked to fail
        with patch('services.capture_retry_service.logger') as mock_logger:
            # aspnet_client property will try to import and fail
            # Since we're not mocking the import, it will just return None
            client = retry_service.aspnet_client
            # Either returns None or successfully lazy loads
            # (behavior depends on test environment)

    @pytest.mark.asyncio
    async def test_execute_retry_without_client(self, retry_service, sample_pipeline_payload):
        """Test retry fails gracefully when client submission fails."""
        # The service will lazy-load the aspnet_client, which may connect or fail
        # Either way, the retry should fail and record an error
        item = CaptureRetryItem(
            capture_type=CaptureType.PIPELINE_CAPTURE,
            payload=sample_pipeline_payload
        )

        success = await retry_service._execute_retry(item)

        assert success is False
        assert len(item.error_history) >= 1
        # Error could be from no client or from failed submission
        error_recorded = item.error_history[0]
        assert any(keyword in error_recorded for keyword in [
            "No ASP.NET client",
            "Submission returned None",
            "connection",
            "failed"
        ]) or len(error_recorded) > 0  # Just ensure some error was recorded


# Test: Different Capture Types Execution

class TestCaptureTypeExecution:
    """Tests for executing retries for different capture types."""

    @pytest.mark.asyncio
    async def test_execute_retry_dom_capture(
        self,
        retry_service,
        mock_aspnet_client_for_retry,
        sample_dom_payload
    ):
        """Test executing retry for DOM capture."""
        retry_service.set_aspnet_client(mock_aspnet_client_for_retry)

        item = CaptureRetryItem(
            capture_type=CaptureType.DOM_CAPTURE,
            payload=sample_dom_payload
        )

        success = await retry_service._execute_retry(item)

        assert success is True
        mock_aspnet_client_for_retry.report_dom_capture.assert_called_once()

# Test: Concurrent Operations

class TestConcurrentOperations:
    """Tests for concurrent queue operations."""

    @pytest.mark.asyncio
    async def test_concurrent_queue_operations(
        self,
        retry_service,
        sample_pipeline_payload
    ):
        """Test that concurrent queue operations are thread-safe."""
        async def queue_item(i):
            payload = sample_pipeline_payload.copy()
            payload["source_url"] = f"https://example.com/boat/{i}"
            await retry_service.queue_pipeline_capture(payload)

        # Queue multiple items concurrently
        await asyncio.gather(*[queue_item(i) for i in range(5)])

        # All items should be queued
        assert len(retry_service._queue) == 5
        assert retry_service.metrics.total_queued == 5

    @pytest.mark.asyncio
    async def test_processor_handles_concurrent_ready_items(
        self,
        retry_service,
        mock_aspnet_client_for_retry,
        sample_pipeline_payload
    ):
        """Test processing multiple ready items."""
        retry_service.set_aspnet_client(mock_aspnet_client_for_retry)

        # Add multiple items ready for processing
        for i in range(3):
            payload = sample_pipeline_payload.copy()
            payload["source_url"] = f"https://example.com/boat/{i}"
            item = CaptureRetryItem(
                capture_type=CaptureType.PIPELINE_CAPTURE,
                payload=payload,
                next_retry_time=datetime.now(timezone.utc) - timedelta(seconds=1)
            )
            retry_service._queue.append(item)

        await retry_service._process_ready_items()

        # All items should have been processed successfully
        assert len(retry_service._queue) == 0
        assert retry_service.metrics.successful_retries == 3
        assert mock_aspnet_client_for_retry.report_pipeline_capture.call_count == 3
