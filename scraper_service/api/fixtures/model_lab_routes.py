"""Model Lab routes — extracted from fixture_pipeline_api.py.

Sub-router for ``/model-lab/compare`` and ``/model-lab/batch`` endpoints.
Mounted on the parent router via ``include_router`` in
``fixture_pipeline_api.py`` so the original ``/api/v1/fixtures/model-lab/*``
URLs are unchanged.
"""
from __future__ import annotations

import asyncio
import json
import logging
import sys
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, Optional

from fastapi import APIRouter, HTTPException
from pydantic import BaseModel, Field

from engines.pipeline_state_manager import get_pipeline_state_manager

logger = logging.getLogger(__name__)
router = APIRouter(tags=["fixture-pipeline"])

# Paths shared with the parent module — kept in lock-step so the on-disk
# layout the model-lab subprocess writes to is identical.
SCRAPER_ROOT = Path(__file__).parent.parent.parent
TOOLS_DIR = SCRAPER_ROOT / "tools"


def _start_background_task(coro):
    """Imported lazily from the parent module to avoid a circular import."""
    from ..fixture_pipeline_api import _start_background_task as _impl
    return _impl(coro)


def _run_subprocess_streaming(*args, **kwargs):
    from ..fixture_pipeline_api import _run_subprocess_streaming as _impl
    return _impl(*args, **kwargs)


def _get_subprocess_env(*args, **kwargs):
    from ..fixture_pipeline_api import _get_subprocess_env as _impl
    return _impl(*args, **kwargs)


def _record_run(*args, **kwargs):
    from ..fixture_pipeline_api import _record_run as _impl
    return _impl(*args, **kwargs)


async def _save_pipeline_state(*args, **kwargs):
    from .helpers import _save_pipeline_state as _impl
    return await _impl(*args, **kwargs)


# Model Comparison Lab


class ModelLabSourceRef(BaseModel):
    source_type: str = Field(min_length=1, max_length=32)  # "capture" | "fixture"
    capture_id: Optional[int] = Field(default=None, ge=1)
    fixture_key: Optional[str] = Field(default=None, min_length=1, max_length=256)
    template_key: str = Field(default="boat_listing", min_length=1, max_length=128)


class ModelLabModelRef(BaseModel):
    provider_id: int = Field(ge=1)
    model_id: str = Field(min_length=1, max_length=256)
    server_id: Optional[int] = Field(default=None, ge=1)
    label: Optional[str] = Field(default=None, min_length=1, max_length=128)


class ModelLabCompareRequest(BaseModel):
    run_id: str = Field(min_length=1, max_length=128)
    source: ModelLabSourceRef
    models: list[ModelLabModelRef] = Field(min_length=1, max_length=20)
    ground_truth: Optional[Dict[str, Any]] = None
    notes: Optional[str] = Field(default=None, max_length=5_000)


class ModelLabCompareResponse(BaseModel):
    success: bool
    run_id: str
    message: str


class ModelLabBatchRunEntry(BaseModel):
    run_id: str = Field(min_length=1, max_length=128)
    fixture_key: str = Field(min_length=1, max_length=256)


class ModelLabBatchRequest(BaseModel):
    batch_id: int = Field(ge=1)
    runs: list[ModelLabBatchRunEntry] = Field(min_length=1, max_length=500)
    models: list[ModelLabModelRef] = Field(min_length=1, max_length=20)
    template_key: str = Field(default="boat_listing", min_length=1, max_length=128)


class ModelLabBatchResponse(BaseModel):
    success: bool
    batch_id: int
    total: int
    message: str


@router.post("/model-lab/compare", response_model=ModelLabCompareResponse)
async def start_model_lab_run(request: ModelLabCompareRequest):
    """Run a single source through N LLM models and stream progress.

    Mutually exclusive with other pipeline operations — returns 409 if
    another pipeline run is active. Progress is streamed via the
    existing subprocess-token mechanism (``MODEL_STARTED``,
    ``MODEL_EXTRACTED``, ``MODEL_FAILED``, ``MODEL_LAB_COMPLETE``) which
    the frontend observes via SignalR.
    """
    mgr = get_pipeline_state_manager()
    current = await mgr.get_status()
    if current in ("capturing", "extracting", "model_lab"):
        raise HTTPException(
            status_code=409,
            detail=f"Pipeline busy (status={current}). Cancel first or wait."
        )

    if not request.models:
        raise HTTPException(status_code=400, detail="At least one model must be specified")

    if request.source.source_type not in ("capture", "fixture"):
        raise HTTPException(status_code=400, detail="source_type must be 'capture' or 'fixture'")

    source_ref: str
    if request.source.source_type == "capture":
        if request.source.capture_id is None:
            raise HTTPException(status_code=400, detail="capture_id required for source_type=capture")
        source_ref = str(request.source.capture_id)
    else:
        if not request.source.fixture_key:
            raise HTTPException(status_code=400, detail="fixture_key required for source_type=fixture")
        source_ref = request.source.fixture_key

    # Kick off the subprocess as a background task
    _start_background_task(
        _run_model_lab_subprocess(
            run_id=request.run_id,
            source_type=request.source.source_type,
            source_ref=source_ref,
            template_key=request.source.template_key,
            models=[m.model_dump() for m in request.models],
            ground_truth=request.ground_truth,
            notes=request.notes,
        )
    )
    return ModelLabCompareResponse(
        success=True,
        run_id=request.run_id,
        message=f"Model Lab run started: {len(request.models)} models",
    )


@router.post("/model-lab/batch", response_model=ModelLabBatchResponse)
async def start_model_lab_batch(request: ModelLabBatchRequest):
    """Run a Model Lab batch (N fixtures × N models) in a single subprocess.

    Runs fixtures sequentially inside one Python process so the pipeline
    mutex isn't violated. Each fixture posts its own callback to .NET
    so the frontend can render cells incrementally.
    """
    mgr = get_pipeline_state_manager()
    current = await mgr.get_status()
    if current in ("capturing", "extracting", "model_lab", "batch_model_lab"):
        raise HTTPException(
            status_code=409,
            detail=f"Pipeline busy (status={current}). Cancel first or wait."
        )

    if not request.runs:
        raise HTTPException(status_code=400, detail="At least one run entry is required")
    if not request.models:
        raise HTTPException(status_code=400, detail="At least one model is required")

    _start_background_task(
        _run_model_lab_batch_subprocess(
            batch_id=request.batch_id,
            runs=[{"run_id": e.run_id, "fixture_key": e.fixture_key} for e in request.runs],
            template_key=request.template_key,
            models=[m.model_dump() for m in request.models],
        )
    )
    return ModelLabBatchResponse(
        success=True,
        batch_id=request.batch_id,
        total=len(request.runs),
        message=f"Batch started: {len(request.runs)} fixtures × {len(request.models)} models",
    )


async def _run_model_lab_batch_subprocess(
    *,
    batch_id: int,
    runs: list[dict],
    template_key: str,
    models: list[dict],
) -> None:
    """Spawn extract_fixtures.py in batch-model-lab mode."""
    mgr = get_pipeline_state_manager()
    start_time = time.time()

    async with mgr.lock:
        await mgr.update_state(
            status="batch_model_lab",
            last_run=datetime.now(timezone.utc).isoformat(),
            current_fixture=f"batch#{batch_id}",
            last_error=None,
        )
    await _save_pipeline_state()

    try:
        runs_json = json.dumps(runs)
        models_json = json.dumps(models)
        cmd = [
            sys.executable, str(TOOLS_DIR / "extract_fixtures.py"),
            "--mode", "batch-model-lab",
            "--batch-id", str(batch_id),
            "--batch-runs", runs_json,
            "--models", models_json,
            "--template-key", template_key,
        ]

        # 15 min per (fixture × model) with a 10-min floor
        timeout = max(600, len(runs) * len(models) * 900)
        logger.info(
            "Batch Model Lab: starting batch_id=%d, %d runs × %d models (timeout=%ds)",
            batch_id, len(runs), len(models), timeout,
        )

        async def _progress_cb(line: str) -> None:
            try:
                if line.startswith("BATCH_FIXTURE_STARTED:") or line.startswith("BATCH_FIXTURE_COMPLETE:"):
                    parts = line.split(":", 4)
                    if len(parts) >= 4:
                        async with mgr.lock:
                            await mgr.update_state(current_fixture=f"batch#{batch_id} {parts[2]}:{parts[3]}")
            except Exception as exc:
                logger.debug("Batch progress parse error: %s", exc)

        result = await _run_subprocess_streaming(
            cmd=cmd,
            cwd=str(SCRAPER_ROOT),
            env=_get_subprocess_env(),
            timeout=timeout,
            log_prefix=f"batch-lab-{batch_id}",
            progress_callback=_progress_cb,
        )

        duration = time.time() - start_time
        async with mgr.lock:
            await mgr.update_state(
                last_subprocess_stdout=result.stdout[-5000:] if result.stdout else None,
                last_subprocess_stderr=result.stderr[-5000:] if result.stderr else None,
            )
            if result.returncode == 0:
                await mgr.update_state(status="complete", current_fixture=None)
                await _record_run("batch_model_lab", "complete", duration)
            else:
                err = result.stderr[-500:] if result.stderr else f"exit code {result.returncode}"
                await mgr.update_state(status="error", last_error=err, current_fixture=None)
                await _record_run("batch_model_lab", "error", duration, error=err)
        await _save_pipeline_state()

    except asyncio.CancelledError:
        duration = time.time() - start_time
        async with mgr.lock:
            await mgr.update_state(status="cancelled",
                                    last_error="Batch Model Lab cancelled by user",
                                    current_fixture=None)
        await _record_run("batch_model_lab", "cancelled", duration)
        await _save_pipeline_state()
        raise
    except Exception as exc:
        duration = time.time() - start_time
        logger.exception("Batch Model Lab batch_id=%d failed", batch_id)
        async with mgr.lock:
            await mgr.update_state(status="error", last_error=str(exc), current_fixture=None)
        await _record_run("batch_model_lab", "error", duration, error=str(exc))
        await _save_pipeline_state()


async def _run_model_lab_subprocess(
    *,
    run_id: str,
    source_type: str,
    source_ref: str,
    template_key: str,
    models: list[dict],
    ground_truth: Optional[dict],
    notes: Optional[str],
) -> None:
    """Spawn ``extract_fixtures.py --mode model-lab`` with proper env."""
    mgr = get_pipeline_state_manager()
    start_time = time.time()

    async with mgr.lock:
        await mgr.update_state(
            status="model_lab",
            last_run=datetime.now(timezone.utc).isoformat(),
            current_fixture=f"{source_type}:{source_ref}",
            last_error=None,
        )
    await _save_pipeline_state()

    try:
        models_json = json.dumps(models)
        cmd = [
            sys.executable, str(TOOLS_DIR / "extract_fixtures.py"),
            "--mode", "model-lab",
            "--run-id", run_id,
            "--source-type", source_type,
            "--source-ref", source_ref,
            "--template-key", template_key,
            "--models", models_json,
        ]
        if ground_truth:
            cmd.extend(["--ground-truth", "@inline:" + json.dumps(ground_truth)])

        timeout = max(1200, len(models) * 600)
        logger.info("Model Lab: starting %d models for run_id=%s (timeout=%ds)", len(models), run_id, timeout)

        async def _progress_cb(line: str) -> None:
            """Forward Model Lab tokens into state for frontend polling."""
            try:
                if line.startswith("MODEL_STARTED:"):
                    _, _rid, model_id = line.split(":", 2)
                    async with mgr.lock:
                        await mgr.update_state(current_fixture=f"model:{model_id}")
                elif line.startswith(("MODEL_EXTRACTED:", "MODEL_FAILED:")):
                    parts = line.split(":", 3)
                    if len(parts) >= 4:
                        async with mgr.lock:
                            await mgr.update_state(current_fixture=f"model:{parts[2]} ({parts[3]})")
            except Exception as exc:
                logger.debug("Model Lab progress parse error: %s", exc)

        result = await _run_subprocess_streaming(
            cmd=cmd,
            cwd=str(SCRAPER_ROOT),
            env=_get_subprocess_env(),
            timeout=timeout,
            log_prefix=f"model-lab-{run_id}",
            progress_callback=_progress_cb,
        )

        duration = time.time() - start_time

        async with mgr.lock:
            await mgr.update_state(
                last_subprocess_stdout=result.stdout[-5000:] if result.stdout else None,
                last_subprocess_stderr=result.stderr[-5000:] if result.stderr else None,
            )
            if result.returncode == 0:
                await mgr.update_state(status="complete", current_fixture=None)
                await _record_run("model_lab", "complete", duration,
                                  error=None)
            else:
                err = result.stderr[-500:] if result.stderr else f"exit code {result.returncode}"
                await mgr.update_state(status="error", last_error=err, current_fixture=None)
                await _record_run("model_lab", "error", duration, error=err)
        await _save_pipeline_state()

    except asyncio.CancelledError:
        duration = time.time() - start_time
        async with mgr.lock:
            await mgr.update_state(status="cancelled",
                                    last_error="Model Lab cancelled by user",
                                    current_fixture=None)
        await _record_run("model_lab", "cancelled", duration)
        await _save_pipeline_state()
        raise
    except Exception as exc:
        duration = time.time() - start_time
        logger.exception("Model Lab run %s failed", run_id)
        async with mgr.lock:
            await mgr.update_state(status="error", last_error=str(exc), current_fixture=None)
        await _record_run("model_lab", "error", duration, error=str(exc))
        await _save_pipeline_state()

