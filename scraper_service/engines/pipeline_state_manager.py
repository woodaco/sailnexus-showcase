"""
Pipeline State Manager - Redis-backed state management for the fixture pipeline.

Replaces the global mutable state (_pipeline_state, _run_history, _current_subprocess_pid)
in fixture_pipeline_api.py with a centralized manager that stores state in Redis.
Falls back to in-memory storage when Redis is unavailable.
"""
import asyncio
import json
import logging
import os
import signal
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional

logger = logging.getLogger(__name__)

MAX_RUN_HISTORY = 20

# Persistent state file path (for disk persistence on save/load)
_SCRAPER_ROOT = Path(__file__).parent.parent
PIPELINE_STATE_PATH = _SCRAPER_ROOT / "data" / "pipeline_state.json"


class PipelineStateManager:
    """Manages pipeline state in Redis with in-memory fallback.

    Centralizes all mutable pipeline state that was previously scattered
    across module-level globals (_pipeline_state, _run_history,
    _current_subprocess_pid).

    State keys stored in Redis:
    scraper:pipeline:state - JSON dict of pipeline status fields
    scraper:pipeline:history - JSON list of run history entries
    scraper:pipeline:pid - Current subprocess PID (or empty)
    """

    def __init__(self, redis_client=None):
        self._redis = redis_client
        self._key_prefix = "scraper:pipeline"
        self._lock = asyncio.Lock()
        # Hold strong refs to fire-and-forget .NET-report tasks so the
        # event loop's weak-ref doesn't GC them mid-write — losing one
        # desyncs the admin UI's pipeline-state view from reality.
        self._background_tasks: set[asyncio.Task] = set()

        # In-memory fallback state (used when Redis is unavailable)
        self._mem_state: Dict[str, Any] = {
            "status": "idle",
            "last_run": None,
            "last_error": None,
            "fixtures_captured": 0,
            "listings_extracted": 0,
            "models_extracted": 0,
            "auto_run_completed": False,
            "last_subprocess_stdout": None,
            "last_subprocess_stderr": None,
        }
        self._mem_history: List[Dict[str, Any]] = []
        self._mem_pid: Optional[int] = None

    def _key(self, suffix: str) -> str:
        return f"{self._key_prefix}:{suffix}"

    # Status / State

    async def get_state(self) -> Dict[str, Any]:
        """Get the full pipeline state dict."""
        if self._redis:
            try:
                raw = await self._redis.get(self._key("state"))
                if raw:
                    return json.loads(raw)
            except Exception as e:
                logger.warning("Redis read failed for pipeline state, using memory: %s", e)
        return dict(self._mem_state)

    async def set_state(self, state: Dict[str, Any]) -> None:
        """Replace the full pipeline state dict."""
        self._mem_state = dict(state)
        if self._redis:
            try:
                await self._redis.set(
                    self._key("state"),
                    json.dumps(state, default=str),
                )
            except Exception as e:
                logger.warning("Redis write failed for pipeline state: %s", e)

        # Report state to .NET (fire-and-forget so it doesn't block the pipeline)
        # Skipped under PYTHON_TEST_MODE to avoid leaking HTTP tasks into pytest event loops.
        import os as _os
        if _os.environ.get("PYTHON_TEST_MODE", "").lower() != "true":
            t = asyncio.create_task(self._report_state_to_aspnet())
            self._background_tasks.add(t)
            t.add_done_callback(self._background_tasks.discard)

    async def _report_state_to_aspnet(self):
        """Report pipeline state changes to .NET for persistence and SignalR broadcasting."""
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client
            from constants.callback_endpoints import CallbackEndpoints

            aspnet_client = get_aspnet_http_client()
            if not aspnet_client:
                return

            payload = {
                'pythonRunId': self._mem_state.get('run_id', ''),
                'status': self._mem_state.get('status', 'idle'),
                'startedAt': self._mem_state.get('started_at'),
                'completedAt': self._mem_state.get('completed_at'),
                'fixturesCaptured': int(self._mem_state.get('fixtures_captured', 0)),
                'listingsExtracted': int(self._mem_state.get('listings_extracted', 0)),
                'modelsExtracted': int(self._mem_state.get('models_extracted', 0)),
                'currentFixture': self._mem_state.get('current_fixture'),
                'errorMessage': self._mem_state.get('last_error'),
                'durationMs': self._mem_state.get('duration_ms'),
                'triggeredBy': self._mem_state.get('triggered_by', 'api'),
                'streamPhase': self._mem_state.get('stream_phase'),
                'streamThinkingTokens': int(self._mem_state.get('stream_thinking_tokens', 0)),
                'streamOutputTokens': int(self._mem_state.get('stream_output_tokens', 0)),
                'streamSpeed': self._mem_state.get('stream_speed'),
                'streamElapsed': self._mem_state.get('stream_elapsed')
            }

            response = await aspnet_client._make_request(
                "POST",
                CallbackEndpoints.PIPELINE_RUN_STATUS,
                json=payload,
                timeout=10.0
            )

            if response.status_code in (200, 201):
                logger.debug(f"Pipeline state reported to .NET: {self._mem_state.get('status')}")
            else:
                logger.warning(f"Failed to report pipeline state to .NET: {response.status_code}")
        except Exception as e:
            logger.warning(f"Failed to report pipeline state to .NET: {e}")

    async def get_status(self) -> str:
        """Get the current pipeline status string."""
        state = await self.get_state()
        return state.get("status", "idle")

    async def set_status(self, status: str) -> None:
        """Update just the status field."""
        state = await self.get_state()
        state["status"] = status
        await self.set_state(state)

    async def update_state(self, **kwargs) -> None:
        """Update one or more fields in the pipeline state."""
        state = await self.get_state()
        state.update(kwargs)
        await self.set_state(state)

    # Run History

    async def get_run_history(self, limit: int = MAX_RUN_HISTORY) -> List[Dict[str, Any]]:
        """Get recent pipeline run history entries."""
        if self._redis:
            try:
                raw = await self._redis.get(self._key("history"))
                if raw:
                    history = json.loads(raw)
                    return history[-limit:] if len(history) > limit else history
            except Exception as e:
                logger.warning("Redis read failed for run history: %s", e)
        return list(self._mem_history[-limit:])

    async def _next_run_id(self) -> int:
        """Generate the next monotonically increasing run ID.

        Uses Redis INCR when available for atomicity across instances,
        but always verifies the result exceeds the max existing ID to
        handle Redis restarts that reset the counter.
        """
        # Always determine the floor from existing history first
        history = await self.get_run_history(limit=MAX_RUN_HISTORY)
        max_existing_id = max((entry.get("id", 0) for entry in history), default=0)
        floor_id = max_existing_id + 1

        if self._redis:
            try:
                redis_id = await self._redis.incr(self._key("run_id_counter"))
                if redis_id >= floor_id:
                    return redis_id
                # Redis counter was reset (e.g. after restart) — resync it
                await self._redis.set(self._key("run_id_counter"), str(floor_id))
                return floor_id
            except Exception as e:
                logger.warning("Redis INCR failed for run_id_counter: %s", e)

        return floor_id

    async def clear_history(self) -> int:
        """Clear all run history entries. Returns the number of entries cleared."""
        count = len(self._mem_history)
        self._mem_history = []
        if self._redis:
            try:
                await self._redis.delete(self._key("history"))
                await self._redis.set(self._key("run_id_counter"), "0")
            except Exception as e:
                logger.warning("Redis clear failed for run history: %s", e)
        await self.save_to_disk()
        return count

    async def record_run(self, run_data: Dict[str, Any]) -> None:
        """Append a run record to history, enforcing the max size."""
        history = await self.get_run_history(limit=MAX_RUN_HISTORY + 1)
        run_data["id"] = await self._next_run_id()
        history.append(run_data)
        if len(history) > MAX_RUN_HISTORY:
            history = history[-MAX_RUN_HISTORY:]

        self._mem_history = list(history)
        if self._redis:
            try:
                await self._redis.set(
                    self._key("history"),
                    json.dumps(history, default=str),
                )
            except Exception as e:
                logger.warning("Redis write failed for run history: %s", e)

        # Also persist to disk
        await self.save_to_disk()

    # Subprocess PID

    async def get_current_pid(self) -> Optional[int]:
        """Get the PID of the currently running subprocess, if any."""
        if self._redis:
            try:
                raw = await self._redis.get(self._key("pid"))
                if raw and raw != "":
                    return int(raw)
                return None
            except Exception as e:
                logger.warning("Redis read failed for PID: %s", e)
        return self._mem_pid

    async def set_current_pid(self, pid: Optional[int]) -> None:
        """Set or clear the current subprocess PID."""
        self._mem_pid = pid
        if self._redis:
            try:
                if pid is None:
                    await self._redis.delete(self._key("pid"))
                else:
                    await self._redis.set(self._key("pid"), str(pid))
            except Exception as e:
                logger.warning("Redis write failed for PID: %s", e)

    # Lock

    @property
    def lock(self) -> asyncio.Lock:
        """Get the pipeline lock for coordinating state transitions."""
        return self._lock

    # Disk Persistence (for surviving full restarts when Redis is also down)

    async def save_to_disk(self) -> None:
        """Atomic write to prevent corruption on crash."""
        try:
            import aiofiles

            state = await self.get_state()
            # Exclude transient subprocess output from disk persistence
            state_data = {
                'state': {k: v for k, v in state.items()
                         if k not in ("last_subprocess_stdout", "last_subprocess_stderr")},
                'history': await self.get_run_history(),
                'saved_at': datetime.now(timezone.utc).isoformat()
            }

            PIPELINE_STATE_PATH.parent.mkdir(parents=True, exist_ok=True)

            temp_path = f"{PIPELINE_STATE_PATH}.tmp"
            async with aiofiles.open(temp_path, 'w') as f:
                await f.write(json.dumps(state_data, indent=2, default=str))

            # Atomic rename (POSIX guarantees atomicity)
            os.replace(temp_path, str(PIPELINE_STATE_PATH))
        except Exception as e:
            logger.warning("Failed to save pipeline state to disk: %s", e)

    async def load_from_disk(self) -> None:
        """Load pipeline state from disk on startup. Marks interrupted runs as errors."""
        if not PIPELINE_STATE_PATH.exists():
            return
        try:
            data = json.loads(PIPELINE_STATE_PATH.read_text(encoding="utf-8"))
            state = await self.get_state()

            # Support both old format (flat) and new format (nested under 'state')
            state_data = data.get("state", data)
            history = data.get("history", data.get("run_history", []))

            for key in ("last_run", "last_error", "fixtures_captured",
                        "listings_extracted", "models_extracted", "auto_run_completed"):
                if key in state_data:
                    state[key] = state_data[key]

            # If the service was stopped mid-run, the saved status is
            # one of the in-progress values. The subprocess usually lives
            # in the same container we just started, so reset to idle.
            #
            # BUT: if the parent backend was SIGKILL'd (dotnet run restart,
            # OOM, etc.) the Python subprocess may have been orphaned and
            # kept running — fixtures 1–3 complete, fixture 4 wedges on an
            # LLM call for the next 9 minutes while we come back up and
            # think everything is idle. PR_SET_PDEATHSIG now covers the
            # forward path, but any subprocess started before that fix is
            # still orphanable, so we reap here too:
            # 1. Read the stored PID.
            # 2. Probe with ``kill(pid, 0)`` — raises if dead.
            # 3. If alive, SIGKILL the whole process group (setsid).
            #
            # The failed run entry stays in history for forensics; only the
            # live state is cleaned.
            saved_status = state_data.get("status", "idle")
            if saved_status in ("capturing", "extracting", "cancelling", "model_lab", "batch_model_lab"):
                stored_pid = await self.get_current_pid()
                if stored_pid:
                    try:
                        os.kill(stored_pid, 0)
                        # Still alive — SIGKILL the process group so any
                        # child httpx / LLM client dies with it.
                        logger.warning(
                            "Stale subprocess PID %d is still alive from previous run "
                            "(status=%s); SIGKILLing process group to reclaim.",
                            stored_pid, saved_status,
                        )
                        try:
                            os.killpg(os.getpgid(stored_pid), signal.SIGKILL)
                        except Exception:
                            try:
                                os.kill(stored_pid, signal.SIGKILL)
                            except Exception as kill_exc:
                                logger.debug(
                                    "Both killpg and kill failed for orphan PID %d: %s",
                                    stored_pid, kill_exc,
                                )
                    except ProcessLookupError:
                        pass  # Already dead, nothing to reap.
                    except Exception as exc:
                        logger.debug("Orphan probe for PID %d failed: %s", stored_pid, exc)
                    await self.set_current_pid(None)

                logger.info(
                    "Found stale in-progress status '%s' from a previous run; "
                    "resetting live state to idle (history entry preserved).",
                    saved_status,
                )
                state["status"] = "idle"
                state.pop("last_error", None)
                # Also wipe the per-fixture progress tracker so the UI
                # doesn't render a stale "7/176 boattrader/..." fixture
                # label from the previous run as if the pipeline picked
                # up where it left off.
                state["current_fixture"] = None
                state["stream_phase"] = None
                state["stream_thinking_tokens"] = 0
                state["stream_output_tokens"] = 0
                state["stream_speed"] = None
                state["stream_elapsed"] = None
                # Mark the most recent history entry as errored if we can
                # see one for the same run.
                try:
                    if history:
                        latest = history[-1]
                        if latest.get("status") in ("capturing", "extracting", "model_lab", "batch_model_lab", "running"):
                            latest["status"] = "error"
                            latest["error"] = f"Service stopped while pipeline was '{saved_status}'"
                except Exception as exc:
                    logger.debug("history backfill while reconciling stale state failed: %s", exc)
            elif saved_status in ("idle", "complete", "error", "cancelled"):
                state["status"] = saved_status

            await self.set_state(state)

            # Deduplicate history IDs — older data may contain duplicates from
            # Redis counter resets. Re-assign sequential IDs where needed.
            seen_ids: set = set()
            next_repair_id = max((e.get("id", 0) for e in history), default=0) + 1
            for entry in history:
                eid = entry.get("id")
                if eid is None or eid in seen_ids:
                    entry["id"] = next_repair_id
                    next_repair_id += 1
                seen_ids.add(entry["id"])

            self._mem_history = list(history)
            if self._redis:
                try:
                    await self._redis.set(
                        self._key("history"),
                        json.dumps(history, default=str),
                    )
                    # Sync Redis counter to highest known ID
                    max_id = max((e.get("id", 0) for e in history), default=0)
                    await self._redis.set(self._key("run_id_counter"), str(max_id))
                except Exception as exc:
                    logger.debug("redis sync of repaired history failed: %s", exc)

            logger.info(
                "Loaded pipeline state from disk: status=%s, history=%d runs",
                state["status"], len(history),
            )
        except Exception as e:
            logger.warning("Could not load pipeline state from disk: %s", e)


# Module-level singleton

_instance: Optional[PipelineStateManager] = None


def get_pipeline_state_manager() -> PipelineStateManager:
    """Get the singleton PipelineStateManager instance.

    Creates a no-Redis fallback instance if none has been initialized.
    """
    global _instance
    if _instance is None:
        _instance = PipelineStateManager()
    return _instance


def initialize_pipeline_state_manager(redis_client=None) -> PipelineStateManager:
    """Initialize the singleton PipelineStateManager with an optional Redis client.

    Called from main.py during startup.
    """
    global _instance
    _instance = PipelineStateManager(redis_client=redis_client)
    return _instance
