"""
Cancellation Registry Service

Centralized registry for tracking cancelled scraping runs.
This allows all components (orchestrator, adaptive learning workers, URL discovery)
to check if a run has been cancelled and stop processing accordingly.

The registry is thread-safe and supports async operations.
"""

import asyncio
from datetime import datetime, timedelta, timezone
from typing import Dict, Optional, Set, Callable, Awaitable, Any
from dataclasses import dataclass
from collections import defaultdict

import structlog

logger = structlog.get_logger(__name__)
@dataclass
class CancellationRecord:
    """Record of a cancelled run"""
    run_id: int
    cancelled_at: datetime
    reason: str
    acknowledged: bool = False
    acknowledged_at: Optional[datetime] = None


class CancellationRegistry:
    """
    Global registry for tracking cancelled scraping runs.

    Features:
    - Track cancelled runs globally across all components
    - Notify registered listeners when a run is cancelled
    - Auto-cleanup old records to prevent memory leaks
    - Thread-safe operations
    """

    def __init__(self, cleanup_after_hours: int = 24):
        # Cancelled run tracking
        self._cancelled_runs: Dict[int, CancellationRecord] = {}

        # Active run tracking (for cleanup and visibility)
        self._active_runs: Set[int] = set()

        # Listeners for cancellation events (run_id -> list of callbacks)
        self._cancellation_listeners: Dict[int, list] = defaultdict(list)

        # Global listeners (notified on all cancellations)
        self._global_listeners: list = []

        # Lock for thread-safe operations
        self._lock = asyncio.Lock()

        # Cleanup configuration
        self._cleanup_after = timedelta(hours=cleanup_after_hours)
        self._last_cleanup = datetime.now(timezone.utc)

        logger.info("🔴 Cancellation registry initialized")

    async def mark_run_active(self, run_id: int) -> None:
        """
        Mark a run as active (starting).

        Args:
        run_id: The run ID being started
        """
        async with self._lock:
            self._active_runs.add(run_id)
            # Clear any stale cancellation record for this run
            if run_id in self._cancelled_runs:
                del self._cancelled_runs[run_id]
            logger.debug(f"Run {run_id} marked as active")

    async def mark_run_cancelled(
        self,
        run_id: int,
        reason: str = "user_requested"
    ) -> None:
        """
        Mark a run as cancelled and notify listeners.

        Args:
        run_id: The run ID being cancelled
        reason: Reason for cancellation
        """
        async with self._lock:
            if run_id in self._cancelled_runs:
                logger.debug(f"Run {run_id} already marked as cancelled")
                return

            record = CancellationRecord(
                run_id=run_id,
                cancelled_at=datetime.now(timezone.utc),
                reason=reason
            )
            self._cancelled_runs[run_id] = record

            # Remove from active runs
            self._active_runs.discard(run_id)

            logger.warning(f"🛑 Run {run_id} marked as CANCELLED: {reason}")

        # Notify listeners (outside the lock to prevent deadlocks)
        await self._notify_listeners(run_id, reason)

        # Periodic cleanup
        await self._maybe_cleanup()

    async def acknowledge_cancellation(self, run_id: int) -> bool:
        """
        Acknowledge that a cancellation was processed.

        Args:
        run_id: The run ID being acknowledged

        Returns:
        True if acknowledged, False if run wasn't in cancelled state
        """
        async with self._lock:
            if run_id not in self._cancelled_runs:
                return False

            record = self._cancelled_runs[run_id]
            record.acknowledged = True
            record.acknowledged_at = datetime.now(timezone.utc)

            logger.info(f"✅ Run {run_id} cancellation acknowledged")
            return True

    async def mark_run_completed(self, run_id: int) -> None:
        """
        Mark a run as completed (cleanup).

        Args:
        run_id: The run ID that completed
        """
        async with self._lock:
            self._active_runs.discard(run_id)
            # Keep cancellation record for a while for any late-arriving tasks
            logger.debug(f"Run {run_id} marked as completed")

    def is_cancelled(self, run_id: int) -> bool:
        """
        Check if a run is cancelled (synchronous for use in sync contexts).

        Args:
        run_id: The run ID to check

        Returns:
        True if the run is cancelled
        """
        return run_id in self._cancelled_runs

    async def is_cancelled_async(self, run_id: int) -> bool:
        """
        Check if a run is cancelled (async with lock).

        Args:
        run_id: The run ID to check

        Returns:
        True if the run is cancelled
        """
        async with self._lock:
            return run_id in self._cancelled_runs

    def is_active(self, run_id: int) -> bool:
        """
        Check if a run is currently active.

        Args:
        run_id: The run ID to check

        Returns:
        True if the run is active
        """
        return run_id in self._active_runs

    def get_cancellation_reason(self, run_id: int) -> Optional[str]:
        """
        Get the reason a run was cancelled.

        Args:
        run_id: The run ID to check

        Returns:
        Cancellation reason or None if not cancelled
        """
        record = self._cancelled_runs.get(run_id)
        return record.reason if record else None

    async def register_listener(
        self,
        run_id: int,
        callback: Callable[[int, str], Awaitable[None]]
    ) -> None:
        """
        Register a callback to be notified when a specific run is cancelled.

        Args:
        run_id: The run ID to listen for
        callback: Async function(run_id, reason) to call on cancellation
        """
        async with self._lock:
            self._cancellation_listeners[run_id].append(callback)
            logger.debug(f"Registered cancellation listener for run {run_id}")

    async def register_global_listener(
        self,
        callback: Callable[[int, str], Awaitable[None]]
    ) -> None:
        """
        Register a callback to be notified on all cancellations.

        Args:
        callback: Async function(run_id, reason) to call on any cancellation
        """
        async with self._lock:
            self._global_listeners.append(callback)
            logger.debug("Registered global cancellation listener")

    async def unregister_listener(
        self,
        run_id: int,
        callback: Callable[[int, str], Awaitable[None]]
    ) -> None:
        """
        Unregister a run-specific listener.

        Args:
        run_id: The run ID to stop listening for
        callback: The callback to remove
        """
        async with self._lock:
            if run_id in self._cancellation_listeners:
                try:
                    self._cancellation_listeners[run_id].remove(callback)
                except ValueError:
                    pass

    async def _notify_listeners(self, run_id: int, reason: str) -> None:
        """Notify all registered listeners about a cancellation"""
        # Get listeners while holding lock
        async with self._lock:
            run_listeners = list(self._cancellation_listeners.get(run_id, []))
            global_listeners = list(self._global_listeners)

        # Notify without holding lock
        all_listeners = run_listeners + global_listeners

        for callback in all_listeners:
            try:
                await callback(run_id, reason)
            except Exception as e:
                logger.error(f"Error notifying cancellation listener: {e}")

    async def _maybe_cleanup(self) -> None:
        """Periodically clean up old cancellation records"""
        now = datetime.now(timezone.utc)
        if (now - self._last_cleanup) < timedelta(hours=1):
            return

        async with self._lock:
            self._last_cleanup = now
            cutoff = now - self._cleanup_after

            # Remove old acknowledged cancellations
            old_runs = [
                run_id for run_id, record in self._cancelled_runs.items()
                if record.acknowledged and record.acknowledged_at and record.acknowledged_at < cutoff
            ]

            for run_id in old_runs:
                del self._cancelled_runs[run_id]
                if run_id in self._cancellation_listeners:
                    del self._cancellation_listeners[run_id]

            if old_runs:
                logger.debug(f"Cleaned up {len(old_runs)} old cancellation records")

    def get_status(self) -> Dict[str, Any]:
        """Get current registry status"""
        return {
            'active_runs': list(self._active_runs),
            'cancelled_runs': list(self._cancelled_runs.keys()),
            'total_listeners': sum(len(l) for l in self._cancellation_listeners.values()) + len(self._global_listeners)
        }

    async def shutdown(self) -> None:
        """Cleanup on shutdown"""
        async with self._lock:
            self._cancelled_runs.clear()
            self._active_runs.clear()
            self._cancellation_listeners.clear()
            self._global_listeners.clear()
        logger.info("Cancellation registry shutdown complete")


# Global singleton instance
_registry: Optional[CancellationRegistry] = None
_registry_lock = asyncio.Lock()


async def get_cancellation_registry() -> CancellationRegistry:
    """
    Get the global cancellation registry instance.

    Returns:
    The singleton CancellationRegistry instance
    """
    global _registry

    if _registry is None:
        async with _registry_lock:
            if _registry is None:
                _registry = CancellationRegistry()

    return _registry


def get_cancellation_registry_sync() -> Optional[CancellationRegistry]:
    """
    Get the global cancellation registry instance (synchronous).
    Returns None if not initialized.

    Returns:
    The singleton CancellationRegistry instance or None
    """
    return _registry


# Convenience functions for common operations
async def is_run_cancelled(run_id: int) -> bool:
    """Check if a run is cancelled"""
    registry = await get_cancellation_registry()
    return registry.is_cancelled(run_id)


async def cancel_run(run_id: int, reason: str = "user_requested") -> None:
    """Cancel a run"""
    registry = await get_cancellation_registry()
    await registry.mark_run_cancelled(run_id, reason)


async def start_run(run_id: int) -> None:
    """Mark a run as starting"""
    registry = await get_cancellation_registry()
    await registry.mark_run_active(run_id)


async def complete_run(run_id: int) -> None:
    """Mark a run as completed"""
    registry = await get_cancellation_registry()
    await registry.mark_run_completed(run_id)
