"""Auto-pipeline: capture-then-extract orchestration that runs at startup
and after DB resets.

Encapsulates the long-running ``auto_run_pipeline`` coroutine plus the
``start_auto_pipeline`` / ``cancel_auto_pipeline`` lifecycle hooks called
from main.py and from the ``/clear-seed-data`` route.
"""

import asyncio
import logging
import os
import sys
import time
from datetime import datetime, timezone

from engines.pipeline_state_manager import get_pipeline_state_manager

from . import _state
from .background import _start_background_task
from .helpers import (
    MANIFEST_PATH,
    SCRAPER_ROOT,
    TOOLS_DIR,
    _count_fixtures,
    _count_manifest_total,
    compute_fixture_timeout,
    _get_all_seed_data_paths,
    _get_subprocess_env,
    _load_pipeline_state,
    _load_seed_data,
    _notify_backend_seed_data_ready,
    _record_run,
    _run_subprocess_streaming,
    _save_pipeline_state,
    FIXTURES_DIR,
    SEED_DATA_DIR_DOCKER,
    SEED_DATA_DIR_LOCAL,
)
from .service_cache import _check_service_available

logger = logging.getLogger(__name__)


async def auto_run_pipeline(force: bool = False, retrigger: bool = False):
    """
    Background task that automatically runs the fixture pipeline on startup.

    Waits for FlareSolverr and a local LLM server to become available, then:
    1. Captures HTML fixtures if any manifest entries are uncaptured
    2. Extracts data if seed data doesn't exist or fixtures are newer
    3. Writes seed data JSON for BoatSeeder consumption

    This runs in the background so it doesn't block service startup.

    Args:
    force: If True, skip the "seed data already exists" check and re-extract.
    retrigger: If True, this is a re-trigger after DB reset. Skip the initial
    stabilization delay since services are already confirmed running.
    """
    start_time = time.time()

    if retrigger:
        # Short delay for re-trigger: just enough for the clear-seed-data response to complete
        await asyncio.sleep(2)
    else:
        # Initial startup: wait for services to stabilize
        await asyncio.sleep(15)

    logger.info("Fixture pipeline: checking if auto-run is needed (force=%s, retrigger=%s)...", force, retrigger)

    # Check if seed data already exists and is recent
    seed_data = _load_seed_data()
    fixture_counts = _count_fixtures()
    total_fixtures = sum(fixture_counts.values())
    logger.info(
        f"Fixture pipeline: seed_data={'exists' if seed_data else 'None'}, "
        f"total_fixtures={total_fixtures}, fixture_counts={fixture_counts}, "
        f"fixtures_dir={FIXTURES_DIR} (exists={FIXTURES_DIR.exists()})"
    )

    # Check how many manifest entries exist to detect incomplete captures
    manifest_total = _count_manifest_total()

    if seed_data and not force:
        listings = len(seed_data.get("listings", []))
        models = len(seed_data.get("boatModels", []))

        if listings > 0 and total_fixtures >= manifest_total:
            # Seed data has actual extracted listings AND all fixtures captured — skip
            logger.info(
                f"Fixture pipeline: seed data already exists ({listings} listings, {models} models, "
                f"{total_fixtures}/{manifest_total} fixtures). "
                "Skipping auto-run. Use POST /api/v1/fixtures/run to force re-extraction."
            )
            mgr = get_pipeline_state_manager()
            await mgr.update_state(
                auto_run_completed=True,
                status="complete",
                fixtures_captured=total_fixtures,
                listings_extracted=listings,
                models_extracted=models,
            )
            await _save_pipeline_state()
            await _notify_backend_seed_data_ready(listings, models)
            return
        elif listings > 0 and total_fixtures < manifest_total:
            # Seed data exists but fixtures are incomplete — re-run to capture missing
            logger.warning(
                f"Fixture pipeline: seed data exists ({listings} listings, {models} models) but "
                f"only {total_fixtures}/{manifest_total} fixtures captured. "
                f"Re-running to capture missing fixtures and re-extract."
            )
            # Clear stale seed data so re-extraction happens after capture
            try:
                for stale_path in _get_all_seed_data_paths():
                    if stale_path.exists():
                        stale_path.unlink()
                        logger.info(f"Deleted incomplete seed data: {stale_path}")
            except Exception as e:
                logger.warning(f"Could not delete stale seed data: {e}")
            seed_data = None
        else:
            # Seed data exists but has 0 listings — previous extraction failed.
            # Delete stale seed data and re-run extraction.
            logger.warning(
                f"Fixture pipeline: seed data exists but has 0 listings (previous extraction failed). "
                f"Deleting stale seed data and re-running extraction ({total_fixtures} fixtures available)."
            )
            try:
                for stale_path in _get_all_seed_data_paths():
                    if stale_path.exists():
                        stale_path.unlink()
                        logger.info(f"Deleted stale seed data: {stale_path}")
            except Exception as e:
                logger.warning(f"Could not delete stale seed data: {e}")
            seed_data = None  # Force re-extraction below

    if force:
        # When force=True (manual full run), clear existing seed data + intermediary files
        for path in _get_all_seed_data_paths():
            if path.exists():
                try:
                    path.unlink()
                    logger.info(f"Cleared existing seed data before forced run: {path}")
                except Exception as e:
                    logger.warning(f"Could not clear seed data {path}: {e}")
        for seed_dir in [SEED_DATA_DIR_LOCAL, SEED_DATA_DIR_DOCKER]:
            for extra_file in ["raw_extraction_results.json", "extraction_progress.json", "extraction_report.json"]:
                extra_path = seed_dir / extra_file
                if extra_path.exists():
                    try:
                        extra_path.unlink()
                        logger.info(f"Cleared {extra_file} before forced run: {extra_path}")
                    except Exception as e:
                        logger.warning(f"Failed to clear {extra_file} at {extra_path} before forced run: {e}")

    # Wait for services with exponential backoff
    from config import config
    from constants.config_keys import ConfigKeys as _CK

    flaresolverr_url = config.get("FLARESOLVERR_URL")
    llm_raw = config.get("LLM_URL") or ""
    llm_url = llm_raw.replace("/v1/completions", "").replace("/v1/chat/completions", "")
    if "/v1/" in llm_url:
        llm_url = llm_url.split("/v1/")[0]
    llm_models_url = (llm_url.rstrip("/") + "/v1/models") if llm_url else ""

    # Backend is required — extraction results must be stored
    aspnet_url = os.environ.get(_CK.ASPNET_BASE_URL) or config.get(_CK.ASPNET_BASE_URL) or ""
    backend_health_url = (aspnet_url.rstrip("/") + "/api/health") if aspnet_url else ""

    # Check if there are uncaptured manifest entries that need FlareSolverr
    needs_capture = total_fixtures < manifest_total

    max_wait = 300  # 5 minutes
    waited = 0
    interval = 10

    while waited < max_wait:
        backend_ok = await _check_service_available(backend_health_url) if backend_health_url else False
        flaresolverr_ok = await _check_service_available(flaresolverr_url, service_type="flaresolverr")
        llm_ok = await _check_service_available(llm_models_url, service_type="llm")

        # Backend is always required — no point extracting data we can't store
        if backend_ok:
            if needs_capture:
                if flaresolverr_ok and llm_ok:
                    break
            else:
                if llm_ok:
                    break

        services_needed = []
        if not backend_ok:
            services_needed.append(f"Backend ({backend_health_url})")
        if needs_capture and not flaresolverr_ok:
            services_needed.append(f"FlareSolverr ({flaresolverr_url})")
        if not llm_ok:
            services_needed.append(f"LLM server ({llm_models_url})")

        logger.info(f"Fixture pipeline: waiting for services: {', '.join(services_needed)} ({waited}s/{max_wait}s)")
        await asyncio.sleep(interval)
        waited += interval
        interval = min(interval * 1.5, 30)

    if waited >= max_wait:
        logger.warning("Fixture pipeline: timed out waiting for services. Auto-run skipped.")
        mgr = get_pipeline_state_manager()
        await mgr.update_state(last_error="Timed out waiting for required services (backend/FlareSolverr/LLM)")
        await _save_pipeline_state()
        return

    # Run the pipeline
    logger.info("Fixture pipeline: all services available, starting auto-run...")
    mgr = get_pipeline_state_manager()

    try:
        # Capture if there are uncaptured manifest entries
        if needs_capture:
            logger.info(
                f"Fixture pipeline: capturing HTML fixtures "
                f"({total_fixtures}/{manifest_total} already captured, "
                f"{manifest_total - total_fixtures} remaining)..."
            )
            async with mgr.lock:
                await mgr.set_status("capturing")
            await _save_pipeline_state()

            result = await _run_subprocess_streaming(
                cmd=[sys.executable, str(TOOLS_DIR / "capture_fixture.py"), "--manifest", str(MANIFEST_PATH)],
                cwd=str(SCRAPER_ROOT),
                env=_get_subprocess_env(),
                timeout=1800,
                log_prefix="capture",
            )
            old_total = total_fixtures
            fixture_counts = _count_fixtures()
            total_fixtures = sum(fixture_counts.values())
            await mgr.update_state(fixtures_captured=total_fixtures)

            if result.returncode != 0 or total_fixtures == 0:
                logger.error(f"Fixture pipeline: capture failed. returncode={result.returncode}, stderr={result.stderr[-300:]}")
                error_msg = f"Auto-capture failed: {result.stderr[-300:] if result.stderr else 'no stderr'}"
                await mgr.update_state(
                    status="error",
                    last_error=error_msg,
                    last_subprocess_stdout=result.stdout[-1000:] if result.stdout else None,
                    last_subprocess_stderr=result.stderr[-1000:] if result.stderr else None,
                )
                duration = time.time() - start_time
                await _record_run("full", "error", duration, fixtures=total_fixtures,
                                  error=error_msg)
                return

            new_captures = total_fixtures - old_total
            if total_fixtures < manifest_total:
                logger.warning(
                    f"Fixture pipeline: captured {new_captures} new fixtures "
                    f"({total_fixtures}/{manifest_total} total). "
                    f"Some fixtures may have failed - check logs for details."
                )
            else:
                logger.info(
                    f"Fixture pipeline: captured {new_captures} new fixtures "
                    f"({total_fixtures}/{manifest_total} total)"
                )

        # Extract
        extract_timeout = compute_fixture_timeout(total_fixtures)
        logger.info(
            f"Fixture pipeline: extracting data from fixtures... "
            f"(fixtures={total_fixtures}, timeout={extract_timeout}s)"
        )
        async with mgr.lock:
            await mgr.update_state(status="extracting", last_error=None)
        await _save_pipeline_state()

        async def _extraction_progress(line: str):
            """Update pipeline state from extraction subprocess progress."""
            parts = line.split(":", maxsplit=3)
            if len(parts) < 3:
                return
            tag = parts[0]
            if tag == "EXTRACTED":
                # e.g. EXTRACTED:boattrader/some-boat:listings=3
                kv = parts[2] if len(parts) > 2 else ""
                if "=" in kv:
                    count = int(kv.split("=")[1])
                    await mgr.update_state(listings_extracted=count)
            elif tag == "PROGRESS":
                # e.g. PROGRESS:marketplace:2/9:boattrader/some-boat
                progress_info = parts[2] if len(parts) > 2 else ""
                fixture_name = parts[3] if len(parts) > 3 else ""
                await mgr.update_state(
                    current_fixture=f"{progress_info} {fixture_name}".strip(),
                    stream_phase="thinking",
                    stream_thinking_tokens=0,
                    stream_output_tokens=0,
                    stream_speed=None,
                    stream_elapsed=None
                )
            elif tag == "FAILED":
                # e.g. FAILED:boattrader/some-boat:failures=1
                fixture_name = parts[1] if len(parts) > 1 else ""
                await mgr.update_state(current_fixture=f"FAILED {fixture_name}".strip())
            elif tag == "STREAM_PROGRESS":
                # e.g. STREAM_PROGRESS:thinking:3450:0:44.1:72
                all_parts = line.split(":")
                if len(all_parts) >= 6:
                    await mgr.update_state(
                        stream_phase=all_parts[1],
                        stream_thinking_tokens=int(all_parts[2]),
                        stream_output_tokens=int(all_parts[3]),
                        stream_speed=all_parts[4],
                        stream_elapsed=all_parts[5]
                    )
            elif tag == "STREAM_THINKING_COMPLETE":
                all_parts = line.split(":")
                await mgr.update_state(
                    stream_phase="output",
                    stream_thinking_tokens=int(all_parts[1]) if len(all_parts) > 1 else 0
                )
            elif tag == "STREAM_COMPLETE":
                all_parts = line.split(":")
                await mgr.update_state(
                    stream_phase="complete",
                    stream_thinking_tokens=int(all_parts[1]) if len(all_parts) > 1 else 0,
                    stream_output_tokens=int(all_parts[2]) if len(all_parts) > 2 else 0
                )

        result = await _run_subprocess_streaming(
            cmd=[sys.executable, str(TOOLS_DIR / "extract_fixtures.py")],
            cwd=str(SCRAPER_ROOT),
            env=_get_subprocess_env(),
            timeout=extract_timeout,
            log_prefix="extract",
            progress_callback=_extraction_progress,
        )

        # Store subprocess output for the status endpoint
        await mgr.update_state(
            last_subprocess_stdout=result.stdout[-1000:] if result.stdout else None,
            last_subprocess_stderr=result.stderr[-1000:] if result.stderr else None,
        )

        seed_data = _load_seed_data()
        duration = time.time() - start_time

        if seed_data and result.returncode == 0:
            listings = len(seed_data.get("listings", []))
            models = len(seed_data.get("boatModels", []))
            logger.info(f"Fixture pipeline: auto-run complete! {listings} listings, {models} models extracted")
            await mgr.update_state(
                status="complete",
                listings_extracted=listings,
                models_extracted=models,
                last_run=datetime.now(timezone.utc).isoformat(),
                auto_run_completed=True,
            )
            run_type = "full" if force else "auto"
            await _record_run(run_type, "complete", duration, fixtures=total_fixtures,
                              listings=listings, models=models)
            await _notify_backend_seed_data_ready(listings, models)
        else:
            error_detail = f"returncode={result.returncode}"
            if result.stderr:
                error_detail += f", stderr={result.stderr[-500:]}"
            if not seed_data:
                error_detail += ", seed_data=None (no output file)"
            logger.error(f"Fixture pipeline: extraction failed. {error_detail}")
            error_msg = f"Auto-extraction failed: {error_detail}"
            await mgr.update_state(status="error", last_error=error_msg)
            run_type = "full" if force else "auto"
            await _record_run(run_type, "error", duration, fixtures=total_fixtures,
                              error=error_msg)

    except asyncio.CancelledError:
        duration = time.time() - start_time
        logger.info("Fixture pipeline: auto-run cancelled (shutdown or re-trigger)")
        await mgr.update_state(status="cancelled", last_error="Cancelled by user")
        run_type = "full" if force else "auto"
        await _record_run(run_type, "cancelled", duration, fixtures=total_fixtures)
    except Exception as e:
        duration = time.time() - start_time
        logger.error(f"Fixture pipeline: auto-run failed: {e}")
        await mgr.update_state(status="error", last_error=str(e))
        run_type = "full" if force else "auto"
        await _record_run(run_type, "error", duration, fixtures=total_fixtures, error=str(e))


def start_auto_pipeline(force: bool = False, retrigger: bool = False):
    """Start the auto-pipeline background task.

    Called from main.py lifespan on startup, and from clear_seed_data() after
    DB resets to re-trigger extraction.

    Args:
    force: If True, skip the "seed data already exists" check.
    retrigger: If True, this is a re-trigger (not initial startup). Skips
    the 15s stabilization delay since services are already confirmed up.
    """
    # Note: _load_pipeline_state is now async, so we schedule it as part of the
    # auto_run_pipeline coroutine. The load_from_disk call happens at the start
    # of the background task.
    _start_background_task(_auto_pipeline_with_load(force=force, retrigger=retrigger))
    logger.info("Fixture pipeline: background auto-run task started (force=%s, retrigger=%s)", force, retrigger)


async def _auto_pipeline_with_load(force: bool = False, retrigger: bool = False):
    """Wrapper that loads state from disk before running auto_run_pipeline."""
    await _load_pipeline_state()
    await auto_run_pipeline(force=force, retrigger=retrigger)


def cancel_auto_pipeline():
    """Cancel the auto-pipeline if still running. Called during shutdown."""
    if _state._active_task and not _state._active_task.done():
        _state._active_task.cancel()
        logger.info("Fixture pipeline: background task cancelled")
