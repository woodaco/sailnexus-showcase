"""
Proxy Service - proxy management for the scraper service.

This service provides:
- Database-driven proxy configuration (via proxy_provider_config_provider)
- Integration with FlareSolverr for Cloudflare bypass with proxies
- Proxy rotation and session management
- Metrics reporting back to the .NET backend

Usage:
 proxy_service = ProxyService()
 await proxy_service.initialize()

 # Get proxy URL for making requests
 proxy_url = await proxy_service.get_proxy_url()

 # Create FlareSolverr session with proxy
 session_id = await proxy_service.create_flaresolverr_session_with_proxy()
"""

import asyncio
import logging
import time
from typing import Dict, Any, Optional, List
from datetime import datetime
from dataclasses import dataclass, field

from config import get_config, ProxyProviderConfigSchema

logger = logging.getLogger(__name__)


@dataclass
class ProxySessionMetrics:
    """Track metrics for a proxy session"""
    provider_id: int
    provider_type: str
    session_id: str
    created_at: datetime = field(default_factory=datetime.now)
    request_count: int = 0
    success_count: int = 0
    failure_count: int = 0
    total_response_time_ms: float = 0.0
    last_error: Optional[str] = None
    last_error_at: Optional[datetime] = None


class ProxyService:
    """
    Proxy management service that integrates:
    - Database configuration from ProxyProviderConfiguration
    - FlareSolverr proxy sessions
    - Proxy rotation and metrics
    - Session-proxy coordination (tracks which sessions use which proxy)
    """

    def __init__(self):
        self._initialized = False
        self._enabled = False
        self._active_provider: Optional[ProxyProviderConfigSchema] = None
        self._all_providers: List[ProxyProviderConfigSchema] = []
        self._current_session_metrics: Optional[ProxySessionMetrics] = None
        self._flaresolverr_session_id: Optional[str] = None
        self._rotation_lock = asyncio.Lock()
        self._metrics_flush_interval = 60  # Flush metrics every 60 seconds
        self._last_metrics_flush: Optional[datetime] = None
        self._rotation_after_requests = 50  # Rotate after N requests
        self._rotation_after_errors = 5  # Rotate after N consecutive errors
        self._consecutive_errors = 0

        # Session-proxy coordination: tracks which FlareSolverr sessions use which proxy
        # This is critical for proper cleanup when rotating proxies
        self._proxy_session_map: Dict[str, str] = {}  # session_id -> proxy_url

    async def initialize(self) -> bool:
        """
        Initialize the proxy service by loading configuration from the database.
        Returns True if proxies are enabled and configured, False otherwise.
        """
        try:
            logger.info("Initializing proxy service...")

            # Get scraper config to check if proxies are enabled
            scraper_config = get_config().scraper_service

            if not scraper_config.enable_proxies:
                logger.info("Proxies are disabled in scraper service configuration")
                self._enabled = False
                self._initialized = True
                return False

            # Load enabled proxy providers from the bootstrap snapshot.
            # BootstrapPayload.proxy_providers is populated by the .NET
            # PythonBootstrapController — this replaces the old standalone
            # load_all_proxy_configs() helper that no longer exists.
            self._all_providers = [
                p for p in (get_config().proxy_providers or [])
                if p.is_enabled
            ]

            if not self._all_providers:
                logger.warning("No enabled proxy providers found in database")
                self._enabled = False
                self._initialized = True
                return False

            # Select the preferred provider based on scraper config
            preferred_provider = scraper_config.proxy_provider

            if preferred_provider:
                # Try to find the preferred provider
                for provider in self._all_providers:
                    if provider.provider_type.lower() == preferred_provider.lower():
                        self._active_provider = provider
                        break

            # If no preferred provider found, use the first enabled one
            if not self._active_provider and self._all_providers:
                self._active_provider = self._all_providers[0]

            if self._active_provider:
                logger.info(f"Proxy service initialized with provider: {self._active_provider.name} ({self._active_provider.provider_type})")
                self._enabled = True
                self._initialized = True

                # Initialize metrics tracking
                self._current_session_metrics = ProxySessionMetrics(
                    provider_id=self._active_provider.id,
                    provider_type=self._active_provider.provider_type,
                    session_id=f"proxy_session_{int(time.time())}"
                )

                return True
            else:
                logger.warning("No suitable proxy provider could be selected")
                self._enabled = False
                self._initialized = True
                return False

        except (AttributeError, KeyError, ValueError) as e:
            logger.error(f"Failed to initialize proxy service: {e}")
            self._enabled = False
            self._initialized = True
            return False

    @property
    def is_enabled(self) -> bool:
        """Check if proxies are enabled and configured"""
        return self._enabled and self._active_provider is not None

    @property
    def is_initialized(self) -> bool:
        """Check if the service has been initialized"""
        return self._initialized

    async def get_proxy_url(self) -> Optional[str]:
        """
        Get the current proxy URL to use for requests.
        Returns None if proxies are disabled or not configured.
        """
        if not self._initialized:
            await self.initialize()

        if not self._enabled or not self._active_provider:
            return None

        return self._active_provider.proxy_url

    async def get_proxy_url_for_httpx(self) -> Optional[str]:
        """
        Get proxy configuration formatted for httpx.
        Returns a proxy URL string for httpx 0.28+ (proxy= parameter) or None.
        """
        proxy_url = await self.get_proxy_url()

        if not proxy_url:
            return None

        return proxy_url

    async def get_active_provider(self) -> Optional[ProxyProviderConfigSchema]:
        """Get the currently active proxy provider configuration"""
        if not self._initialized:
            await self.initialize()

        return self._active_provider

    async def create_flaresolverr_session_with_proxy(self) -> Optional[str]:
        """
        Create a FlareSolverr session with the active proxy configured.
        Returns the session ID or None if creation failed.

        Delegates to the AntiBotFetcher's SessionPool so the pool's
        lifecycle (cleanup loop, TTL eviction, per-proxy invalidation)
        owns the session.
        """
        if not self._enabled:
            return None

        try:
            proxy_url = await self.get_proxy_url()
            if not proxy_url:
                logger.warning("No proxy URL available for FlareSolverr session")
                return None

            from integrations.anti_bot import get_global_fetcher
            fetcher = await get_global_fetcher()
            # Acquire a generic pooled session under the active proxy.
            # Domain is intentionally "_bootstrap_" because this is a
            # warm-up/bootstrap call, not a request against a specific
            # target site.
            pooled = await fetcher._pool.acquire(domain="_bootstrap_", proxy_url=proxy_url)
            self._flaresolverr_session_id = pooled.session_id
            logger.info(f"Created pooled FlareSolverr session with proxy: {pooled.session_id}")
            return pooled.session_id

        except (AttributeError, ConnectionError, OSError, RuntimeError) as e:
            logger.error(f"Failed to create FlareSolverr session with proxy: {e}")
            return None

    async def get_flaresolverr_session_id(self) -> Optional[str]:
        """Get the current FlareSolverr session ID with proxy"""
        return self._flaresolverr_session_id

    def register_session(self, session_id: str, proxy_url: str):
        """
        Register a FlareSolverr session with its associated proxy URL.

        This tracking is critical for proper cleanup when rotating proxies -
        we need to destroy ALL sessions that were using the old proxy to prevent
        requests from leaking through stale sessions with outdated proxy config.

        Args:
        session_id: The FlareSolverr session ID
        proxy_url: The proxy URL this session was created with
        """
        if session_id and proxy_url:
            self._proxy_session_map[session_id] = proxy_url
            logger.debug(f"Registered session {session_id} with proxy {proxy_url[:40]}...")

    def unregister_session(self, session_id: str):
        """
        Unregister a FlareSolverr session from proxy tracking.

        Called when a session is explicitly destroyed or expires.

        Args:
        session_id: The FlareSolverr session ID to unregister
        """
        if session_id in self._proxy_session_map:
            del self._proxy_session_map[session_id]
            logger.debug(f"Unregistered session {session_id} from proxy tracking")

    def get_sessions_for_proxy(self, proxy_url: str) -> List[str]:
        """
        Get all session IDs that are using a specific proxy URL.

        Args:
        proxy_url: The proxy URL to find sessions for

        Returns:
        List of session IDs using this proxy
        """
        return [
            sid for sid, purl in self._proxy_session_map.items()
            if purl == proxy_url
        ]

    async def record_request(self, success: bool, response_time_ms: float = 0, error_message: str = None):
        """
        Record a request made through the proxy for metrics tracking.

        Args:
        success: Whether the request was successful
        response_time_ms: Response time in milliseconds
        error_message: Error message if the request failed
        """
        if not self._current_session_metrics:
            return

        metrics = self._current_session_metrics
        metrics.request_count += 1
        metrics.total_response_time_ms += response_time_ms

        if success:
            metrics.success_count += 1
            self._consecutive_errors = 0
        else:
            metrics.failure_count += 1
            metrics.last_error = error_message
            metrics.last_error_at = datetime.now()
            self._consecutive_errors += 1

        # Check if we should rotate the proxy
        await self._check_rotation()

        # Check if we should flush metrics
        await self._maybe_flush_metrics()

    async def _check_rotation(self):
        """Check if we should rotate to a different proxy provider"""
        if not self._current_session_metrics or len(self._all_providers) <= 1:
            return

        metrics = self._current_session_metrics

        should_rotate = False
        rotation_reason = ""

        # Rotate after too many consecutive errors
        if self._consecutive_errors >= self._rotation_after_errors:
            should_rotate = True
            rotation_reason = f"Too many consecutive errors ({self._consecutive_errors})"

        # Rotate after too many requests on same provider
        elif metrics.request_count >= self._rotation_after_requests:
            should_rotate = True
            rotation_reason = f"Reached request limit ({metrics.request_count})"

        if should_rotate:
            logger.info(f"Rotating proxy provider: {rotation_reason}")
            await self.rotate_provider()

    async def rotate_provider(self) -> bool:
        """
        Rotate to a different proxy provider.

        Destroys all AntiBotFetcher SessionPool sessions tied to the old
        proxy, clears the StrategyLearner entries learned under the old
        proxy_id, and resets any geo-block circuit breakers (those are
        proxy-scoped — a fresh IP may not be geo-blocked). This prevents
        stale sessions, stale learnings, and stuck breakers from bleeding
        into requests routed through the new proxy.
        """
        async with self._rotation_lock:
            if len(self._all_providers) <= 1:
                logger.warning("Cannot rotate - only one provider available")
                return False

            try:
                # Flush metrics for current provider before rotating
                await self._flush_metrics()

                # Capture the provider we're rotating AWAY from BEFORE switching
                old_proxy_url = await self.get_proxy_url()
                old_proxy_id = self._active_provider.id if self._active_provider else None
                current_type = self._active_provider.provider_type.lower() if self._active_provider else None

                for provider in self._all_providers:
                    if provider.provider_type.lower() != current_type:
                        # Invalidate anti-bot pipeline state for the old proxy.
                        # The AntiBotFetcher global singleton (if built) owns
                        # the SessionPool, StrategyLearner, and CircuitBreakerRegistry.
                        try:
                            from integrations.anti_bot import get_global_fetcher
                            try:
                                fetcher = await get_global_fetcher()
                            except (AttributeError, RuntimeError, OSError) as build_err:
                                logger.debug(
                                    f"AntiBotFetcher not built yet at rotation time: {build_err}"
                                )
                                fetcher = None

                            if fetcher is not None:
                                # 1. SessionPool — destroy sessions tied to the old proxy
                                if old_proxy_url:
                                    try:
                                        removed = await fetcher._pool.cleanup_for_proxy(old_proxy_url)
                                        logger.info(
                                            f"Proxy rotation: cleaned up {removed} pooled sessions for old proxy"
                                        )
                                    except (AttributeError, OSError, RuntimeError) as pool_err:
                                        logger.warning(
                                            f"SessionPool cleanup_for_proxy failed on rotation: {pool_err}"
                                        )

                                # 2. StrategyLearner — drop entries learned under the old proxy
                                if old_proxy_id is not None:
                                    try:
                                        cleared = await fetcher._learner.clear_for_proxy(old_proxy_id)
                                        if cleared:
                                            logger.info(
                                                f"Proxy rotation: cleared {cleared} learner entries for proxy_id={old_proxy_id}"
                                            )
                                    except (AttributeError, KeyError, OSError) as learner_err:
                                        logger.warning(
                                            f"StrategyLearner clear_for_proxy failed on rotation: {learner_err}"
                                        )

                                # 3. CircuitBreakerRegistry — reset geo-block breakers
                                # (geo-blocks are proxy-scoped — new IP may not be blocked)
                                try:
                                    await fetcher._circuit.reset_all_geo_blocks()
                                    logger.info("Proxy rotation: reset geo-block circuit breakers")
                                except (AttributeError, KeyError) as cb_err:
                                    logger.warning(
                                        f"CircuitBreaker geo-block reset failed on rotation: {cb_err}"
                                    )
                        except (ImportError, AttributeError, RuntimeError) as e:
                            logger.warning(f"AntiBot invalidation on rotation failed: {e}")

                        # Also drop any legacy per-session tracking on this service
                        # (kept for compat with older proxy-metrics callers).
                        if old_proxy_url:
                            for session_id in self.get_sessions_for_proxy(old_proxy_url):
                                self.unregister_session(session_id)

                        # Switch to new provider
                        old_provider = self._active_provider.name if self._active_provider else "None"
                        self._active_provider = provider

                        # Reset metrics for new provider
                        self._current_session_metrics = ProxySessionMetrics(
                            provider_id=provider.id,
                            provider_type=provider.provider_type,
                            session_id=f"proxy_session_{int(time.time())}"
                        )
                        self._consecutive_errors = 0

                        logger.info(f"Rotated proxy provider from {old_provider} to {provider.name}")
                        return True

                logger.warning("No alternative provider available for rotation")
                return False

            except (AttributeError, ConnectionError, OSError, RuntimeError) as e:
                logger.error(f"Failed to rotate proxy provider: {e}")
                return False

    async def _maybe_flush_metrics(self):
        """Flush metrics if enough time has passed"""
        if not self._last_metrics_flush:
            self._last_metrics_flush = datetime.now()
            return

        if (datetime.now() - self._last_metrics_flush).total_seconds() >= self._metrics_flush_interval:
            await self._flush_metrics()

    async def _flush_metrics(self):
        """Flush current metrics to the backend"""
        if not self._current_session_metrics or not self._active_provider:
            return

        try:
            metrics = self._current_session_metrics

            if metrics.request_count == 0:
                return

            avg_response_time = (
                metrics.total_response_time_ms / metrics.request_count
                if metrics.request_count > 0 else 0
            )

            # Metric reporting to the .NET backend was removed in the
            # Phase 1 config refactor. The in-memory session metrics are
            # still useful for local decision-making (rotation thresholds,
            # status reporting), so we keep the accumulator and just log
            # a debug snapshot here.
            logger.debug(
                "Proxy metrics snapshot for %s: requests=%d success=%d failure=%d avg_ms=%.1f last_error=%s",
                self._active_provider.name,
                metrics.request_count,
                metrics.success_count,
                metrics.failure_count,
                avg_response_time,
                metrics.last_error,
            )

            # Reset counters after flush (but keep cumulative data in metrics object)
            # Actually, we want to accumulate metrics, so don't reset

            self._last_metrics_flush = datetime.now()

        except (AttributeError, KeyError, ZeroDivisionError) as e:
            logger.warning(f"Failed to flush proxy metrics: {e}")

    async def get_status(self) -> Dict[str, Any]:
        """Get proxy service status"""
        status = {
            "initialized": self._initialized,
            "enabled": self._enabled,
            "active_provider": None,
            "all_providers": [],
            "metrics": None,
            "flaresolverr_session_id": self._flaresolverr_session_id,
            "consecutive_errors": self._consecutive_errors
        }

        if self._active_provider:
            status["active_provider"] = {
                "id": self._active_provider.id,
                "name": self._active_provider.name,
                "type": self._active_provider.provider_type,
                "country": self._active_provider.country,
                "session_type": self._active_provider.session_type
            }

        for provider in self._all_providers:
            status["all_providers"].append({
                "id": provider.id,
                "name": provider.name,
                "type": provider.provider_type,
                "enabled": provider.is_enabled
            })

        if self._current_session_metrics:
            metrics = self._current_session_metrics
            status["metrics"] = {
                "session_id": metrics.session_id,
                "request_count": metrics.request_count,
                "success_count": metrics.success_count,
                "failure_count": metrics.failure_count,
                "success_rate": metrics.success_count / metrics.request_count if metrics.request_count > 0 else 0,
                "avg_response_time_ms": metrics.total_response_time_ms / metrics.request_count if metrics.request_count > 0 else 0,
                "last_error": metrics.last_error,
                "last_error_at": metrics.last_error_at.isoformat() if metrics.last_error_at else None
            }

        return status

    async def refresh_configuration(self):
        """Refresh configuration from the database"""
        logger.info("Refreshing proxy service configuration...")

        # Flush current metrics
        await self._flush_metrics()

        # BootstrapPayload caching is owned by config.get_config(); there
        # is no separate proxy-scoped cache to invalidate after Phase 1.

        # Re-initialize
        self._initialized = False
        await self.initialize()

    async def shutdown(self):
        """Shutdown the proxy service and flush final metrics.

        FlareSolverr session cleanup is owned by AntiBotFetcher's
        SessionPool, which the orchestrator shuts down independently.
        Nothing proxy-scoped to tear down here beyond metric flushing.
        """
        logger.info("Shutting down proxy service...")
        await self._flush_metrics()
        self._flaresolverr_session_id = None

        logger.info("Proxy service shutdown complete")


# Global proxy service instance
_proxy_service: Optional[ProxyService] = None


def get_proxy_service() -> ProxyService:
    """Get or create the global proxy service instance"""
    global _proxy_service

    if _proxy_service is None:
        _proxy_service = ProxyService()

    return _proxy_service


async def get_proxy_service_async() -> ProxyService:
    """Get the initialized proxy service instance"""
    service = get_proxy_service()

    if not service.is_initialized:
        await service.initialize()

    return service


# Convenience functions for direct use

async def get_current_proxy_url() -> Optional[str]:
    """Convenience function to get the current proxy URL"""
    service = await get_proxy_service_async()
    return await service.get_proxy_url()


async def is_proxy_enabled() -> bool:
    """Convenience function to check if proxies are enabled"""
    service = await get_proxy_service_async()
    return service.is_enabled


async def record_proxy_request(success: bool, response_time_ms: float = 0, error_message: str = None):
    """Convenience function to record a proxy request"""
    service = get_proxy_service()
    if service.is_initialized:
        await service.record_request(success, response_time_ms, error_message)
