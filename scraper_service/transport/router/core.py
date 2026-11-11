"""``LlmRouter`` — single routing authority for the scraper service.

Owns the per-server ``QueuedServerWorker`` instances, the active
``RouterStrategy``, and the dispatch loop that walks the strategy's
ordered list with failover. Every LLM request originating in Python
(extraction, bosun, vision, tool-calling, embedding) goes through
``LlmRouter.dispatch`` —.NET no longer picks a single URL and hands it
downstream.

Construction lives in ``transport.transport_lifecycle.ensure_transport_ready``.
Callers fetch the router via ``get_router()``.

See ``plans/wild-hugging-gray.md`` for the full design.
"""

from __future__ import annotations

import asyncio
import logging
import time
from typing import Any, Dict, List, Optional, TYPE_CHECKING

from transport.middleware_pkg._contextvars import (
    _resp_server_id,
    _resp_server_name,
    _resp_server_url,
)
from transport.observability import get_observer
from transport.queued_server_worker import (
    CircuitState,
    DeadlineExceeded,
    DistributedSlotUnavailable,
    QueuedServerWorker,
    _coerce_max_concurrent,
)
from transport.router_request import (
    RouterError,
    RouterErrorKind,
    RouterRequest,
    RouterResult,
)
from transport.server_health_monitor import ServerHealthStatus
from transport.strategies import (
    RouterStrategy,
    SelectionStrategy,
    build_strategy,
)

from .cold_start import fire_and_forget_touch, maybe_cold_start_retry
from .error_classification import is_hard_error, is_transient_error

if TYPE_CHECKING:
    from transport.local_transport import LocalLlmTransport
    from transport.server_health_monitor import LlmServerHealthMonitor

logger = logging.getLogger(__name__)


class LlmRouter:
    """Canonical per-process LLM request router.

    Thread-safety: the router's mutable state (workers dict, strategy
    instance) is reconfigured atomically under ``_config_lock``.
    Individual ``QueuedServerWorker`` instances own their own locks
    internally.
    """

    def __init__(
        self,
        *,
        transport: "LocalLlmTransport",
        health_monitor: Optional["LlmServerHealthMonitor"] = None,
        strategy: SelectionStrategy = SelectionStrategy.PRIORITY_FAILOVER,
        distributed_semaphore: Optional[Any] = None,
    ) -> None:
        self._transport = transport
        self._health_monitor = health_monitor
        self._distributed_sem = distributed_semaphore
        self._workers: Dict[int, QueuedServerWorker] = {}
        self._strategy: RouterStrategy = build_strategy(
            strategy, health_monitor=health_monitor
        )
        self._strategy_mode: SelectionStrategy = strategy
        self._config_lock = asyncio.Lock()
        # Shared in-process resource-group semaphores (only used when there is no
        # distributed semaphore). Keyed by group name; reused across reconfigure
        # so in-flight group holds aren't dropped.
        self._group_sems: Dict[str, asyncio.Semaphore] = {}

        # Global observability counters.
        self._total_dispatched = 0
        self._total_succeeded = 0
        self._total_failed_all_workers = 0
        self._total_failover_events = 0

    # ── configuration ────────────────────────────────────────────

    async def configure(
        self,
        servers: List[dict[str, Any]],
        strategy: SelectionStrategy,
    ) -> None:
        """Rebuild workers + strategy for a new server list.

        Called once at startup from ``ensure_transport_ready`` and again
        whenever ``config_polling`` reports a change.
        """
        async with self._config_lock:
            old_workers = dict(self._workers)
            new_workers: Dict[int, QueuedServerWorker] = {}

            for cfg in servers:
                if not isinstance(cfg, dict):
                    continue
                if not cfg.get("is_enabled", True):
                    continue
                try:
                    sid = int(cfg.get("id") or 0)
                except (TypeError, ValueError):
                    continue
                if sid <= 0:
                    continue

                existing = old_workers.get(sid)
                if existing is not None:
                    # Update the config in place. A concurrency change is a
                    # LIVE RESIZE of the existing worker — never a rebuild, which
                    # would orphan in-flight requests + queued waiters and reset
                    # the circuit breaker / live stats.
                    old_max = existing.max_concurrent
                    existing.server_config = cfg
                    try:
                        existing.reload_capabilities()
                    except Exception as exc:
                        logger.warning(
                            "[router] reload_capabilities failed for %s: %s",
                            existing.name, exc,
                        )
                    new_max = _coerce_max_concurrent(
                        cfg, server_id=sid, name=str(cfg.get("name") or ""),
                    )
                    if new_max != old_max:
                        await existing.resize(new_max)
                    # Always refresh shortcut fields from the new dict.
                    existing.name = str(cfg.get("name") or existing.name)
                    existing.url = str(cfg.get("url") or existing.url).rstrip("/")
                    existing.server_type = str(
                        cfg.get("server_type") or existing.server_type
                    )
                    existing.priority = int(cfg.get("priority") or existing.priority)
                    existing.weight = int(cfg.get("weight") or existing.weight)
                    new_workers[sid] = existing
                    continue

                worker = QueuedServerWorker(
                    server_config=cfg,
                    transport=self._transport,
                    health_monitor=self._health_monitor,
                    distributed_semaphore=self._distributed_sem,
                )
                worker.start()
                new_workers[sid] = worker

            # Stop workers for servers that disappeared from the config.
            removed = set(old_workers.keys()) - set(new_workers.keys())
            for sid in removed:
                try:
                    await old_workers[sid].stop()
                except Exception as exc:
                    logger.warning("[router] failed to stop removed worker %s: %s", sid, exc)

            self._workers = new_workers

            # Wire shared in-process resource-group semaphores. Only meaningful
            # when there's no distributed (Redis) semaphore — with Redis, group
            # slots are coordinated cross-process via the distributed semaphore.
            # Reuse an existing semaphore for a group name so a reconfigure
            # doesn't drop in-flight group holds.
            if self._distributed_sem is None:
                next_group_sems: Dict[str, asyncio.Semaphore] = {}
                for w in new_workers.values():
                    g = w.resource_group
                    if not g:
                        continue
                    sem = next_group_sems.get(g) or self._group_sems.get(g)
                    if sem is None:
                        sem = asyncio.Semaphore(max(1, w.resource_group_max))
                    next_group_sems[g] = sem
                    w._group_local_sem = sem
                self._group_sems = next_group_sems

            # Rebuild the strategy ONLY on a genuine mode change. A server-list
            # or concurrency edit (the common case) must NOT discard a live
            # RoundRobin/WeightedRoundRobin cursor — rebuilding resets it to 0
            # and biases load toward the first server after every reconfigure.
            if strategy != self._strategy_mode:
                self._strategy = build_strategy(
                    strategy, health_monitor=self._health_monitor,
                )
                self._strategy_mode = strategy

            logger.info(
                "[router] reconfigured: strategy=%s, workers=%d",
                strategy.value, len(new_workers),
            )

    async def shutdown(self) -> None:
        """Stop every worker. Safe to call more than once."""
        async with self._config_lock:
            workers = list(self._workers.values())
            self._workers.clear()
        for worker in workers:
            try:
                await worker.stop()
            except Exception as exc:
                logger.warning("[router] shutdown failed for %s: %s", worker.server_id, exc)

    # ── dispatch ─────────────────────────────────────────────────

    def _publish_last_worker_identity(self, tried: list[int]) -> None:
        """Stamp the most recently attempted worker's identity onto the
        request-scoped contextvars.

        ``dispatch()`` runs in the caller's task, so contextvars set here
        propagate into ``LoggingMiddleware`` — which is how every audit
        row gets a server name. Without this, failed dispatches (timeout,
        client error, all-workers-failed) reach the audit logger with no
        response object and no metadata, and the admin UI shows "Unknown"
        for the server column — exactly what we saw on the 180s
        ``data_extraction`` timeouts.
        """
        if not tried:
            return
        worker = self._workers.get(tried[-1])
        if worker is None:
            return
        _resp_server_id.set(worker.server_id)
        _resp_server_name.set(worker.name)
        _resp_server_url.set(worker.url or "")

    async def dispatch(self, req: RouterRequest) -> RouterResult:
        """Route a single request and return its result.

        Walks the strategy's ordered list, enqueueing on the first
        non-overflowing worker and falling over on transient failure
        or deadline. Handles budget-aware failover: a ``TokenBudgetError``
        from ``_prepare_request`` retries only on workers with strictly
        larger context windows.
        """
        self._total_dispatched += 1
        start_ns = time.monotonic_ns()
        observer = get_observer()
        caller = self._derive_caller(req)

        # Activity: announce that a new request has entered the router.
        try:
            await observer.on_request_queued(req, caller)
        except Exception:
            logger.debug("observer.on_request_queued raised — ignored", exc_info=True)

        # Snapshot of current workers AND the strategy for this dispatch.
        # Reconfigure can swap either underneath us; dispatch uses the
        # snapshot so it never reads a half-replaced strategy instance.
        workers = list(self._workers.values())
        strategy = self._strategy

        eligible = self._filter_eligible(workers, req)
        if not eligible:
            err = RouterError(
                kind=RouterErrorKind.NO_ELIGIBLE_SERVERS,
                message="no eligible servers for request capability / health / circuit",
                capability=req.capability,
            )
            result = RouterResult(error=err)
            try:
                await observer.on_request_failed(req, err)
            except Exception:
                logger.debug("observer.on_request_failed raised — ignored", exc_info=True)
            return result

        order = await strategy.select_queue_order(eligible, req)
        if not order:
            err = RouterError(
                kind=RouterErrorKind.NO_ELIGIBLE_SERVERS,
                message="strategy returned empty order",
                capability=req.capability,
            )
            return RouterResult(error=err)

        last_error: Optional[RouterError] = None
        tried: list[int] = []
        total_attempts = 0
        failover_count = 0

        # Track the largest window we've tried so BudgetExhausted can
        # skip smaller-window failover candidates.
        largest_window_tried = 0

        for idx, worker in enumerate(order):
            # Overflow skip — only if this isn't the last worker in
            # the order. If every worker is overflowing we fall through
            # and let the one with the shortest queue handle it.
            if worker.is_overflowing() and idx != len(order) - 1:
                continue

            if req.is_expired():
                last_error = RouterError(
                    kind=RouterErrorKind.DEADLINE_EXCEEDED,
                    message="deadline elapsed before dispatch could attempt next worker",
                    tried_workers=list(tried),
                )
                break

            # Budget-aware failover: skip workers whose window can't fit
            # what the last BudgetExhausted attempt was unable to fit.
            worker_window = self._resolve_worker_window(worker)
            if largest_window_tried > 0 and worker_window <= largest_window_tried:
                continue

            tried.append(worker.server_id)
            total_attempts += 1
            if idx > 0:
                failover_count += 1
                self._total_failover_events += 1

            # Activity: announce which worker was picked for this attempt.
            try:
                queue_wait_ms = int((time.monotonic_ns() - start_ns) / 1_000_000)
                await observer.on_request_chosen(req, worker, queue_wait_ms)
            except Exception:
                logger.debug("observer.on_request_chosen raised — ignored", exc_info=True)

            # Enqueue and wait for the worker future to resolve.
            try:
                fut = await worker.enqueue(req)
            except Exception as exc:
                last_error = RouterError(
                    kind=RouterErrorKind.ALL_WORKERS_FAILED,
                    message=f"enqueue failed on worker {worker.server_id}: {exc}",
                    tried_workers=list(tried),
                )
                continue

            try:
                remaining = req.remaining_seconds()
                timeout = remaining if remaining != float("inf") else None
                response = await asyncio.wait_for(fut, timeout=timeout)
            except asyncio.TimeoutError:
                last_error = RouterError(
                    kind=RouterErrorKind.DEADLINE_EXCEEDED,
                    message=f"deadline exceeded on worker {worker.server_id}",
                    tried_workers=list(tried),
                )
                continue
            except DeadlineExceeded:
                last_error = RouterError(
                    kind=RouterErrorKind.DEADLINE_EXCEEDED,
                    message=f"deadline exceeded in worker queue for {worker.server_id}",
                    tried_workers=list(tried),
                )
                continue
            except DistributedSlotUnavailable as exc:
                last_error = RouterError(
                    kind=RouterErrorKind.ALL_WORKERS_FAILED,
                    message=str(exc),
                    tried_workers=list(tried),
                )
                continue
            except Exception as exc:
                # Budget-aware failover — ``TokenBudgetError`` from the
                # builder. We duck-type the class name to avoid a hard
                # import of ``token_budget`` here (which the parallel
                # session is rewriting).
                exc_name = type(exc).__name__
                if exc_name in ("TokenBudgetError", "TokenBudgetExceededError"):
                    largest_window_tried = max(largest_window_tried, worker_window)
                    last_error = RouterError(
                        kind=RouterErrorKind.BUDGET_EXHAUSTED,
                        message=str(exc),
                        tried_workers=list(tried),
                        detail={"worker_window": worker_window},
                    )
                    continue
                last_error = RouterError(
                    kind=RouterErrorKind.ALL_WORKERS_FAILED,
                    message=f"{exc_name}: {exc}",
                    tried_workers=list(tried),
                )
                continue

            # Worker returned a TransportResponse — classify ``error`` into
            # hard (client-side, no-retry), transient (failover), or success.
            # Hard-error detection runs first so "HTTP 500: input too large"
            # doesn't get caught by the transient "HTTP 5" prefix.
            err_text = getattr(response, "error", None)
            if err_text:
                if self._is_hard_error(err_text):
                    err = RouterError(
                        kind=RouterErrorKind.CLIENT_ERROR,
                        message=err_text,
                        tried_workers=list(tried),
                    )
                    self._publish_last_worker_identity(tried)
                    client_err_result = RouterResult(
                        response=response,
                        error=err,
                        chosen_workers=list(tried),
                        total_attempts=total_attempts,
                        failover_count=failover_count,
                        execute_ms=int((time.monotonic_ns() - start_ns) / 1_000_000),
                    )
                    try:
                        await observer.on_request_failed(req, err, worker)
                    except Exception:
                        logger.debug("observer.on_request_failed raised — ignored", exc_info=True)
                    return client_err_result
                if self._is_transient_error(err_text):
                    # Cold-start recovery: a managed instance may have
                    # been stopped by the .NET idle reaper. Ask the
                    # backend to ensure it's running, then retry once on
                    # the same worker before falling over to the next.
                    retried = await self._maybe_cold_start_retry(
                        worker, req, err_text
                    )
                    if retried is not None:
                        response = retried
                        err_text = getattr(response, "error", None)
                        if err_text and self._is_hard_error(err_text):
                            err = RouterError(
                                kind=RouterErrorKind.CLIENT_ERROR,
                                message=err_text,
                                tried_workers=list(tried),
                            )
                            self._publish_last_worker_identity(tried)
                            return RouterResult(
                                response=response,
                                error=err,
                                chosen_workers=list(tried),
                                total_attempts=total_attempts,
                                failover_count=failover_count,
                                execute_ms=int(
                                    (time.monotonic_ns() - start_ns) / 1_000_000
                                ),
                            )
                        if err_text and self._is_transient_error(err_text):
                            last_error = RouterError(
                                kind=RouterErrorKind.ALL_WORKERS_FAILED,
                                message=err_text,
                                tried_workers=list(tried),
                            )
                            continue
                        # err_text empty → fall through to success path
                        # below (the success branch reads err_text and
                        # treats falsy as success).
                    else:
                        last_error = RouterError(
                            kind=RouterErrorKind.ALL_WORKERS_FAILED,
                            message=err_text,
                            tried_workers=list(tried),
                        )
                        continue
                # Unknown error shape — default to the safe "hard" path
                # (return immediately) rather than burning more worker slots.
                err = RouterError(
                    kind=RouterErrorKind.CLIENT_ERROR,
                    message=err_text,
                    tried_workers=list(tried),
                )
                self._publish_last_worker_identity(tried)
                return RouterResult(
                    response=response,
                    error=err,
                    chosen_workers=list(tried),
                    total_attempts=total_attempts,
                    failover_count=failover_count,
                    execute_ms=int((time.monotonic_ns() - start_ns) / 1_000_000),
                )

            # Success — attach router metrics to the response metadata so
            # LoggingMiddleware (and any other post-dispatch consumer) can
            # surface them into llm_request_log without needing a separate
            # side-channel. Every router field is prefixed ``router_`` to
            # avoid colliding with transport-owned metadata keys.
            execute_ms = int((time.monotonic_ns() - start_ns) / 1_000_000)
            try:
                if getattr(response, "metadata", None) is None:
                    response.metadata = {}
                response.metadata["router_chosen_workers"] = list(tried)
                response.metadata["router_total_attempts"] = total_attempts
                response.metadata["router_failover_count"] = failover_count
                response.metadata["router_execute_ms"] = execute_ms
                response.metadata["router_outcome"] = "success"
                response.metadata["router_strategy"] = self._strategy_mode.value
            except Exception as exc:
                # Never let metric tagging break a successful dispatch — log
                # at debug so a persistent tagging bug isn't silently invisible.
                logger.debug("router: metric tagging failed: %s", exc, exc_info=True)

            # Stamp the per-instance "last request" timestamp on the .NET
            # backend if this server is a managed-LLM instance. The
            # backend's ManagedLlmIdleReaperHostedService reads this key
            # (managed-llm:lastreq:{id}) every 5 min to decide what to
            # idle-stop. Fire-and-forget so router throughput never
            # depends on this round-trip.
            self._fire_and_forget_touch(worker.server_config)

            self._total_succeeded += 1
            self._publish_last_worker_identity(tried)
            success_result = RouterResult(
                response=response,
                chosen_workers=list(tried),
                total_attempts=total_attempts,
                failover_count=failover_count,
                execute_ms=execute_ms,
            )
            try:
                await observer.on_request_completed(req, success_result, worker)
            except Exception:
                logger.debug("observer.on_request_completed raised — ignored", exc_info=True)
            return success_result

        # Walked the whole order without a success.
        self._total_failed_all_workers += 1
        if last_error is None:
            last_error = RouterError(
                kind=RouterErrorKind.ALL_WORKERS_FAILED,
                message="all workers exhausted without a response",
                tried_workers=list(tried),
            )
        self._publish_last_worker_identity(tried)
        failed_result = RouterResult(
            error=last_error,
            chosen_workers=list(tried),
            total_attempts=total_attempts,
            failover_count=failover_count,
            execute_ms=int((time.monotonic_ns() - start_ns) / 1_000_000),
        )
        try:
            await observer.on_request_failed(req, last_error)
        except Exception:
            logger.debug("observer.on_request_failed raised — ignored", exc_info=True)
        return failed_result

    # ── filtering / admission ────────────────────────────────────

    def _filter_eligible(
        self,
        workers: list[QueuedServerWorker],
        req: RouterRequest,
    ) -> list[QueuedServerWorker]:
        """Apply pinned_route + capability + health + circuit admission filtering.

        When ``req.payload.metadata['pinned_route']`` points at a specific
        LocalServer (Model Lab deterministic routing), the eligible set
        collapses to that single worker — the router still runs its
        admission checks but won't reroute to a different server even
        on failure. For non-LocalServer pinned routes (CloudProvider),
        the eligible set is empty: the caller (composite_transport)
        should have routed cloud requests directly to CloudLlmTransport,
        not through the router.

        Capability + pinned_route are HARD filters: a worker that can't
        serve the capability (or isn't the pinned target) is never usable.
        Health + circuit are SOFT: if every capable worker is currently
        health-rejected or circuit-open we relax them rather than return an
        empty set. Returning empty fails the request instantly with
        ``NO_ELIGIBLE_SERVERS`` (duration=0ms, no attempt) — which is
        strictly worse than trying the least-bad worker, because a
        *fleet-wide* "all OFFLINE" almost always means the PROBE side
        starved (local CPU pegged, Redis stalled) rather than every remote
        server actually dying. A real attempt either succeeds (the server
        was fine, just mis-probed) or fails through the normal transient /
        circuit path with an accurate error. The circuit breaker remains
        the real backstop for genuinely-dead servers.
        """
        pinned_worker_id = self._extract_pinned_server_id(req)

        # Hard filter: pinned target + capability.
        capable = [
            w
            for w in workers
            if (pinned_worker_id is None or w.server_id == pinned_worker_id)
            and w.supports(req.capability)
        ]
        if not capable:
            return []

        # Preferred: circuit-admitting AND live-health-admitting.
        eligible = [w for w in capable if w.is_admitting() and self._health_admits(w)]
        if eligible:
            return eligible

        # Last resort: every capable worker is circuit-open or health-rejected.
        # Prefer workers whose circuit breaker has NOT tripped (that signal
        # reflects real recent call failures, unlike health which can collapse
        # fleet-wide on a probe-side blip); fall back to all capable workers.
        relaxed = [w for w in capable if w.is_admitting()] or capable
        logger.warning(
            "[router] eligible set empty after health/circuit filter for "
            "capability=%s; admitting %d/%d capable worker(s) as last resort "
            "(probe-side starvation or fleet-wide health blip suspected)",
            req.capability,
            len(relaxed),
            len(capable),
        )
        return relaxed

    @staticmethod
    def _extract_pinned_server_id(req: RouterRequest) -> Optional[int]:
        """Return the pinned server_id when the request carries a
        LocalServer pinned_route, or None otherwise."""
        payload = req.payload
        metadata = getattr(payload, "metadata", None) if payload is not None else None
        if not metadata or not isinstance(metadata, dict):
            return None
        pinned = metadata.get("pinned_route")
        if not isinstance(pinned, dict):
            return None
        target = (pinned.get("target_type") or "").lower()
        if target != "localserver":
            return None
        sid = pinned.get("server_id")
        try:
            return int(sid) if sid is not None else None
        except (TypeError, ValueError):
            return None

    def _health_admits(self, worker: QueuedServerWorker) -> bool:
        """Reject workers whose live health is Offline/Unhealthy/Maintenance.

        Consults ``LlmServerHealthMonitor`` — the single source of truth
        for live server health. The .NET ``LlmServer.HealthStatus`` column
        is not read here; that DB field is a historical snapshot populated
        by the backend's own monitor and our report-back push, and the
        router's bootstrap copy of it never refreshes. Reading it for
        routing decisions led to servers being rejected indefinitely after
        a transient startup failure even after they recovered.

        UNKNOWN and DEGRADED admit. DEGRADED means "alive but slow / wrong
        model / partial failures" — still worth routing to when it's the
        only option; failing fast via the circuit breaker beats refusing
        to try. UNKNOWN means the first probe hasn't landed yet; we admit
        so callers during the warm-up window can make progress, with the
        circuit breaker as the backstop for actual failures.
        """
        monitor = self._health_monitor
        if monitor is None:
            return True
        try:
            metrics = monitor.get_metrics(worker.server_id)
        except Exception:
            return True
        if metrics is None:
            return True
        return metrics.health_status not in (
            ServerHealthStatus.OFFLINE,
            ServerHealthStatus.UNHEALTHY,
            ServerHealthStatus.MAINTENANCE,
        )

    def _resolve_worker_window(self, worker: QueuedServerWorker) -> int:
        """Best-effort context window lookup for budget-aware failover.

        Reads ``context_window_override`` then ``detected_context_window``
        from the worker's config dict. Returns 0 when neither is set;
        the dispatch loop treats 0 as "unknown" and does not apply the
        budget-skip optimization.
        """
        override = worker.server_config.get("context_window_override")
        if override:
            try:
                return int(override)
            except (TypeError, ValueError):
                pass
        detected = worker.server_config.get("detected_context_window")
        if detected:
            try:
                return int(detected)
            except (TypeError, ValueError):
                pass
        return 0

    # Error-text classification — delegated to error_classification module.
    @staticmethod
    def _is_transient_error(error_text: str) -> bool:
        return is_transient_error(error_text)

    @staticmethod
    def _is_hard_error(error_text: str) -> bool:
        """Return True when ``error_text`` is a known client-side failure.

        Hard errors will fail identically on every worker; retrying wastes
        the next server's concurrency slot. The dispatch loop returns
        immediately instead of failing over.
        """
        return is_hard_error(error_text)

    # ── managed-LLM idle-tracking ──────────────────────────────────

    async def _maybe_cold_start_retry(
        self,
        worker: QueuedServerWorker,
        req: RouterRequest,
        prior_error: str,
    ) -> Optional[Any]:
        return await maybe_cold_start_retry(self, worker, req, prior_error)

    def _fire_and_forget_touch(self, server_config: dict[str, Any]) -> None:
        fire_and_forget_touch(server_config)

    @staticmethod
    def _derive_caller(req: RouterRequest) -> str:
        """Best-effort identifier for which subsystem invoked the LLM.

        Used by the activity observer to tag every audit row with its origin
        ("Enrichment.Description", "LLMEngine.Score", "Bosun.RAG", …) so
        the admin UI can filter by who's burning the LLM budget.

        Resolution order:
          1) explicit ``metadata['caller']`` on the request payload
          2) explicit ``metadata['operation_type']`` on the payload
          3) ``RouterRequest.op_name`` (always populated)
        """
        payload = getattr(req, "payload", None)
        metadata = getattr(payload, "metadata", None) if payload is not None else None
        if isinstance(metadata, dict):
            caller = metadata.get("caller")
            if isinstance(caller, str) and caller:
                return caller[:100]
            op_type = metadata.get("operation_type")
            if isinstance(op_type, str) and op_type:
                return op_type[:100]
        return (req.op_name or "unknown")[:100]

    # ── operator-facing helpers ──────────────────────────────────

    def reset_circuit(self, server_id: int) -> bool:
        worker = self._workers.get(int(server_id))
        if worker is None:
            return False
        worker.circuit.state = CircuitState.CLOSED
        worker.circuit.consecutive_failures = 0
        worker.circuit.opened_at = None
        return True

    def reset_all_circuits(self) -> int:
        count = 0
        for w in self._workers.values():
            w.circuit.state = CircuitState.CLOSED
            w.circuit.consecutive_failures = 0
            w.circuit.opened_at = None
            count += 1
        return count

    def current_strategy(self) -> SelectionStrategy:
        return self._strategy_mode

    def worker_count(self) -> int:
        return len(self._workers)

    def worker_for(self, server_id: int) -> Optional[QueuedServerWorker]:
        return self._workers.get(int(server_id))

    def snapshot(self) -> dict[str, Any]:
        workers = [w.snapshot() for w in self._workers.values()]
        return {
            "strategy": self._strategy_mode.value,
            "workers": workers,
            "global": {
                "total_dispatched": self._total_dispatched,
                "total_succeeded": self._total_succeeded,
                "total_failed_all_workers": self._total_failed_all_workers,
                "total_failover_events": self._total_failover_events,
            },
        }


# ── module singleton ────────────────────────────────────────────────


_router_singleton: Optional[LlmRouter] = None


def get_router() -> Optional[LlmRouter]:
    return _router_singleton


def set_router(router: Optional[LlmRouter]) -> None:
    global _router_singleton
    _router_singleton = router
