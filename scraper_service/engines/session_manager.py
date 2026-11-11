"""
Session Manager - Run lifecycle, cancellation, and cleanup.

Extracted from ScrapingOrchestrator to handle:
- Run lifecycle (start, cancel, complete)
- Cancellation detection and propagation
- Background task tracking and cleanup
- Per-run dedup state management
- DOM capture storage
"""

import asyncio
import time
from typing import Dict, List, Optional, Any

import structlog

logger = structlog.get_logger(__name__)
from services.cancellation_registry import (
    cancel_run,
    start_run,
    complete_run
)


# Canonical class lives in `cancellation.exceptions` to break the import
# cycle between `cancellation.poller` and the `engines` package. Re-exported
# here so existing `from engines.session_manager import
# ScrapingCancelledException` callers continue to work.
from cancellation.exceptions import ScrapingCancelledException  # noqa: E402, F401


class SessionManager:
    """
    Manages scraping run lifecycle, cancellation, and cleanup.

    Tracks the current run state, handles cancellation checks against
    the ASP.NET backend, manages background tasks, and maintains
    per-run deduplication state.
    """

    def __init__(self, aspnet_client=None, cancellation_check_interval: int = 5):
        """
        Args:
        aspnet_client: ASP.NET callback client for cancellation checks.
        Can be None (e.g. in test mode).
        cancellation_check_interval: Seconds between cancellation checks.
        """
        self._aspnet_client = aspnet_client
        self._cancellation_check_interval = cancellation_check_interval

        # Run state
        self._current_run_id: Optional[int] = None
        self._cancelled: bool = False
        self._last_cancellation_check: float = 0

        # Redis Streams heartbeat publishing (dual-write)
        self._stream_publisher = None
        self._heartbeat_interval: float = 30.0  # Publish heartbeat every 30 seconds
        self._last_heartbeat_time: float = 0
        self._heartbeat_task: Optional[asyncio.Task] = None

        # Background task tracking for cleanup on cancellation
        self._background_tasks: List[asyncio.Task] = []

        # In-memory deduplication of listing submissions per run.
        # Key: str(run_id) -> set(stable_listing_id)
        self._submitted_listing_ids_by_run: Dict[str, set] = {}

        # DOM capture tracking per URL for visual replay.
        # Key: URL (str) -> DomCapture object
        self._dom_captures_by_url: Dict[str, Any] = {}
        self._dom_capture_lock = asyncio.Lock()

    @property
    def current_run_id(self) -> Optional[int]:
        return self._current_run_id

    @property
    def cancelled(self) -> bool:
        return self._cancelled

    @property
    def dom_captures_by_url(self) -> Dict[str, Any]:
        return self._dom_captures_by_url

    @property
    def background_tasks(self) -> List[asyncio.Task]:
        return self._background_tasks

    def set_aspnet_client(self, client) -> None:
        """Update the ASP.NET client (useful when lazy-loaded)."""
        self._aspnet_client = client
        # Also pick up the stream publisher from the ASP.NET client
        if client is not None and self._stream_publisher is None:
            self._stream_publisher = getattr(client, "stream_publisher", None)

    def set_stream_publisher(self, publisher) -> None:
        """Set the Redis Streams publisher for heartbeat dual-write."""
        self._stream_publisher = publisher

    def get_submitted_ids_for_run(self, run_id) -> set:
        """Get or create the set of submitted listing IDs for a run."""
        run_key = str(run_id)
        return self._submitted_listing_ids_by_run.setdefault(run_key, set())

    @staticmethod
    def _normalize_url(url: str) -> str:
        """Normalize URL for consistent key lookup (strip fragment, trailing slash)."""
        url = url.split('#')[0]
        url = url.rstrip('/')
        return url

    async def store_dom_capture(self, url: str, dom_capture: Any) -> None:
        """Store a DOM capture indexed by URL (async-safe with lock)."""
        key = self._normalize_url(url)
        async with self._dom_capture_lock:
            if key in self._dom_captures_by_url:
                logger.warning(f"Overwriting existing DOM capture for URL: {url[:80]}")
            self._dom_captures_by_url[key] = dom_capture

    async def pop_dom_capture(self, url: str) -> Optional[Any]:
        """Retrieve and remove a DOM capture for a URL (async-safe with lock)."""
        key = self._normalize_url(url)
        async with self._dom_capture_lock:
            return self._dom_captures_by_url.pop(key, None)

    def track_background_task(self, task: asyncio.Task) -> None:
        """Track a background task for cleanup on cancellation."""
        self._background_tasks.append(task)

    async def start_run(self, run_id: int) -> None:
        """
        Initialize state for a new scraping run.

        Resets cancellation state, registers with the global registry,
        and starts a background heartbeat task.
        """
        self.reset_cancellation_state()
        self._current_run_id = run_id
        logger.info(f"Cancellation tracking enabled for run {self._current_run_id}")
        await self._register_run_with_registry(run_id)

        # Start background heartbeat task so heartbeats are sent even during long LLM calls
        self._start_heartbeat_task()

    def _start_heartbeat_task(self) -> None:
        """Start a background task that publishes heartbeats every 30 seconds."""
        if self._heartbeat_task is not None:
            self._heartbeat_task.cancel()
        self._heartbeat_task = asyncio.create_task(self._heartbeat_loop())

    async def _heartbeat_loop(self) -> None:
        """Background loop that publishes heartbeats independently of check_cancellation."""
        try:
            while not self._cancelled and self._current_run_id is not None:
                if self._stream_publisher is not None:
                    try:
                        await self._stream_publisher.publish_heartbeat(run_id=self._current_run_id)
                        logger.debug(f"Background heartbeat sent for run {self._current_run_id}")
                    except Exception as e:
                        logger.debug(f"Background heartbeat publish failed (non-fatal): {e}")
                await asyncio.sleep(self._heartbeat_interval)
        except asyncio.CancelledError:
            pass

    def _stop_heartbeat_task(self) -> None:
        """Cancel the background heartbeat task if running."""
        if self._heartbeat_task is not None:
            self._heartbeat_task.cancel()
            self._heartbeat_task = None

    def reset_cancellation_state(self) -> None:
        """Reset cancellation state for a new run (local state only)."""
        self._stop_heartbeat_task()
        self._cancelled = False
        self._current_run_id = None
        self._last_cancellation_check = 0
        self._last_heartbeat_time = 0

    async def check_cancellation(self, force: bool = False) -> bool:
        """
        Check if the current run has been cancelled by the user.

        Args:
        force: If True, check immediately regardless of interval.

        Returns:
        True if cancelled, False if should continue.

        Raises:
        ScrapingCancelledException if cancelled (for clean abort).
        """
        if self._current_run_id is None:
            return False

        # Rate limit checks to avoid hammering the backend
        current_time = time.time()
        if not force and (current_time - self._last_cancellation_check) < self._cancellation_check_interval:
            return self._cancelled

        self._last_cancellation_check = current_time

        # Publish heartbeat to Redis Streams at a lower frequency (every 30s)
        if (
            self._stream_publisher is not None
            and self._current_run_id is not None
            and (current_time - self._last_heartbeat_time) >= self._heartbeat_interval
        ):
            try:
                await self._stream_publisher.publish_heartbeat(run_id=self._current_run_id)
                self._last_heartbeat_time = current_time
            except Exception as e:
                logger.debug(f"Heartbeat publish failed (non-fatal): {e}")

        # Cancellation is detected via a Redis key set by .NET
        # (``scraper:run:{run_id}:cancel_requested``). No HTTP round-trip.
        from integrations.cancellation_signal import get_cancellation_signal
        from integrations.aspnet_http_client import get_aspnet_http_client

        signal = get_cancellation_signal()
        if signal is None:
            return False

        try:
            cancelled = await signal.is_cancel_requested(self._current_run_id)
            if cancelled:
                reason = "cancellation_requested"
                self._cancelled = True
                logger.warning(f"CANCELLATION DETECTED for run {self._current_run_id}: {reason}")

                # Register cancellation in the global registry
                try:
                    await cancel_run(self._current_run_id, reason)
                except Exception as e:
                    logger.warning(f"Failed to register cancellation in global registry: {e}")

                # Acknowledge the cancellation to .NET (state → Cancelled)
                try:
                    await get_aspnet_http_client().acknowledge_cancellation(self._current_run_id)
                except Exception as e:
                    logger.warning(f"acknowledge_cancellation failed: {e}")

                # Mark the signal as acknowledged for observers
                try:
                    await signal.acknowledge(self._current_run_id)
                except Exception:  # best-effort
                    pass

                raise ScrapingCancelledException(
                    f"Run {self._current_run_id} cancelled: {reason}",
                    run_id=self._current_run_id,
                    reason=reason
                )

            return False

        except ScrapingCancelledException:
            raise

        except Exception as e:
            logger.debug(f"Cancellation check error (non-fatal): {e}")
            return False

    async def cancel_background_tasks(self) -> int:
        """
        Cancel all tracked background tasks.

        Returns:
        Number of tasks that were cancelled.
        """
        if not self._background_tasks:
            return 0

        cancelled_count = 0
        for task in self._background_tasks:
            if not task.done():
                task.cancel()
                cancelled_count += 1

        if self._background_tasks:
            await asyncio.gather(*self._background_tasks, return_exceptions=True)

        task_count = len(self._background_tasks)
        self._background_tasks.clear()

        if cancelled_count > 0:
            logger.debug(f"Cancelled {cancelled_count} of {task_count} background tasks")

        return cancelled_count

    async def complete_run(self) -> None:
        """
        Finalize the current run: cancel background tasks, mark complete,
        clean up dedup state, reset cancellation state.
        """
        await self.cancel_background_tasks()

        if self._current_run_id:
            await self._complete_run_in_registry(self._current_run_id)
            self._cleanup_run_submission_dedup(self._current_run_id)

        self.reset_cancellation_state()

    def _cleanup_run_submission_dedup(self, run_id: Optional[int]) -> None:
        """Clean up in-memory per-run dedup state."""
        if run_id is None:
            return
        self._submitted_listing_ids_by_run.pop(str(run_id), None)

    async def _register_run_with_registry(self, run_id: int) -> None:
        """Register a run with the global cancellation registry."""
        try:
            await start_run(run_id)
            logger.debug(f"Run {run_id} registered with global cancellation registry")
        except Exception as e:
            logger.warning(f"Failed to register run {run_id} with cancellation registry: {e}")

    async def _complete_run_in_registry(self, run_id: int) -> None:
        """Mark a run as complete in the global cancellation registry."""
        try:
            await complete_run(run_id)
            logger.debug(f"Run {run_id} marked complete in global cancellation registry")
        except Exception as e:
            logger.warning(f"Failed to mark run {run_id} complete in cancellation registry: {e}")
