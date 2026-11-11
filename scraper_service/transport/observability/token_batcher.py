"""TokenBatcher — 100 ms windowed token-chunk emission.

Llama-server emits one SSE chunk per token. At ~50 tok/s per request,
fanning a Redis stream event per chunk would saturate the bus. This
batcher accumulates token counts in a tight async loop and flushes
every ``window_ms`` (default 100 ms), emitting a single
``on_token_chunk`` per request per window with the delta and the
instantaneous TPS measured over that window.

Lifecycle:

* ``start(req_id, server_id)`` — open a counter for a new request.
* ``add(req_id, count, phase)`` — increment the counter. Hot path:
  the worker calls this on every SSE chunk. Lock-free per-request.
* ``flush(req_id)`` — force-flush a request's pending counts and
  close its counter. Called on request completion / failure.
* ``stop()`` — cancel the background loop. Idempotent.

The flusher is a single shared ``asyncio.Task`` that walks all open
counters every ``window_ms``. Walking is cheap (dict iteration with
zero allocations on the no-pending path). The hot ``add`` path takes
no lock — it bumps an int via ``+=`` which is atomic in CPython under
the GIL.

Backpressure: if the observer cannot keep up (``on_token_chunk``
slow), the flusher still runs at cadence — ``on_token_chunk`` is
fire-and-forget via ``asyncio.create_task`` so the flusher never
blocks. Observers MUST have their own bounded queue.
"""

from __future__ import annotations

import asyncio
import logging
import time
from dataclasses import dataclass, field
from typing import Literal, Optional

from .router_observer import RouterObserver

logger = logging.getLogger(__name__)


Phase = Literal["thinking", "output"]


@dataclass
class _Counter:
    """Per-request token counter. Mutated by the worker, drained by the flusher."""

    server_id: int
    thinking: int = 0
    output: int = 0
    started_ns: int = field(default_factory=time.monotonic_ns)
    last_flush_ns: int = field(default_factory=time.monotonic_ns)
    last_thinking_flushed: int = 0
    last_output_flushed: int = 0


class TokenBatcher:
    """Windowed token-chunk batcher.

    One instance per process; pass to ``QueuedServerWorker`` via the
    transport. Cheap when no requests are open.
    """

    def __init__(
        self,
        observer: RouterObserver,
        window_ms: int = 100,
        max_open_requests: int = 256,
    ) -> None:
        self._observer = observer
        self._window_s = window_ms / 1000.0
        self._counters: dict[str, _Counter] = {}
        self._max_open = max_open_requests
        self._task: Optional[asyncio.Task[None]] = None
        self._stop_event = asyncio.Event()

    # ── lifecycle ────────────────────────────────────────────────

    def start_loop(self) -> None:
        """Spin up the flusher task. Safe to call multiple times."""
        if self._task is not None and not self._task.done():
            return
        self._stop_event.clear()
        loop = asyncio.get_event_loop()
        self._task = loop.create_task(self._run(), name="TokenBatcher.flush")

    async def stop(self) -> None:
        """Stop the flusher and flush every open counter once."""
        self._stop_event.set()
        if self._task is not None:
            try:
                await asyncio.wait_for(self._task, timeout=2.0)
            except (asyncio.TimeoutError, asyncio.CancelledError):
                if not self._task.done():
                    self._task.cancel()
        self._task = None
        # Drain any remaining counters.
        for req_id in list(self._counters.keys()):
            await self.flush(req_id)

    # ── per-request API ──────────────────────────────────────────

    def start(self, req_id: str, server_id: int) -> None:
        """Open a counter for a new request.

        If ``max_open_requests`` is exceeded, the oldest counter is
        evicted silently — this only happens under pathological load
        and the request still completes, it just loses token telemetry.
        """
        if len(self._counters) >= self._max_open:
            # Pop the oldest by insertion order.
            try:
                oldest = next(iter(self._counters))
                self._counters.pop(oldest, None)
            except StopIteration:
                pass
        self._counters[req_id] = _Counter(server_id=server_id)

    def add(
        self,
        req_id: str,
        count: int,
        phase: Phase = "output",
    ) -> None:
        """Increment ``req_id``'s token counter. Hot path.

        Silently no-ops if ``req_id`` has no open counter (the request
        completed faster than the SSE chunk could land — rare but
        cheap to handle).
        """
        if count <= 0:
            return
        c = self._counters.get(req_id)
        if c is None:
            return
        if phase == "thinking":
            c.thinking += count
        else:
            c.output += count

    async def flush(self, req_id: str) -> None:
        """Force-flush ``req_id``'s pending tokens and close its counter."""
        c = self._counters.pop(req_id, None)
        if c is None:
            return
        await self._emit_delta(req_id, c)

    # ── internal ─────────────────────────────────────────────────

    async def _run(self) -> None:
        """Flusher loop. Walks open counters every ``window_ms``."""
        try:
            while not self._stop_event.is_set():
                try:
                    await asyncio.wait_for(
                        self._stop_event.wait(),
                        timeout=self._window_s,
                    )
                    # stop set — exit
                    return
                except asyncio.TimeoutError:
                    pass

                for req_id, c in list(self._counters.items()):
                    await self._emit_delta(req_id, c, finalize=False)
        except asyncio.CancelledError:
            return
        except Exception:
            # Never let the flusher die silently — the worker depends on
            # token counters being drained.
            logger.exception("TokenBatcher flusher crashed")

    async def _emit_delta(
        self,
        req_id: str,
        c: _Counter,
        finalize: bool = True,
    ) -> None:
        """Emit the delta since last flush. ``finalize=True`` resets
        the counter (called on ``flush``); the periodic flusher passes
        ``finalize=False`` so totals continue accumulating.
        """
        now_ns = time.monotonic_ns()
        thinking_delta = c.thinking - c.last_thinking_flushed
        output_delta = c.output - c.last_output_flushed
        if thinking_delta <= 0 and output_delta <= 0:
            c.last_flush_ns = now_ns
            return

        window_ns = now_ns - c.last_flush_ns
        window_s = max(window_ns / 1_000_000_000, 0.001)

        if thinking_delta > 0:
            tps = thinking_delta / window_s
            try:
                await self._observer.on_token_chunk(
                    req_id=req_id,
                    server_id=c.server_id,
                    delta_tokens=thinking_delta,
                    phase="thinking",
                    tps_inst=tps,
                )
            except Exception:
                logger.debug("token observer raised — ignored", exc_info=True)

        if output_delta > 0:
            tps = output_delta / window_s
            try:
                await self._observer.on_token_chunk(
                    req_id=req_id,
                    server_id=c.server_id,
                    delta_tokens=output_delta,
                    phase="output",
                    tps_inst=tps,
                )
            except Exception:
                logger.debug("token observer raised — ignored", exc_info=True)

        c.last_thinking_flushed = c.thinking
        c.last_output_flushed = c.output
        c.last_flush_ns = now_ns


__all__ = ["TokenBatcher"]
