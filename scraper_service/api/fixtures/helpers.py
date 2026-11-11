"""Subprocess execution, environment building, path resolution, and
fixture-count helpers for the fixture-pipeline API.

Hoisted out of the monolithic ``fixture_pipeline_api.py`` during the
size-reduction refactor; behavior is unchanged.
"""

import asyncio
import json
import logging
import os
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional

from constants.config_keys import ConfigKeys
from engines.pipeline_state_manager import get_pipeline_state_manager

logger = logging.getLogger(__name__)


# Paths relative to the scraper_service root
SCRAPER_ROOT = Path(__file__).parent.parent.parent
TOOLS_DIR = SCRAPER_ROOT / "tools"
FIXTURES_DIR = SCRAPER_ROOT / "tests" / "integration" / "fixtures"
MANIFEST_PATH = TOOLS_DIR / "capture_manifest.json"

# Seed data can be at two locations:
# 1. Inside the scraper_service data dir (Docker/production - writable)
# 2. At the .NET project path (local dev - where BoatSeeder reads it)
SEED_DATA_DIR_LOCAL = (SCRAPER_ROOT.parent / "Data" / "SeedData").resolve()
SEED_DATA_DIR_DOCKER = (SCRAPER_ROOT / "data" / "seed_data").resolve()

MAX_RUN_HISTORY = 20


# State Persistence Helpers

async def _save_pipeline_state():
    """Persist pipeline state + run history to disk. Called on every state transition."""
    mgr = get_pipeline_state_manager()
    await mgr.save_to_disk()


async def _load_pipeline_state():
    """Load pipeline state from disk on startup. Marks interrupted runs as errors."""
    mgr = get_pipeline_state_manager()
    await mgr.load_from_disk()


async def _record_run(run_type: str, status: str, duration_seconds: float,
                      fixtures: int = 0, listings: int = 0, models: int = 0,
                      error: Optional[str] = None):
    """Record a completed run in history."""
    mgr = get_pipeline_state_manager()
    await mgr.record_run({
        "type": run_type,
        "status": status,
        "started_at": datetime.fromtimestamp(
            time.time() - duration_seconds, tz=timezone.utc
        ).isoformat(),
        "completed_at": datetime.now(timezone.utc).isoformat(),
        "duration_seconds": round(duration_seconds, 1),
        "fixtures_captured": fixtures,
        "listings_extracted": listings,
        "models_extracted": models,
        "error": error,
    })


# Subprocess Execution

class _StreamingSubprocessResult:
    """Result from a streaming subprocess run, compatible with subprocess.CompletedProcess."""
    def __init__(self, returncode: int, stdout: str, stderr: str):
        self.returncode = returncode
        self.stdout = stdout
        self.stderr = stderr


async def _run_subprocess_streaming(
    cmd: List[str],
    cwd: str,
    env: dict,
    timeout: int = 900,
    log_prefix: str = "subprocess",
    progress_callback: Optional[Callable] = None,
) -> _StreamingSubprocessResult:
    """Run a subprocess with real-time line-by-line output logging.

    Unlike subprocess.run(capture_output=True) which buffers all output until
    the process finishes, this streams each line to the parent process's logger
    as it's produced. This gives real-time visibility in Docker logs during
    long-running LLM extraction.
    """
    mgr = get_pipeline_state_manager()

    stdout_lines: List[str] = []
    stderr_lines: List[str] = []

    # Force unbuffered output so lines appear in real-time
    unbuffered_env = {**env, "PYTHONUNBUFFERED": "1"}

    process = await asyncio.create_subprocess_exec(
        *cmd,
        cwd=cwd,
        env=unbuffered_env,
        stdout=asyncio.subprocess.PIPE,
        stderr=asyncio.subprocess.PIPE,
    )

    await mgr.set_current_pid(process.pid)
    logger.info(f"[{log_prefix}] Subprocess started (PID {process.pid})")

    async def _read_stream(stream, lines: List[str], is_stderr: bool):
        while True:
            line = await stream.readline()
            if not line:
                break
            decoded = line.decode("utf-8", errors="replace").rstrip("\n").rstrip("\r")
            lines.append(decoded)
            if is_stderr:
                logger.warning(f"[{log_prefix}] {decoded}")
            else:
                logger.info(f"[{log_prefix}] {decoded}")
                # Parse structured progress lines from extraction subprocess
                if progress_callback and decoded.startswith((
                    "PROGRESS:", "EXTRACTED:", "FAILED:",
                    "STREAM_PROGRESS:", "STREAM_THINKING_COMPLETE:", "STREAM_COMPLETE:",
                    "MODEL_STARTED:", "MODEL_EXTRACTED:", "MODEL_FAILED:", "MODEL_LAB_COMPLETE:",
                    "BATCH_FIXTURE_STARTED:", "BATCH_FIXTURE_COMPLETE:", "BATCH_FIXTURE_FAILED:",
                    "BATCH_MODEL_LAB_COMPLETE:",
                )):
                    try:
                        await progress_callback(decoded)
                    except Exception as e:
                        logger.debug(f"[{log_prefix}] Progress callback error: {e}")

    try:
        await asyncio.wait_for(
            asyncio.gather(
                _read_stream(process.stdout, stdout_lines, False),
                _read_stream(process.stderr, stderr_lines, True),
                process.wait(),
            ),
            timeout=timeout,
        )
    except asyncio.TimeoutError:
        process.kill()
        await process.wait()
        stderr_lines.append(f"Process killed after {timeout}s timeout")
        return _StreamingSubprocessResult(
            returncode=-1,
            stdout="\n".join(stdout_lines),
            stderr="\n".join(stderr_lines),
        )
    except asyncio.CancelledError:
        process.kill()
        await process.wait()
        logger.info(f"[{log_prefix}] Subprocess killed due to task cancellation")
        raise  # Re-raise so the caller knows it was cancelled
    finally:
        await mgr.set_current_pid(None)

    return _StreamingSubprocessResult(
        returncode=process.returncode,
        stdout="\n".join(stdout_lines),
        stderr="\n".join(stderr_lines),
    )


async def _notify_backend_seed_data_ready(listings: int, models: int):
    """Best-effort notification to ASP.NET backend that seed data is ready.

    Triggers the backend to re-run BoatSeeder, replacing placeholder data
    with real extracted data. If this fails, the seed data file is still
    on disk and will be loaded on the next backend restart.
    """
    try:
        from integrations.callback_publisher import get_callback_publisher
        client = get_callback_publisher()
        if client is not None:
            await client.report_fixture_pipeline_completed(listings, models)
    except Exception as e:
        logger.warning(f"Could not notify backend for re-seed: {e}")


def _get_subprocess_env() -> dict:
    """Build environment dict for subprocess calls with correct service URLs.

    The capture/extract tools read FLARESOLVERR_URL, LLM_SERVER_URL, and SEED_DATA_DIR
    from env, defaulting to localhost / relative paths. In Docker, the parent process
    knows the real service hostnames and writable paths from its config, so we pass
    them through.
    """
    from config import config

    env = os.environ.copy()

    # Signal to extract_fixtures.py that it's being launched from the service,
    # so it should load real config from the backend instead of using test mode.
    env["FIXTURE_EXTRACT_FROM_SERVICE"] = "true"
    # Don't let PYTHON_TEST_MODE leak into the subprocess
    env.pop(ConfigKeys.PYTHON_TEST_MODE, None)

    # FlareSolverr URL - may be flaresolverr:8191 in Docker
    fs_url = config.get("FLARESOLVERR_URL", None)
    if fs_url:
        env["FLARESOLVERR_URL"] = fs_url

    # LLM server URL - may be host.docker.internal:1234 in Docker
    llm_url = config.get("LLM_URL", None)
    if llm_url:
        # LLM_URL might be http://host.docker.internal:1234/v1/chat/completions
        # We need just the base: http://host.docker.internal:1234
        base = llm_url.rstrip("/")
        if "/v1/" in base:
            base = base.split("/v1/")[0]
        env["LLM_SERVER_URL"] = base

    # Seed data output directory - in Docker the default .NET-relative path
    # (../../Data/SeedData) resolves outside the container. Point to the
    # Docker-writable path instead.
    if "SEED_DATA_DIR" not in env:
        if os.environ.get("ENVIRONMENT") == "production" or not SEED_DATA_DIR_LOCAL.parent.exists():
            env["SEED_DATA_DIR"] = str(SEED_DATA_DIR_DOCKER)
            logger.debug(f"SEED_DATA_DIR -> Docker path: {SEED_DATA_DIR_DOCKER}")
        else:
            env["SEED_DATA_DIR"] = str(SEED_DATA_DIR_LOCAL)
            logger.debug(f"SEED_DATA_DIR -> local dev path: {SEED_DATA_DIR_LOCAL}")

    # Backend connection - ensure subprocess can reach the .NET backend for
    # audit logging (LlmRequestLogger) and status callbacks. These come from
    # the parent process's environment or config; pass them explicitly so the
    # subprocess doesn't fall back to hardcoded localhost.
    aspnet_url = os.environ.get(ConfigKeys.ASPNET_BASE_URL) or config.get(ConfigKeys.ASPNET_BASE_URL)
    if aspnet_url:
        env[ConfigKeys.ASPNET_BASE_URL] = aspnet_url
    api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY) or config.get(ConfigKeys.PYTHON_SCRAPER_API_KEY)
    if api_key:
        env[ConfigKeys.PYTHON_SCRAPER_API_KEY] = api_key
    signing_secret = os.environ.get("REQUEST_SIGNING_SECRET") or config.get("REQUEST_SIGNING_SECRET")
    if signing_secret:
        env["REQUEST_SIGNING_SECRET"] = signing_secret

    # Redis connection — critical for cross-process distributed-semaphore
    # slot coordination. Without REDIS_URL in the subprocess env, the
    # subprocess builds its LlmRouter with a local-only asyncio.Semaphore
    # and racing with the main process against a 1-slot Ollama endpoint.
    # Pass the fully-resolved URL (post password-injection) from the parent
    # config; fall back to the raw env vars if config-side resolution
    # hasn't populated REDIS_URL yet.
    redis_url = config.get("REDIS_URL") or os.environ.get("REDIS_URL")
    if redis_url:
        env["REDIS_URL"] = redis_url
    redis_password = os.environ.get("REDIS_PASSWORD")
    if redis_password:
        env["REDIS_PASSWORD"] = redis_password

    # LLM model config - pass the real model name and server URLs from the
    # parent process's loaded config so the extraction subprocess uses the
    # same model the actual scraper system uses (not test-mode defaults).
    #
    # Phase 3f: `LlmConfigSchema` is a frozen Pydantic model with no `is_loaded`
    # attribute — readiness is tracked on the loader, not the snapshot.
    try:
        from config import get_config_loader
        loader = get_config_loader()
        if loader.is_loaded:
            llm_cfg = loader.get().llm
            if llm_cfg.model_name and llm_cfg.model_name != "test-model":
                env["LLM_MODEL_NAME"] = llm_cfg.model_name
            if llm_cfg.context_window_size:
                env["LLM_CONTEXT_WINDOW"] = str(llm_cfg.context_window_size)
            if llm_cfg.temperature:
                env["LLM_TEMPERATURE"] = str(llm_cfg.temperature)
            if llm_cfg.max_tokens:
                env["LLM_MAX_TOKENS"] = str(llm_cfg.max_tokens)
            # Pass timeout config so extraction uses the same timeouts as production
            if llm_cfg.timeout_seconds and llm_cfg.timeout_seconds > 0:
                env["LLM_TIMEOUT_SECONDS"] = str(llm_cfg.timeout_seconds)
            if llm_cfg.data_extraction_timeout_seconds and llm_cfg.data_extraction_timeout_seconds > 0:
                env["LLM_DATA_EXTRACTION_TIMEOUT"] = str(llm_cfg.data_extraction_timeout_seconds)
            if llm_cfg.sailboat_data_extraction_timeout_seconds and llm_cfg.sailboat_data_extraction_timeout_seconds > 0:
                env["LLM_SAILBOATDATA_TIMEOUT"] = str(llm_cfg.sailboat_data_extraction_timeout_seconds)
            # Pass top_k and top_p for matching production inference params
            if llm_cfg.top_k:
                env["LLM_TOP_K"] = str(llm_cfg.top_k)
            if llm_cfg.top_p:
                env["LLM_TOP_P"] = str(llm_cfg.top_p)
            # Pass all server URLs so extraction can use the same server pool
            server_urls = llm_cfg.get_server_urls()
            if server_urls:
                env["LLM_SERVER_URLS"] = ",".join(server_urls)
            import json as _json
            # Pass server type mapping so extraction builds correct payloads per server
            # (Ollama needs options dict, OpenAI-compatible needs top-level params)
            if llm_cfg.servers:
                server_types = {}
                for s in llm_cfg.servers:
                    url = (s.get("url") or s.get("Url") or "").rstrip("/")
                    st = s.get("serverType") or s.get("server_type") or "OpenAICompatible"
                    if url:
                        server_types[url] = st
                if server_types:
                    env["LLM_SERVER_TYPES"] = _json.dumps(server_types)
            # Pass model type routes so extraction uses per-server model names
            # (e.g., LM Studio gets "qwen/qwen3.5-9b", Ollama gets "qwen3.5:9b")
            if llm_cfg.model_type_routes:
                env["LLM_MODEL_TYPE_ROUTES"] = _json.dumps(llm_cfg.model_type_routes)
    except Exception as e:
        logger.debug(f"Could not pass LLM config to subprocess: {e}")

    return env


def _get_seed_data_path() -> Path:
    """Get the appropriate seed data output path based on environment."""
    # In Docker, the .NET project path doesn't exist, use the scraper data dir
    if os.environ.get("ENVIRONMENT") == "production" or not SEED_DATA_DIR_LOCAL.parent.exists():
        return SEED_DATA_DIR_DOCKER / "extracted_listings.json"
    return SEED_DATA_DIR_LOCAL / "extracted_listings.json"


def _get_all_seed_data_paths() -> List[Path]:
    """Get all paths where seed data might exist (for cleanup/deletion purposes only).

    Returns the primary path plus both possible locations so that clear-seed-data
    can delete stale files from either location. No copying between locations is done.
    """
    paths = [_get_seed_data_path()]
    local_path = SEED_DATA_DIR_LOCAL / "extracted_listings.json"
    docker_path = SEED_DATA_DIR_DOCKER / "extracted_listings.json"
    if local_path not in paths:
        paths.append(local_path)
    if docker_path not in paths:
        paths.append(docker_path)
    return paths


def _load_seed_data() -> Optional[Dict[str, Any]]:
    """Load seed data from whichever location has it."""
    for path in [_get_seed_data_path(), SEED_DATA_DIR_LOCAL / "extracted_listings.json", SEED_DATA_DIR_DOCKER / "extracted_listings.json"]:
        if path.exists():
            try:
                return json.loads(path.read_text(encoding="utf-8"))
            except Exception:
                continue
    return None


def compute_fixture_timeout(fixture_count: int) -> int:
    """Compute subprocess timeout based on fixture count.

    Each fixture can take up to 1800 s (per-fixture budget in extract_fixtures.py).
    We give each fixture 1800 s of budget plus a generous startup buffer for
    config loading, LLM warmup, and the connectivity test.

    Returns seconds.
    """
    # 1800 s per fixture (most complete in <60 s, capped by per-fixture budget)
    # plus 900 s buffer for subprocess startup, config loading, and LLM warmup
    return max(10800, fixture_count * 1800 + 900)


# Backward-compatible alias
_extraction_subprocess_timeout = compute_fixture_timeout


def _count_fixtures() -> Dict[str, int]:
    """Count captured fixtures by site."""
    counts: Dict[str, int] = {}
    if not FIXTURES_DIR.exists():
        return counts
    for site_dir in FIXTURES_DIR.iterdir():
        if not site_dir.is_dir() or site_dir.name.startswith(".") or site_dir.name == "__pycache__":
            continue
        count = sum(1 for d in site_dir.iterdir() if d.is_dir() and (d / "page.html").exists())
        if count > 0:
            counts[site_dir.name] = count
    return counts


def _count_manifest_total() -> int:
    """Count the total number of entries in capture_manifest.json."""
    if not MANIFEST_PATH.exists():
        return 0
    try:
        manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
        return sum(len(site.get("listings", [])) for site in manifest.get("sites", {}).values())
    except Exception:
        return 0
