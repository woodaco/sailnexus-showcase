"""
Fixture Pipeline API - Automated capture, extraction, and seed data generation.

Provides HTTP endpoints for the fixture pipeline that:
1. Captures HTML from curated listing URLs (requires FlareSolverr)
2. Extracts structured boat data using LLM (requires a local LLM server)
3. Serves generated seed data JSON for the .NET BoatSeeder

The pipeline runs automatically on startup when both FlareSolverr and a local LLM server
are available, and can also be triggered manually via these endpoints.

Implementation note: the pipeline was hoisted out of one 1500-line module
into the :mod:`api.fixtures` sub-package. This module owns only the route
declarations + the public symbols that ``main.py`` and other plugins still
import from this path. Helpers, the service-availability cache, the
background tasks, the model lab, and the auto-pipeline all live in
sibling modules under :mod:`api.fixtures`.
"""

import asyncio
import json
import logging
import os
import signal
import sys
import time
from datetime import datetime, timezone
from typing import Any, Dict, List

from fastapi import APIRouter, HTTPException

from engines.pipeline_state_manager import get_pipeline_state_manager

from .fixtures import _state
from .fixtures.auto_pipeline import (
    cancel_auto_pipeline,
    start_auto_pipeline,
)
from .fixtures.background import (
    _background_capture,
    _background_extract,
    _cancel_and_reset_if_running,
    _start_background_task,
)
from .fixtures.helpers import (
    FIXTURES_DIR,
    MANIFEST_PATH,
    SEED_DATA_DIR_DOCKER,
    SEED_DATA_DIR_LOCAL,
    _count_fixtures,
    _get_all_seed_data_paths,
    _get_seed_data_path,
    _load_seed_data,
    _save_pipeline_state,
)
from .fixtures.service_cache import (
    _compute_llm_models_url,
    start_service_cache_poller,
)

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/api/v1/fixtures", tags=["fixture-pipeline"])


# API Endpoints

@router.get("/status")
async def get_pipeline_status():
    """Get current fixture pipeline status including captured fixtures and seed data."""
    fixture_counts = _count_fixtures()
    total_fixtures = sum(fixture_counts.values())

    seed_data = _load_seed_data()
    seed_info = None
    if seed_data:
        seed_info = {
            "generated_at": seed_data.get("generatedAt"),
            "listings_count": len(seed_data.get("listings", [])),
            "models_count": len(seed_data.get("boatModels", [])),
            "path": str(_get_seed_data_path()),
        }

    # Check manifest
    manifest_info = None
    if MANIFEST_PATH.exists():
        try:
            manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
            total_entries = sum(len(site.get("listings", [])) for site in manifest.get("sites", {}).values())
            manifest_info = {
                "path": str(MANIFEST_PATH),
                "total_entries": total_entries,
                "sites": list(manifest.get("sites", {}).keys()),
            }
        except Exception as e:
            logger.error(f"Failed to parse capture manifest at {MANIFEST_PATH}: {e}", exc_info=True)

    # Service-availability is served from the background cache refreshed
    # every 10s (see _service_cache_poller). The endpoint must NEVER do a
    # synchronous HTTP probe on the hot path — each probe has a 5s timeout
    # and the admin dashboard polls /status every ~3s.
    from config import config
    flaresolverr_url = config.get("FLARESOLVERR_URL")
    llm_models_url = _compute_llm_models_url()

    # Build pipeline info, excluding large stdout/stderr from default status
    mgr = get_pipeline_state_manager()
    pipeline_state = await mgr.get_state()
    pipeline_summary = {k: v for k, v in pipeline_state.items()
                        if k not in ("last_subprocess_stdout", "last_subprocess_stderr")}
    # Include a flag indicating whether subprocess output is available
    pipeline_summary["has_subprocess_output"] = bool(
        pipeline_state.get("last_subprocess_stdout") or pipeline_state.get("last_subprocess_stderr")
    )

    return {
        "pipeline": pipeline_summary,
        "fixtures": {
            "total": total_fixtures,
            "by_site": fixture_counts,
            "directory": str(FIXTURES_DIR),
        },
        "seed_data": seed_info,
        "manifest": manifest_info,
        "services": {
            "flaresolverr_url": flaresolverr_url,
            "llm_url": llm_models_url.replace("/v1/models", ""),
            "flaresolverr_available": bool(_state._service_cache.get("flaresolverr_available", False)),
            "llm_available": bool(_state._service_cache.get("llm_available", False)),
            "cache_age_seconds": (
                round(time.time() - _state._service_cache["last_update"], 1)
                if _state._service_cache.get("last_update") else None
            ),
        },
        "timestamp": datetime.now(timezone.utc).isoformat(),
    }


@router.get("/status/subprocess-output")
async def get_subprocess_output():
    """Get the last subprocess stdout/stderr for debugging extraction failures."""
    mgr = get_pipeline_state_manager()
    state = await mgr.get_state()
    return {
        "stdout": state.get("last_subprocess_stdout"),
        "stderr": state.get("last_subprocess_stderr"),
        "status": state.get("status"),
        "last_error": state.get("last_error"),
    }


# Trigger Endpoints (all return immediately, run in background)

@router.post("/capture")
async def trigger_capture():
    """Trigger HTML fixture capture from manifest URLs. Requires FlareSolverr.

    Returns immediately -- capture runs in background. Poll GET /status for progress.
    Cancels any existing pipeline operation first (explicit user action takes priority).
    """
    await _cancel_and_reset_if_running()
    _start_background_task(_background_capture())
    return {"success": True, "message": "Capture started in background"}


@router.post("/extract")
async def trigger_extraction():
    """Trigger LLM extraction from captured fixtures. Requires a local LLM server.

    Returns immediately -- extraction runs in background. Poll GET /status for progress.
    Cancels any existing pipeline operation first (explicit user action takes priority).
    """
    await _cancel_and_reset_if_running()
    _start_background_task(_background_extract())
    return {"success": True, "message": "Extraction started in background"}


@router.post("/run")
async def trigger_full_pipeline():
    """Run the full pipeline: capture (if needed) → extract → generate seed data.

    Returns immediately -- pipeline runs in background. Poll GET /status for progress.
    Always forces re-extraction (clears existing seed data first).
    Cancels any existing pipeline operation first (explicit user action takes priority).
    """
    await _cancel_and_reset_if_running()
    # Use start_auto_pipeline with force=True to run the full pipeline in background.
    # This reuses the battle-tested auto_run_pipeline function.
    start_auto_pipeline(force=True, retrigger=True)
    return {"success": True, "message": "Full pipeline started in background"}


@router.post("/cancel")
async def cancel_pipeline():
    """Cancel the currently running pipeline operation.

    Kills the active subprocess and cancels the background task.
    """
    mgr = get_pipeline_state_manager()

    async with mgr.lock:
        current_status = await mgr.get_status()
        if current_status not in ("capturing", "extracting", "model_lab", "batch_model_lab"):
            raise HTTPException(
                status_code=409,
                detail=f"Pipeline is not running (status: {current_status})"
            )
        await mgr.set_status("cancelling")
    await _save_pipeline_state()

    cancelled_pid = None
    cancelled_task = False

    # Kill the subprocess directly if we have its PID
    current_pid = await mgr.get_current_pid()
    if current_pid:
        try:
            if sys.platform == "win32":
                # On Windows, SIGTERM doesn't work for subprocesses. Use taskkill /F
                # to forcefully terminate the process tree.
                import subprocess as _sp
                _sp.run(
                    ["taskkill", "/F", "/T", "/PID", str(current_pid)],
                    capture_output=True, timeout=10,
                )
            else:
                os.kill(current_pid, signal.SIGTERM)
            cancelled_pid = current_pid
            logger.info(f"Terminated subprocess PID {current_pid} (platform={sys.platform})")
        except (ProcessLookupError, PermissionError, OSError) as e:
            logger.warning(f"Could not kill subprocess PID {current_pid}: {e}")

    # Cancel the asyncio task (also kills subprocess via CancelledError handler)
    if _state._active_task and not _state._active_task.done():
        _state._active_task.cancel()
        cancelled_task = True
        logger.info("Cancelled active pipeline asyncio task")

    # The task's CancelledError handler will set status to "cancelled" and record the run.
    # But if there's no task (shouldn't happen), set it here as fallback.
    await asyncio.sleep(0.5)  # Give the task a moment to handle cancellation
    async with mgr.lock:
        status = await mgr.get_status()
        if status == "cancelling":
            await mgr.update_state(status="cancelled", last_error="Cancelled by user")
    await _save_pipeline_state()

    return {
        "success": True,
        "message": "Pipeline cancellation requested",
        "cancelled_pid": cancelled_pid,
        "cancelled_task": cancelled_task,
    }


@router.post("/clear-seed-data")
async def clear_seed_data(auto_retrigger: bool = True):
    """Delete all seed data files AND reset pipeline state.

    Called by the .NET AdminDatabaseManager during DB resets (auto_retrigger=True)
    to force a fresh LLM extraction. Also called from the admin UI via the .NET
    proxy (auto_retrigger=False) where the user will manually trigger Full Run.

    Args:
    auto_retrigger: If True (default), automatically start the pipeline after
    clearing. Set to False when called from the admin UI so the user can
    explicitly trigger the run via the Full Run button.
    """
    # Cancel any running pipeline first
    await _cancel_and_reset_if_running()

    deleted_count = 0
    deleted_paths = []

    for path in _get_all_seed_data_paths():
        if path.exists():
            try:
                path.unlink()
                deleted_count += 1
                deleted_paths.append(str(path))
                logger.info(f"Deleted seed data: {path}")
            except Exception as e:
                logger.warning(f"Could not delete {path}: {e}")

    # Also delete raw extraction results and progress files if present
    for seed_dir in [SEED_DATA_DIR_LOCAL, SEED_DATA_DIR_DOCKER]:
        for extra_file in ["raw_extraction_results.json", "extraction_progress.json", "extraction_report.json"]:
            extra_path = seed_dir / extra_file
            if extra_path.exists():
                try:
                    extra_path.unlink()
                    deleted_count += 1
                    deleted_paths.append(str(extra_path))
                    logger.info(f"Deleted {extra_file}: {extra_path}")
                except Exception as e:
                    logger.warning(f"Failed to delete {extra_file} at {extra_path}: {e}")

    # Reset pipeline state and clear run history. Wipe every transient
    # field that tracks "what the subprocess was doing" — otherwise the
    # admin UI's Live LLM Stream keeps rendering the last fixture the
    # cancelled run was on (e.g. "7/176 boattrader/...") as if the new
    # run resumed from that spot, even though the new subprocess is
    # actually starting at #1.
    mgr = get_pipeline_state_manager()
    async with mgr.lock:
        await mgr.update_state(
            status="idle",
            auto_run_completed=False,
            listings_extracted=0,
            models_extracted=0,
            last_subprocess_stdout=None,
            last_subprocess_stderr=None,
            current_fixture=None,
            last_error=None,
            stream_phase=None,
            stream_thinking_tokens=0,
            stream_output_tokens=0,
            stream_speed=None,
            stream_elapsed=None,
        )
    history_cleared = await mgr.clear_history()
    await _save_pipeline_state()

    logger.info(f"Cleared {deleted_count} seed data file(s), {history_cleared} history entries, pipeline state reset")

    pipeline_retriggered = False
    if auto_retrigger:
        # Re-trigger the auto-run pipeline so extraction starts automatically.
        # Used by AdminDatabaseManager DB resets where no user is watching the pipeline UI.
        start_auto_pipeline(force=True, retrigger=True)
        pipeline_retriggered = True
        logger.info("Fixture pipeline: re-triggered after seed data clear (will re-extract from fixtures)")
    else:
        logger.info("Fixture pipeline: seed data cleared (no auto-retrigger, user will trigger manually)")

    return {
        "success": True,
        "files_deleted": deleted_count,
        "deleted_paths": deleted_paths,
        "pipeline_retriggered": pipeline_retriggered,
    }


@router.get("/list")
async def list_fixtures():
    """List every individual fixture on disk with its metadata.

    Used by the Model Comparison Lab to populate the source picker with
    site/name pairs and per-fixture ground-truth flags (from the
    capture manifest).
    """
    from tests.integration.fixture_helpers import discover_fixtures, load_fixture

    items: List[Dict[str, Any]] = []

    # Load ground truth lookup once from the manifest
    gt_map: Dict[str, Dict[str, Any]] = {}
    try:
        if MANIFEST_PATH.exists():
            manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
            for site, site_entry in (manifest.get("sites") or {}).items():
                for listing in (site_entry.get("listings") or []):
                    name = listing.get("name")
                    if name:
                        key = f"{site}/{name}"
                        if listing.get("ground_truth"):
                            gt_map[key] = listing["ground_truth"]
    except Exception as exc:
        logger.warning("Failed to load capture manifest for GT map: %s", exc)

    try:
        fixtures = discover_fixtures()
        for site, name, fixture_dir in fixtures:
            key = f"{site}/{name}"
            try:
                _html, meta = load_fixture(fixture_dir)
            except Exception:
                meta = {}
            items.append({
                "site": site,
                "name": name,
                "key": key,
                "url": (meta or {}).get("url"),
                "page_title": (meta or {}).get("page_title"),
                "has_ground_truth": key in gt_map,
                "notes": (meta or {}).get("notes"),
            })
    except Exception as exc:
        logger.warning("Failed to enumerate fixtures: %s", exc)

    items.sort(key=lambda x: x["key"])
    return {"items": items, "total": len(items)}


@router.get("/seed-data")
async def get_seed_data():
    """
    Serve the generated seed data JSON.

    The .NET BoatSeeder calls this endpoint to fetch extracted boat data
    when the local seed data file doesn't exist.
    """
    seed_data = _load_seed_data()
    if not seed_data:
        raise HTTPException(
            status_code=404,
            detail="No seed data available. Run the fixture pipeline first: POST /api/v1/fixtures/run",
        )
    return seed_data


@router.get("/run-history")
async def get_run_history():
    """Get recent pipeline run history (newest first)."""
    mgr = get_pipeline_state_manager()
    history = await mgr.get_run_history()
    return {
        "runs": list(reversed(history)),
        "total": len(history),
    }


@router.delete("/run-history")
async def clear_run_history():
    """Clear all pipeline run history entries."""
    mgr = get_pipeline_state_manager()
    count = await mgr.clear_history()
    logger.info(f"Cleared {count} run history entries")
    return {"cleared": count}


@router.get("/extraction-progress")
async def get_extraction_progress():
    """Get real-time extraction progress from the subprocess progress file.

    The extract_fixtures.py subprocess writes extraction_progress.json as it
    processes each fixture. This endpoint reads that file for live progress.
    """
    for seed_dir in [SEED_DATA_DIR_LOCAL, SEED_DATA_DIR_DOCKER]:
        progress_path = seed_dir / "extraction_progress.json"
        if progress_path.exists():
            try:
                data = json.loads(progress_path.read_text(encoding="utf-8"))
                return {
                    "available": True,
                    "saved_at": data.get("saved_at"),
                    "listings_count": data.get("listings_count", 0),
                    "specs_count": data.get("specs_count", 0),
                    "completed_fixtures": data.get("completed_fixtures", []),
                    "completed_count": len(data.get("completed_fixtures", [])),
                }
            except Exception as e:
                logger.error(f"Failed to read extraction progress from {progress_path}: {e}", exc_info=True)
    return {"available": False}


# Sub-router mounts (model lab, promotion). Endpoints extracted during the
# P5 large-file split; URLs are preserved 1:1.
from .fixtures.model_lab_routes import router as _model_lab_router  # noqa: E402
from .fixtures.promotion_routes import router as _promotion_router  # noqa: E402

router.include_router(_model_lab_router)
router.include_router(_promotion_router)


__all__ = [
    "router",
    "start_auto_pipeline",
    "cancel_auto_pipeline",
    "start_service_cache_poller",
]
