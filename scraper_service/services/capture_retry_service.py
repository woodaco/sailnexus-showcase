"""
Capture Retry Queue Service

Implements a resilient retry queue for failed extraction capture submissions.
Handles pipeline captures and DOM captures with:
- Exponential backoff retry strategy
- Configurable max retry attempts
- Persistent failure logging for debugging
- Background processing of queued items
- Graceful shutdown support

Usage:
 from services.capture_retry_service import get_capture_retry_service

 retry_service = get_capture_retry_service()

 # Queue a failed capture for retry
 retry_service.queue_pipeline_capture(capture_payload)
 retry_service.queue_dom_capture(dom_payload)
"""

import asyncio
import logging
import random
from collections import deque
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone
from enum import Enum
from typing import Any, Dict, List, Optional, TYPE_CHECKING

if TYPE_CHECKING:
    from integrations.callback_publisher import CallbackPublisher

logger = logging.getLogger(__name__)


class CaptureType(Enum):
    """Types of captures that can be queued for retry."""
    PIPELINE_CAPTURE = "pipeline_capture"
    DOM_CAPTURE = "dom_capture"


@dataclass
class CaptureRetryItem:
    """
    Represents a capture submission queued for retry.

    Attributes:
    capture_type: Type of capture (pipeline, DOM, or review)
    payload: The capture data to submit
    attempt_count: Number of retry attempts made
    max_attempts: Maximum retry attempts before permanent failure
    next_retry_time: When the next retry should be attempted
    error_history: List of error messages from previous attempts
    original_timestamp: When the capture was first queued
    identifier: Human-readable identifier for logging (e.g., URL or ID)
    """
    capture_type: CaptureType
    payload: Dict[str, Any]
    attempt_count: int = 0
    max_attempts: int = 5
    next_retry_time: datetime = field(default_factory=lambda: datetime.now(timezone.utc))
    error_history: List[str] = field(default_factory=list)
    original_timestamp: datetime = field(default_factory=lambda: datetime.now(timezone.utc))
    identifier: str = ""

    def __post_init__(self):
        """Extract identifier from payload if not provided."""
        if not self.identifier:
            if self.capture_type == CaptureType.PIPELINE_CAPTURE:
                self.identifier = self.payload.get("source_url", "unknown")[:80]
            elif self.capture_type == CaptureType.DOM_CAPTURE:
                self.identifier = f"capture_id:{self.payload.get('extraction_capture_id', 0)}"


@dataclass
class RetryMetrics:
    """Metrics for monitoring the retry queue performance."""
    total_queued: int = 0
    successful_retries: int = 0
    failed_after_max_retries: int = 0
    current_queue_size: int = 0
    pipeline_captures_queued: int = 0
    dom_captures_queued: int = 0
    last_successful_retry: Optional[datetime] = None
    last_permanent_failure: Optional[datetime] = None


class CaptureRetryService:
    """
    Service for managing retry of failed extraction capture submissions.

    Implements a resilient queue with exponential backoff to handle temporary
    failures when submitting captures to the ASP.NET backend.

    Key features:
    - Separate queuing for pipeline captures and DOM captures
    - Exponential backoff with jitter to prevent thundering herd
    - Configurable max retry attempts
    - Detailed failure logging for debugging
    - Background task processing
    - Metrics for monitoring
    """

    def __init__(
        self,
        aspnet_client: Optional['CallbackPublisher'] = None,
        base_retry_delay: float = 2.0,
        max_retry_delay: float = 300.0,
        max_queue_size: int = 500,
        default_max_attempts: int = 5,
        processing_interval: float = 5.0
    ):
        """
        Initialize the capture retry service.

        Args:
        aspnet_client: ASP.NET callback client for submission
        base_retry_delay: Base delay in seconds for exponential backoff
        max_retry_delay: Maximum delay between retries in seconds
        max_queue_size: Maximum items allowed in queue
        default_max_attempts: Default max retry attempts per item
        processing_interval: How often to check queue for items to process
        """
        self._aspnet_client = aspnet_client
        self.base_retry_delay = base_retry_delay
        self.max_retry_delay = max_retry_delay
        self.max_queue_size = max_queue_size
        self.default_max_attempts = default_max_attempts
        self.processing_interval = processing_interval

        # The retry queue
        self._queue: deque[CaptureRetryItem] = deque()
        self._queue_lock = asyncio.Lock()

        # Processing state
        self._processor_task: Optional[asyncio.Task] = None
        self._running = False
        self._shutdown_event = asyncio.Event()

        # Metrics
        self.metrics = RetryMetrics()

        logger.debug(
            f"CaptureRetryService initialized: base_delay={base_retry_delay}s, "
            f"max_delay={max_retry_delay}s, max_queue={max_queue_size}, "
            f"max_attempts={default_max_attempts}"
        )

    @property
    def aspnet_client(self) -> Optional['CallbackPublisher']:
        """Get the ASP.NET client, lazily loading if needed."""
        if self._aspnet_client is None:
            try:
                from integrations.callback_publisher import get_callback_publisher
                self._aspnet_client = get_callback_publisher()
            except ImportError:
                logger.warning("Could not import ASP.NET client for retry service")
        return self._aspnet_client

    def set_aspnet_client(self, client: 'CallbackPublisher') -> None:
        """Set the ASP.NET client explicitly."""
        self._aspnet_client = client

    async def start(self) -> None:
        """Start the background queue processor."""
        if self._running:
            logger.debug("Retry service already running")
            return

        self._running = True
        self._shutdown_event.clear()

        try:
            loop = asyncio.get_running_loop()
            self._processor_task = loop.create_task(self._process_queue())
            logger.info("Capture retry service started")
        except RuntimeError:
            logger.warning("No event loop running, retry processor will start when queue is used")

    async def stop(self) -> None:
        """Stop the background queue processor gracefully."""
        if not self._running:
            return

        logger.info("Stopping capture retry service...")
        self._running = False
        self._shutdown_event.set()

        if self._processor_task and not self._processor_task.done():
            self._processor_task.cancel()
            try:
                await self._processor_task
            except asyncio.CancelledError:
                pass

        # Log final queue state
        if len(self._queue) > 0:
            logger.warning(
                f"Capture retry service stopped with {len(self._queue)} items still in queue"
            )
        else:
            logger.info("Capture retry service stopped cleanly")

    def _calculate_retry_delay(self, attempt: int) -> float:
        """
        Calculate delay for next retry using exponential backoff with jitter.

        Formula: min(base_delay * 2^attempt + jitter, max_delay)
        Jitter is random 0-30% of base delay to prevent thundering herd.

        Args:
        attempt: Current attempt number (0-indexed)

        Returns:
        Delay in seconds before next retry
        """
        base_delay = self.base_retry_delay * (2 ** attempt)
        jitter = random.uniform(0, self.base_retry_delay * 0.3)
        return min(base_delay + jitter, self.max_retry_delay)

    async def _ensure_processor_running(self) -> None:
        """Ensure the background processor is running."""
        if not self._running:
            await self.start()

    async def queue_pipeline_capture(
        self,
        payload: Dict[str, Any],
        max_attempts: Optional[int] = None
    ) -> bool:
        """
        Queue a failed pipeline capture for retry.

        Args:
        payload: Pipeline capture data (snake_case keys)
        max_attempts: Optional override for max retry attempts

        Returns:
        True if queued successfully, False if queue is full
        """
        return await self._queue_item(
            CaptureType.PIPELINE_CAPTURE,
            payload,
            max_attempts or self.default_max_attempts
        )

    async def queue_dom_capture(
        self,
        payload: Dict[str, Any],
        max_attempts: Optional[int] = None
    ) -> bool:
        """
        Queue a failed DOM capture for retry.

        Args:
        payload: DOM capture data (snake_case keys)
        max_attempts: Optional override for max retry attempts

        Returns:
        True if queued successfully, False if queue is full
        """
        return await self._queue_item(
            CaptureType.DOM_CAPTURE,
            payload,
            max_attempts or self.default_max_attempts
        )

    async def _queue_item(
        self,
        capture_type: CaptureType,
        payload: Dict[str, Any],
        max_attempts: int
    ) -> bool:
        """
        Internal method to queue any capture type.

        Args:
        capture_type: Type of capture
        payload: Capture data
        max_attempts: Max retry attempts

        Returns:
        True if queued, False if queue full
        """
        await self._ensure_processor_running()

        async with self._queue_lock:
            if len(self._queue) >= self.max_queue_size:
                # Queue is full - drop oldest item
                dropped = self._queue.popleft()
                logger.warning(
                    f"Retry queue full ({self.max_queue_size}), dropped oldest item: "
                    f"type={dropped.capture_type.value}, id={dropped.identifier}, "
                    f"attempts={dropped.attempt_count}"
                )

            # Calculate initial retry delay
            delay = self._calculate_retry_delay(0)

            item = CaptureRetryItem(
                capture_type=capture_type,
                payload=payload.copy(),  # Copy to prevent mutations
                max_attempts=max_attempts,
                next_retry_time=datetime.now(timezone.utc) + timedelta(seconds=delay)
            )

            self._queue.append(item)

            # Update metrics
            self.metrics.total_queued += 1
            self.metrics.current_queue_size = len(self._queue)

            if capture_type == CaptureType.PIPELINE_CAPTURE:
                self.metrics.pipeline_captures_queued += 1
            elif capture_type == CaptureType.DOM_CAPTURE:
                self.metrics.dom_captures_queued += 1

            logger.info(
                f"Queued {capture_type.value} for retry: {item.identifier}, "
                f"next_retry={item.next_retry_time.isoformat()}, "
                f"queue_size={len(self._queue)}"
            )

        return True

    async def _process_queue(self) -> None:
        """
        Background task that processes the retry queue.

        Runs continuously, checking for items ready to retry.
        Uses exponential backoff on failures.
        """
        logger.info("Capture retry queue processor started")

        while self._running:
            try:
                await self._process_ready_items()

                # Wait for next processing interval or shutdown
                try:
                    await asyncio.wait_for(
                        self._shutdown_event.wait(),
                        timeout=self.processing_interval
                    )
                    # If we get here, shutdown was requested
                    break
                except asyncio.TimeoutError:
                    # Normal timeout, continue processing
                    pass

            except asyncio.CancelledError:
                logger.debug("Queue processor cancelled")
                break
            except Exception as e:
                logger.error(
                    f"Error in retry queue processor: {e}",
                    exc_info=True
                )
                await asyncio.sleep(self.processing_interval * 2)

        logger.info("Capture retry queue processor stopped")

    async def _process_ready_items(self) -> None:
        """Process all items in the queue that are ready for retry."""
        current_time = datetime.now(timezone.utc)
        items_to_requeue: List[CaptureRetryItem] = []

        async with self._queue_lock:
            items_to_process = []

            # Collect ready items
            while self._queue:
                item = self._queue.popleft()

                if current_time >= item.next_retry_time:
                    items_to_process.append(item)
                else:
                    # Not ready yet, will requeue
                    items_to_requeue.append(item)

        # Process items outside the lock
        for item in items_to_process:
            success = await self._execute_retry(item)

            if not success:
                if item.attempt_count < item.max_attempts:
                    # Schedule for another retry
                    delay = self._calculate_retry_delay(item.attempt_count)
                    item.next_retry_time = datetime.now(timezone.utc) + timedelta(seconds=delay)
                    items_to_requeue.append(item)
                else:
                    # Max attempts reached - log permanent failure
                    await self._handle_permanent_failure(item)

        # Requeue items
        async with self._queue_lock:
            for item in items_to_requeue:
                self._queue.append(item)

            self.metrics.current_queue_size = len(self._queue)

    async def _execute_retry(self, item: CaptureRetryItem) -> bool:
        """
        Execute a retry attempt for a capture.

        Args:
        item: The retry item to process

        Returns:
        True if successful, False if retry needed
        """
        item.attempt_count += 1

        logger.info(
            f"Retrying {item.capture_type.value} (attempt {item.attempt_count}/{item.max_attempts}): "
            f"{item.identifier}"
        )

        client = self.aspnet_client
        if client is None:
            error_msg = "No ASP.NET client available for retry"
            item.error_history.append(f"[{datetime.now(timezone.utc).isoformat()}] {error_msg}")
            logger.warning(error_msg)
            return False

        try:
            result: Optional[int] = None

            if item.capture_type == CaptureType.PIPELINE_CAPTURE:
                result = await client.report_pipeline_capture(item.payload)
            elif item.capture_type == CaptureType.DOM_CAPTURE:
                result = await client.report_dom_capture(item.payload)

            if result is not None:
                # Success!
                self.metrics.successful_retries += 1
                self.metrics.last_successful_retry = datetime.now(timezone.utc)

                logger.info(
                    f"Retry successful for {item.capture_type.value}: {item.identifier}, "
                    f"created_id={result}, attempts={item.attempt_count}"
                )
                return True
            else:
                # Submission returned None (failure)
                error_msg = "Submission returned None"
                item.error_history.append(f"[{datetime.now(timezone.utc).isoformat()}] {error_msg}")

                logger.warning(
                    f"Retry failed for {item.capture_type.value}: {item.identifier}, "
                    f"attempt={item.attempt_count}/{item.max_attempts}"
                )
                return False

        except Exception as e:
            error_msg = f"{type(e).__name__}: {str(e)}"
            item.error_history.append(f"[{datetime.now(timezone.utc).isoformat()}] {error_msg}")

            logger.warning(
                f"Retry exception for {item.capture_type.value}: {item.identifier}, "
                f"attempt={item.attempt_count}/{item.max_attempts}, error={error_msg}"
            )
            return False

    async def _handle_permanent_failure(self, item: CaptureRetryItem) -> None:
        """
        Handle a capture that has exceeded max retry attempts.

        Logs detailed failure information for debugging and monitoring.

        Args:
        item: The failed retry item
        """
        self.metrics.failed_after_max_retries += 1
        self.metrics.last_permanent_failure = datetime.now(timezone.utc)

        # Calculate total time spent trying
        total_duration = datetime.now(timezone.utc) - item.original_timestamp

        logger.error(
            f"PERMANENT FAILURE: {item.capture_type.value} after {item.max_attempts} attempts\n"
            f"  Identifier: {item.identifier}\n"
            f"  Original timestamp: {item.original_timestamp.isoformat()}\n"
            f"  Total duration: {total_duration}\n"
            f"  Error history:\n" +
            "\n".join(f"    - {error}" for error in item.error_history[-5:])  # Last 5 errors
        )

        # Log payload summary for debugging (not full payload to avoid log bloat)
        if item.capture_type == CaptureType.PIPELINE_CAPTURE:
            logger.error(
                f"  Payload summary: run_id={item.payload.get('scraper_run_id')}, "
                f"url={item.payload.get('source_url', '')[:100]}"
            )
        elif item.capture_type == CaptureType.DOM_CAPTURE:
            logger.error(
                f"  Payload summary: capture_id={item.payload.get('extraction_capture_id')}, "
                f"page_title={item.payload.get('page_title', '')[:50]}"
            )

    async def purge_for_run(self, run_id: int) -> int:
        """
        Remove all queued items for a cancelled/completed run.

        Useful when a scraper run is cancelled to avoid processing
        stale captures.

        Args:
        run_id: The scraper run ID to purge

        Returns:
        Number of items purged
        """
        async with self._queue_lock:
            initial_count = len(self._queue)

            self._queue = deque(
                item for item in self._queue
                if item.payload.get("scraper_run_id") != run_id
            )

            purged_count = initial_count - len(self._queue)
            self.metrics.current_queue_size = len(self._queue)

        if purged_count > 0:
            logger.info(f"Purged {purged_count} retry items for run {run_id}")

        return purged_count

    def get_queue_status(self) -> Dict[str, Any]:
        """
        Get current queue status and metrics.

        Returns:
        Dictionary with queue status information
        """
        # Count items by type and status
        by_type = {t.value: 0 for t in CaptureType}
        ready_count = 0
        current_time = datetime.now(timezone.utc)

        for item in self._queue:
            by_type[item.capture_type.value] += 1
            if current_time >= item.next_retry_time:
                ready_count += 1

        return {
            "queue_size": len(self._queue),
            "ready_for_retry": ready_count,
            "by_type": by_type,
            "metrics": {
                "total_queued": self.metrics.total_queued,
                "successful_retries": self.metrics.successful_retries,
                "failed_after_max_retries": self.metrics.failed_after_max_retries,
                "last_successful_retry": (
                    self.metrics.last_successful_retry.isoformat()
                    if self.metrics.last_successful_retry else None
                ),
                "last_permanent_failure": (
                    self.metrics.last_permanent_failure.isoformat()
                    if self.metrics.last_permanent_failure else None
                )
            },
            "config": {
                "base_retry_delay": self.base_retry_delay,
                "max_retry_delay": self.max_retry_delay,
                "max_queue_size": self.max_queue_size,
                "default_max_attempts": self.default_max_attempts
            },
            "processor_running": self._running
        }


# Global singleton instance
_capture_retry_service: Optional[CaptureRetryService] = None


def get_capture_retry_service() -> CaptureRetryService:
    """
    Get the global capture retry service instance.

    Creates the service on first access (lazy initialization).

    Returns:
    The global CaptureRetryService instance
    """
    global _capture_retry_service

    if _capture_retry_service is None:
        _capture_retry_service = CaptureRetryService()

    return _capture_retry_service


def set_capture_retry_service(service: CaptureRetryService) -> None:
    """
    Set the global capture retry service instance.

    Useful for testing or custom configurations.

    Args:
    service: The service instance to use globally
    """
    global _capture_retry_service
    _capture_retry_service = service


async def shutdown_capture_retry_service() -> None:
    """
    Shutdown the global capture retry service.

    Should be called during application shutdown.
    """
    global _capture_retry_service

    if _capture_retry_service is not None:
        await _capture_retry_service.stop()
        _capture_retry_service = None
