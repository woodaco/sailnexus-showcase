"""Tests for PipelineStateManager - Redis-backed pipeline state management."""
import asyncio
import json
import os
import sys
from unittest.mock import AsyncMock, patch

import pytest

# Ensure scraper_service is on the path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from engines.pipeline_state_manager import (
    MAX_RUN_HISTORY,
    PipelineStateManager,
    get_pipeline_state_manager,
    initialize_pipeline_state_manager,
)


# Fixtures

@pytest.fixture
def mock_redis():
    """Create a mock Redis client with async methods."""
    redis = AsyncMock()
    redis.get = AsyncMock(return_value=None)
    redis.set = AsyncMock(return_value=True)
    redis.delete = AsyncMock(return_value=1)
    return redis


@pytest.fixture
def manager(mock_redis):
    """Create a PipelineStateManager with mock Redis."""
    return PipelineStateManager(redis_client=mock_redis)


@pytest.fixture
def manager_no_redis():
    """Create a PipelineStateManager without Redis (in-memory only)."""
    return PipelineStateManager(redis_client=None)


@pytest.fixture
def tmp_state_file(tmp_path):
    """Provide a temporary pipeline state file path and patch the module constant."""
    state_path = tmp_path / "pipeline_state.json"
    with patch("engines.pipeline_state_manager.PIPELINE_STATE_PATH", state_path):
        yield state_path


# State Management Tests

class TestGetState:
    @pytest.mark.asyncio
    async def test_returns_default_state_when_redis_empty(self, manager, mock_redis):
        mock_redis.get.return_value = None
        state = await manager.get_state()
        assert state["status"] == "idle"
        assert state["last_run"] is None
        assert state["fixtures_captured"] == 0

    @pytest.mark.asyncio
    async def test_returns_state_from_redis(self, manager, mock_redis):
        stored = {"status": "complete", "last_run": "2026-01-01T00:00:00", "fixtures_captured": 5,
                  "listings_extracted": 10, "models_extracted": 3, "auto_run_completed": True,
                  "last_error": None, "last_subprocess_stdout": None, "last_subprocess_stderr": None}
        mock_redis.get.return_value = json.dumps(stored)
        state = await manager.get_state()
        assert state["status"] == "complete"
        assert state["fixtures_captured"] == 5
        assert state["listings_extracted"] == 10

    @pytest.mark.asyncio
    async def test_falls_back_to_memory_on_redis_error(self, manager, mock_redis):
        mock_redis.get.side_effect = ConnectionError("Redis down")
        manager._mem_state["status"] = "extracting"
        state = await manager.get_state()
        assert state["status"] == "extracting"

    @pytest.mark.asyncio
    async def test_returns_memory_state_when_no_redis(self, manager_no_redis):
        state = await manager_no_redis.get_state()
        assert state["status"] == "idle"


class TestSetState:
    @pytest.mark.asyncio
    async def test_writes_to_redis_and_memory(self, manager, mock_redis):
        new_state = {"status": "capturing", "last_run": None, "last_error": None,
                     "fixtures_captured": 0, "listings_extracted": 0, "models_extracted": 0,
                     "auto_run_completed": False, "last_subprocess_stdout": None,
                     "last_subprocess_stderr": None}
        await manager.set_state(new_state)
        mock_redis.set.assert_called_once()
        assert manager._mem_state["status"] == "capturing"

    @pytest.mark.asyncio
    async def test_updates_memory_on_redis_write_failure(self, manager, mock_redis):
        mock_redis.set.side_effect = ConnectionError("Redis down")
        await manager.set_state({"status": "error", "last_error": "test"})
        assert manager._mem_state["status"] == "error"

    @pytest.mark.asyncio
    async def test_works_without_redis(self, manager_no_redis):
        await manager_no_redis.set_state({"status": "complete", "last_run": "now"})
        assert manager_no_redis._mem_state["status"] == "complete"


class TestGetSetStatus:
    @pytest.mark.asyncio
    async def test_get_status_returns_current(self, manager, mock_redis):
        mock_redis.get.return_value = json.dumps({"status": "extracting"})
        status = await manager.get_status()
        assert status == "extracting"

    @pytest.mark.asyncio
    async def test_get_status_defaults_to_idle(self, manager, mock_redis):
        mock_redis.get.return_value = None
        status = await manager.get_status()
        assert status == "idle"

    @pytest.mark.asyncio
    async def test_set_status_updates_only_status(self, manager, mock_redis):
        initial = {"status": "idle", "last_run": "2026-01-01", "last_error": None,
                   "fixtures_captured": 5, "listings_extracted": 0, "models_extracted": 0,
                   "auto_run_completed": False, "last_subprocess_stdout": None,
                   "last_subprocess_stderr": None}
        mock_redis.get.return_value = json.dumps(initial)
        await manager.set_status("capturing")
        # Verify set was called with updated status but preserved other fields
        call_args = mock_redis.set.call_args
        saved = json.loads(call_args[0][1])
        assert saved["status"] == "capturing"
        assert saved["fixtures_captured"] == 5
        assert saved["last_run"] == "2026-01-01"


class TestUpdateState:
    @pytest.mark.asyncio
    async def test_partial_update(self, manager, mock_redis):
        initial = {"status": "idle", "last_run": None, "last_error": None,
                   "fixtures_captured": 0, "listings_extracted": 0, "models_extracted": 0,
                   "auto_run_completed": False, "last_subprocess_stdout": None,
                   "last_subprocess_stderr": None}
        mock_redis.get.return_value = json.dumps(initial)
        await manager.update_state(status="complete", listings_extracted=15, models_extracted=3)
        call_args = mock_redis.set.call_args
        saved = json.loads(call_args[0][1])
        assert saved["status"] == "complete"
        assert saved["listings_extracted"] == 15
        assert saved["models_extracted"] == 3
        assert saved["last_error"] is None  # Unchanged


# Run History Tests

class TestRunHistory:
    @pytest.mark.asyncio
    async def test_get_empty_history(self, manager, mock_redis):
        mock_redis.get.return_value = None
        history = await manager.get_run_history()
        assert history == []

    @pytest.mark.asyncio
    async def test_get_history_from_redis(self, manager, mock_redis):
        runs = [{"id": 1, "type": "auto", "status": "complete"}]
        mock_redis.get.return_value = json.dumps(runs)
        history = await manager.get_run_history()
        assert len(history) == 1
        assert history[0]["type"] == "auto"

    @pytest.mark.asyncio
    async def test_get_history_with_limit(self, manager, mock_redis):
        runs = [{"id": i, "type": "auto", "status": "complete"} for i in range(10)]
        mock_redis.get.return_value = json.dumps(runs)
        history = await manager.get_run_history(limit=3)
        assert len(history) == 3
        # Should return the last 3
        assert history[0]["id"] == 7
        assert history[2]["id"] == 9

    @pytest.mark.asyncio
    async def test_record_run_appends(self, manager, mock_redis, tmp_state_file):
        mock_redis.get.return_value = json.dumps([])
        run_data = {"type": "auto", "status": "complete", "duration_seconds": 120.5}
        await manager.record_run(run_data)
        # Check that set was called for history
        history_calls = [c for c in mock_redis.set.call_args_list
                         if "history" in str(c[0][0])]
        assert len(history_calls) == 1
        saved = json.loads(history_calls[0][0][1])
        assert len(saved) == 1
        assert saved[0]["id"] == 1
        assert saved[0]["type"] == "auto"

    @pytest.mark.asyncio
    async def test_record_run_enforces_max_history(self, manager, mock_redis, tmp_state_file):
        existing = [{"id": i, "type": "auto", "status": "complete"} for i in range(MAX_RUN_HISTORY)]
        mock_redis.get.return_value = json.dumps(existing)
        await manager.record_run({"type": "full", "status": "error"})
        history_calls = [c for c in mock_redis.set.call_args_list
                         if "history" in str(c[0][0])]
        saved = json.loads(history_calls[0][0][1])
        assert len(saved) == MAX_RUN_HISTORY
        # Oldest entry should be dropped
        assert saved[-1]["type"] == "full"

    @pytest.mark.asyncio
    async def test_record_run_falls_back_to_memory(self, manager_no_redis, tmp_state_file):
        run_data = {"type": "auto", "status": "complete", "duration_seconds": 60}
        await manager_no_redis.record_run(run_data)
        assert len(manager_no_redis._mem_history) == 1
        assert manager_no_redis._mem_history[0]["type"] == "auto"

    @pytest.mark.asyncio
    async def test_history_falls_back_on_redis_error(self, manager, mock_redis):
        mock_redis.get.side_effect = ConnectionError("Redis down")
        manager._mem_history = [{"id": 1, "status": "complete"}]
        history = await manager.get_run_history()
        assert len(history) == 1


# Subprocess PID Tests

class TestSubprocessPid:
    @pytest.mark.asyncio
    async def test_get_pid_none_by_default(self, manager, mock_redis):
        mock_redis.get.return_value = None
        pid = await manager.get_current_pid()
        assert pid is None

    @pytest.mark.asyncio
    async def test_get_pid_from_redis(self, manager, mock_redis):
        mock_redis.get.return_value = "12345"
        pid = await manager.get_current_pid()
        assert pid == 12345

    @pytest.mark.asyncio
    async def test_get_pid_empty_string_returns_none(self, manager, mock_redis):
        mock_redis.get.return_value = ""
        pid = await manager.get_current_pid()
        assert pid is None

    @pytest.mark.asyncio
    async def test_set_pid(self, manager, mock_redis):
        await manager.set_current_pid(9999)
        mock_redis.set.assert_called_once_with("scraper:pipeline:pid", "9999")
        assert manager._mem_pid == 9999

    @pytest.mark.asyncio
    async def test_clear_pid(self, manager, mock_redis):
        await manager.set_current_pid(None)
        mock_redis.delete.assert_called_once_with("scraper:pipeline:pid")
        assert manager._mem_pid is None

    @pytest.mark.asyncio
    async def test_pid_falls_back_on_redis_error(self, manager, mock_redis):
        mock_redis.get.side_effect = ConnectionError("Redis down")
        manager._mem_pid = 42
        pid = await manager.get_current_pid()
        assert pid == 42

    @pytest.mark.asyncio
    async def test_set_pid_handles_redis_write_failure(self, manager, mock_redis):
        mock_redis.set.side_effect = ConnectionError("Redis down")
        await manager.set_current_pid(1234)
        # Memory should still be updated
        assert manager._mem_pid == 1234

    @pytest.mark.asyncio
    async def test_pid_without_redis(self, manager_no_redis):
        await manager_no_redis.set_current_pid(5678)
        pid = await manager_no_redis.get_current_pid()
        assert pid == 5678

        await manager_no_redis.set_current_pid(None)
        pid = await manager_no_redis.get_current_pid()
        assert pid is None


# Lock Tests

class TestLock:
    def test_lock_is_asyncio_lock(self, manager):
        assert isinstance(manager.lock, asyncio.Lock)

    def test_lock_is_same_instance(self, manager):
        assert manager.lock is manager.lock


# Disk Persistence Tests

class TestDiskPersistence:
    @pytest.mark.asyncio
    async def test_save_to_disk(self, manager_no_redis, tmp_state_file):
        await manager_no_redis.set_state({
            "status": "complete",
            "last_run": "2026-01-01T00:00:00",
            "last_error": None,
            "fixtures_captured": 5,
            "listings_extracted": 10,
            "models_extracted": 3,
            "auto_run_completed": True,
            "last_subprocess_stdout": "should not be saved",
            "last_subprocess_stderr": "should not be saved",
        })
        await manager_no_redis.save_to_disk()
        assert tmp_state_file.exists()
        data = json.loads(tmp_state_file.read_text())
        # save_to_disk writes a nested envelope {state: {...}, history: [...], saved_at: ...}
        assert data["state"]["status"] == "complete"
        assert data["state"]["fixtures_captured"] == 5
        # Transient fields should be excluded
        assert "last_subprocess_stdout" not in data["state"]
        assert "last_subprocess_stderr" not in data["state"]

    @pytest.mark.asyncio
    async def test_save_includes_run_history(self, manager_no_redis, tmp_state_file):
        manager_no_redis._mem_history = [
            {"id": 1, "type": "auto", "status": "complete"},
        ]
        await manager_no_redis.save_to_disk()
        data = json.loads(tmp_state_file.read_text())
        assert len(data["history"]) == 1

    @pytest.mark.asyncio
    async def test_load_from_disk_restores_state(self, manager_no_redis, tmp_state_file):
        tmp_state_file.write_text(json.dumps({
            "status": "complete",
            "last_run": "2026-01-01T00:00:00",
            "last_error": None,
            "fixtures_captured": 8,
            "listings_extracted": 20,
            "models_extracted": 5,
            "auto_run_completed": True,
            "run_history": [{"id": 1, "type": "auto", "status": "complete"}],
        }))
        await manager_no_redis.load_from_disk()
        state = await manager_no_redis.get_state()
        assert state["status"] == "complete"
        assert state["fixtures_captured"] == 8
        assert state["listings_extracted"] == 20

    @pytest.mark.asyncio
    async def test_load_resets_interrupted_capturing_to_idle(self, manager_no_redis, tmp_state_file):
        tmp_state_file.write_text(json.dumps({
            "status": "capturing",
            "fixtures_captured": 3,
        }))
        await manager_no_redis.load_from_disk()
        state = await manager_no_redis.get_state()
        assert state["status"] == "idle"

    @pytest.mark.asyncio
    async def test_load_resets_interrupted_extracting_to_idle(self, manager_no_redis, tmp_state_file):
        tmp_state_file.write_text(json.dumps({
            "status": "extracting",
        }))
        await manager_no_redis.load_from_disk()
        state = await manager_no_redis.get_state()
        assert state["status"] == "idle"

    @pytest.mark.asyncio
    async def test_load_resets_interrupted_cancelling_to_idle(self, manager_no_redis, tmp_state_file):
        tmp_state_file.write_text(json.dumps({
            "status": "cancelling",
        }))
        await manager_no_redis.load_from_disk()
        state = await manager_no_redis.get_state()
        assert state["status"] == "idle"

    @pytest.mark.asyncio
    async def test_load_preserves_idle_status(self, manager_no_redis, tmp_state_file):
        tmp_state_file.write_text(json.dumps({"status": "idle"}))
        await manager_no_redis.load_from_disk()
        state = await manager_no_redis.get_state()
        assert state["status"] == "idle"

    @pytest.mark.asyncio
    async def test_load_preserves_cancelled_status(self, manager_no_redis, tmp_state_file):
        tmp_state_file.write_text(json.dumps({"status": "cancelled"}))
        await manager_no_redis.load_from_disk()
        state = await manager_no_redis.get_state()
        assert state["status"] == "cancelled"

    @pytest.mark.asyncio
    async def test_load_restores_run_history(self, manager_no_redis, tmp_state_file):
        tmp_state_file.write_text(json.dumps({
            "status": "idle",
            "run_history": [
                {"id": 1, "type": "auto", "status": "complete"},
                {"id": 2, "type": "full", "status": "error"},
            ],
        }))
        await manager_no_redis.load_from_disk()
        assert len(manager_no_redis._mem_history) == 2

    @pytest.mark.asyncio
    async def test_load_no_file_does_nothing(self, manager_no_redis, tmp_state_file):
        # tmp_state_file doesn't exist yet
        await manager_no_redis.load_from_disk()
        state = await manager_no_redis.get_state()
        assert state["status"] == "idle"

    @pytest.mark.asyncio
    async def test_load_handles_corrupt_file(self, manager_no_redis, tmp_state_file):
        tmp_state_file.write_text("not valid json {{{")
        await manager_no_redis.load_from_disk()
        state = await manager_no_redis.get_state()
        assert state["status"] == "idle"  # Unchanged from default

    @pytest.mark.asyncio
    async def test_load_from_disk_with_redis(self, manager, mock_redis, tmp_state_file):
        """Verify load_from_disk writes to Redis when available."""
        tmp_state_file.write_text(json.dumps({
            "status": "complete",
            "last_run": "2026-01-01",
            "fixtures_captured": 3,
            "run_history": [{"id": 1, "type": "auto"}],
        }))
        # First get returns default state, subsequent returns whatever was set
        mock_redis.get.return_value = None
        await manager.load_from_disk()
        # Should have written state and history to Redis
        assert mock_redis.set.call_count >= 1


# Singleton Tests

class TestSingleton:
    def test_get_creates_default_instance(self):
        import engines.pipeline_state_manager as mod
        old = mod._instance
        try:
            mod._instance = None
            mgr = get_pipeline_state_manager()
            assert mgr is not None
            assert mgr._redis is None
        finally:
            mod._instance = old

    def test_initialize_creates_with_redis(self):
        import engines.pipeline_state_manager as mod
        old = mod._instance
        try:
            mock_redis = AsyncMock()
            mgr = initialize_pipeline_state_manager(redis_client=mock_redis)
            assert mgr._redis is mock_redis
            assert get_pipeline_state_manager() is mgr
        finally:
            mod._instance = old

    def test_get_returns_same_instance(self):
        import engines.pipeline_state_manager as mod
        old = mod._instance
        try:
            mod._instance = None
            a = get_pipeline_state_manager()
            b = get_pipeline_state_manager()
            assert a is b
        finally:
            mod._instance = old


# Integration-style Tests (no Redis, full workflow)

class TestFullWorkflow:
    @pytest.mark.asyncio
    async def test_capture_extract_complete_cycle(self, manager_no_redis, tmp_state_file):
        mgr = manager_no_redis

        # Start capturing
        async with mgr.lock:
            await mgr.update_state(status="capturing", last_error=None)
        state = await mgr.get_state()
        assert state["status"] == "capturing"

        # Set subprocess PID
        await mgr.set_current_pid(12345)
        assert await mgr.get_current_pid() == 12345

        # Capture complete, start extracting
        async with mgr.lock:
            await mgr.update_state(status="extracting", fixtures_captured=10)

        # Clear PID
        await mgr.set_current_pid(None)
        assert await mgr.get_current_pid() is None

        # Extraction complete
        await mgr.update_state(
            status="complete",
            listings_extracted=25,
            models_extracted=8,
            last_run="2026-03-08T12:00:00Z",
            auto_run_completed=True,
        )

        # Record the run
        await mgr.record_run({
            "type": "auto",
            "status": "complete",
            "duration_seconds": 300.5,
            "fixtures_captured": 10,
            "listings_extracted": 25,
            "models_extracted": 8,
        })

        # Verify final state
        state = await mgr.get_state()
        assert state["status"] == "complete"
        assert state["listings_extracted"] == 25
        assert state["auto_run_completed"] is True

        history = await mgr.get_run_history()
        assert len(history) == 1
        assert history[0]["status"] == "complete"

        # Verify disk persistence (nested envelope shape).
        assert tmp_state_file.exists()
        disk_data = json.loads(tmp_state_file.read_text())
        assert disk_data["state"]["status"] == "complete"
        assert len(disk_data["history"]) == 1

    @pytest.mark.asyncio
    async def test_error_recovery_cycle(self, manager_no_redis, tmp_state_file):
        mgr = manager_no_redis

        # Simulate error during extraction
        await mgr.update_state(status="extracting")
        await mgr.update_state(status="error", last_error="LLM server timeout")

        await mgr.record_run({
            "type": "auto",
            "status": "error",
            "duration_seconds": 60,
            "error": "LLM server timeout",
        })

        # Reset for retry
        await mgr.update_state(status="idle", last_error=None)
        state = await mgr.get_state()
        assert state["status"] == "idle"
        assert state["last_error"] is None

    @pytest.mark.asyncio
    async def test_cancellation_cycle(self, manager_no_redis, tmp_state_file):
        mgr = manager_no_redis

        await mgr.update_state(status="capturing")
        await mgr.set_current_pid(9999)

        # Cancel
        await mgr.update_state(status="cancelling")
        await mgr.set_current_pid(None)
        await mgr.update_state(status="cancelled", last_error="Cancelled by user")

        state = await mgr.get_state()
        assert state["status"] == "cancelled"
        assert await mgr.get_current_pid() is None
