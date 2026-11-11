"""
Tests for the Cancellation Registry Service.

This module tests the CancellationRegistry class which provides thread-safe
tracking of cancelled scraping runs, listener notification, and cleanup operations.
"""

import pytest
import asyncio
import sys
import os
from datetime import datetime, timedelta, timezone

# Add parent directory to path for direct module imports (avoiding __init__.py chain)
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Import directly from the module file to avoid triggering services/__init__.py imports
# which would load config and other dependencies
import importlib.util
spec = importlib.util.spec_from_file_location(
    "cancellation_registry",
    os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "services", "cancellation_registry.py")
)
cancellation_registry_module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cancellation_registry_module)

CancellationRegistry = cancellation_registry_module.CancellationRegistry
CancellationRecord = cancellation_registry_module.CancellationRecord
get_cancellation_registry = cancellation_registry_module.get_cancellation_registry
get_cancellation_registry_sync = cancellation_registry_module.get_cancellation_registry_sync
is_run_cancelled = cancellation_registry_module.is_run_cancelled
cancel_run = cancellation_registry_module.cancel_run
start_run = cancellation_registry_module.start_run
complete_run = cancellation_registry_module.complete_run


# Fixtures

@pytest.fixture
def registry():
    """Create a fresh CancellationRegistry instance for each test."""
    return CancellationRegistry(cleanup_after_hours=24)


@pytest.fixture
def registry_short_cleanup():
    """Create a registry with short cleanup time for testing cleanup logic."""
    return CancellationRegistry(cleanup_after_hours=1)


@pytest.fixture
def reset_global_registry():
    """Reset the global registry before and after tests that use it."""
    original = cancellation_registry_module._registry
    cancellation_registry_module._registry = None
    yield
    cancellation_registry_module._registry = original


# CancellationRecord Tests

class TestCancellationRecord:
    """Tests for the CancellationRecord dataclass."""

    def test_record_creation_with_defaults(self):
        """Test creating a record with default values."""
        record = CancellationRecord(
            run_id=123,
            cancelled_at=datetime.now(timezone.utc),
            reason="user_requested"
        )

        assert record.run_id == 123
        assert record.reason == "user_requested"
        assert record.acknowledged is False
        assert record.acknowledged_at is None

    def test_record_creation_with_all_fields(self):
        """Test creating a record with all fields specified."""
        cancelled_time = datetime.now(timezone.utc)
        acknowledged_time = datetime.now(timezone.utc)

        record = CancellationRecord(
            run_id=456,
            cancelled_at=cancelled_time,
            reason="timeout",
            acknowledged=True,
            acknowledged_at=acknowledged_time
        )

        assert record.run_id == 456
        assert record.cancelled_at == cancelled_time
        assert record.reason == "timeout"
        assert record.acknowledged is True
        assert record.acknowledged_at == acknowledged_time


# Run Lifecycle Tests

class TestRunLifecycle:
    """Tests for run lifecycle management (active/completed states)."""

    @pytest.mark.asyncio
    async def test_mark_run_active(self, registry):
        """Test marking a run as active."""
        await registry.mark_run_active(100)

        assert registry.is_active(100)
        assert not registry.is_cancelled(100)

    @pytest.mark.asyncio
    async def test_mark_run_active_clears_stale_cancellation(self, registry):
        """Test that marking a run active clears any stale cancellation record."""
        # First cancel the run
        await registry.mark_run_cancelled(100, "old_reason")
        assert registry.is_cancelled(100)

        # Now mark it active again (new run with same ID)
        await registry.mark_run_active(100)

        assert registry.is_active(100)
        assert not registry.is_cancelled(100)

    @pytest.mark.asyncio
    async def test_mark_run_completed(self, registry):
        """Test marking a run as completed."""
        await registry.mark_run_active(200)
        assert registry.is_active(200)

        await registry.mark_run_completed(200)

        assert not registry.is_active(200)

    @pytest.mark.asyncio
    async def test_mark_run_completed_nonexistent(self, registry):
        """Test marking a non-existent run as completed (should not raise)."""
        # Should not raise any exception
        await registry.mark_run_completed(999)

        assert not registry.is_active(999)

    @pytest.mark.asyncio
    async def test_multiple_active_runs(self, registry):
        """Test tracking multiple active runs simultaneously."""
        await registry.mark_run_active(1)
        await registry.mark_run_active(2)
        await registry.mark_run_active(3)

        assert registry.is_active(1)
        assert registry.is_active(2)
        assert registry.is_active(3)

        await registry.mark_run_completed(2)

        assert registry.is_active(1)
        assert not registry.is_active(2)
        assert registry.is_active(3)


# Cancellation Tests

class TestCancellation:
    """Tests for cancellation requests and handling."""

    @pytest.mark.asyncio
    async def test_mark_run_cancelled(self, registry):
        """Test basic cancellation of a run."""
        await registry.mark_run_active(300)
        await registry.mark_run_cancelled(300, "user_requested")

        assert registry.is_cancelled(300)
        assert not registry.is_active(300)
        assert registry.get_cancellation_reason(300) == "user_requested"

    @pytest.mark.asyncio
    async def test_mark_run_cancelled_with_default_reason(self, registry):
        """Test cancellation with default reason."""
        await registry.mark_run_cancelled(301)

        assert registry.is_cancelled(301)
        assert registry.get_cancellation_reason(301) == "user_requested"

    @pytest.mark.asyncio
    async def test_double_cancellation_ignored(self, registry):
        """Test that double cancellation is ignored."""
        await registry.mark_run_cancelled(400, "first_reason")

        # Second cancellation should be ignored
        await registry.mark_run_cancelled(400, "second_reason")

        # Should still have the first reason
        assert registry.get_cancellation_reason(400) == "first_reason"

    @pytest.mark.asyncio
    async def test_cancel_nonexistent_run(self, registry):
        """Test cancelling a run that was never marked as active."""
        await registry.mark_run_cancelled(500, "cancel_inactive")

        assert registry.is_cancelled(500)
        assert registry.get_cancellation_reason(500) == "cancel_inactive"

    @pytest.mark.asyncio
    async def test_is_cancelled_async(self, registry):
        """Test the async version of is_cancelled."""
        await registry.mark_run_cancelled(600, "test")

        result = await registry.is_cancelled_async(600)
        assert result is True

        result = await registry.is_cancelled_async(601)
        assert result is False

    @pytest.mark.asyncio
    async def test_acknowledge_cancellation(self, registry):
        """Test acknowledging a cancellation."""
        await registry.mark_run_cancelled(700, "test")

        result = await registry.acknowledge_cancellation(700)

        assert result is True
        record = registry._cancelled_runs[700]
        assert record.acknowledged is True
        assert record.acknowledged_at is not None

    @pytest.mark.asyncio
    async def test_acknowledge_nonexistent_cancellation(self, registry):
        """Test acknowledging a non-existent cancellation returns False."""
        result = await registry.acknowledge_cancellation(999)

        assert result is False

    @pytest.mark.asyncio
    async def test_get_cancellation_reason_not_cancelled(self, registry):
        """Test getting cancellation reason for non-cancelled run."""
        reason = registry.get_cancellation_reason(888)

        assert reason is None


# Listener Tests

class TestListeners:
    """Tests for listener registration and notification."""

    @pytest.mark.asyncio
    async def test_register_run_specific_listener(self, registry):
        """Test registering a listener for a specific run."""
        callback_called = []

        async def callback(run_id, reason):
            callback_called.append((run_id, reason))

        await registry.register_listener(800, callback)
        await registry.mark_run_cancelled(800, "test_reason")

        assert len(callback_called) == 1
        assert callback_called[0] == (800, "test_reason")

    @pytest.mark.asyncio
    async def test_register_global_listener(self, registry):
        """Test registering a global listener that receives all cancellations."""
        callback_called = []

        async def global_callback(run_id, reason):
            callback_called.append((run_id, reason))

        await registry.register_global_listener(global_callback)

        await registry.mark_run_cancelled(900, "reason1")
        await registry.mark_run_cancelled(901, "reason2")

        assert len(callback_called) == 2
        assert (900, "reason1") in callback_called
        assert (901, "reason2") in callback_called

    @pytest.mark.asyncio
    async def test_listener_not_called_for_other_runs(self, registry):
        """Test that run-specific listener is not called for other runs."""
        callback_called = []

        async def callback(run_id, reason):
            callback_called.append((run_id, reason))

        await registry.register_listener(1000, callback)
        await registry.mark_run_cancelled(1001, "different_run")

        # The listener for run 1000 should not be called
        assert len(callback_called) == 0

    @pytest.mark.asyncio
    async def test_multiple_listeners_same_run(self, registry):
        """Test multiple listeners for the same run."""
        results = []

        async def callback1(run_id, reason):
            results.append(("cb1", run_id, reason))

        async def callback2(run_id, reason):
            results.append(("cb2", run_id, reason))

        await registry.register_listener(1100, callback1)
        await registry.register_listener(1100, callback2)
        await registry.mark_run_cancelled(1100, "test")

        assert len(results) == 2
        assert ("cb1", 1100, "test") in results
        assert ("cb2", 1100, "test") in results

    @pytest.mark.asyncio
    async def test_unregister_listener(self, registry):
        """Test unregistering a listener."""
        callback_called = []

        async def callback(run_id, reason):
            callback_called.append((run_id, reason))

        await registry.register_listener(1200, callback)
        await registry.unregister_listener(1200, callback)
        await registry.mark_run_cancelled(1200, "test")

        # Callback should not be called after unregistration
        assert len(callback_called) == 0

    @pytest.mark.asyncio
    async def test_unregister_nonexistent_listener(self, registry):
        """Test unregistering a listener that was never registered."""
        async def callback(run_id, reason):
            pass

        # Should not raise
        await registry.unregister_listener(9999, callback)

    @pytest.mark.asyncio
    async def test_listener_exception_does_not_propagate(self, registry):
        """Test that exceptions in listeners don't stop notification of others."""
        results = []

        async def failing_callback(run_id, reason):
            raise ValueError("Intentional test error")

        async def working_callback(run_id, reason):
            results.append((run_id, reason))

        await registry.register_listener(1300, failing_callback)
        await registry.register_listener(1300, working_callback)

        # Should not raise and working_callback should still be called
        await registry.mark_run_cancelled(1300, "test")

        assert len(results) == 1
        assert results[0] == (1300, "test")

    @pytest.mark.asyncio
    async def test_combined_run_and_global_listeners(self, registry):
        """Test that both run-specific and global listeners are notified."""
        run_results = []
        global_results = []

        async def run_callback(run_id, reason):
            run_results.append((run_id, reason))

        async def global_callback(run_id, reason):
            global_results.append((run_id, reason))

        await registry.register_listener(1400, run_callback)
        await registry.register_global_listener(global_callback)

        await registry.mark_run_cancelled(1400, "test")

        assert len(run_results) == 1
        assert len(global_results) == 1
        assert run_results[0] == (1400, "test")
        assert global_results[0] == (1400, "test")


# Cleanup Tests

class TestCleanup:
    """Tests for cleanup operations."""

    @pytest.mark.asyncio
    async def test_maybe_cleanup_skips_recent(self, registry):
        """Test that cleanup is skipped if done recently."""
        # Set last cleanup to now
        registry._last_cleanup = datetime.now(timezone.utc)

        await registry.mark_run_cancelled(1500, "test")
        await registry.acknowledge_cancellation(1500)

        # Force record to look old
        record = registry._cancelled_runs[1500]
        record.acknowledged_at = datetime.now(timezone.utc) - timedelta(hours=48)

        # Cleanup should be skipped because last cleanup was recent
        await registry._maybe_cleanup()

        # Record should still exist
        assert 1500 in registry._cancelled_runs

    @pytest.mark.asyncio
    async def test_cleanup_removes_old_acknowledged_records(self, registry):
        """Test that cleanup removes old acknowledged cancellation records."""
        await registry.mark_run_cancelled(1600, "test")
        await registry.acknowledge_cancellation(1600)

        # Make the record look old enough to be cleaned up (older than 24 hour cleanup_after)
        record = registry._cancelled_runs[1600]
        record.acknowledged_at = datetime.now(timezone.utc) - timedelta(hours=48)

        # Also add a listener that should be cleaned up
        async def dummy_callback(run_id, reason):
            pass
        await registry.register_listener(1600, dummy_callback)

        # Reset last cleanup to ensure cleanup will run (must be > 1 hour ago)
        registry._last_cleanup = datetime.now(timezone.utc) - timedelta(hours=2)

        # Trigger cleanup
        await registry._maybe_cleanup()

        # Old record should be removed
        assert 1600 not in registry._cancelled_runs
        assert 1600 not in registry._cancellation_listeners

    @pytest.mark.asyncio
    async def test_cleanup_preserves_unacknowledged_records(self, registry):
        """Test that cleanup preserves records that haven't been acknowledged."""
        registry._last_cleanup = datetime.now(timezone.utc) - timedelta(hours=2)

        await registry.mark_run_cancelled(1700, "test")
        # Don't acknowledge the cancellation

        await registry._maybe_cleanup()

        # Record should still exist because it's not acknowledged
        assert 1700 in registry._cancelled_runs

    @pytest.mark.asyncio
    async def test_shutdown_clears_all_data(self, registry):
        """Test that shutdown clears all registry data."""
        # Add some data
        await registry.mark_run_active(1800)
        await registry.mark_run_cancelled(1801, "test")

        async def callback(run_id, reason):
            pass
        await registry.register_listener(1801, callback)
        await registry.register_global_listener(callback)

        # Shutdown
        await registry.shutdown()

        # Everything should be cleared
        assert len(registry._active_runs) == 0
        assert len(registry._cancelled_runs) == 0
        assert len(registry._cancellation_listeners) == 0
        assert len(registry._global_listeners) == 0


# Status and Introspection Tests

class TestStatusAndIntrospection:
    """Tests for status reporting and introspection."""

    @pytest.mark.asyncio
    async def test_get_status_empty(self, registry):
        """Test get_status on empty registry."""
        status = registry.get_status()

        assert status['active_runs'] == []
        assert status['cancelled_runs'] == []
        assert status['total_listeners'] == 0

    @pytest.mark.asyncio
    async def test_get_status_with_data(self, registry):
        """Test get_status with active and cancelled runs."""
        await registry.mark_run_active(1900)
        await registry.mark_run_active(1901)
        await registry.mark_run_cancelled(1902, "test")

        async def callback(run_id, reason):
            pass
        await registry.register_listener(1902, callback)
        await registry.register_global_listener(callback)

        status = registry.get_status()

        assert set(status['active_runs']) == {1900, 1901}
        assert status['cancelled_runs'] == [1902]
        assert status['total_listeners'] == 2  # 1 run-specific + 1 global


# Global Singleton Tests

class TestGlobalSingleton:
    """Tests for the global singleton pattern."""

    @pytest.mark.asyncio
    async def test_get_cancellation_registry_creates_singleton(self, reset_global_registry):
        """Test that get_cancellation_registry creates a singleton."""
        registry1 = await get_cancellation_registry()
        registry2 = await get_cancellation_registry()

        assert registry1 is registry2

    @pytest.mark.asyncio
    async def test_get_cancellation_registry_sync_returns_none_before_init(self, reset_global_registry):
        """Test that sync getter returns None if registry not initialized."""
        result = get_cancellation_registry_sync()

        assert result is None

    @pytest.mark.asyncio
    async def test_get_cancellation_registry_sync_returns_registry_after_init(self, reset_global_registry):
        """Test that sync getter returns registry after initialization."""
        await get_cancellation_registry()

        result = get_cancellation_registry_sync()

        assert result is not None
        assert isinstance(result, CancellationRegistry)


# Convenience Function Tests

class TestConvenienceFunctions:
    """Tests for the module-level convenience functions."""

    @pytest.mark.asyncio
    async def test_is_run_cancelled_function(self, reset_global_registry):
        """Test the is_run_cancelled convenience function."""
        await cancel_run(2000, "test")

        result = await is_run_cancelled(2000)
        assert result is True

        result = await is_run_cancelled(2001)
        assert result is False

    @pytest.mark.asyncio
    async def test_cancel_run_function(self, reset_global_registry):
        """Test the cancel_run convenience function."""
        await cancel_run(2100, "custom_reason")

        registry = await get_cancellation_registry()
        assert registry.is_cancelled(2100)
        assert registry.get_cancellation_reason(2100) == "custom_reason"

    @pytest.mark.asyncio
    async def test_start_run_function(self, reset_global_registry):
        """Test the start_run convenience function."""
        await start_run(2200)

        registry = await get_cancellation_registry()
        assert registry.is_active(2200)

    @pytest.mark.asyncio
    async def test_complete_run_function(self, reset_global_registry):
        """Test the complete_run convenience function."""
        await start_run(2300)
        await complete_run(2300)

        registry = await get_cancellation_registry()
        assert not registry.is_active(2300)


# Thread Safety Tests

class TestThreadSafety:
    """Tests for thread-safe operations under concurrent access."""

    @pytest.mark.asyncio
    async def test_concurrent_cancellations(self, registry):
        """Test concurrent cancellation requests don't cause issues."""
        async def cancel_run_task(run_id):
            await registry.mark_run_cancelled(run_id, f"reason_{run_id}")

        # Create many concurrent cancellation tasks
        tasks = [cancel_run_task(i) for i in range(2400, 2450)]
        await asyncio.gather(*tasks)

        # All should be cancelled
        for i in range(2400, 2450):
            assert registry.is_cancelled(i)

    @pytest.mark.asyncio
    async def test_concurrent_active_and_cancel(self, registry):
        """Test concurrent mark_active and mark_cancelled operations."""
        results = []

        async def mark_active_task():
            for i in range(2500, 2510):
                await registry.mark_run_active(i)
                results.append(('active', i))

        async def mark_cancel_task():
            for i in range(2500, 2510):
                await asyncio.sleep(0.001)  # Small delay to interleave
                await registry.mark_run_cancelled(i, "test")
                results.append(('cancelled', i))

        await asyncio.gather(mark_active_task(), mark_cancel_task())

        # All runs should end up cancelled (cancellation happens after active)
        for i in range(2500, 2510):
            assert registry.is_cancelled(i)


# Edge Cases

class TestEdgeCases:
    """Tests for edge cases and boundary conditions."""

    @pytest.mark.asyncio
    async def test_negative_run_id(self, registry):
        """Test handling of negative run IDs."""
        await registry.mark_run_active(-1)
        await registry.mark_run_cancelled(-1, "test")

        assert registry.is_cancelled(-1)
        assert registry.get_cancellation_reason(-1) == "test"

    @pytest.mark.asyncio
    async def test_zero_run_id(self, registry):
        """Test handling of zero as run ID."""
        await registry.mark_run_active(0)
        await registry.mark_run_cancelled(0, "test")

        assert registry.is_cancelled(0)

    @pytest.mark.asyncio
    async def test_large_run_id(self, registry):
        """Test handling of very large run IDs."""
        large_id = 2**31 - 1  # Max 32-bit signed integer

        await registry.mark_run_active(large_id)
        await registry.mark_run_cancelled(large_id, "test")

        assert registry.is_cancelled(large_id)

    @pytest.mark.asyncio
    async def test_empty_reason(self, registry):
        """Test cancellation with empty reason string."""
        await registry.mark_run_cancelled(2600, "")

        assert registry.is_cancelled(2600)
        assert registry.get_cancellation_reason(2600) == ""

    @pytest.mark.asyncio
    async def test_unicode_reason(self, registry):
        """Test cancellation with Unicode characters in reason."""
        unicode_reason = "Cancelled: 取消 🛑"
        await registry.mark_run_cancelled(2700, unicode_reason)

        assert registry.get_cancellation_reason(2700) == unicode_reason

    @pytest.mark.asyncio
    async def test_very_long_reason(self, registry):
        """Test cancellation with very long reason string."""
        long_reason = "x" * 10000
        await registry.mark_run_cancelled(2800, long_reason)

        assert registry.get_cancellation_reason(2800) == long_reason
