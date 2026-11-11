"""Managed-LLM cold-start retry + idle-touch helpers for the router.

These split out of ``LlmRouter`` (now in ``core.py``) but remain
methods on the router instance — they reach into ``self`` for worker
state and config. Defined as module-level functions taking the router
instance so the dispatch loop can call them without a circular import.
"""

from __future__ import annotations

import asyncio
import logging
from typing import Any, Optional

from transport.queued_server_worker import QueuedServerWorker
from transport.router_request import RouterRequest

logger = logging.getLogger(__name__)

# Hold strong refs to fire-and-forget managed-LLM keepalive tasks so the
# event loop's weak-ref doesn't GC them mid-call.
_COLD_START_BG_TASKS: set[asyncio.Task] = set()

# Per-instance single-flight for ensure-running. Under concurrent load, N
# requests hitting one stopped managed instance would each POST ensure-running
# (duplicate spawn attempts, wasted 120s waits, log spam). The leader issues a
# single call; followers await its result.
_ENSURE_INFLIGHT: dict[int, asyncio.Future] = {}
_ENSURE_LOCK = asyncio.Lock()


async def _ensure_running_singleflight(client: Any, instance_id: int) -> bool:
    """Coalesce concurrent ensure-running calls for ``instance_id`` onto one
    backend round-trip. The leader calls the backend; followers await its
    result (or exception)."""
    async with _ENSURE_LOCK:
        fut = _ENSURE_INFLIGHT.get(instance_id)
        leader = fut is None
        if leader:
            fut = asyncio.get_running_loop().create_future()
            _ENSURE_INFLIGHT[instance_id] = fut
    if not leader:
        return await fut  # type: ignore[arg-type]

    try:
        result = await client.ensure_managed_instance_running(instance_id)
    except BaseException as exc:
        async with _ENSURE_LOCK:
            _ENSURE_INFLIGHT.pop(instance_id, None)
        if not fut.done():
            fut.set_exception(exc)
        raise
    async with _ENSURE_LOCK:
        _ENSURE_INFLIGHT.pop(instance_id, None)
    if not fut.done():
        fut.set_result(result)
    return result


async def maybe_cold_start_retry(
    router: Any,
    worker: QueuedServerWorker,
    req: RouterRequest,
    prior_error: str,
) -> Optional[Any]:
    """If ``worker`` is a managed instance, ask the .NET backend to
    bring it back up and re-enqueue ``req`` once on the same worker.

    Returns the retried response, or ``None`` when:
      * the worker is not a managed instance (no respawn possible),
      * the backend's ensure-running endpoint reported failure,
      * re-enqueue itself failed.

    The caller treats ``None`` as "fall over to the next worker" —
    it does NOT block other workers in the failover order.

    Cold-start scenarios this catches:
      1. Idle reaper stopped the container (most common in dev/prod).
      2. Container crashed and reconciler hasn't auto-recovered yet.
      3. Manual ``docker stop`` from an operator script.
    """
    cfg = worker.server_config
    instance_id = cfg.get("managed_instance_id") or cfg.get("managedInstanceId")
    if not instance_id:
        return None
    try:
        instance_id_int = int(instance_id)
    except (TypeError, ValueError):
        return None
    if instance_id_int <= 0:
        return None

    # Lazy import — same shape as the touch helper, avoids a circular
    # import surface at router import time.
    try:
        from integrations.aspnet_http_client import (
            get_aspnet_http_client,
        )

        client = get_aspnet_http_client()
    except Exception:
        return None
    if client is None:
        return None

    logger.warning(
        "router cold-start: worker %d (managed instance %d) returned "
        "transient error %r — calling ensure-running",
        worker.server_id,
        instance_id_int,
        prior_error,
    )

    try:
        ensured = await _ensure_running_singleflight(client, instance_id_int)
    except Exception as exc:
        logger.warning(
            "router cold-start: ensure-running raised for instance %d (%s) — "
            "falling over to next worker",
            instance_id_int, exc,
        )
        return None
    if not ensured:
        logger.warning(
            "router cold-start: ensure-running failed for instance %d — "
            "falling over to next worker",
            instance_id_int,
        )
        return None

    # Re-enqueue once on the same worker. The orchestrator's
    # StartAsync awaits readiness before returning, so the worker
    # should now accept inference traffic.
    try:
        retry_fut = await worker.enqueue(req)
    except Exception as exc:
        logger.warning(
            "router cold-start: re-enqueue on worker %d failed after respawn: %s",
            worker.server_id,
            exc,
        )
        return None

    try:
        remaining = req.remaining_seconds()
        timeout = remaining if remaining != float("inf") else None
        return await asyncio.wait_for(retry_fut, timeout=timeout)
    except asyncio.TimeoutError:
        logger.warning(
            "router cold-start: retry timed out on worker %d after respawn",
            worker.server_id,
        )
        return None
    except Exception as exc:
        logger.warning(
            "router cold-start: retry on worker %d raised %s after respawn: %s",
            worker.server_id,
            type(exc).__name__,
            exc,
        )
        return None


def fire_and_forget_touch(server_config: dict[str, Any]) -> None:
    """Schedule an async POST to /api/managed-llm/instances/{id}/touch
    on the .NET backend if ``server_config`` describes a managed
    instance. No-op for BYO servers (Ollama, cloud providers, etc.).

    Called from the success branch of ``dispatch``. We deliberately
    don't await — the call is observability for the idle reaper, not
    critical-path. Cache stamping failure does NOT degrade routing.
    """
    instance_id = server_config.get("managed_instance_id") or server_config.get(
        "managedInstanceId"
    )
    if not instance_id:
        return
    try:
        instance_id_int = int(instance_id)
    except (TypeError, ValueError):
        return
    if instance_id_int <= 0:
        return

    async def _touch() -> None:
        try:
            # Lazy import — keeps router import-time decoupled from
            # aspnet client construction (which reads config and
            # may itself import router-adjacent code).
            from integrations.aspnet_http_client import (
                get_aspnet_http_client,
            )

            client = get_aspnet_http_client()
            if client is None:
                return
            await client.touch_managed_instance(instance_id_int)
        except Exception:
            # Already swallowed in the client; double-belt here so a
            # background-task failure can never crash the loop.
            pass

    try:
        # Park on a module-level set so the loop's weak-ref can't GC
        # the touch mid-flight. Not load-bearing (managed-LLM keepalive
        # is best-effort), but consistent with the strong-ref policy
        # adopted across other fire-and-forget sites.
        _t = asyncio.create_task(
            _touch(), name=f"managed-llm-touch-{instance_id_int}"
        )
        _COLD_START_BG_TASKS.add(_t)
        _t.add_done_callback(_COLD_START_BG_TASKS.discard)
    except RuntimeError:
        # No running event loop (unit-test harness, etc.) — drop.
        pass
