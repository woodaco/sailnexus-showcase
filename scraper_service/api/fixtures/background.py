"""Background task implementations for fixture capture and LLM extraction.

Triggered by the ``/capture``, ``/extract``, and ``/run`` routes; runs on the
``_active_task`` slot in :mod:`._state` so that cancellation / re-trigger
logic has a single handle to operate on.
"""

import asyncio
import logging
import sys
import time
from datetime import datetime, timezone

from engines.pipeline_state_manager import get_pipeline_state_manager

from . import _state
from .helpers import (
    FIXTURES_DIR,
    MANIFEST_PATH,
    SCRAPER_ROOT,
    TOOLS_DIR,
    _count_fixtures,
    compute_fixture_timeout,
    _get_subprocess_env,
    _load_seed_data,
    _notify_backend_seed_data_ready,
    _record_run,
    _run_subprocess_streaming,
    _save_pipeline_state,
)

logger = logging.getLogger(__name__)


# Background Pipeline Operations

async def _background_capture():
    """Background task for HTML fixture capture only."""
    mgr = get_pipeline_state_manager()
    start_time = time.time()
    try:
        async with mgr.lock:
            await mgr.update_state(status="capturing", last_error=None)
        await _save_pipeline_state()

        result = await _run_subprocess_streaming(
            cmd=[sys.executable, str(TOOLS_DIR / "capture_fixture.py"), "--manifest", str(MANIFEST_PATH)],
            cwd=str(SCRAPER_ROOT),
            env=_get_subprocess_env(),
            timeout=1800,
            log_prefix="capture",
        )

        fixture_counts = _count_fixtures()
        total = sum(fixture_counts.values())
        duration = time.time() - start_time

        async with mgr.lock:
            await mgr.update_state(
                fixtures_captured=total,
                last_subprocess_stdout=result.stdout[-5000:] if result.stdout else None,
                last_subprocess_stderr=result.stderr[-5000:] if result.stderr else None,
            )
            if result.stdout:
                logger.debug(f"Capture subprocess stdout (full): {result.stdout}")
            if result.stderr:
                logger.debug(f"Capture subprocess stderr (full): {result.stderr}")
            if result.returncode == 0:
                await mgr.update_state(
                    status="capture_complete",
                    last_run=datetime.now(timezone.utc).isoformat(),
                )
                await _record_run("capture", "complete", duration, fixtures=total)
            else:
                error_msg = result.stderr[-500:] if result.stderr else "Capture failed"
                await mgr.update_state(status="error", last_error=error_msg)
                await _record_run("capture", "error", duration, fixtures=total, error=error_msg)

    except asyncio.CancelledError:
        duration = time.time() - start_time
        async with mgr.lock:
            await mgr.update_state(status="cancelled", last_error="Capture cancelled by user")
        await _record_run("capture", "cancelled", duration)
    except Exception as e:
        duration = time.time() - start_time
        async with mgr.lock:
            await mgr.update_state(status="error", last_error=str(e))
        await _record_run("capture", "error", duration, error=str(e))


async def _background_extract():
    """Background task for LLM extraction only."""
    mgr = get_pipeline_state_manager()
    start_time = time.time()
    try:
        async with mgr.lock:
            await mgr.update_state(status="extracting", last_error=None)
        await _save_pipeline_state()

        fixture_counts = _count_fixtures()
        fixture_total = sum(fixture_counts.values())
        extract_timeout = compute_fixture_timeout(fixture_total)
        logger.info(f"Fixture pipeline: starting extraction (fixtures={fixture_total}, timeout={extract_timeout}s)")

        result = await _run_subprocess_streaming(
            cmd=[sys.executable, str(TOOLS_DIR / "extract_fixtures.py")],
            cwd=str(SCRAPER_ROOT),
            env=_get_subprocess_env(),
            timeout=extract_timeout,
            log_prefix="extract",
        )

        seed_data = _load_seed_data()
        duration = time.time() - start_time

        async with mgr.lock:
            await mgr.update_state(
                last_subprocess_stdout=result.stdout[-5000:] if result.stdout else None,
                last_subprocess_stderr=result.stderr[-5000:] if result.stderr else None,
            )
            if result.stdout:
                logger.debug(f"Extract subprocess stdout (full): {result.stdout}")
            if result.stderr:
                logger.debug(f"Extract subprocess stderr (full): {result.stderr}")
            listings = len(seed_data.get("listings", [])) if seed_data else 0
            models = len(seed_data.get("boatModels", [])) if seed_data else 0
            if result.returncode == 0 and seed_data and listings > 0:
                await mgr.update_state(
                    status="complete",
                    listings_extracted=listings,
                    models_extracted=models,
                    last_run=datetime.now(timezone.utc).isoformat(),
                )
                await _record_run("extract", "complete", duration, fixtures=fixture_total,
                                  listings=listings, models=models)
                await _notify_backend_seed_data_ready(listings, models)
            else:
                if result.returncode == 0 and listings == 0:
                    error_msg = "Extraction produced 0 listings — seed data is empty"
                else:
                    error_msg = result.stderr[-500:] if result.stderr else "Extraction failed"
                await mgr.update_state(status="error", last_error=error_msg)
                await _record_run("extract", "error", duration, fixtures=fixture_total, error=error_msg)

    except asyncio.CancelledError:
        duration = time.time() - start_time
        async with mgr.lock:
            # Wipe the per-fixture progress tracker on cancel so the UI
            # doesn't keep rendering the last PROGRESS message as if the
            # pipeline is still on that fixture. Status=cancelled is the
            # correct terminal state; current_fixture must clear with it.
            await mgr.update_state(
                status="cancelled",
                last_error="Extraction cancelled by user",
                current_fixture=None,
                stream_phase=None,
                stream_thinking_tokens=0,
                stream_output_tokens=0,
                stream_speed=None,
                stream_elapsed=None,
            )
        await _record_run("extract", "cancelled", duration)
    except Exception as e:
        duration = time.time() - start_time
        async with mgr.lock:
            await mgr.update_state(
                status="error",
                last_error=str(e),
                current_fixture=None,
                stream_phase=None,
            )
        await _record_run("extract", "error", duration, error=str(e))


# Helpers for Trigger Endpoints

async def _cancel_and_reset_if_running():
    """Cancel any running pipeline task and reset status to idle.

    Called before starting a new operation from an explicit user trigger.
    This prevents 409 conflicts when e.g. clear-seed-data auto-triggered
    a background pipeline and the user then clicks Full Run.
    """
    if _state._active_task and not _state._active_task.done():
        _state._active_task.cancel()
        logger.info("Fixture pipeline: cancelling existing task for new explicit trigger")
        # Give the task time to handle CancelledError and clean up subprocess
        await asyncio.sleep(0.5)

    mgr = get_pipeline_state_manager()
    async with mgr.lock:
        status = await mgr.get_status()
        if status in ("capturing", "extracting", "cancelling"):
            await mgr.update_state(status="idle", last_error=None)
    await _save_pipeline_state()


def _start_background_task(coro):
    """Start a background pipeline task, cancelling any existing one."""
    if _state._active_task and not _state._active_task.done():
        _state._active_task.cancel()
        logger.info("Fixture pipeline: cancelled existing task for new operation")
    _state._active_task = asyncio.create_task(coro)


# Re-export for downstream importers that touch FIXTURES_DIR via background module.
__all__ = [
    "_background_capture",
    "_background_extract",
    "_cancel_and_reset_if_running",
    "_start_background_task",
    "FIXTURES_DIR",
]
