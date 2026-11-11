"""``QueuedServerWorker`` — the per-server drain worker.

Owns the priority queue, the local + distributed semaphores, and the
heartbeat task. The state classes live in ``state``; this module is
purely the drain/run/acquire lifecycle.
"""

from __future__ import annotations

import asyncio
import itertools
import logging
import time
from typing import Any, Optional, TYPE_CHECKING

from transport.capability import LlmCapability
from transport.observability import get_llm_cancellation_signal, get_observer
from transport.router_request import RouterRequest

from .state import (
    NO_DEADLINE_CEILING_SECONDS,
    CircuitBreakerState,
    DeadlineExceeded,
    DistributedSlotUnavailable,
    ServerConnectionStats,
    _Enqueued,
)

if TYPE_CHECKING:
    from transport.local_transport import LocalLlmTransport
    from transport.server_health_monitor import LlmServerHealthMonitor

logger = logging.getLogger(__name__)


def _coerce_max_concurrent(cfg: dict[str, Any], *, server_id: int, name: str) -> int:
    """Resolve a server config's ``max_concurrent_requests`` to a positive int.

    The single source of truth shared by the worker ctor and the router's
    live-resize path (``transport/router/core.py``) so the two agree exactly.
    The ingestion boundary (``aspnet_client`` ``llm_routing``) already floors +
    logs contract violations; this is the defensive consumer-side clamp.
    """
    raw = cfg.get("max_concurrent_requests")
    try:
        val = int(raw)
    except (TypeError, ValueError):
        val = 0
    if val < 1:
        logger.warning(
            "[worker] server_id=%d name=%r resolved non-positive "
            "max_concurrent_requests=%r — clamping to 1",
            server_id, name, raw,
        )
        return 1
    return val


# ── QueuedServerWorker ───────────────────────────────────────────────


class QueuedServerWorker:
    """One drain worker per ``LlmServer`` row.

    Public attributes consumed by the router / observability:

    * ``server_config: dict[str, Any]`` — raw server dict, guaranteed
    to carry the keys documented in ``plans/wild-hugging-gray.md §0``
    Q3. Consumed by ``BudgetBuilder`` implementations without going
    through the router.
    * ``server_id``, ``name``, ``url``, ``server_type`` — shortcuts for
    logging and routing.
    * ``stats`` — live ``ServerConnectionStats``.
    * ``circuit`` — ``CircuitBreakerState``.
    """

    def __init__(
        self,
        server_config: dict[str, Any],
        transport: "LocalLlmTransport",
        health_monitor: Optional["LlmServerHealthMonitor"] = None,
        *,
        distributed_semaphore: Optional[Any] = None,
    ) -> None:
        if not isinstance(server_config, dict):
            raise TypeError(f"server_config must be dict, got {type(server_config).__name__}")

        self.server_config: dict[str, Any] = server_config
        self.server_id: int = int(server_config.get("id") or 0)
        self.name: str = str(server_config.get("name") or f"server-{self.server_id}")
        self.url: str = str(server_config.get("url") or "").rstrip("/")
        self.server_type: str = str(server_config.get("server_type") or "OpenAICompatible")
        self.priority: int = int(server_config.get("priority") or 10)
        self.weight: int = int(server_config.get("weight") or 100)
        # Bearer token for Authorization on every /v1/* call. Empty string
        # when the server doesn't require auth (BYO on trusted LAN).
        # Managed llama-server instances always have a key.
        self.api_key: str = str(server_config.get("api_key") or "")

        self.max_concurrent: int = _coerce_max_concurrent(
            server_config, server_id=self.server_id, name=self.name,
        )

        self._transport = transport
        self._health_monitor = health_monitor
        self._distributed_sem = distributed_semaphore

        self._sem = asyncio.Semaphore(self.max_concurrent)
        self._queue: asyncio.PriorityQueue[_Enqueued] = asyncio.PriorityQueue()
        self._seq = itertools.count()
        self._stopped = asyncio.Event()
        self._drain_task: Optional[asyncio.Task] = None

        # Live-resize state (see ``resize``). ``_sem_capacity`` tracks the
        # local semaphore's current ceiling so grow/shrink reconcile correctly
        # even when a slow shrink (waiting on in-flight requests) overlaps a
        # later resize. All three are mutated only under ``_resize_lock``.
        self._resize_lock = asyncio.Lock()
        self._sem_capacity: int = self.max_concurrent
        self._reconciler: Optional[asyncio.Task] = None

        # Resource group: a set of servers that share a physical resource (CPU
        # cores / host RAM) and must NOT all be busy at once. A grouped request
        # holds a shared cross-server group slot — acquired OUTERMOST, before the
        # per-server slot — so the group's combined in-flight count is capped
        # below the sum of the members' per-server caps. ``_group_local_sem`` is
        # the shared in-process semaphore the router injects when there's no
        # distributed (Redis) semaphore; with Redis, group slots are coordinated
        # cross-process via ``llm_group:{name}:{slot}``.
        self.resource_group: Optional[str] = (server_config.get("resource_group") or None) or None
        self.resource_group_max: int = max(1, int(server_config.get("resource_group_max_concurrent") or 1))
        self._group_local_sem: Optional[asyncio.Semaphore] = None

        # Slot ownership is per-request, tracked on the local variable in
        # `_run_one` — never on the worker instance. Multiple in-flight
        # `_run_one` tasks ran concurrently on the same `_held_distributed_slot`
        # instance field, overwriting each other's slot index. When the first
        # request's finally released what it thought was slot 0 it was really
        # slot 1 (set by the second request), so slot 0 stayed held in Redis
        # forever. The fix is structural: remove the instance-level state.

        self.stats = ServerConnectionStats(server_id=self.server_id)
        self.circuit = CircuitBreakerState()

        # Overflow threshold — how many queued+active we'll tolerate before
        # the router's strategy layer skips us in favor of a less-busy
        # worker. 2× max_concurrent is the default.
        self.soft_overflow: int = max(2, self.max_concurrent * 2)

        # Capability mask derived from server_config["model_configs"] if
        # present; otherwise we assume text-generation only. Populated in
        # ``reload_capabilities`` and cached.
        self._capabilities: LlmCapability = LlmCapability.TEXT_GENERATION
        self.reload_capabilities()

    # ── lifecycle ────────────────────────────────────────────────

    def start(self) -> None:
        """Start the background drain task. Call once after construction."""
        if self._drain_task is not None and not self._drain_task.done():
            return
        self._stopped.clear()
        self._drain_task = asyncio.create_task(
            self._drain(), name=f"queued-worker-drain-{self.server_id}"
        )

    async def stop(self) -> None:
        """Stop the drain task and drain any queued waiters with DeadlineExceeded."""
        self._stopped.set()
        if self._drain_task is not None:
            self._drain_task.cancel()
            try:
                await self._drain_task
            except (asyncio.CancelledError, Exception):
                pass
            self._drain_task = None
        # Heartbeat tasks live inside each _run_one invocation now — they
        # are cancelled by the run-task's finally block. Nothing worker-level
        # to clean up for them.
        # Fail any remaining queued waiters.
        while not self._queue.empty():
            try:
                item = self._queue.get_nowait()
            except asyncio.QueueEmpty:
                break
            if not item.future.done():
                item.future.set_exception(DeadlineExceeded())
        if self._reconciler is not None:
            self._reconciler.cancel()
            self._reconciler = None

    async def resize(self, new_max: int) -> None:
        """Change the concurrency cap in place — no rebuild, no orphaned work.

        The old path (``stop()`` + construct a new worker) orphaned in-flight
        requests and queued waiters and reset circuit/stats. Here the running
        drain task, queue, circuit, and stats all survive; only the local
        semaphore's permit count moves.

        The *distributed* semaphore needs no separate resize: it is handed
        ``self.max_concurrent`` at each acquire (``_acquire_slot_for_request``),
        so new acquisitions follow the new cap immediately and any distributed
        slot held above the new cap is freed when its request finishes.

        Growing hands the local semaphore extra permits at once. Shrinking
        cannot forcibly reclaim a permit a running request holds, so a
        background reconciler acquires-and-holds the surplus permits one at a
        time — effective capacity drops gracefully as in-flight requests
        complete, never by cancelling them. ``_sem_capacity`` is reconciled
        toward ``max_concurrent`` so overlapping grow/shrink calls stay correct.
        """
        new_max = max(1, int(new_max))
        async with self._resize_lock:
            old = self.max_concurrent
            if new_max == old:
                return
            self.max_concurrent = new_max
            self.soft_overflow = max(2, new_max * 2)
            if new_max > self._sem_capacity:
                for _ in range(new_max - self._sem_capacity):
                    self._sem.release()
                self._sem_capacity = new_max
            elif new_max < self._sem_capacity:
                self._ensure_reconciler()
            logger.info(
                "[worker] server_id=%d resized max_concurrent %d→%d "
                "(soft_overflow=%d, sem_capacity=%d)",
                self.server_id, old, new_max, self.soft_overflow, self._sem_capacity,
            )

    def _ensure_reconciler(self) -> None:
        if self._reconciler is None or self._reconciler.done():
            self._reconciler = asyncio.create_task(
                self._reconcile_permits(),
                name=f"queued-worker-resize-{self.server_id}",
            )

    async def _reconcile_permits(self) -> None:
        """Drive ``_sem_capacity`` down to ``max_concurrent`` by holding permits."""
        while True:
            async with self._resize_lock:
                if self._sem_capacity - self.max_concurrent <= 0:
                    return
            # Acquire outside the lock — may block until an in-flight request
            # releases. The permit is then held (never released) to shrink.
            await self._sem.acquire()
            async with self._resize_lock:
                if self._sem_capacity - self.max_concurrent > 0:
                    self._sem_capacity -= 1
                else:
                    # A concurrent grow caught up — give the permit back.
                    self._sem.release()

    def reload_capabilities(self) -> None:
        """Rebuild the capability bitmask from ``server_config``.

        Reads ``server_config["model_configs"]`` if present. Each entry
        is expected to carry ``model_type`` (either the IntFlag value or
        a string/list) and ``is_enabled``. If no model_configs are
        present, defaults to ``TEXT_GENERATION`` — matching the shipping
        default for a newly-seeded ``LlmServer`` row.
        """
        configs = self.server_config.get("model_configs") or []
        if not configs:
            self._capabilities = LlmCapability.TEXT_GENERATION
            return
        mask = LlmCapability.NONE
        for entry in configs:
            if not isinstance(entry, dict):
                continue
            if not entry.get("is_enabled", True):
                continue
            mt = entry.get("model_type")
            if mt is None:
                continue
            if isinstance(mt, int):
                try:
                    mask |= LlmCapability(mt & 0xF)
                except ValueError:
                    pass
                continue
            if isinstance(mt, str):
                mask |= LlmCapability.from_string(mt)
                continue
            if isinstance(mt, (list, tuple)):
                for item in mt:
                    if isinstance(item, str):
                        mask |= LlmCapability.from_string(item)
        self._capabilities = mask or LlmCapability.TEXT_GENERATION

    # ── router-facing API ────────────────────────────────────────

    def supports(self, capability: LlmCapability) -> bool:
        """Does this worker's configured model mask include ``capability``?"""
        if capability == LlmCapability.NONE:
            return True
        return (self._capabilities & capability) == capability

    def is_admitting(self) -> bool:
        """Circuit-breaker admission gate."""
        return self.circuit.is_admitting()

    def queue_depth(self) -> int:
        return self._queue.qsize()

    def active_count(self) -> int:
        return self.stats.active_connections

    def is_overflowing(self) -> bool:
        """Advisory backpressure hint for the load-balancer strategy.

        Reads queue depth and active count once each into locals (no recompute).
        A request may complete between the two reads, so the value is a soft
        signal — the strategy uses it to *prefer* a less-busy worker, never as a
        hard gate, so a one-request skew is harmless and a lock isn't warranted.
        """
        depth = self.queue_depth()
        active = self.active_count()
        return (depth + active) >= self.soft_overflow

    async def enqueue(self, req: RouterRequest) -> asyncio.Future:
        """Add a request to this worker's priority queue.

        Returns a future that resolves to a ``TransportResponse`` (or
        raises an exception) when the worker picks it up and runs it.
        """
        if self._drain_task is None or self._drain_task.done():
            self.start()
        if req.is_expired():
            fut: asyncio.Future = asyncio.get_running_loop().create_future()
            fut.set_exception(DeadlineExceeded())
            return fut
        fut = asyncio.get_running_loop().create_future()
        item = _Enqueued(
            priority=int(req.priority),
            seq=next(self._seq),
            enqueued_at_ns=time.monotonic_ns(),
            request=req,
            future=fut,
        )
        await self._queue.put(item)
        logger.info(
            "[router] enqueued on server_id=%d op=%s priority=%s "
            "(queue_depth=%d, active=%d, deadline_remaining=%.1fs)",
            self.server_id,
            req.op_name,
            req.priority.name if hasattr(req.priority, "name") else req.priority,
            self._queue.qsize(),
            self.stats.active_connections,
            req.remaining_seconds(),
        )
        return fut

    # ── drain loop ───────────────────────────────────────────────

    async def _drain(self) -> None:
        """Main drain loop — pop the queue, spawn a runner per item.

        Slot acquisition happens INSIDE ``_run_one`` (both the local
        asyncio semaphore and the cross-process distributed slot). The
        drain loop itself never holds a slot — it only hands items off
        to per-request runners. This is the fix for the duplicate-token
        leak we used to hit when acquire/release straddled the drain
        loop and a concurrent task: by keeping the slot index as a
        local in ``_run_one`` there's no shared state to clobber.
        """
        while not self._stopped.is_set():
            try:
                item = await self._queue.get()
            except asyncio.CancelledError:
                return

            if item.request.is_expired():
                if not item.future.done():
                    item.future.set_exception(DeadlineExceeded())
                continue

            # Spawn a per-request runner. ``_run_one`` owns slot lifecycle
            # end-to-end: acquire at the top, release in finally, no
            # instance-level state.
            asyncio.create_task(
                self._run_one(item),
                name=f"queued-worker-run-{self.server_id}",
            )

    async def _run_one(self, item: _Enqueued) -> None:
        """Execute one request on this worker and release the slot.

        Slot lifecycle is strictly LOCAL to this invocation: ``slot_idx``
        and ``heartbeat`` are parameters / locals, never instance fields.
        That's what prevents the previous bug where concurrent runs
        overwrote ``self._held_distributed_slot``.
        """
        started_ns = time.monotonic_ns()
        slot_idx: Optional[int] = None
        heartbeat: Optional[asyncio.Task] = None
        local_acquired = False
        group_hold: tuple[Optional[int], Optional[asyncio.Task], bool] = (None, None, False)

        try:
            # Acquire the slot INSIDE this task so its release (in the
            # matching finally) is guaranteed paired. If the acquire
            # itself raises, we fall through to the finally which sees
            # slot_idx=None / local_acquired=False and skips release
            # cleanly — no leak.
            remaining_s = item.request.remaining_seconds()
            # Resource-group gate first (outermost): serializes/caps across the
            # set of servers that share a physical resource.
            group_hold = await self._acquire_group_for_request(remaining_s)
            slot_idx, heartbeat = await self._acquire_slot_for_request(remaining_s)
            local_acquired = True

            if item.request.is_expired():
                if not item.future.done():
                    item.future.set_exception(DeadlineExceeded())
                return

            self.stats.active_connections += 1
            self.stats.total_requests += 1

            prepared = self._prepare_request(item.request)

            # Slot-starvation safety rail: cancel any request that holds
            # its slot past the deadline derived from its configured per-op
            # timeout. ``remaining_seconds()`` returns ``inf`` when no
            # deadline was set, in which case the absolute ceiling
            # (NO_DEADLINE_CEILING_SECONDS) is the final rail.
            remaining = item.request.remaining_seconds()
            max_hold = remaining if remaining != float("inf") else NO_DEADLINE_CEILING_SECONDS

            # Activity: this is the moment we hand the request over to the
            # underlying HTTP path. Emit ``request_started`` so the admin
            # UI can flip the request packet from queued → active.
            observer = get_observer()
            try:
                await observer.on_request_started(prepared, self)
            except Exception:
                logger.debug("observer.on_request_started raised — ignored", exc_info=True)

            # Thread correlation_id + active server_id into the payload's
            # metadata so downstream tool loops + SSE relays can emit
            # per-token / per-tool events tied back to the originating
            # request. Best-effort — never block the request on telemetry.
            try:
                payload_md = getattr(prepared.payload, "metadata", None)
                if payload_md is None or not isinstance(payload_md, dict):
                    try:
                        prepared.payload.metadata = {}
                        payload_md = prepared.payload.metadata
                    except Exception:
                        payload_md = None
                if isinstance(payload_md, dict):
                    if prepared.correlation_id:
                        payload_md["correlation_id"] = prepared.correlation_id
                    payload_md["_active_server_id"] = self.server_id
            except Exception:
                logger.debug("payload metadata stamping failed", exc_info=True)

            # Activity: honour mid-stream cancel before kicking off the HTTP
            # dispatch. The .NET ``LlmActivityController.Cancel`` endpoint
            # sets ``llm:cancel:{request_id}`` (5min TTL); we read it here
            # so an operator clicking "cancel" in the activity dashboard
            # stops the request before it ever touches llama-server. Mid-stream
            # cancellation during a long generation still needs the SSE
            # relay rewrite (deferred) but pre-dispatch cancel is the most
            # common case — and works today.
            cancel_signal = get_llm_cancellation_signal()
            req_id = getattr(prepared, "correlation_id", None)
            if cancel_signal is not None and await cancel_signal.is_cancel_requested(req_id):
                try:
                    await observer.on_request_cancelled(
                        req_id=str(req_id) if req_id else "",
                        server_id=self.server_id,
                        reason="operator_cancel",
                        at_phase="pre_dispatch",
                    )
                except Exception:
                    logger.debug(
                        "observer.on_request_cancelled raised — ignored",
                        exc_info=True,
                    )
                # Best-effort cleanup of the flag so a redelivered request
                # with the same id doesn't auto-cancel.
                try:
                    if req_id:
                        await cancel_signal.clear(str(req_id))
                except Exception:
                    pass
                if not item.future.done():
                    item.future.set_exception(
                        asyncio.CancelledError(f"operator cancelled request {req_id}")
                    )
                return

            execute_coro = self._transport._execute_on_server(self, prepared)  # type: ignore[attr-defined]
            try:
                response = await asyncio.wait_for(execute_coro, timeout=max_hold)
            except asyncio.TimeoutError:
                logger.warning(
                    "[router] worker %s (%s) op=%s exceeded deadline cap %.1fs — "
                    "cancelled to release slot",
                    self.server_id, self.name, item.request.op_name, max_hold,
                )
                self._record_failure()
                if not item.future.done():
                    item.future.set_exception(
                        asyncio.TimeoutError(
                            f"op={item.request.op_name} exceeded deadline {max_hold:.1f}s "
                            f"on server_id={self.server_id}"
                        )
                    )
                return  # Let the finally block release the slot.

            # Annotate the success response with worker identity. The
            # metadata dict travels back through the future's return value
            # so the caller's task can read it (contextvars set inside
            # this task don't propagate up — that's the router's job in
            # ``dispatch()``).
            server_url = getattr(self, "url", None) or ""
            try:
                meta = getattr(response, "metadata", None)
                if meta is None:
                    response.metadata = {
                        "server_id": self.server_id,
                        "server_name": self.name,
                        "server_url": server_url,
                    }
                else:
                    meta.setdefault("server_id", self.server_id)
                    meta.setdefault("server_name", self.name)
                    meta.setdefault("server_url", server_url)
            except Exception as obs_exc:
                # Never let observability wiring break the request.
                logger.debug("response-metadata stamping failed: %s", obs_exc)

            if getattr(response, "error", None):
                self._record_failure()
            else:
                self._record_success(started_ns)

            if not item.future.done():
                item.future.set_result(response)
        except DistributedSlotUnavailable as exc:
            if not item.future.done():
                item.future.set_exception(exc)
        except asyncio.CancelledError:
            if not item.future.done():
                item.future.set_exception(DeadlineExceeded())
            raise
        except Exception as exc:
            self._record_failure()
            if not item.future.done():
                item.future.set_exception(exc)
        finally:
            if local_acquired:
                self.stats.active_connections = max(0, self.stats.active_connections - 1)
            await self._release_slot_for_request(slot_idx, heartbeat, local_acquired)
            # Release the group gate LAST (reverse of acquire order).
            await self._release_group_for_request(group_hold)

    def _prepare_request(self, req: RouterRequest) -> RouterRequest:
        """Per-worker request preparation hook (BudgetBuilder integration).

        When ``req.budget_builder`` is not None, invoke it with this
        worker and rebuild the request with the derived budget + prepared
        content. When None, return the request unchanged — the generic
        path for non-extraction callers.

        Raises:
        TokenBudgetError (propagated from the builder) when the
        content cannot fit in this worker's context window.
        Router's failover loop catches this and retries only on
        workers with strictly larger windows.
        """
        builder = req.budget_builder
        if builder is None:
            return req

        budget, messages = builder.build(self, req.raw_content_tokens)

        payload = req.payload
        from dataclasses import replace as _dc_replace

        # Copy-on-write the payload with the worker-specific budget and
        # the builder's freshly-assembled messages. Duck-typing via
        # ``replace`` so we don't depend on the ChatRequest / ToolRequest
        # type here (the router is payload-agnostic).
        new_payload = payload
        try:
            new_payload = _dc_replace(payload, budget=budget, messages=messages)
        except TypeError:
            # Payload doesn't have both ``budget`` and ``messages`` (e.g.
            # embed/vision paths that shouldn't invoke a builder anyway).
            # Fall back to budget-only update.
            try:
                new_payload = _dc_replace(payload, budget=budget)
            except TypeError:
                pass

        return req.with_payload(new_payload)

    # ── slot acquisition / release (per-request, no shared state) ────

    async def _acquire_slot_for_request(
        self, deadline_remaining_s: float,
    ) -> tuple[Optional[int], Optional[asyncio.Task]]:
        """Acquire one execution slot for a single request.

        Returns a tuple ``(slot_idx, heartbeat_task)`` — both ``None``
        when there is no distributed semaphore configured. The caller is
        REQUIRED to pass these back to ``_release_slot_for_request`` in a
        finally block. Do NOT store either on ``self``: the whole point
        of the refactor is that no slot state is shared across concurrent
        ``_run_one`` invocations.

        Acquisition order (matches prior behavior): distributed first
        (authoritative across processes), local semaphore second
        (in-process ordering / max_concurrent cap). Release must reverse.
        """
        slot_idx: Optional[int] = None
        heartbeat: Optional[asyncio.Task] = None

        if self._distributed_sem is not None:
            timeout_ms = max(int(deadline_remaining_s * 1000), 1000)
            logger.debug(
                "[router] server_id=%d acquiring distributed slot "
                "(max_concurrent=%d, timeout_ms=%d)",
                self.server_id, self.max_concurrent, timeout_ms,
            )
            slot_idx = await self._distributed_sem.acquire(  # type: ignore[attr-defined]
                server_id=self.server_id,
                max_concurrent=self.max_concurrent,
                timeout_ms=timeout_ms,
            )
            if slot_idx is None:
                raise DistributedSlotUnavailable(
                    f"distributed slot unavailable for server_id={self.server_id}"
                )
            logger.debug(
                "[router] server_id=%d acquired distributed slot idx=%d",
                self.server_id, slot_idx,
            )
            heartbeat = asyncio.create_task(
                self._heartbeat_for(slot_idx),
                name=f"queued-worker-heartbeat-{self.server_id}-{slot_idx}",
            )

        try:
            await self._sem.acquire()
        except BaseException:
            # Distributed already held at this point — release it before
            # propagating so we don't leak a Redis slot.
            if slot_idx is not None and self._distributed_sem is not None:
                try:
                    if heartbeat is not None:
                        heartbeat.cancel()
                    await self._distributed_sem.release(  # type: ignore[attr-defined]
                        server_id=self.server_id,
                        slot_index=slot_idx,
                    )
                except Exception as rel_exc:
                    logger.warning(
                        "[router] worker %s partial-rollback release of slot %d failed: %s",
                        self.server_id, slot_idx, rel_exc,
                    )
            raise

        return slot_idx, heartbeat

    async def _release_slot_for_request(
        self,
        slot_idx: Optional[int],
        heartbeat: Optional[asyncio.Task],
        local_acquired: bool,
    ) -> None:
        """Release the slot acquired for a single request.

        Tolerates partial states: if ``slot_idx`` is None the distributed
        release is skipped; if ``local_acquired`` is False the local
        semaphore release is skipped. This covers every failure path in
        ``_acquire_slot_for_request`` (distributed fails, local fails
        after distributed succeeded, etc.) without leaking either half.
        """
        if heartbeat is not None:
            heartbeat.cancel()
            try:
                await heartbeat
            except (asyncio.CancelledError, Exception):
                pass

        if local_acquired:
            try:
                self._sem.release()
            except Exception as exc:  # pragma: no cover — defensive
                logger.warning(
                    "[router] worker %s local semaphore release error: %s",
                    self.server_id, exc,
                )

        if self._distributed_sem is not None and slot_idx is not None:
            try:
                await self._distributed_sem.release(  # type: ignore[attr-defined]
                    server_id=self.server_id,
                    slot_index=slot_idx,
                )
            except Exception as exc:
                logger.warning(
                    "[router] worker %s failed to release distributed slot %d: %s",
                    self.server_id, slot_idx, exc,
                )

    async def _heartbeat_for(self, slot_idx: int) -> None:
        """Extend the distributed slot TTL periodically while held.

        Takes the slot index as a parameter so each in-flight request's
        heartbeat tracks its own slot, even when several are active
        concurrently. The heartbeat task is cancelled by
        ``_release_slot_for_request`` in the same finally.
        """
        assert self._distributed_sem is not None
        interval = getattr(self._distributed_sem, "heartbeat_interval_seconds", lambda: 30)()
        try:
            while True:
                await asyncio.sleep(interval)
                try:
                    await self._distributed_sem.extend(  # type: ignore[attr-defined]
                        server_id=self.server_id,
                        slot_index=slot_idx,
                    )
                except Exception as exc:
                    logger.warning(
                        "[router] heartbeat extend failed for worker %s slot %d: %s",
                        self.server_id, slot_idx, exc,
                    )
        except asyncio.CancelledError:
            return

    # ── resource-group gate (cross-server, outermost) ────────────────

    async def _acquire_group_for_request(
        self, deadline_remaining_s: float,
    ) -> tuple[Optional[int], Optional[asyncio.Task], bool]:
        """Acquire the resource-group slot, if this server is in a group.

        Acquired OUTERMOST — before the per-server slot — and released LAST.
        Returns ``(group_slot, group_heartbeat, group_local_acquired)`` to hand
        back to ``_release_group_for_request`` in the finally. Raises
        ``DistributedSlotUnavailable`` on timeout so the router fails over.
        """
        if not self.resource_group:
            return None, None, False

        timeout_ms = max(int(deadline_remaining_s * 1000), 1000)
        if self._distributed_sem is not None:
            group_slot = await self._distributed_sem.acquire_group(  # type: ignore[attr-defined]
                group=self.resource_group,
                max_concurrent=self.resource_group_max,
                timeout_ms=timeout_ms,
            )
            if group_slot is None:
                raise DistributedSlotUnavailable(
                    f"distributed group slot unavailable for group={self.resource_group}"
                )
            group_hb = asyncio.create_task(
                self._group_heartbeat_for(group_slot),
                name=f"queued-worker-group-hb-{self.resource_group}-{group_slot}",
            )
            logger.debug(
                "[router] server_id=%d acquired GROUP slot group=%s idx=%d "
                "(group_max=%d, distributed)",
                self.server_id, self.resource_group, group_slot, self.resource_group_max,
            )
            return group_slot, group_hb, False

        if self._group_local_sem is not None:
            try:
                await asyncio.wait_for(
                    self._group_local_sem.acquire(),
                    timeout=max(deadline_remaining_s, 0.001),
                )
            except asyncio.TimeoutError as exc:
                raise DistributedSlotUnavailable(
                    f"in-process group slot unavailable for group={self.resource_group}"
                ) from exc
            logger.debug(
                "[router] server_id=%d acquired GROUP slot group=%s (in-process, group_max=%d)",
                self.server_id, self.resource_group, self.resource_group_max,
            )
            return None, None, True

        return None, None, False

    async def _release_group_for_request(
        self, hold: tuple[Optional[int], Optional[asyncio.Task], bool],
    ) -> None:
        group_slot, group_hb, group_local = hold
        if group_hb is not None:
            group_hb.cancel()
            try:
                await group_hb
            except (asyncio.CancelledError, Exception):
                pass
        if group_local and self._group_local_sem is not None:
            try:
                self._group_local_sem.release()
            except Exception as exc:  # pragma: no cover — defensive
                logger.warning(
                    "[router] worker %s in-process group release error: %s",
                    self.server_id, exc,
                )
        if self._distributed_sem is not None and group_slot is not None and self.resource_group:
            try:
                await self._distributed_sem.release_group(  # type: ignore[attr-defined]
                    group=self.resource_group, slot_index=group_slot,
                )
            except Exception as exc:
                logger.warning(
                    "[router] worker %s failed to release group slot %s: %s",
                    self.server_id, group_slot, exc,
                )

    async def _group_heartbeat_for(self, group_slot: int) -> None:
        """Extend the distributed group-slot TTL while held."""
        assert self._distributed_sem is not None
        interval = getattr(self._distributed_sem, "heartbeat_interval_seconds", lambda: 30)()
        try:
            while True:
                await asyncio.sleep(interval)
                try:
                    await self._distributed_sem.extend_group(  # type: ignore[attr-defined]
                        group=self.resource_group, slot_index=group_slot,
                    )
                except Exception as exc:
                    logger.warning(
                        "[router] group heartbeat extend failed for group=%s slot %s: %s",
                        self.resource_group, group_slot, exc,
                    )
        except asyncio.CancelledError:
            return

    # ── stats update helpers ─────────────────────────────────────

    def _record_success(self, started_ns: int) -> None:
        duration_ms = (time.monotonic_ns() - started_ns) / 1_000_000.0
        self.stats.successful_requests += 1
        self.stats.total_duration_ms += duration_ms
        self.stats.recent_durations.append(duration_ms)
        self.stats.recent_successes.append(1.0)
        self.circuit.record_success()

    def _record_failure(self) -> None:
        self.stats.failed_requests += 1
        self.stats.recent_successes.append(0.0)
        self.circuit.record_failure()

    # ── snapshot for observability ───────────────────────────────

    def snapshot(self) -> dict[str, Any]:
        """Return a JSON-serializable status snapshot for /router/status."""
        capabilities_list = [
            cap.name for cap in (
                LlmCapability.TEXT_GENERATION,
                LlmCapability.EMBEDDING,
                LlmCapability.VISION,
                LlmCapability.TOOL_CALLING,
            )
            if (self._capabilities & cap) == cap
        ]
        return {
            "server_id": self.server_id,
            "name": self.name,
            "url": self.url,
            "server_type": self.server_type,
            "priority": self.priority,
            "weight": self.weight,
            "max_concurrent": self.max_concurrent,
            "active": self.active_count(),
            "queue_depth": self.queue_depth(),
            "circuit_state": self.circuit.state,
            "consecutive_failures": self.circuit.consecutive_failures,
            "total_requests": self.stats.total_requests,
            "successful_requests": self.stats.successful_requests,
            "failed_requests": self.stats.failed_requests,
            "success_rate": round(self.stats.success_rate, 3),
            "avg_duration_ms": round(self.stats.avg_duration_ms, 1),
            "capabilities": capabilities_list,
            # Slot state is now per-request (owned by each _run_one task),
            # so there is no single "currently-held slot" at the worker
            # level. Active-connections below approximates concurrent holds.
            "active_slot_count": self.stats.active_connections,
        }
