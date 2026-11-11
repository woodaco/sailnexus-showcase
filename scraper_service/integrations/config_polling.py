"""
Configuration Polling Service

Background service that periodically checks for configuration changes
from the ASP.NET backend. This serves as a fallback mechanism in case
the webhook notification from SystemSettingsController fails.

The poller:
1. Hashes important config values (max_concurrent_scrapers, load_balancing_strategy)
2. Only reloads if the hash changes
3. Runs every 60 seconds by default
"""

import asyncio
import hashlib
import json
import logging
from datetime import datetime, timezone
from typing import Optional, Dict, Any

import httpx

from transport.http_pool import HttpClientKind, get_client

from constants.config_keys import ConfigKeys

logger = logging.getLogger(__name__)


class ConfigPollingService:
    """
    Background service that polls for configuration changes.
    Ensures eventual consistency even if webhooks fail.
    """

    _instance: Optional['ConfigPollingService'] = None

    def __new__(cls):
        if cls._instance is None:
            cls._instance = super().__new__(cls)
        return cls._instance

    def __init__(self):
        if hasattr(self, '_initialized') and self._initialized:
            return
        self._initialized = True

        self._poll_interval_seconds = 60  # Poll every 60 seconds
        self._running = False
        self._task: Optional[asyncio.Task] = None
        self._last_config_hash: Optional[str] = None
        self._last_poll_time: Optional[datetime] = None
        self._poll_count = 0
        self._reload_count = 0
        self._backend_was_healthy = True

    def _compute_config_hash(self, config_values: Dict[str, Any]) -> str:
        """Compute hash of ALL critical configuration values, not just 5.

        This ensures that ANY config change in the database is detected
        by the polling service, not just the 5 values we originally
        monitored. The hash must be derived from the passed-in
        ``config_values`` dict so two different snapshots produce
        different hashes — do not pull from the global config singleton
        or every call would be identical.
        """
        try:
            hash_values = {
                # Original 5 values
                'MAX_CONCURRENT_SCRAPERS': config_values.get('MAX_CONCURRENT_SCRAPERS', ''),
                'LOAD_BALANCING_STRATEGY': config_values.get('LOAD_BALANCING_STRATEGY', ''),
                'MAX_CONCURRENT_REQUESTS': config_values.get('MAX_CONCURRENT_REQUESTS', ''),
                'LLM_MODEL_NAME': config_values.get('LLM_MODEL_NAME', ''),
                # Quality thresholds
                'QUALITY_THRESHOLD_EXCELLENT': config_values.get('QUALITY_THRESHOLD_EXCELLENT', ''),
                'QUALITY_THRESHOLD_GOOD': config_values.get('QUALITY_THRESHOLD_GOOD', ''),
                'QUALITY_THRESHOLD_ACCEPTABLE': config_values.get('QUALITY_THRESHOLD_ACCEPTABLE', ''),
                'MIN_QUALITY_SCORE': config_values.get('MIN_QUALITY_SCORE', ''),
                # Resilience settings
                'CIRCUIT_BREAKER_FAILURE_THRESHOLD': config_values.get('CIRCUIT_BREAKER_FAILURE_THRESHOLD', ''),
                'CIRCUIT_BREAKER_RECOVERY_TIMEOUT': config_values.get('CIRCUIT_BREAKER_RECOVERY_TIMEOUT', ''),
                'MAX_RETRY_ATTEMPTS': config_values.get('MAX_RETRY_ATTEMPTS', ''),
                # Extraction settings
                'LLM_TEMPERATURE': config_values.get('LLM_TEMPERATURE', ''),
                'LLM_MAX_TOKENS': config_values.get('LLM_MAX_TOKENS', ''),
                'EXTRACTION_TIMEOUT_SECONDS': config_values.get('EXTRACTION_TIMEOUT_SECONDS', ''),
                # Image processing
                'IMAGE_DOWNLOAD_ENABLED': config_values.get('IMAGE_DOWNLOAD_ENABLED', ''),
                'IMAGE_MAX_WIDTH': config_values.get('IMAGE_MAX_WIDTH', ''),
                'IMAGE_MAX_HEIGHT': config_values.get('IMAGE_MAX_HEIGHT', ''),
                # Scraping behavior
                'RESPECT_ROBOTS_TXT': config_values.get('RESPECT_ROBOTS_TXT', ''),
                'DEFAULT_USER_AGENT': config_values.get('DEFAULT_USER_AGENT', ''),
                'FLARESOLVERR_ENABLED': config_values.get('FLARESOLVERR_ENABLED', ''),
                # Service URLs
                ConfigKeys.ASPNET_BASE_URL: config_values.get(ConfigKeys.ASPNET_BASE_URL, ''),
                'FLARESOLVERR_URL': config_values.get('FLARESOLVERR_URL', ''),
                'QDRANT_URL': config_values.get('QDRANT_URL', ''),
                'REDIS_URL': config_values.get('REDIS_URL', ''),
            }

            config_str = json.dumps(hash_values, sort_keys=True)
            return hashlib.md5(config_str.encode()).hexdigest()
        except (TypeError, ValueError, AttributeError) as e:
            logger.warning(f"Error computing config hash: {e}")
            return ""

    async def _check_backend_health(self) -> bool:
        """Quick check that .NET backend is reachable."""
        try:
            from config import config as app_config, get_config

            aspnet_url = app_config.get(ConfigKeys.ASPNET_BASE_URL, '')
            if not aspnet_url:
                return False

            client = get_client(HttpClientKind.Internal)
            # Backend is reached via the internal Docker network (service-to-service)
            # over plain HTTP — TLS verification is not in play. If backend ever becomes
            # externally routable via HTTPS, set verify on the Internal client builder.
            timeout_seconds = get_config().config_polling.http_timeout_seconds
            resp = await client.get(f"{aspnet_url}/health/basic", timeout=timeout_seconds)
            is_healthy = resp.status_code == 200

            if not is_healthy and self._backend_was_healthy:
                logger.warning("Backend health check failed - .NET backend may be down")
                self._backend_was_healthy = False
            elif is_healthy and not self._backend_was_healthy:
                logger.info("Backend health restored - triggering full config reload")
                self._backend_was_healthy = True
                # Force a full config reload when backend comes back
                await app_config.load_from_database(force_reload=True)
                # Rebuild the transport so the balancer picks up servers
                # that weren't reachable when we booted. Without this the
                # singleton keeps its empty balancer and every LLM call
                # fails with "No server balancer configured".
                try:
                    from transport import reconfigure_transport
                    ok = await reconfigure_transport()
                    if ok:
                        logger.info("Transport rebuilt with live server list")
                    else:
                        logger.warning("Transport rebuild returned zero servers")
                except (ImportError, AttributeError, OSError, httpx.HTTPError) as exc:
                    logger.warning(f"Transport reconfigure failed: {exc}")

            return is_healthy
        except (httpx.HTTPError, OSError, AttributeError):
            if self._backend_was_healthy:
                logger.warning("Backend health check failed - connection error")
                self._backend_was_healthy = False
            return False

    async def _refresh_llm_routes(self):
        """
        Refresh model-type routes from the backend.
        Routes are fetched via the ASP.NET client and applied to the cached LlmConfig.
        This ensures route changes made in the admin UI are picked up without
        requiring a full config reload or service restart.
        """
        try:
            from config import get_config
            from integrations.aspnet_http_client import get_aspnet_http_client

            llm_config = get_config().llm
            aspnet_client = get_aspnet_http_client()
            if not aspnet_client:
                return

            new_routes = await aspnet_client.get_model_type_routes()
            if new_routes is not None:
                old_count = len(llm_config.model_type_routes) if llm_config.model_type_routes else 0
                new_count = len(new_routes)
                if new_routes != llm_config.model_type_routes:
                    llm_config.replace_routes(new_routes)
                    logger.info(f"Config poller: Refreshed model-type routes ({old_count} -> {new_count} entries)")
        except (ImportError, AttributeError, httpx.HTTPError, OSError) as e:
            logger.debug(f"Config poller: Could not refresh model-type routes: {e}")

    async def _poll_and_reload(self):
        """
        Check current config against last known values.
        Only force reload from database if values have changed.

        Also refreshes LLM config (including model-type routes) every cycle,
        since route changes are not reflected in the config hash.
        """
        try:
            from config import config

            # Check backend health first - triggers full reload on recovery
            await self._check_backend_health()

            # Self-heal: if the transport booted with zero servers (LLM
            # unreachable at startup) but the backend has been healthy
            # since, try rebuilding the transport now that the env might
            # have caught up. This is cheap — reconfigure_transport is
            # a no-op once server_count > 0.
            try:
                from transport import transport_lifecycle as _tl
                if _tl._server_count == 0:
                    from transport import reconfigure_transport
                    ok = await reconfigure_transport()
                    if ok:
                        logger.info(
                            "Config poller: transport recovered with live "
                            "server list"
                        )
            except (ImportError, AttributeError, OSError) as exc:
                logger.debug(f"Config poller: transport self-heal skipped: {exc}")

            # Always refresh LLM config (including model-type routes) on every poll.
            # Route changes in the admin UI don't affect the config hash below,
            # so we need this unconditional refresh to pick up route updates.
            # The underlying API fetch has its own 60s cache, so this is cheap
            # when nothing changed.
            await self._refresh_llm_routes()

            # Get current config values (from cache - cheap operation)
            llm_model_name = ""
            try:
                from config import get_config
                llm_model_name = get_config().llm.model_name
            except (ImportError, AttributeError) as e:
                logger.warning(f"Failed to propagate config change: {e}")

            current_values = {
                'MAX_CONCURRENT_SCRAPERS': config.get_int('MAX_CONCURRENT_SCRAPERS', 10),
                'LOAD_BALANCING_STRATEGY': config.get('LOAD_BALANCING_STRATEGY', 'RoundRobin'),
                'MAX_CONCURRENT_REQUESTS': config.get_int('MAX_CONCURRENT_REQUESTS', 5),
                'LLM_MODEL_NAME': llm_model_name,
            }

            # Compute hash of current cached values
            current_hash = self._compute_config_hash(current_values)

            self._poll_count += 1
            self._last_poll_time = datetime.now(timezone.utc)

            # First poll - just record the hash, don't reload
            if self._last_config_hash is None:
                self._last_config_hash = current_hash
                return

            # Only force reload if we detect the config might have changed
            # by comparing current cached values to last known values
            # This avoids unnecessary API calls when nothing changed
            if current_hash != self._last_config_hash:
                logger.info("Config hash changed, force reloading configuration")
                await config.load_from_database(force_reload=True)

                # Also reload LLM config to pick up model name changes
                new_llm_model = ""
                try:
                    from config import get_config_loader
                    refreshed_llm = (await get_config_loader().reload()).llm
                    new_llm_model = refreshed_llm.model_name
                except (ImportError, AttributeError, httpx.HTTPError, OSError) as e:
                    logger.warning(f"Failed to propagate config change: {e}")

                # Get new values after reload
                new_values = {
                    'MAX_CONCURRENT_SCRAPERS': config.get_int('MAX_CONCURRENT_SCRAPERS', 10),
                    'LOAD_BALANCING_STRATEGY': config.get('LOAD_BALANCING_STRATEGY', 'RoundRobin'),
                    'MAX_CONCURRENT_REQUESTS': config.get_int('MAX_CONCURRENT_REQUESTS', 5),
                    'LLM_MODEL_NAME': new_llm_model,
                }

                new_hash = self._compute_config_hash(new_values)

                if new_hash != self._last_config_hash:
                    # Config actually changed - reload LoadBalancer
                    logger.info(f"Config changed, reloading LoadBalancer: {new_values}")
                    try:
                        from integrations.load_balancer import get_load_balancer

                        lb = get_load_balancer()
                        await lb.reload_config()

                        self._reload_count += 1
                    except (ImportError, AttributeError, httpx.HTTPError, OSError) as e:
                        logger.error(f"Config poller: Failed to reload LoadBalancer: {e}")

                    # Propagate the change to the transport / LlmRouter.
                    # Any config-hash change triggers this (model name OR
                    # server-selection strategy OR concurrency settings) —
                    # a full transport rebuild cycles the router so the new
                    # strategy, worker set, and model default all take effect.
                    try:
                        from transport import get_transport
                        transport = get_transport()
                        await transport.reload_config()
                        logger.info(
                            "Config poller: transport reloaded "
                            "(strategy=%s, model=%s)",
                            new_values.get('LOAD_BALANCING_STRATEGY'),
                            new_llm_model or '<unchanged>',
                        )
                    except (ImportError, AttributeError, httpx.HTTPError, OSError) as e:
                        logger.warning(f"Failed to propagate config change: {e}")

                    # Propagate session-pool resize to the anti-bot fetcher so
                    # changes to MaxSessionsPerDomain take effect live.
                    try:
                        from integrations.anti_bot.builder import get_global_fetcher
                        fetcher = get_global_fetcher()
                        if fetcher:
                            await fetcher.reload_concurrency()
                    except (ImportError, AttributeError, OSError) as e:
                        logger.warning(f"Config poller: Failed to reload anti-bot fetcher: {e}")

                    # Reset VisionClient so it picks up updated vision model name
                    try:
                        from api.vision_endpoints import reset_vision_client
                        reset_vision_client()
                    except (ImportError, AttributeError) as e:
                        logger.warning(f"Failed to propagate config change: {e}")

                    # Check embedding dimension compatibility on model change
                    try:
                        from services.vector_service import get_vector_service
                        vs = get_vector_service()
                        if vs and vs.is_initialized:
                            for name, collection_name in vs.collections.items():
                                validation = await vs.validate_collection_dimensions(collection_name)
                                if not validation.get('valid', True):
                                    logger.warning(
                                        f"Embedding dimension mismatch after model change for {name}: "
                                        f"collection={validation.get('collection_dimension')} vs "
                                        f"model={validation.get('expected_dimension')}. "
                                        f"Consider reindexing via POST /api/v1/semantic/reindex"
                                    )
                    except (ImportError, AttributeError, ConnectionError, OSError) as e:
                        logger.debug(f"Could not validate embedding dimensions: {e}")

                self._last_config_hash = new_hash
        # No log when config unchanged - that's the normal case

        except Exception as e:  # noqa: BLE001 — poll cycle must survive any backend error
            logger.exception(f"Config poller error: {e}")

    async def _poll_loop(self):
        """Main polling loop"""

        while self._running:
            try:
                await self._poll_and_reload()
            except Exception as e:  # noqa: BLE001 — poll loop must never die
                logger.exception(f"Config poll loop error: {e}")

            # Wait for next poll interval
            await asyncio.sleep(self._poll_interval_seconds)

        logger.info("🛑 Config polling service stopped")

    async def start(self, poll_interval_seconds: int = 60):
        """Start the background polling task"""
        if self._running:
            return

        self._poll_interval_seconds = poll_interval_seconds
        self._running = True
        self._task = asyncio.create_task(self._poll_loop())
    # Note: startup message is logged in _poll_loop() to avoid duplicate logs

    async def stop(self):
        """Stop the background polling task"""
        if not self._running:
            return

        self._running = False

        if self._task:
            self._task.cancel()
            try:
                await self._task
            except asyncio.CancelledError:
                pass
            self._task = None

    def get_status(self) -> Dict[str, Any]:
        """Get current status of the polling service"""
        return {
            "running": self._running,
            "poll_interval_seconds": self._poll_interval_seconds,
            "last_poll_time": self._last_poll_time.isoformat() if self._last_poll_time else None,
            "poll_count": self._poll_count,
            "reload_count": self._reload_count,
            "last_config_hash": self._last_config_hash[:8] + "..." if self._last_config_hash else None
        }


# Global instance accessor
_config_poller: Optional[ConfigPollingService] = None


def get_config_poller() -> ConfigPollingService:
    """Get the global config polling service instance"""
    global _config_poller
    if _config_poller is None:
        _config_poller = ConfigPollingService()
    return _config_poller


async def start_config_polling(poll_interval_seconds: int = 60):
    """Start the config polling service"""
    poller = get_config_poller()
    await poller.start(poll_interval_seconds)


async def stop_config_polling():
    """Stop the config polling service"""
    poller = get_config_poller()
    await poller.stop()
