"""LlmServerHealthMonitor — runs continuous health checks across servers."""

import asyncio
import logging
from typing import Any, Dict, List, Optional

from integrations.llm_model_utils import models_match

from .checker import LlmServerHealthChecker
from .metrics import (
    ServerHealthStatus,
    ServerMetrics,
    FIRST_REPORT_WAIT_SECONDS,
    GENERATION_FAILURE_DEGRADE_THRESHOLD,
    GENERATION_FAILURE_UNHEALTHY_THRESHOLD,
    MONITOR_LOOP_BACKOFF_SECONDS,
)

logger = logging.getLogger(__name__)

# Low-nibble capability bit for text generation in LlmServerModelConfig
# .model_type — mirrors transport.capability.LlmCapability.TEXT_GENERATION.
# Kept as a local literal so this module stays free of a transport import.
_TEXT_GENERATION_BIT = 1

# Consecutive unreachable probes required before a previously-up server is
# committed to OFFLINE. At the default 30s probe interval this is ~90s of
# sustained unreachability — long enough to ride out a local CPU/Redis stall
# that times out the in-process probe, short enough to react to a real outage.
REACHABILITY_OFFLINE_THRESHOLD = 3


class LlmServerHealthMonitor:
    """
    Monitors health of multiple LLM servers continuously.
    Reports metrics to the ASP.NET backend for load balancing decisions.
    """

    # How often to force a full report even if nothing changed (in report cycles)
    # With 60s report interval, 5 cycles = 5 minutes
    FORCE_REPORT_EVERY_N_CYCLES = 5

    def __init__(
        self,
        check_interval: float = 30.0,
        backend_report_interval: float = 60.0
    ):
        """
        Initialize the health monitor.

        Args:
        check_interval: Seconds between health checks for each server
        backend_report_interval: Seconds between reporting metrics to backend
        """
        self.check_interval = check_interval
        self.backend_report_interval = backend_report_interval

        self._checker = LlmServerHealthChecker()
        self._servers: Dict[int, Dict[str, Any]] = {}  # server_id -> server config
        self._metrics: Dict[int, ServerMetrics] = {}  # server_id -> latest metrics
        self._expected_model: Optional[str] = None

        self._is_running = False
        self._monitor_task: Optional[asyncio.Task] = None
        self._report_task: Optional[asyncio.Task] = None
        self._lock = asyncio.Lock()
        self._first_check_complete = asyncio.Event()  # Signal when first health check is done

        # Track previous health status to detect changes and reduce log spam
        self._previous_status: Dict[int, ServerHealthStatus] = {}  # server_id -> last known status
        self._report_cycle_count = 0  # Count report cycles for periodic forced reports

        logger.info(
            f"LlmServerHealthMonitor initialized "
            f"(check_interval={check_interval}s, report_interval={backend_report_interval}s)"
        )

    async def start(
        self,
        servers: List[Dict[str, Any]],
        expected_model: Optional[str] = None
    ):
        """
        Start monitoring the specified servers.

        Args:
        servers: List of server configurations with id, url, name, tags, etc.
        expected_model: Model that should be available on servers
        """
        if self._is_running:
            logger.warning("Health monitor is already running")
            return

        self._expected_model = expected_model

        # Register servers
        async with self._lock:
            logger.info(f"Registering {len(servers)} servers for health monitoring:")
            for server in servers:
                server_id = server.get('id')
                if server_id is not None:
                    self._servers[server_id] = server
                    # Initialize metrics
                    self._metrics[server_id] = ServerMetrics(
                        server_id=server_id,
                        url=server.get('url', ''),
                        server_name=server.get('name'),
                        tags=server.get('tags', '').split(',') if server.get('tags') else []
                    )
                    logger.info(
                        f"  → Server ID {server_id}: {server.get('name')} "
                        f"at {server.get('url')} (tags: {server.get('tags')})"
                    )
                else:
                    logger.warning(f" Server has no ID, skipping: {server}")

        self._is_running = True

        # Start monitoring loop
        self._monitor_task = asyncio.create_task(self._monitor_loop())

        # Start backend reporting loop
        self._report_task = asyncio.create_task(self._report_loop())

        logger.info(
            f"✅ Health monitoring started for {len(self._servers)} servers "
            f"(expected_model={expected_model})"
        )

    async def stop(self):
        """Stop monitoring all servers"""
        if not self._is_running:
            return

        self._is_running = False

        # Cancel tasks
        if self._monitor_task and not self._monitor_task.done():
            self._monitor_task.cancel()
            try:
                await self._monitor_task
            except asyncio.CancelledError:
                pass

        if self._report_task and not self._report_task.done():
            self._report_task.cancel()
            try:
                await self._report_task
            except asyncio.CancelledError:
                pass

        logger.info("Health monitoring stopped")

    async def wait_for_first_check(self, timeout: float = 30.0) -> bool:
        """
        Wait until the first health check pass completes.

        This is useful for consumers (like the LLM health endpoint) that want to make
        health-aware decisions immediately on startup.
        """
        try:
            await asyncio.wait_for(self._first_check_complete.wait(), timeout=timeout)
            return True
        except asyncio.TimeoutError:
            return False

    async def _monitor_loop(self):
        """Main monitoring loop - checks all servers periodically"""
        first_check = True
        while self._is_running:
            try:
                await self._check_all_servers()

                # Signal that the first health check is complete
                if first_check:
                    first_check = False
                    self._first_check_complete.set()

                await asyncio.sleep(self.check_interval)
            except asyncio.CancelledError:
                break
            except Exception as e:
                logger.error(f"Error in health monitoring loop: {e}")
                await asyncio.sleep(min(self.check_interval, MONITOR_LOOP_BACKOFF_SECONDS))

    async def _report_loop(self):
        """Background loop for reporting metrics to backend"""
        first_report = True
        while self._is_running:
            try:
                if first_report:
                    # Wait for the first health check to complete before sending any reports
                    try:
                        await asyncio.wait_for(
                            self._first_check_complete.wait(),
                            timeout=FIRST_REPORT_WAIT_SECONDS,
                        )
                    except asyncio.TimeoutError:
                        logger.warning(
                            "First health check timed out after %.0fs, reporting anyway",
                            FIRST_REPORT_WAIT_SECONDS,
                        )
                    first_report = False
                else:
                    await asyncio.sleep(self.backend_report_interval)
                await self._report_metrics_to_backend()
            except asyncio.CancelledError:
                break
            except Exception as e:
                logger.error(f"Error in backend reporting loop: {e}")

    async def _check_all_servers(self):
        """Check health of all registered servers in parallel"""
        if not self._servers:
            return

        # Take a snapshot of servers to check under lock
        async with self._lock:
            servers_to_check = list(self._servers.items())
            # Also capture current metrics state for servers we'll check
            # This ensures we have a consistent view for later updates
            metrics_snapshot: Dict[int, Optional[ServerMetrics]] = {
                server_id: self._metrics.get(server_id)
                for server_id, _ in servers_to_check
            }

        # Create tasks for parallel health checks
        tasks = []
        for server_id, server_config in servers_to_check:
            # Skip disabled servers
            if not server_config.get('is_enabled', True):
                continue

            # Skip servers in maintenance mode (using snapshot)
            current_metrics = metrics_snapshot.get(server_id)
            if current_metrics and current_metrics.health_status == ServerHealthStatus.MAINTENANCE:
                continue

            # Resolve the model THIS server should be hosting. The global
            # expected model is a TEXT model; forcing it onto every server
            # falsely DEGRADES any box that deliberately hosts a different
            # model — the 122B deep box on :8083 (loads Qwen3.5-122B-A10B,
            # never the 9B), a dedicated embedding box, etc. Resolution:
            #   1. If the server hosts the global model under a backend-native
            #      tag (Ollama "qwen3.5:9b" vs llama-server "Qwen3.5-9B-Q4_K_M"),
            #      probe that exact tag.
            #   2. Otherwise probe the server's OWN primary model — prefer a
            #      text-generation config (apples-to-apples with the text
            #      global); fall back to the sole enabled config for a
            #      dedicated embed/vision box.
            #   3. A multi-model box with no clear primary keeps the global
            #      name verbatim (llama-server router mode accepts it).
            #
            # We do NOT blindly grab the "first enabled" row of a multi-config
            # server: admin sync can populate unrelated models (Devstral, GLM,
            # Nemotron …) and the wrong pick misreports the server. The
            # type-preference + sole-config rules avoid that.
            per_server_expected = self._expected_model
            mcs = server_config.get('model_configs') or server_config.get('modelConfigs') or []
            enabled: list[tuple[str, int]] = []
            for mc in mcs:
                if not isinstance(mc, dict):
                    continue
                if not mc.get('is_enabled', mc.get('isEnabled', True)):
                    continue
                name = mc.get('model_name') or mc.get('modelName')
                if not name:
                    continue
                mt = mc.get('model_type', mc.get('modelType', 0))
                enabled.append((name, mt if isinstance(mt, int) else 0))

            matched = False
            if per_server_expected:
                for name, _mt in enabled:
                    try:
                        if models_match(per_server_expected, name):
                            per_server_expected = name
                            matched = True
                            break
                    except Exception:
                        continue
            if not matched and enabled:
                # Low nibble of model_type carries the capability bits
                # (TEXT_GENERATION=1, EMBEDDING=2, VISION=4, TOOL_CALLING=8),
                # matching transport.capability.LlmCapability.
                text_cfgs = [n for (n, mt) in enabled if (mt & _TEXT_GENERATION_BIT)]
                if text_cfgs:
                    per_server_expected = text_cfgs[0]
                elif len(enabled) == 1:
                    per_server_expected = enabled[0][0]
            logger.info(
                "Health probe server_id=%s using expected_model=%r (global=%r, model_configs=%d rows)",
                server_id, per_server_expected, self._expected_model,
                len(server_config.get('model_configs') or server_config.get('modelConfigs') or []),
            )
            task = asyncio.create_task(
                self._checker.check_server_health(
                    server_id=server_id,
                    url=server_config.get('url', ''),
                    expected_model=per_server_expected,
                    server_name=server_config.get('name'),
                    tags=server_config.get('tags', '').split(',') if server_config.get('tags') else []
                )
            )
            tasks.append((server_id, task))

        # Gather all results first (outside lock)
        results: List[tuple] = []
        for server_id, task in tasks:
            try:
                metrics = await task
                results.append((server_id, metrics, None))
            except Exception as e:
                results.append((server_id, None, e))

        # Apply all updates atomically under a single lock acquisition
        async with self._lock:
            for server_id, metrics, error in results:
                if error is not None:
                    logger.warning(f"Failed to check server {server_id}: {error}")
                    continue

                if metrics is None:
                    continue

                # Preserve consecutive failures count and history across checks
                if server_id in self._metrics:
                    old_metrics = self._metrics[server_id]
                    if not metrics.is_reachable:
                        metrics.consecutive_failures = old_metrics.consecutive_failures + 1
                        # Reachability hysteresis: a SINGLE failed probe must not
                        # offline a server. The probe runs IN-PROCESS; when local
                        # CPU is pegged or Redis stalls, httpx GETs time out for
                        # EVERY server in the same cycle and we wrongly offline a
                        # healthy fleet — collapsing the router's eligible set to
                        # empty and producing a NO_ELIGIBLE_SERVERS storm. Hold a
                        # previously-up server at DEGRADED (still router-admitted)
                        # until enough consecutive misses accumulate to trust a
                        # real OFFLINE.
                        if (
                            metrics.health_status == ServerHealthStatus.OFFLINE
                            and metrics.consecutive_failures < REACHABILITY_OFFLINE_THRESHOLD
                            and old_metrics.health_status
                            in (
                                ServerHealthStatus.HEALTHY,
                                ServerHealthStatus.DEGRADED,
                                ServerHealthStatus.UNKNOWN,
                            )
                        ):
                            logger.warning(
                                "Server %s unreachable (%d/%d consecutive) — holding "
                                "at DEGRADED instead of OFFLINE (probe-side starvation "
                                "guard)",
                                server_id,
                                metrics.consecutive_failures,
                                REACHABILITY_OFFLINE_THRESHOLD,
                            )
                            metrics.health_status = ServerHealthStatus.DEGRADED
                    # Preserve history
                    metrics.recent_response_times = old_metrics.recent_response_times
                    metrics.recent_successes = old_metrics.recent_successes
                    if metrics.is_reachable:
                        metrics.recent_response_times.append(metrics.response_time_ms)
                        metrics.recent_successes.append(1)
                    else:
                        metrics.recent_successes.append(0)

                self._metrics[server_id] = metrics

        # Emit per-server load snapshot for the activity stream so
        # the gauges (CPU / mem / GPU) move in real time. Best
        # effort — observer failures never affect health monitoring.
        try:
            from transport.observability import ServerLoadSnapshot, get_observer
            obs = get_observer()
            async with self._lock:
                # Snapshot under lock; emit outside lock so a slow observer
                # never blocks the next probe sweep.
                snapshots = []
                for sid, m in self._metrics.items():
                    if m is None:
                        continue
                    # Health probes contribute gauges only — queue_depth
                    # and active are intentionally unset; the router's
                    # lifecycle counts are authoritative.
                    snapshots.append(
                        ServerLoadSnapshot(
                            server_id=sid,
                            cpu_pct=m.cpu_percent,
                            mem_pct=m.memory_percent,
                            gpu_pct=m.gpu_memory_percent,
                        )
                    )
            for snap in snapshots:
                try:
                    await obs.on_server_load(snap)
                except Exception:
                    logger.debug("on_server_load raised — ignored", exc_info=True)
        except Exception:
            logger.debug("Activity server-load emit failed", exc_info=True)

    async def _report_metrics_to_backend(self):
        """Report health metrics to ASP.NET backend"""
        if not self._metrics:
            return

        try:
            from integrations.aspnet_http_client import get_aspnet_http_client

            client = get_aspnet_http_client()
            if not client:
                logger.warning("ASP.NET client not available for metrics reporting")
                return

            # Collect all metrics
            async with self._lock:
                metrics_data = [
                    metrics.to_dict()
                    for metrics in self._metrics.values()
                ]

            # Detect status changes to reduce log spam
            self._report_cycle_count += 1
            status_changed = False
            changed_servers = []

            for m in metrics_data:
                server_id = m.get('server_id')
                # Use health_status_value (integer) not health_status (string name)
                status_value = m.get('health_status_value', 0)
                current_status = ServerHealthStatus(status_value)
                previous_status = self._previous_status.get(server_id, ServerHealthStatus.UNKNOWN)

                if current_status != previous_status:
                    status_changed = True
                    changed_servers.append((server_id, previous_status, current_status, m.get('url')))
                    self._previous_status[server_id] = current_status

            # Only log when status changes or on periodic forced reports
            if status_changed:
                for server_id, old_status, new_status, url in changed_servers:
                    logger.info(
                        f"Server {server_id} ({url}) status changed: "
                        f"{old_status.name} → {new_status.name}"
                    )

            # Send to backend (always send to keep backend in sync)
            success = await client.report_llm_server_health(metrics_data)

            if not success:
                logger.warning(f"Failed to report health metrics for {len(metrics_data)} servers")

        except Exception as e:
            logger.error(f" Error reporting metrics to backend: {e}", exc_info=True)

    def get_metrics(self, server_id: int) -> Optional[ServerMetrics]:
        """Get metrics for a specific server"""
        return self._metrics.get(server_id)

    def get_all_metrics(self) -> Dict[int, ServerMetrics]:
        """Get metrics for all servers"""
        return dict(self._metrics)

    def get_healthy_servers(self) -> List[ServerMetrics]:
        """Get list of healthy server metrics"""
        return [
            metrics for metrics in self._metrics.values()
            if metrics.health_status in (ServerHealthStatus.HEALTHY, ServerHealthStatus.DEGRADED)
            and metrics.is_reachable
        ]

    def check_model_ready(self, server_id: int, model: str) -> bool:
        """
        Check if specific model is loaded and ready on server.

        Args:
        server_id: ID of the server to check
        model: Model name to check for

        Returns:
        True if model is loaded and ready, False otherwise
        """
        metrics = self._metrics.get(server_id)
        if not metrics:
            return False

        # Check if any loaded model matches the expected model using normalized comparison.
        # Config names like "Qwen3.5-9B-Q4_K_M" must match Ollama names like "qwen3.5:9b".
        model_loaded = any(models_match(model, m) for m in (metrics.loaded_models or []))

        # Model must be loaded AND not currently loading
        return model_loaded and not metrics.model_loading

    # get_effective_context_window was deleted — the router's per-worker
    # BudgetBuilder path calls server_config_resolver.resolve_context_window
    # with the chosen worker's config dict, which gives a correct per-server
    # answer without any health-monitor aggregation. The old min()/max()
    # aggregation was always wrong in some direction; the router simply
    # never needs it.

    def get_expected_model(self) -> Optional[str]:
        """Get the expected model name for health monitoring"""
        return self._expected_model

    def set_server_maintenance(self, server_id: int, in_maintenance: bool):
        """Set maintenance mode for a server"""
        if server_id in self._metrics:
            if in_maintenance:
                self._metrics[server_id].health_status = ServerHealthStatus.MAINTENANCE
            else:
                self._metrics[server_id].health_status = ServerHealthStatus.UNKNOWN

    def report_generation_failure(
        self,
        server_id: int,
        failure_type: str,
        duration_ms: float
    ):
        """
        Report a generation failure from LLM client for faster health degradation.
        This allows the health monitor to react to actual generation failures
        (timeouts, errors) without waiting for the next API health check cycle.

        Args:
        server_id: ID of the server that failed
        failure_type: Type of failure ("timeout", "error", "exception")
        duration_ms: How long the request took before failing
        """
        if server_id not in self._metrics:
            logger.debug(f"Cannot report failure for unknown server {server_id}")
            return

        metrics = self._metrics[server_id]
        prior_status = metrics.health_status
        metrics.record_failure()

        # Timeouts are severe - immediately degrade healthy servers
        if failure_type == "timeout":
            if metrics.health_status == ServerHealthStatus.HEALTHY:
                metrics.health_status = ServerHealthStatus.DEGRADED
                logger.warning(
                    f"Server {server_id} DEGRADED after generation timeout "
                    f"(duration={duration_ms:.0f}ms)"
                )
            elif metrics.health_status == ServerHealthStatus.DEGRADED:
                # Already degraded, check if we should go to unhealthy
                if metrics.consecutive_failures >= GENERATION_FAILURE_DEGRADE_THRESHOLD:
                    metrics.health_status = ServerHealthStatus.UNHEALTHY
                    logger.warning(
                        f"Server {server_id} UNHEALTHY after {metrics.consecutive_failures} "
                        f"consecutive generation failures"
                    )
        else:
            # Non-timeout failures - degrade after multiple failures
            if metrics.consecutive_failures >= GENERATION_FAILURE_DEGRADE_THRESHOLD:
                if metrics.health_status == ServerHealthStatus.HEALTHY:
                    metrics.health_status = ServerHealthStatus.DEGRADED
                    logger.warning(
                        f"Server {server_id} DEGRADED after {metrics.consecutive_failures} "
                        f"consecutive generation failures (type={failure_type})"
                    )
                elif metrics.health_status == ServerHealthStatus.DEGRADED:
                    if metrics.consecutive_failures >= GENERATION_FAILURE_UNHEALTHY_THRESHOLD:
                        metrics.health_status = ServerHealthStatus.UNHEALTHY
                        logger.warning(
                            f"Server {server_id} UNHEALTHY after {metrics.consecutive_failures} "
                            f"consecutive generation failures"
                        )

        logger.debug(
            f"Generation failure reported for server {server_id}: "
            f"type={failure_type}, duration={duration_ms:.0f}ms, "
            f"consecutive_failures={metrics.consecutive_failures}, "
            f"status={metrics.health_status.name}"
        )

        if metrics.health_status != prior_status:
            self._emit_server_state_change(server_id, prior_status, metrics.health_status)

    def report_generation_success(self, server_id: int, duration_ms: float):
        """
        Report a generation success for recovery tracking.
        Successful generations help servers recover from degraded state.

        Args:
        server_id: ID of the server that succeeded
        duration_ms: How long the generation took
        """
        if server_id not in self._metrics:
            logger.debug(f"Cannot report success for unknown server {server_id}")
            return

        metrics = self._metrics[server_id]
        prior_status = metrics.health_status
        metrics.record_success(duration_ms)

        # Recover IMMEDIATELY from DEGRADED on any success. The prior
        # "consecutive_failures == 0" guard kept servers stuck as
        # Degraded in the admin UI for minutes after a single transient
        # timeout (e.g. during a cold model load). A server that just
        # served a successful generation IS healthy by any reasonable
        # definition; leave UNHEALTHY/OFFLINE recovery to the longer
        # health-monitor cycle that hits /v1/models separately.
        if metrics.health_status == ServerHealthStatus.DEGRADED:
            metrics.health_status = ServerHealthStatus.HEALTHY
            logger.info(
                f"Server {server_id} recovered to HEALTHY on successful generation "
                f"(duration={duration_ms:.0f}ms, consecutive_failures={metrics.consecutive_failures})"
            )

        logger.debug(
            f"Generation success reported for server {server_id}: "
            f"duration={duration_ms:.0f}ms, status={metrics.health_status.name}"
        )

        if metrics.health_status != prior_status:
            self._emit_server_state_change(server_id, prior_status, metrics.health_status)

    def _emit_server_state_change(
        self,
        server_id: int,
        from_status: "ServerHealthStatus",
        to_status: "ServerHealthStatus",
    ) -> None:
        """Fire-and-forget activity-stream emission on health transition."""
        try:
            from transport.observability import get_observer
            obs = get_observer()
            coro = obs.on_server_state_changed(
                server_id=server_id,
                from_state=from_status.name,
                to_state=to_status.name,
            )
            asyncio.create_task(coro)
        except RuntimeError:
            # No running loop — drop the event; called from sync context.
            pass
        except Exception:
            logger.debug("on_server_state_changed emit failed", exc_info=True)

    def update_server_list(self, servers: List[Dict[str, Any]]):
        """Update the list of servers to monitor"""
        new_server_ids = {s.get('id') for s in servers if s.get('id') is not None}

        # Remove servers no longer in list
        removed_ids = set(self._servers.keys()) - new_server_ids
        for server_id in removed_ids:
            self._servers.pop(server_id, None)
            self._metrics.pop(server_id, None)

        # Add/update servers
        for server in servers:
            server_id = server.get('id')
            if server_id is not None:
                self._servers[server_id] = server
                if server_id not in self._metrics:
                    self._metrics[server_id] = ServerMetrics(
                        server_id=server_id,
                        url=server.get('url', ''),
                        server_name=server.get('name'),
                        tags=server.get('tags', '').split(',') if server.get('tags') else []
                    )

    def get_status(self) -> Dict[str, Any]:
        """Get current monitor status"""
        healthy_count = len([
            m for m in self._metrics.values()
            if m.health_status == ServerHealthStatus.HEALTHY
        ])
        degraded_count = len([
            m for m in self._metrics.values()
            if m.health_status == ServerHealthStatus.DEGRADED
        ])
        unhealthy_count = len([
            m for m in self._metrics.values()
            if m.health_status in (ServerHealthStatus.UNHEALTHY, ServerHealthStatus.OFFLINE)
        ])

        return {
            'is_running': self._is_running,
            'check_interval': self.check_interval,
            'report_interval': self.backend_report_interval,
            'expected_model': self._expected_model,
            'server_count': len(self._servers),
            'healthy_count': healthy_count,
            'degraded_count': degraded_count,
            'unhealthy_count': unhealthy_count,
            'servers': {
                server_id: metrics.to_dict()
                for server_id, metrics in self._metrics.items()
            }
        }
