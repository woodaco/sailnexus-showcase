"""Canonical transport initialization for all contexts.

Both the FastAPI process (``main.py`` lifespan) and subprocess entry
points (``tools/extract_fixtures.py``) call :func:`ensure_transport_ready`
before touching :func:`get_transport`. This guarantees the transport
singleton is fully wired — config loaded, router populated, health
monitor running, cloud providers built — regardless of which process
is using it.

Owner of router construction: this module is the one place the router
is instantiated. The parallel session's Phase B.7 swaps the
``distributed_semaphore=None`` placeholder here for a real
``DistributedServerSemaphore`` without editing the router itself.
"""

from __future__ import annotations

import asyncio
import logging
import os
import time
from typing import Any, Dict, List, Optional

from config import get_config
from transport.router import LlmRouter, set_router
from transport.server_health_monitor import (
    get_llm_health_monitor,
    start_llm_health_monitoring,
    stop_llm_health_monitoring,
)
from transport.strategies import SelectionStrategy
from transport.providers.base import LlmProviderConfig
from transport.providers.factory import ProviderManager

logger = logging.getLogger(__name__)

_init_lock = asyncio.Lock()
_initialized = False
_server_count = 0  # last successful init's server count — drives recovery
_router: Optional[LlmRouter] = None


async def ensure_transport_ready() -> None:
    """Initialize the transport stack so :func:`get_transport` works.

    Idempotent — safe to call multiple times. The first call performs
    the full init sequence; subsequent calls return immediately *unless*
    the previous init produced zero servers (in which case this retries
    in case the backend has come online since).

    Init sequence:
    1. Load config from .NET backend (or env vars in test mode).
    2. Fetch LLM servers, start health monitoring.
    3. Construct (or reconfigure) the router with per-server workers.
    4. Build cloud provider manager.
    5. Rebuild the singleton transport with the composite stack.
    """
    global _initialized, _server_count, _router
    if _initialized and _server_count > 0:
        return

    async with _init_lock:
        if _initialized and _server_count > 0:
            return

        logger.info("Initializing transport layer...")
        start = time.monotonic()

        llm_config = get_config().llm
        model_name = llm_config.model_name

        # --- 1. Server list + health monitor ---
        servers = await _fetch_servers()
        health_monitor = None

        if servers:
            health_monitor = get_llm_health_monitor()
            try:
                await start_llm_health_monitoring(
                    servers=servers,
                    expected_model=model_name,
                    check_interval=30.0,
                )
                logger.debug("Started health monitoring for %d server(s)", len(servers))
            except Exception as exc:
                logger.warning("Failed to start health monitoring: %s", exc)

            if health_monitor and len(servers) > 1:
                await health_monitor.wait_for_first_check(timeout=20.0)
        else:
            logger.warning("No LLM servers returned from backend — local-model calls will fail")

        # --- 2. Cloud provider manager ---
        provider_manager = _build_provider_manager(llm_config)

        # --- 3. Build the transport singleton ---
        from transport import build_transport
        import transport as _transport_module

        from transport.composite_transport import CompositeTransport
        from transport.local_transport import LocalLlmTransport
        from transport.cloud_transport import CloudLlmTransport

        local = LocalLlmTransport(health_monitor=health_monitor)
        cloud = CloudLlmTransport(provider_manager=provider_manager)

        # Cross-process slot coordination. Main process + extract_fixtures
        # subprocess each call ensure_transport_ready() and each end up
        # with their own LlmRouter; without a shared semaphore, each one's
        # per-server asyncio.Semaphore thinks it owns the slot while the
        # real HTTP endpoint is single-parallel. We construct a Redis-
        # backed DistributedServerSemaphore once per process and thread
        # it through every QueuedServerWorker. When Redis is unreachable
        # or no REDIS_URL is configured the factory returns None and the
        # router runs with local semaphores only (correct single-process
        # semantics, same as the prior default).
        from transport.distributed_semaphore import build_distributed_semaphore

        # Resolve REDIS_URL. The subprocess (``extract_fixtures.py``) only
        # bootstraps the typed ``ConfigLoader`` snapshot — it does not
        # populate the legacy ``ServiceCoreConfig._db_config`` that
        # ``config.get`` reads from — so we must consult the typed
        # snapshot first. Env var still wins for ops overrides.
        redis_url = _resolve_redis_url()
        # TTL + heartbeat are derived from the worst-case LLM request timeout
        # plus a 2× safety multiplier so long extractions never lose their
        # slot between heartbeats. Heartbeat is TTL/3 so two missed
        # extensions still leave the slot alive.
        request_timeout_s = int(getattr(llm_config, "timeout_seconds", 300) or 300)
        ttl_seconds = max(600, request_timeout_s * 2)
        heartbeat_seconds = max(30, ttl_seconds // 3)
        distributed_semaphore = await build_distributed_semaphore(
            redis_url,
            default_ttl_seconds=ttl_seconds,
            heartbeat_seconds=heartbeat_seconds,
        )

        # Reap stale distributed slot leases from previously-dead processes
        # (SIGKILL'd / OOM'd / crashed subprocesses that never released their
        # slot). Without this, a fresh subprocess can spend up to the full
        # TTL silently blocked trying to acquire a slot held by a ghost PID.
        if distributed_semaphore is not None:
            try:
                reaped = await distributed_semaphore.reap_dead_owners()
                if reaped:
                    logger.info(
                        "Transport startup: reaped %d stale distributed slot(s) "
                        "from dead PID(s)", reaped,
                    )
            except Exception as exc:
                logger.warning(
                    "Transport startup: reap_dead_owners failed (non-fatal): %s",
                    exc,
                )

        # Router construction / reconfiguration. The same ``LlmRouter``
        # instance persists across reconfigures so long-lived callers
        # keep working; only its worker set and strategy change.
        strategy = _resolve_strategy(llm_config)
        if _router is None:
            _router = LlmRouter(
                transport=local,
                health_monitor=health_monitor,
                strategy=strategy,
                distributed_semaphore=distributed_semaphore,
            )
            set_router(_router)
        await _router.configure(servers, strategy)

        composite = CompositeTransport(
            local_transport=local,
            cloud_transport=cloud,
            router=_router,
            provider_manager=provider_manager,
        )
        transport = build_transport(inner=composite)

        _transport_module._transport_singleton = transport

        _initialized = True
        _server_count = len(servers)
        elapsed = time.monotonic() - start
        logger.info(
            "Transport layer ready (%.1fs): %d server(s), strategy=%s, %d cloud provider(s)",
            elapsed,
            len(servers),
            strategy.value,
            len(provider_manager) if provider_manager else 0,
        )

        # Quick reachability probe (non-blocking — warn but don't fail)
        try:
            from transport.http_pool import get_llm_http_pool
            if servers:
                url = (servers[0].get("url") or "").rstrip("/")
                if url:
                    pool = get_llm_http_pool()
                    resp = await pool.get(
                        f"{url}/v1/models",
                        timeout=3.0,
                    )
                    if resp.status_code == 200:
                        logger.info("LLM service reachable at %s", url)
                    else:
                        logger.warning("LLM service returned %d at %s", resp.status_code, url)
        except Exception as exc:
            logger.warning("LLM service not reachable during init: %s", exc)


async def reconfigure_transport() -> bool:
    """Force a fresh transport init regardless of prior state.

    Called when the backend becomes reachable after a period of being
    down, or when the admin saves LLM server config. Rebuilds the
    router's worker set in place without touching the singleton so
    in-flight requests continue to completion.

    Returns True if the rebuilt transport now has ≥1 server, False if
    the backend is still returning empty (caller can retry later).
    """
    global _initialized, _server_count
    async with _init_lock:
        _initialized = False
        _server_count = 0
    await ensure_transport_ready()
    return _server_count > 0


async def shutdown_transport() -> None:
    """Tear down the transport stack. Call from app shutdown."""
    global _initialized, _server_count, _router

    if _router is not None:
        try:
            await _router.shutdown()
        except Exception as exc:
            logger.warning("Error shutting down router: %s", exc)
        _router = None
        set_router(None)

    try:
        await stop_llm_health_monitoring()
    except Exception as exc:
        logger.warning("Error stopping health monitoring: %s", exc)

    try:
        from transport.http_pool import close_llm_http_pool
        await close_llm_http_pool()
    except Exception as exc:
        logger.warning("Error closing HTTP pool: %s", exc)

    try:
        # Best-effort cleanup during shutdown — flush pending LLM request logs.
        from integrations.llm_request_logger import get_llm_request_logger
        log = get_llm_request_logger()
        if log:
            await log.flush()
    except Exception as flush_exc:
        logger.debug("llm request logger flush during shutdown failed: %s", flush_exc)

    _initialized = False
    _server_count = 0
    logger.info("Transport layer shut down")


def reset_for_tests() -> None:
    """Allow tests to re-initialize the transport."""
    global _initialized, _server_count
    _initialized = False
    _server_count = 0


def get_active_router() -> Optional[LlmRouter]:
    """Return the currently-configured router, if any.

    Used by ``api/llm_endpoints.py`` for dispatch and by the
    ``/router/status`` observability endpoint. Returns None when
    ``ensure_transport_ready`` hasn't run yet.
    """
    return _router


# ── helpers ────────────────────────────────────────────────────────


async def _fetch_servers() -> List[Dict[str, Any]]:
    """Fetch enabled LLM servers from the .NET backend."""
    try:
        from integrations.aspnet_http_client import get_aspnet_http_client
        client = get_aspnet_http_client()
        if not client:
            logger.debug("ASP.NET client not available for server fetch")
            return []
        servers = await client.get_llm_servers()
        return servers or []
    except Exception as exc:
        logger.warning("Failed to fetch LLM servers from backend: %s", exc)
        return []


def _resolve_strategy(llm_config: Any) -> SelectionStrategy:
    """Pick the routing strategy from config or env override."""
    # DB config is the canonical source.
    db_value = getattr(llm_config, "server_selection_strategy", None)
    if db_value:
        return SelectionStrategy.from_string(str(db_value))
    env_value = os.environ.get("LOAD_BALANCING_STRATEGY")
    if env_value:
        return SelectionStrategy.from_string(env_value)
    return SelectionStrategy.PRIORITY_FAILOVER


def _resolve_redis_url() -> str:
    """Return the configured Redis URL, reading from whichever layer has it.

    Resolution order:
    1. ``REDIS_URL`` env var (ops override).
    2. Typed :class:`ConfigLoader` snapshot's
    ``service_urls.redis_url``. The subprocess only loads this
    snapshot; it does not populate the legacy ``_db_config``.
    3. Legacy ``ServiceCoreConfig._db_config`` — main process's
    long-standing path.
    4. Empty string (distributed semaphore disabled).

    Layers 2 and 3 both go through
    :func:`apply_redis_password_from_env` at ingestion time, so the
    returned URL already carries ``REDIS_PASSWORD`` if that env var
    is set. No re-injection happens here.
    """
    env_url = os.environ.get("REDIS_URL")
    if env_url and env_url.strip():
        return env_url.strip()

    try:
        from config.loader import get_config_loader
        snapshot = get_config_loader()._snapshot
        if snapshot is not None:
            url = getattr(snapshot.service_urls, "redis_url", "") or ""
            if url:
                # The typed snapshot carries the raw URL straight from the
                # backend; the legacy path normalizes it via
                # ``adjust_url_for_docker`` and injects the password from
                # ``REDIS_PASSWORD``. Apply the same here so callers see a
                # fully-formed URL regardless of which layer resolved it.
                from config.settings import (
                    adjust_url_for_docker,
                    apply_redis_password_from_env,
                )
                url = adjust_url_for_docker(url, "redis")
                url = apply_redis_password_from_env(url)
                return url
    except Exception as exc:
        logger.debug("Redis URL lookup via ConfigLoader failed: %s", exc)

    try:
        from config import config as app_config
        if hasattr(app_config, "get"):
            url = app_config.get("REDIS_URL", "") or ""
            if url:
                return url
    except Exception as exc:
        logger.debug("Redis URL lookup via legacy config failed: %s", exc)

    return ""


def _build_provider_manager(llm_config: Any) -> Optional[ProviderManager]:
    """Build a cloud ProviderManager from config providers list."""
    provider_configs: List[LlmProviderConfig] = []
    for p in llm_config.providers or []:
        if p.get("is_enabled", True):
            try:
                cfg = LlmProviderConfig.from_dict(p)
                if cfg.provider_type.lower() != "local":
                    provider_configs.append(cfg)
            except Exception as exc:
                logger.warning("Failed to parse provider config: %s", exc)

    if provider_configs:
        mgr = ProviderManager(provider_configs)
        logger.info("Initialized %d cloud provider(s)", len(mgr))
        return mgr
    return None


__all__ = [
    "ensure_transport_ready",
    "reconfigure_transport",
    "shutdown_transport",
    "reset_for_tests",
    "get_active_router",
]
