"""Cancellation poller — race long renders against the Redis cancel key.

The orchestrator (``SessionManager.check_cancellation``) already polls the
cancellation signal per URL boundary. The functions here cover the gap
*inside* a single URL render: a 90s FlareSolverr challenge solve, a
multi-step Playwright expansion, or any other operation that holds the
event loop in a single await long enough that .NET's cancel request
goes unobserved.

Callers should:

- Use ``raise_if_cancelled(run_id)`` between long stages.
- Use ``watchdog(run_id, coro_factory)`` to wrap a single long awaitable
  so it gets cancelled mid-flight if the operator pulls the cord.

Both helpers raise ``RunCancelledError`` (an alias of the canonical
``engines.session_manager.ScrapingCancelledException``) so existing
``except ScrapingCancelledException`` blocks in the orchestrator catch
the exception unchanged.
"""

from __future__ import annotations

import asyncio
import logging
from typing import Any, Awaitable, Callable, Optional

from cancellation.exceptions import ScrapingCancelledException
from integrations.cancellation_signal import get_cancellation_signal

logger = logging.getLogger(__name__)

# Public alias — spec name. Catching either name catches the same class.
RunCancelledError = ScrapingCancelledException

# Default poll cadence: 3s lands inside the spec's 2-5s window and keeps
# Redis hit rate modest (one EXISTS per 3s per active long render).
DEFAULT_POLL_INTERVAL_S = 3.0


async def raise_if_cancelled(run_id: Optional[int]) -> None:
    """Raise ``RunCancelledError`` if cancellation is requested for ``run_id``.

    A no-op when ``run_id`` is None or zero, when the cancellation signal
    is not initialized (test mode, early startup), or when Redis reports
    the key as absent.
    """
    if not run_id:
        return
    signal = get_cancellation_signal()
    if signal is None:
        return
    if await signal.is_cancel_requested(int(run_id)):
        logger.warning(
            "Cancellation detected mid-render for run_id=%s; raising RunCancelledError",
            run_id,
        )
        raise RunCancelledError(
            f"Run {run_id} cancelled mid-render",
            run_id=int(run_id),
            reason="cancellation_requested",
        )


async def watchdog(
    run_id: Optional[int],
    coro_factory: Callable[[], Awaitable[Any]],
    *,
    poll_interval: float = DEFAULT_POLL_INTERVAL_S,
    label: str = "render",
) -> Any:
    """Race ``coro_factory()`` against a periodic cancellation poll.

    ``coro_factory`` is called once and the resulting coroutine is
    scheduled as a task. While that task runs, this function polls the
    cancellation signal every ``poll_interval`` seconds. If the signal
    fires, the task is cancelled and ``RunCancelledError`` is raised.
    Otherwise the task's result is returned.

    Why a factory instead of a coroutine: lets the call site read like
    ``await watchdog(run_id, lambda: client.request_get(...))`` without
    risking double-await on retry paths.
    """
    if not run_id:
        return await coro_factory()

    signal = get_cancellation_signal()
    if signal is None:
        return await coro_factory()

    work_task = asyncio.create_task(coro_factory(), name=f"watchdog.{label}.{run_id}")

    try:
        while True:
            done, _ = await asyncio.wait({work_task}, timeout=poll_interval)
            if work_task in done:
                # Task finished — surface its result/exception unchanged.
                return work_task.result()

            # Timeout fired — poll the cancel key.
            try:
                cancelled = await signal.is_cancel_requested(int(run_id))
            except Exception:
                # Failure-tolerant per CancellationSignal contract.
                continue

            if cancelled:
                logger.warning(
                    "Cancellation detected during %s for run_id=%s; cancelling task",
                    label, run_id,
                )
                work_task.cancel()
                try:
                    await work_task
                except (asyncio.CancelledError, Exception):
                    pass
                raise RunCancelledError(
                    f"Run {run_id} cancelled during {label}",
                    run_id=int(run_id),
                    reason="cancellation_requested",
                )
    except RunCancelledError:
        raise
    except BaseException:
        # Propagate any other failure from the work task; ensure the
        # task is awaited so we don't leak a dangling future.
        if not work_task.done():
            work_task.cancel()
            try:
                await work_task
            except BaseException:
                # Intentional: the cancelled task's exception is irrelevant
                # here — we are about to `raise` the original failure from
                # the outer handler. Best-effort cleanup so we don't leak.
                pass
        raise
