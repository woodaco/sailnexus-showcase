"""Tests for SessionManager - run lifecycle, cancellation, cleanup."""

import pytest
import asyncio
import os
import sys
import time
from unittest.mock import Mock, AsyncMock, patch

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from engines.session_manager import SessionManager, ScrapingCancelledException


class TestScrapingCancelledException:
    def test_basic_creation(self):
        exc = ScrapingCancelledException("Test")
        assert str(exc) == "Test"
        assert exc.run_id is None
        assert exc.reason is None

    def test_with_run_id_and_reason(self):
        exc = ScrapingCancelledException("Cancelled", run_id=42, reason="User request")
        assert exc.run_id == 42
        assert exc.reason == "User request"

    def test_is_exception(self):
        exc = ScrapingCancelledException("Test")
        assert isinstance(exc, Exception)


class TestSessionManagerInit:
    def test_default_state(self):
        sm = SessionManager()
        assert sm.current_run_id is None
        assert sm.cancelled is False
        assert sm.dom_captures_by_url == {}
        assert sm.background_tasks == []

    def test_custom_interval(self):
        sm = SessionManager(cancellation_check_interval=10)
        assert sm._cancellation_check_interval == 10


class TestSessionManagerRunLifecycle:
    @pytest.mark.asyncio
    async def test_start_run(self):
        sm = SessionManager()
        with patch("engines.session_manager.start_run", new_callable=AsyncMock) as mock_start:
            await sm.start_run(123)
            assert sm.current_run_id == 123
            mock_start.assert_awaited_once_with(123)

    @pytest.mark.asyncio
    async def test_complete_run_cleans_up(self):
        sm = SessionManager()
        with patch("engines.session_manager.start_run", new_callable=AsyncMock):
            await sm.start_run(42)

        sm._submitted_listing_ids_by_run["42"] = {"id1", "id2"}

        with patch("engines.session_manager.complete_run", new_callable=AsyncMock) as mock_complete:
            await sm.complete_run()
            mock_complete.assert_awaited_once_with(42)

        assert sm.current_run_id is None
        assert sm.cancelled is False
        assert "42" not in sm._submitted_listing_ids_by_run

    def test_reset_cancellation_state(self):
        sm = SessionManager()
        sm._current_run_id = 10
        sm._cancelled = True
        sm._last_cancellation_check = 99.9

        sm.reset_cancellation_state()

        assert sm.current_run_id is None
        assert sm.cancelled is False
        assert sm._last_cancellation_check == 0


class TestSessionManagerCancellation:
    @pytest.mark.asyncio
    async def test_no_run_id_returns_false(self):
        sm = SessionManager()
        result = await sm.check_cancellation()
        assert result is False

    @pytest.mark.asyncio
    async def test_no_aspnet_client_returns_false(self):
        sm = SessionManager()
        sm._current_run_id = 1
        result = await sm.check_cancellation(force=True)
        assert result is False

    @pytest.mark.asyncio
    async def test_cancellation_detected(self):
        # Cancellation is now Redis-backed via CancellationSignal. Mock the
        # signal returned by get_cancellation_signal() and the aspnet HTTP
        # client used for acknowledge_cancellation.
        mock_signal = AsyncMock()
        mock_signal.is_cancel_requested = AsyncMock(return_value=True)
        mock_signal.acknowledge = AsyncMock()

        mock_http_client = AsyncMock()
        mock_http_client.acknowledge_cancellation = AsyncMock()

        sm = SessionManager()
        sm._current_run_id = 5

        with patch("integrations.cancellation_signal.get_cancellation_signal",
                   return_value=mock_signal), \
             patch("integrations.aspnet_http_client.get_aspnet_http_client",
                   return_value=mock_http_client), \
             patch("engines.session_manager.cancel_run", new_callable=AsyncMock):
            with pytest.raises(ScrapingCancelledException) as exc_info:
                await sm.check_cancellation(force=True)

        assert exc_info.value.run_id == 5
        assert "cancellation_requested" in exc_info.value.reason
        assert sm.cancelled is True

    @pytest.mark.asyncio
    async def test_should_continue_returns_false(self):
        mock_client = AsyncMock()
        mock_client.should_continue_run = AsyncMock(return_value=(True, ""))

        sm = SessionManager(aspnet_client=mock_client)
        sm._current_run_id = 5

        result = await sm.check_cancellation(force=True)
        assert result is False
        assert sm.cancelled is False

    @pytest.mark.asyncio
    async def test_rate_limited_check(self):
        """Without force, should use cached result within interval."""
        mock_client = AsyncMock()
        mock_client.should_continue_run = AsyncMock(return_value=(True, ""))

        sm = SessionManager(aspnet_client=mock_client, cancellation_check_interval=9999)
        sm._current_run_id = 1
        sm._last_cancellation_check = time.time()  # Just checked — interval not elapsed

        result = await sm.check_cancellation(force=False)
        assert result is False
        mock_client.should_continue_run.assert_not_awaited()


class TestSessionManagerBackgroundTasks:
    @pytest.mark.asyncio
    async def test_cancel_no_tasks(self):
        sm = SessionManager()
        count = await sm.cancel_background_tasks()
        assert count == 0

    @pytest.mark.asyncio
    async def test_cancel_pending_tasks(self):
        sm = SessionManager()
        future = asyncio.get_event_loop().create_future()
        future.set_result(None)
        sm._background_tasks.append(future)

        count = await sm.cancel_background_tasks()
        assert count == 0  # Already done, so not cancelled
        assert len(sm.background_tasks) == 0

    def test_track_background_task(self):
        sm = SessionManager()
        mock_task = Mock()
        sm.track_background_task(mock_task)
        assert mock_task in sm.background_tasks


class TestSessionManagerDedupState:
    def test_get_submitted_ids_creates_set(self):
        sm = SessionManager()
        ids = sm.get_submitted_ids_for_run(42)
        assert isinstance(ids, set)
        assert len(ids) == 0

    def test_get_submitted_ids_returns_same_set(self):
        sm = SessionManager()
        ids1 = sm.get_submitted_ids_for_run(42)
        ids1.add("listing1")
        ids2 = sm.get_submitted_ids_for_run(42)
        assert "listing1" in ids2

    def test_cleanup_removes_run(self):
        sm = SessionManager()
        sm.get_submitted_ids_for_run(42).add("x")
        sm._cleanup_run_submission_dedup(42)
        assert "42" not in sm._submitted_listing_ids_by_run

    def test_cleanup_none_is_noop(self):
        sm = SessionManager()
        sm._cleanup_run_submission_dedup(None)  # Should not raise


class TestSessionManagerDomCaptures:
    @pytest.mark.asyncio
    async def test_store_and_pop(self):
        sm = SessionManager()
        await sm.store_dom_capture("http://example.com", {"html": "test"})
        assert "http://example.com" in sm.dom_captures_by_url

        result = await sm.pop_dom_capture("http://example.com")
        assert result == {"html": "test"}
        assert "http://example.com" not in sm.dom_captures_by_url

    @pytest.mark.asyncio
    async def test_pop_missing_returns_none(self):
        sm = SessionManager()
        assert await sm.pop_dom_capture("http://missing.com") is None

    def test_set_aspnet_client(self):
        sm = SessionManager()
        mock_client = Mock()
        sm.set_aspnet_client(mock_client)
        assert sm._aspnet_client is mock_client
