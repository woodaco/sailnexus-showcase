import asyncio
import logging
import os
import signal
from contextlib import asynccontextmanager
from datetime import datetime, timezone
from types import FrameType
from typing import Any, AsyncIterator, Callable, Dict, Optional

from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from dotenv import load_dotenv

import sys
import os
sys.path.append(os.path.dirname(os.path.abspath(__file__)))

from constants.config_keys import ConfigKeys
from api.llm_endpoints import router as llm_router
from transport import ensure_transport_ready, shutdown_transport
from api.log_endpoints import router as log_router
from api.vision_endpoints import router as vision_router
from api.monitoring_routes import router as monitoring_router
from api.crawl4ai_api import router as crawl4ai_router
from api.n8n_webhooks import router as n8n_router
from api.semantic_api import router as semantic_router, analysis_router as analysis_lifecycle_router
from api.semantic_routes import router as semantic_cf_router  # Collaborative filtering routes
from api.optimization_routes import router as optimization_router
from api.admin_api import router as admin_router
from api.adaptive_learning import router as adaptive_learning_router
from api.moderation_webhooks import router as moderation_webhooks_router
from api.fixture_pipeline_api import (
    router as fixture_pipeline_router,
    start_auto_pipeline,
    cancel_auto_pipeline,
    start_service_cache_poller,
)
from api.image_download_api import router as image_download_router
from api.scraper_health_api import router as scraper_health_router
from api.anti_bot_api import router as anti_bot_router
from api.atlas_routes import router as atlas_router
from engines.pipeline_state_manager import initialize_pipeline_state_manager
from utils.logging_setup import setup_logging
from config import health_status
from utils.resilience import get_shutdown_coordinator, GracefulShutdown
from middleware.error_handler import ErrorHandlingMiddleware
from middleware.auth import APIKeyAuthMiddleware
from middleware.rate_limiter import RateLimitMiddleware
from middleware.security_headers import SecurityHeadersMiddleware, InputValidationMiddleware
from middleware.request_tracing import RequestTracingMiddleware
from monitoring.health_monitor import initialize_health_monitor, get_health_monitor
from config import config
from config.loader import get_config

# Load environment variables from .env file
load_dotenv()

# Default configuration constants for LLM request logging
DEFAULT_BATCH_SIZE = 20
DEFAULT_FLUSH_INTERVAL_SECONDS = 5.0

# Setup logging with Windows compatibility
logger = setup_logging(
    log_level=config.get("LOG_LEVEL", "INFO"),
    enable_structured_logging=False  # Disable structured logging for Windows console compatibility
)

# Attach the run-context filter to the root logger so every record
# emitted while a scraper run is active carries run_id/worker_id for
# log correlation. See observability/run_context.py for the contextvars
# stack and observability/log_filter.py for the filter itself.
from observability.log_filter import RunContextLogFilter as _RunContextLogFilter

_run_context_filter = _RunContextLogFilter()
logging.getLogger().addFilter(_run_context_filter)
for _handler in logging.getLogger().handlers:
    _handler.addFilter(_run_context_filter)

# Global service status tracking
service_status = {
    "capture_retry_service": False,
    "vector_service": False,
    "enrichment_stream_consumer": False,
    "learning_rules_consumer": False,
    "semantic_intelligence": False,
    "adaptive_learning": False,
    "quality_predictor": False,
    "scheduler_service": False,
    "production_optimizer": False,
    "testing_system": False,
    "health_monitor": False,
    "llm_client": False,
    "proxy_service": False,
    "redis_streams": False
}

# CRITICAL: Track when service initialization is complete
# The health endpoint should return 503 until this is True
# This prevents ASP.NET from thinking the service is ready when it's still initializing
_initialization_complete: bool = False
_initialization_start_time: Optional[datetime] = None

def is_initialization_complete() -> bool:
    """Check if the service has completed initialization."""
    return _initialization_complete

def get_initialization_start_time() -> Optional[datetime]:
    """Get when initialization started (for calculating uptime during init)."""
    return _initialization_start_time

shutdown_event = asyncio.Event()
_shutdown_coordinator: GracefulShutdown = get_shutdown_coordinator()


def signal_handler(signum: int, frame: Optional[FrameType]) -> None:
    """Handle shutdown signals"""
    logger.info(f"Received signal {signum}, initiating graceful shutdown...")
    shutdown_event.set()
    # Also set the shutdown coordinator's event
    try:
        loop = asyncio.get_running_loop()
        loop.call_soon_threadsafe(lambda: asyncio.ensure_future(_shutdown_coordinator.initiate_shutdown()))
    except RuntimeError:
        pass  # No running loop — shutdown_event.set() is sufficient


# Register signal handlers
signal.signal(signal.SIGTERM, signal_handler)
signal.signal(signal.SIGINT, signal_handler)

def is_production_mode() -> bool:
    """Detect if running in production mode"""
    return config.is_production()


def is_shutting_down() -> bool:
    """Check if the service is in the process of shutting down."""
    return _shutdown_coordinator.is_shutting_down


def get_shutdown_status() -> Dict[str, Any]:
    """Get current shutdown status."""
    return _shutdown_coordinator.get_status()

def should_fail_on_missing_services() -> bool:
    """Determine if service should fail when dependencies are missing.
    Always fail on missing services unless in test mode (fail-fast behavior)."""
    return not config.is_test_mode()

async def graceful_service_init(
    service_name: str,
    init_func: Callable[..., Any],
    *args: Any,
    critical: bool = False,
    **kwargs: Any,
) -> bool:
    """Initialize a service with graceful degradation.

    Args:
        service_name: Human-readable name for logging.
        init_func: Async or sync callable that returns True on success.
        critical: If True, failure crashes the app even in non-test mode.
            If False (default), failure only logs a warning and disables the feature.
    """
    try:
        logger.info(f"Initializing {service_name}...")

        if asyncio.iscoroutinefunction(init_func):
            success = await init_func(*args, **kwargs)
        else:
            success = init_func(*args, **kwargs)

        if success:
            logger.debug(f"{service_name} initialized")
            service_status[service_name.lower().replace(" ", "_")] = True
            return True
        else:
            logger.warning(f"{service_name} initialization failed - feature disabled")
            if critical and should_fail_on_missing_services():
                raise Exception(f"{service_name} initialization failed in strict mode")
            return False

    except ImportError as e:
        logger.warning(f"{service_name} dependencies not available: {e} - feature disabled")
        if critical and should_fail_on_missing_services():
            raise
        return False
    except Exception as e:
        logger.error(f"{service_name} initialization error: {e}")
        if critical and should_fail_on_missing_services():
            raise
        return False

# Service initialization helper functions
async def _init_capture_retry_service() -> bool:
    """Initialize the capture retry service for resilient capture submissions."""
    try:
        from services.capture_retry_service import get_capture_retry_service
        retry_service = get_capture_retry_service()
        await retry_service.start()
        logger.debug("Capture retry service initialized")
        return True
    except ImportError as e:
        logger.warning(f"Capture retry service dependencies not available: {e}")
        return False
    except Exception as e:
        logger.error(f"Capture retry service initialization failed: {e}")
        return False


async def _init_vector_service() -> bool:
    """
    Initialize vector service with retry for Qdrant connection.

    Uses the already-confirmed service status from wait_for_services() rather
    than force-rechecking, which would reset the status tracker and cause
    spurious "service not available" warnings. Only re-checks on retry if
    the first initialization attempt fails.

    In TEST MODE, skips retries since Qdrant is not available.
    """
    # In TEST MODE, Qdrant is not available - skip retries entirely
    if config.is_test_mode():
        logger.debug("TEST MODE: Skipping vector service initialization (Qdrant unavailable)")
        return False

    startup_retry = get_config().startup_retry
    max_retries = startup_retry.max_retries
    retry_delay = startup_retry.retry_delay_seconds

    for attempt in range(max_retries):
        # On first attempt, trust the service status already confirmed by
        # wait_for_services() in the startup sequence. Only force-recheck
        # on retries where the previous attempt actually failed.
        if attempt > 0:
            config.refresh_service_status(force_recheck=True)

        if not config.is_service_available('qdrant'):
            if attempt < max_retries - 1:
                logger.info(
                    f"Qdrant not available yet, retrying in {retry_delay}s "
                    f"(attempt {attempt + 1}/{max_retries})"
                )
                await asyncio.sleep(retry_delay)
                continue
            else:
                logger.warning(
                    "Qdrant not available after retries - "
                    "vector service will use in-memory mode"
                )

        try:
            from services.vector_service import initialize_vector_service
            return await initialize_vector_service()
        except ImportError as e:
            logger.warning(f"Vector service dependencies not available: {e}")
            return False
        except Exception as e:
            if attempt < max_retries - 1:
                logger.warning(f"Vector service init failed: {e}, retrying...")
                await asyncio.sleep(retry_delay)
            else:
                logger.error(
                    f"Vector service initialization failed after "
                    f"{max_retries} attempts: {e}"
                )
                return False

    return False


async def _init_semantic_intelligence() -> bool:
    """
    Initialize semantic components.

    This should be called AFTER vector service initialization.
    Components will work with or without Qdrant - they use sklearn for clustering.
    """
    try:
        from api.semantic_api import initialize_semantic_components
        success = initialize_semantic_components()

        if success:
            logger.info("Semantic components initialized successfully")
        else:
            logger.warning("Semantic initialization returned False")

        return success

    except ImportError as e:
        logger.warning(f"Semantic dependencies not available: {e}")
        return False
    except Exception as e:
        logger.error(f"Error initializing semantic components: {e}", exc_info=True)
        return False


async def _init_semantic_routes_service() -> bool:
    """
    Initialize the semantic routes service (for CF endpoints).

    This service is separate from semantic_api components and must be initialized
    for collaborative filtering endpoints to work.
    """
    try:
        from api.semantic_routes import initialize_semantic_service
        success = await initialize_semantic_service()

        if success:
            logger.info("Semantic routes service (CF) initialized successfully")
        else:
            logger.warning("Semantic routes service initialization returned False")

        return success

    except ImportError as e:
        logger.warning(f"Semantic routes dependencies not available: {e}")
        return False
    except Exception as e:
        logger.error(f"Error initializing semantic routes service: {e}", exc_info=True)
        return False

async def _init_adaptive_learning() -> bool:
    """Initialize adaptive learning system"""
    try:
        from adaptive.integration_manager import initialize_adaptive_integration
        return await initialize_adaptive_integration()
    except ImportError as e:
        logger.warning(f"Adaptive learning dependencies not available: {e}")
        return False

async def _init_quality_predictor() -> bool:
    """Initialize quality predictor"""
    try:
        from ml.quality_predictor import initialize_quality_predictor
        from services.vector_service import get_vector_service
        from vector.pattern_learning_service import get_pattern_learning_service
        
        # Only initialize if vector service is available
        if not service_status.get("vector_service", False):
            logger.warning("Quality predictor requires vector service - skipping")
            return False
        
        return await initialize_quality_predictor(
            vector_service=get_vector_service(),
            pattern_learning=get_pattern_learning_service()
        )
    except ImportError as e:
        logger.warning(f"Quality predictor dependencies not available: {e}")
        return False

async def _init_scheduler_service() -> bool:
    """Initialize the Redis-backed task scheduler service"""
    try:
        from services.scheduler_service import initialize_scheduler_service
        return await initialize_scheduler_service()
    except ImportError as e:
        logger.warning(f"Scheduler service dependencies not available: {e}")
        return False
    except Exception as e:
        logger.error(f"Scheduler service initialization error: {e}")
        return False

async def _init_production_optimizer() -> bool:
    """Initialize production optimizer"""
    try:
        from optimization.production_optimizer import initialize_production_optimizer
        from adaptive.learning_orchestrator import get_global_orchestrator
        from ml.quality_predictor import get_quality_predictor
        from services.scheduler_service import get_scheduler_service

        return await initialize_production_optimizer(
            orchestrator=get_global_orchestrator() if service_status.get("adaptive_learning", False) else None,
            scheduler=get_scheduler_service() if service_status.get("scheduler_service", False) else None,
            predictor=get_quality_predictor() if service_status.get("quality_predictor", False) else None,
            monitor=None     # Will be integrated with monitoring system
        )
    except ImportError as e:
        logger.warning(f"Production optimizer dependencies not available: {e}")
        return False

async def _init_testing_system(app: FastAPI) -> bool:
    """Initialize testing system (development only)"""
    try:
        from testing.platform_test_runner import PlatformTestRunner
        from adaptive.learning_orchestrator import get_global_orchestrator
        from ml.quality_predictor import get_quality_predictor
        from services.scheduler_service import get_scheduler_service

        test_suite = PlatformTestRunner(
            orchestrator=get_global_orchestrator() if service_status.get("adaptive_learning", False) else None,
            scheduler=get_scheduler_service() if service_status.get("scheduler_service", False) else None,
            predictor=get_quality_predictor() if service_status.get("quality_predictor", False) else None,
            graph_evolution=None
        )
        
        # Store test suite globally for access via API endpoints
        app.state.test_suite = test_suite
        return True
    except ImportError as e:
        logger.warning(f"Testing system dependencies not available: {e}")
        return False

async def _init_health_monitor() -> bool:
    """Initialize health monitoring system"""
    try:
        return await initialize_health_monitor()
    except ImportError as e:
        logger.warning(f"Health monitor dependencies not available: {e}")
        return False

async def _init_llm_transport() -> bool:
    """
    Initialize the transport singleton with multi-server support and retry logic.

    The transport handles config loading, balancer init, health monitoring,
    and cloud provider setup. Model loads lazily on first actual LLM request.

    In TEST MODE, skips retries since LLM service is not available.
    """
    # In TEST MODE, LLM service is not available - skip retries entirely
    if config.is_test_mode():
        logger.debug("TEST MODE: Skipping transport initialization (LLM service unavailable)")
        return False

    startup_retry = get_config().startup_retry
    max_retries = startup_retry.max_retries
    retry_delay = startup_retry.retry_delay_seconds

    for attempt in range(max_retries):
        # Refresh service status with HTTP-level health check
        config.refresh_service_status(force_recheck=True)

        if not config.is_service_available('llm'):
            if attempt < max_retries - 1:
                logger.info(
                    f"LLM service not available yet, retrying in {retry_delay}s "
                    f"(attempt {attempt + 1}/{max_retries})"
                )
                await asyncio.sleep(retry_delay)
                continue
            else:
                # LLM unreachable but we still init the transport so the
                # balancer/health-monitor scaffolding exists. The config
                # poller's recovery hook will call reconfigure_transport()
                # once the backend comes online.
                logger.warning(
                    "LLM service not reachable at boot — transport will "
                    "initialize with zero servers and recover on next "
                    "successful config poll"
                )

        try:
            await ensure_transport_ready()

            # Initialize request logger for full observability. The transport's
            # LoggingMiddleware lazy-resolves this via ``get_llm_request_logger()``
            # on every call, so as soon as ``set_llm_request_logger`` runs here
            # every subsequent chat/embed/vision/tool call is audit-logged.
            try:
                from integrations.aspnet_http_client import get_aspnet_http_client
                from integrations.llm_request_logger import (
                    LlmRequestLogger,
                    set_llm_request_logger,
                )

                aspnet_client = get_aspnet_http_client()
                if aspnet_client:
                    request_logger = LlmRequestLogger(
                        aspnet_client=aspnet_client,
                        batch_size=DEFAULT_BATCH_SIZE,
                        flush_interval_seconds=DEFAULT_FLUSH_INTERVAL_SECONDS,
                        enabled=True
                    )
                    await request_logger.start_flush_loop()
                    set_llm_request_logger(request_logger)
                    # Stash so cleanup can stop it.
                    global _request_logger_singleton
                    _request_logger_singleton = request_logger
                    logger.info("LLM request logging enabled (flush every %ss, batch %d)",
                                DEFAULT_FLUSH_INTERVAL_SECONDS, DEFAULT_BATCH_SIZE)

                    # Set request logger on VisionClient for vision operation observability
                    try:
                        from api.vision_endpoints import set_vision_request_logger
                        set_vision_request_logger(request_logger)
                        logger.debug("VisionClient request logging enabled")
                    except Exception as vision_logger_error:
                        logger.debug(f"Could not set request logger on VisionClient: {vision_logger_error}")
                else:
                    logger.warning("AspNetClient not available - request logging disabled")
            except Exception as e:
                logger.warning(f"Request logger initialization failed: {e}")

            return True
        except Exception as e:
            if attempt < max_retries - 1:
                logger.warning(f"Transport init failed: {e}, retrying...")
                await asyncio.sleep(retry_delay)
            else:
                logger.warning(f"Transport initialization failed after {max_retries} attempts: {e}")
                return False

    return False


# Set by _init_llm_transport so _cleanup_llm_transport can stop it.
_request_logger_singleton: Optional[Any] = None

async def _init_proxy_service() -> bool:
    """
    Initialize the proxy service for routing scraper requests through proxy providers.
    Loads proxy configuration from the database and sets up metrics reporting.
    """
    try:
        from integrations.proxy_service import get_proxy_service_async

        proxy_service = await get_proxy_service_async()

        if proxy_service.is_enabled:
            status = await proxy_service.get_status()
            active_provider = status.get("active_provider", {})
            provider_name = active_provider.get("name", "Unknown") if active_provider else "None"
            logger.debug(f"Proxy service initialized with provider: {provider_name}")
            return True
        else:
            logger.debug("Proxy service disabled or no providers configured")
            return True  # Still return True since it initialized successfully (just disabled)

    except Exception as e:
        logger.warning(f"Proxy service initialization failed: {e}")
        return False

async def _init_redis_streams(app: FastAPI) -> bool:
    """Initialize Redis Streams publisher for dual-write event publishing.

    Creates a ``RedisStreamPublisher`` backed by the configured REDIS_URL
    and stores it on ``app.state.stream_publisher`` so routes and services
    can access it. In test mode or when Redis is unavailable the publisher
    is set to ``None`` and scraping continues via HTTP callbacks only.
    """
    try:
        import redis.asyncio as aioredis
        from streams import RedisStreamPublisher

        redis_url = config.get("REDIS_URL", "")
        if not redis_url:
            logger.warning("REDIS_URL not configured - Redis Streams publisher disabled")
            app.state.stream_publisher = None
            return False

        from config.redis_client import create_async_redis

        # Resilient client (health-check + retry_on_timeout + keepalive) so the
        # Streams publisher rides through transient CPU/Redis stalls instead of
        # surfacing read timeouts to every publish.
        redis_client = create_async_redis(
            redis_url,
            decode_responses=True,
        )
        # Verify connectivity
        await redis_client.ping()

        publisher = RedisStreamPublisher(redis_client)
        await publisher.initialize_streams()

        app.state.stream_publisher = publisher
        logger.info("Redis Streams publisher initialized successfully")
        return True

    except Exception as e:
        logger.warning("Redis Streams publisher initialization failed: %s - dual-write disabled", e)
        app.state.stream_publisher = None
        return False


# Service cleanup helper functions
async def _cleanup_capture_retry_service() -> None:
    """Cleanup capture retry service"""
    try:
        from services.capture_retry_service import shutdown_capture_retry_service
        await shutdown_capture_retry_service()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)


async def _cleanup_vector_service() -> None:
    """Cleanup vector service"""
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if hasattr(vector_service, 'cleanup'):
            await vector_service.cleanup()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)


async def _cleanup_adaptive_learning() -> None:
    """Cleanup adaptive learning orchestrator"""
    try:
        from adaptive.learning_orchestrator import get_global_orchestrator
        orchestrator = get_global_orchestrator()
        if hasattr(orchestrator, 'shutdown'):
            await orchestrator.shutdown()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)

async def _cleanup_quality_predictor() -> None:
    """Cleanup quality predictor"""
    try:
        from ml.quality_predictor import get_quality_predictor
        predictor = get_quality_predictor()
        if hasattr(predictor, 'cleanup'):
            await predictor.cleanup()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)

async def _cleanup_scheduler_service() -> None:
    """Cleanup scheduler service"""
    try:
        from services.scheduler_service import get_scheduler_service
        scheduler = get_scheduler_service()
        if hasattr(scheduler, 'cleanup'):
            await scheduler.cleanup()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)

async def _cleanup_production_optimizer() -> None:
    """Cleanup production optimizer"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        if hasattr(optimizer, 'cleanup'):
            await optimizer.cleanup()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)

async def _cleanup_health_monitor() -> None:
    """Cleanup health monitor"""
    try:
        from monitoring import get_health_monitor
        health_monitor = get_health_monitor()
        if hasattr(health_monitor, 'shutdown'):
            await health_monitor.shutdown()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)

async def _cleanup_llm_transport() -> None:
    """Cleanup transport singleton, request logger, and related background tasks."""
    try:
        global _request_logger_singleton
        if _request_logger_singleton is not None:
            logger.info("Stopping LLM request logger...")
            await _request_logger_singleton.stop_flush_loop()
            _request_logger_singleton = None
            try:
                # Best-effort cleanup during shutdown — clearing the
                # module-level request-logger reference can fail if the
                # module reimport races teardown; swallowed because the
                # outer handler already records the broader cleanup.
                from integrations.llm_request_logger import set_llm_request_logger
                set_llm_request_logger(None)
            except Exception:
                pass
    except Exception as e:
        logger.debug(f"Request logger cleanup: {e}")

    try:
        await shutdown_transport()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)

    # Close every kind-tuned client in the process-wide HTTP pool.
    try:
        from transport.http_pool import close_all as _close_http_pool
        await _close_http_pool()
    except Exception as exc:  # Best-effort cleanup during shutdown
        logger.debug("shutdown cleanup step failed: %s", exc)

async def _cleanup_proxy_service() -> None:
    """Cleanup proxy service and flush final metrics"""
    try:
        from integrations.proxy_service import get_proxy_service
        proxy_service = get_proxy_service()
        if proxy_service and proxy_service.is_initialized:
            logger.info("Shutting down proxy service...")
            await proxy_service.shutdown()
    except Exception as e:
        logger.debug(f"Proxy service cleanup: {e}")

@asynccontextmanager
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    """Application lifespan manager for startup and shutdown events."""
    global _initialization_complete, _initialization_start_time

    _initialization_start_time = datetime.now(timezone.utc)
    _initialization_complete = False  # Ensure we start as not ready

    logger.info("=" * 60)
    logger.info("Starting Python Scraper Service...")
    logger.info("=" * 60)

    # Check if running in TEST MODE
    is_test_mode = config.is_test_mode()
    if is_test_mode:
        logger.info("TEST MODE: Service will start with mock configuration")
        logger.info("TEST MODE: External services (LLM, Qdrant, Redis, etc.) are DISABLED")

    # Load configuration from database FIRST (single source of truth)
    # Only ASPNET_BASE_URL and PYTHON_SCRAPER_API_KEY come from environment
    # In TEST MODE: Uses mock configuration instead
    logger.info("Loading configuration...")
    _config_loaded_from_db = False
    try:
        if is_test_mode:
            await config.load_from_database()
            logger.debug("TEST MODE configuration loaded")
            _config_loaded_from_db = True
        else:
            # Backend is required before we come up — the compose healthcheck
            # gate ensures it's reachable. No more disk-snapshot degraded mode
            # (it masked real failures for hours). If the call raises, we
            # exit and compose restarts us.
            # 10 retries × 30s timeout × ~3s exponential backoff = ~5 min
            # total bootstrap budget. Matches backend's worst-case cold-start
            # window on a busy system and still fails fast enough that
            # compose's on-failure:5 restart policy has useful retries left
            # before hitting its own cap.
            _config_loaded_from_db = await config.load_from_database_or_fallback(quick_retries=10)
            if _config_loaded_from_db:
                logger.debug("Configuration loaded from database")
            else:
                # load_from_database_or_fallback now raises on failure, but
                # TEST_MODE still returns False — treat that as success.
                logger.debug("Configuration loaded in test mode")
    except Exception as e:
        if is_test_mode:
            logger.warning(f"TEST MODE: Config load failed, using defaults: {e}")
        else:
            logger.critical(f"FATAL: Failed to load configuration from database: {e}")
            logger.critical("Service cannot start without database configuration.")
            logger.critical("Ensure .NET backend is running and accessible at ASPNET_BASE_URL")
            raise SystemExit(1)

    # ─────────────────────────────────────────────────────────────────────
    # T-0269: AntiBotConfig fail-fast
    # Per CLAUDE.md, all anti-bot knobs are sourced from the single-row
    # AntiBotConfiguration DB entity. If that row is missing at startup,
    # silently falling back to defaults masks a deployment misconfig — so
    # we explicitly probe the loaded config and SystemExit(1) when the
    # anti_bot section is absent or unreadable. PYTHON_TEST_MODE bypasses
    # this gate (mock config has no DB row).
    if not is_test_mode:
        try:
            from config.loader import get_config as _get_bootstrap_config
            _bootstrap = _get_bootstrap_config()
            _anti_bot_section = getattr(_bootstrap, "anti_bot", None)
            if _anti_bot_section is None:
                logger.critical(
                    "FATAL: AntiBotConfiguration DB row is missing — the "
                    "single-row anti-bot config is required at startup. "
                    "Seed the AntiBotConfiguration table on the .NET backend "
                    "before bringing the scraper up."
                )
                raise SystemExit(1)
            logger.debug("AntiBotConfiguration loaded from database")
        except SystemExit:
            raise
        except Exception as _anti_bot_err:
            logger.critical(
                "FATAL: AntiBotConfiguration could not be loaded: %s. "
                "Seed/repair the AntiBotConfiguration row on the .NET "
                "backend before bringing the scraper up.",
                _anti_bot_err,
            )
            raise SystemExit(1)
    # ─────────────────────────────────────────────────────────────────────

    logger.debug(f"LLM Model: {config.get('LLM_MODEL', 'NOT CONFIGURED')}")
    logger.debug(f"LLM URL: {config.get('LLM_URL', 'NOT CONFIGURED')}")
    logger.debug(f"LLM Timeout: {config.get('LLM_TIMEOUT', '60')}s")
    logger.debug(f"Quality Threshold: {config.get('SAILBOAT_QUALITY_THRESHOLD', '50.0')}%")
    logger.info("=" * 60)
    logger.info(f"Production mode: {is_production_mode()}")
    if is_test_mode:
        logger.info("TEST MODE: Enabled")

    # Determine if we should skip backend-dependent initialization
    _skip_backend_init = is_test_mode or config.is_using_fallback_config()

    # Initialize LoadBalancer with config from database (for concurrency limits)
    # Skip in test mode (backend not available)
    if _skip_backend_init:
        logger.debug("Skipping LoadBalancer database config (test mode)")
    else:
        try:
            from integrations.load_balancer import get_load_balancer, OperationType
            lb = get_load_balancer()
            await lb.load_config()
            from transport.transport_lifecycle import get_active_router
            router = get_active_router()
            llm_worker_count = router.worker_count() if router else 0
            logger.debug(f"LoadBalancer initialized: strategy={lb._strategy.value}, "
                       f"scraping_limit={lb._limits.get(OperationType.SCRAPING)}, "
                       f"llm_workers={llm_worker_count}")
        except Exception as e:
            logger.warning(f"LoadBalancer initialization failed: {e} - using defaults")

    # Start config polling service (fallback for webhook failures)
    # Skip in test mode (backend not available)
    if _skip_backend_init:
        logger.debug("Skipping config polling service (test mode)")
    else:
        try:
            from integrations.config_polling import start_config_polling
            await start_config_polling(poll_interval_seconds=60)
            logger.debug("Config polling service started (60s interval)")
        except Exception as e:
            logger.warning(f"Config polling service failed to start: {e}")

    # Initialize tool calling configuration asynchronously
    # This preloads from database so properties don't need to make blocking HTTP calls
    if _skip_backend_init:
        logger.debug("Skipping tool config async initialization (test mode)")
    else:
        try:
            from tools.definitions import init_tool_config_async
            await init_tool_config_async()
        except Exception as e:
            logger.warning(f"Tool config async init failed: {e} - will use sync fallback")

    # Service discovery and availability check with HTTP-level health checks
    # This replaces the TCP socket checks which can succeed before apps are ready
    if not _skip_backend_init:
        logger.info("Waiting for external services to become available...")
        available_services = await config.wait_for_services(
            max_wait=30.0,
            required_services=[],  # No services are strictly required
            optional_services=['qdrant', 'redis', 'llm', 'flaresolverr']
        )
    else:
        # In test mode, skip waiting for services
        config.refresh_service_status()
        available_services = config.get_service_status()
    logger.info(f"Service discovery results: {available_services}")
    
    # Initialize services with graceful degradation

    # Initialize capture retry service (for resilient capture submissions)
    await graceful_service_init("capture_retry_service", _init_capture_retry_service)

    # Initialize LLM transport BEFORE vector service — the vector service's embedding
    # test needs the LLM server balancer to be populated with servers
    await graceful_service_init("llm_client", _init_llm_transport)

    # Initialize vector service (depends on LLM balancer for embedding route chain)
    await graceful_service_init("vector_service", _init_vector_service)

    # Initialize proxy service (for routing requests through proxy providers)
    await graceful_service_init("proxy_service", _init_proxy_service)

    # Initialize Redis Streams publisher for dual-write event publishing
    # Skip in test mode (no external services)
    if not _skip_backend_init:
        await graceful_service_init("redis_streams", _init_redis_streams, app)
    else:
        app.state.stream_publisher = None
        logger.debug("Skipping Redis Streams publisher (test mode)")

    # Initialize PipelineStateManager with Redis if available
    _pipeline_redis = None
    publisher = getattr(app.state, "stream_publisher", None)
    if publisher is not None:
        _pipeline_redis = publisher._redis
    initialize_pipeline_state_manager(redis_client=_pipeline_redis)
    logger.debug("PipelineStateManager initialized (redis=%s)", _pipeline_redis is not None)

    # Install the process-global CallbackPublisher (stream-only callback surface).
    # When Redis is unavailable (test mode / startup failure) the publisher is
    # left unset and every call site's best-effort ``if publisher:`` check
    # degrades to a no-op. HTTP-only interactions still work via the
    # AspNetHttpClient singleton.
    if getattr(app.state, "stream_publisher", None) is not None:
        try:
            from integrations.callback_publisher import (
                CallbackPublisher,
                set_callback_publisher,
            )
            set_callback_publisher(CallbackPublisher(app.state.stream_publisher))
            logger.debug("CallbackPublisher installed (Redis Streams)")
        except Exception as e:
            logger.warning("Failed to install CallbackPublisher: %s", e)

    # Install the LLM activity observer onto the router so every
    # request lifecycle event lands on the ``llm:activity`` Redis stream
    # for the .NET LlmActivityStreamConsumerService to fan out. Token
    # chunks are batched at 100ms windows by TokenBatcher to avoid Redis
    # saturation under high TPS.
    #
    # Also installs LlmCancellationSignal — the QueuedServerWorker polls
    # ``llm:cancel:{request_id}`` before each HTTP dispatch so the admin
    # UI's per-request cancel button is honored mid-stream.
    app.state.helm_observer = None
    app.state.helm_token_batcher = None
    publisher = getattr(app.state, "stream_publisher", None)
    if publisher is not None:
        try:
            from transport.observability import (
                LlmCancellationSignal,
                TokenBatcher,
                set_llm_cancellation_signal,
                set_observer,
            )
            from transport.observability.activity_publisher import RedisStreamObserver

            helm_observer = RedisStreamObserver(publisher._redis)
            await helm_observer.start()

            token_batcher = TokenBatcher(observer=helm_observer)
            token_batcher.start_loop()

            set_observer(helm_observer)
            set_llm_cancellation_signal(LlmCancellationSignal(publisher._redis))
            app.state.helm_observer = helm_observer
            app.state.helm_token_batcher = token_batcher
            logger.info("LLM activity observer + cancellation signal installed (stream=llm:activity)")
        except Exception as e:
            logger.warning("Failed to install LLM activity observer: %s", e)
    else:
        logger.debug("LLM activity observer skipped — no Redis publisher")

    # Start the enrichment-request stream consumer. This is the Python end of
    # the ``enrichment:requests`` → ``enrichment:results`` contract with .NET.
    app.state.enrichment_shutdown_event = asyncio.Event()
    app.state.enrichment_consumer_task = None
    publisher = getattr(app.state, "stream_publisher", None)
    if publisher is not None:
        try:
            from streams.enrichment_stream_consumer import run as run_enrichment_consumer
            app.state.enrichment_consumer_task = asyncio.create_task(
                run_enrichment_consumer(
                    publisher._redis,
                    app.state.enrichment_shutdown_event,
                )
            )
            service_status["enrichment_stream_consumer"] = True
            logger.info("Enrichment stream consumer started")
        except Exception as e:
            logger.error("Failed to start enrichment stream consumer: %s", e)
    else:
        logger.warning(
            "Redis publisher unavailable — enrichment stream consumer NOT started"
        )

    # Start the learning-rules stream consumer (python-rules-mirror group).
    # Drives AdaptiveRulesCache.invalidate_rule() on rule_deactivated /
    # rule_metric_updated envelopes published by .NET's optimizer.
    app.state.learning_rules_shutdown_event = asyncio.Event()
    app.state.learning_rules_consumer_task = None
    if publisher is not None:
        try:
            from streams.learning_rules_consumer import run as run_learning_rules_consumer
            app.state.learning_rules_consumer_task = asyncio.create_task(
                run_learning_rules_consumer(
                    publisher._redis,
                    app.state.learning_rules_shutdown_event,
                )
            )
            service_status["learning_rules_consumer"] = True
            logger.info("Learning rules stream consumer started")
        except Exception as e:
            logger.error("Failed to start learning rules consumer: %s", e)
    else:
        logger.warning(
            "Redis publisher unavailable — learning rules consumer NOT started"
        )

    # Initialize semantic intelligence components (depends on vector service)
    await graceful_service_init("semantic_intelligence", _init_semantic_intelligence)

    # Initialize semantic routes service (for CF endpoints) - depends on semantic intelligence
    await graceful_service_init("semantic_cf_service", _init_semantic_routes_service)

    # Initialize adaptive learning system
    await graceful_service_init("adaptive_learning", _init_adaptive_learning)
    
    # Initialize quality predictor
    await graceful_service_init("quality_predictor", _init_quality_predictor)

    # Initialize scheduler service (Redis-backed task scheduling)
    await graceful_service_init("scheduler_service", _init_scheduler_service)

    # Initialize production optimizer (uses scheduler if available)
    await graceful_service_init("production_optimizer", _init_production_optimizer)
    
    # Initialize health monitor (always enabled for monitoring)
    await graceful_service_init("health_monitor", _init_health_monitor)
    
    # Initialize testing system (only in development/testing mode)
    if config.get_bool("ENABLE_TESTING", False) and not is_production_mode():
        await graceful_service_init("testing_system", _init_testing_system, app)
    
    # Log final service status
    enabled_services = [name for name, status in service_status.items() if status]
    disabled_services = [name for name, status in service_status.items() if not status]
    
    logger.info("Python scraper service started")
    logger.debug(f"Enabled services: {enabled_services}")
    if disabled_services:
        logger.warning(f"Disabled services: {disabled_services}")

    # Core Crawl4AI engine is always available
    logger.debug("Core scraping engine (Crawl4AI) is ready")

    # CRITICAL: Refresh service status AFTER services have connected
    # The initial check at startup happens BEFORE services connect, so it shows them as unavailable
    # This refresh picks up the actual connection status after initialization
    # In TEST MODE or DEGRADED MODE, skip the force recheck (no external services to check)
    if not _skip_backend_init:
        config.refresh_service_status(force_recheck=True)
    final_service_status = config.get_service_status()
    logger.debug(f"Final service status: {final_service_status}")

    # CRITICAL: Mark initialization as complete
    # Health endpoint will now return 200 instead of 503
    _initialization_complete = True
    logger.info("Service initialization complete")

    # AntiBot import guard: scan sys.modules once and warn on any
    # non-AntiBot module that pulled in requests/httpx/aiohttp/urllib.request.
    try:
        from integrations.anti_bot.check_direct_fetches import scan_imported_modules
        scan_imported_modules()
    except Exception as e:  # Best-effort guard — never crash startup.
        logger.debug(f"AntiBot import guard scan failed: {e}")

    # Reset any stale circuit-breaker state carried over from a previous
    # run. The .NET ScraperHealthMonitorService historically routed its
    # startup sweep through FlareSolverr; failures from that sweep wedged
    # breakers OPEN for every protected domain (yachtworld /
    # sailboatlistings / boattrader / sailboatdata) which then blocked
    # real scrapes for the next 60s. Probe path no longer feeds the
    # breakers, but the registry is rebuilt lazily so this only fires
    # if some other code path has already touched it. Safe + cheap
    # otherwise. Best-effort — never crash startup.
    try:
        from integrations.anti_bot.builder import _global_fetcher as _existing_fetcher
        if _existing_fetcher is not None:
            await _existing_fetcher._circuit.reset_all()
            logger.info("Reset all anti-bot circuit breakers on startup")
    except Exception as e:
        logger.debug(f"Startup circuit-breaker reset skipped: {e}")

    # Start fixture pipeline auto-run in background (captures HTML + extracts seed data)
    # This runs asynchronously so it doesn't block service startup.
    #
    # CRITICAL: skip in E2E. The pipeline is a multi-hour LLM-bound
    # extraction job (258 fixtures × ~3min/each on Qwen3.5-9B CPU). It
    # saturates the managed e2e-text llama-server, so any test scenario
    # whose page touches an LLM-driven endpoint (recommendations,
    # market sentiment, dashboard) blocks behind the extraction queue
    # for minutes. The watchdog kills the suite long before it
    # finishes. The fixture pipeline is for offline seed-data
    # generation, never exercised by E2E scenarios.
    fixture_pipeline_disabled = os.getenv("FIXTURE_PIPELINE_DISABLED", "").lower() in ("1", "true", "yes")
    if not is_test_mode and not fixture_pipeline_disabled:
        start_auto_pipeline()
        # Addendum 8 L2: background poller keeps the fixture /status endpoint
        # fast by pre-probing flaresolverr + LLM every 10s. Without this,
        # every admin /status poll did two sequential 5s-timeout HTTP calls
        # and the .NET dashboard saw "Request to Python service timed out".
        start_service_cache_poller()

    # If running with fallback config, start background task to load real config
    _config_retry_task = None
    if config.is_using_fallback_config():
        logger.info("Starting background config retry task (every 30s)")
        _config_retry_task = asyncio.create_task(config.retry_load_from_database(interval=30.0))

    yield

    # Cancel background config retry if still running
    if _config_retry_task is not None and not _config_retry_task.done():
        _config_retry_task.cancel()
        try:
            await _config_retry_task
        except asyncio.CancelledError:
            pass

    # Trigger graceful shutdown using the coordinator
    logger.info("=" * 60)
    logger.info("Initiating graceful shutdown...")
    logger.info("=" * 60)

    # Cancel fixture pipeline background task if still running
    cancel_auto_pipeline()

    # Stop enrichment stream consumer (before closing the shared Redis client)
    try:
        ev = getattr(app.state, "enrichment_shutdown_event", None)
        task = getattr(app.state, "enrichment_consumer_task", None)
        if ev is not None:
            ev.set()
        if task is not None:
            try:
                await asyncio.wait_for(task, timeout=10.0)
            except asyncio.TimeoutError:
                logger.warning("Enrichment stream consumer did not exit within 10s; cancelling")
                task.cancel()
                try:
                    await task
                except (asyncio.CancelledError, Exception):
                    pass
            logger.debug("Enrichment stream consumer stopped")
    except Exception as e:
        logger.debug(f"Enrichment stream consumer shutdown: {e}")

    # Stop learning_rules stream consumer.
    try:
        ev = getattr(app.state, "learning_rules_shutdown_event", None)
        task = getattr(app.state, "learning_rules_consumer_task", None)
        if ev is not None:
            ev.set()
        if task is not None:
            try:
                await asyncio.wait_for(task, timeout=10.0)
            except asyncio.TimeoutError:
                logger.warning("Learning rules consumer did not exit within 10s; cancelling")
                task.cancel()
                try:
                    await task
                except (asyncio.CancelledError, Exception):
                    pass
            logger.debug("Learning rules consumer stopped")
    except Exception as e:
        logger.debug(f"Learning rules consumer shutdown: {e}")

    # Stop the LLM activity observer + token batcher (before closing
    # the shared Redis client they sit on).
    try:
        helm_batcher = getattr(app.state, "helm_token_batcher", None)
        if helm_batcher is not None:
            await helm_batcher.stop()
            app.state.helm_token_batcher = None
        helm_observer = getattr(app.state, "helm_observer", None)
        if helm_observer is not None:
            await helm_observer.stop()
            app.state.helm_observer = None
            from transport.observability import (
                set_llm_cancellation_signal as _set_cancel,
                set_observer as _set_obs,
            )
            _set_obs(None)
            _set_cancel(None)
            logger.debug("LLM activity observer stopped")
    except Exception as e:
        logger.debug(f"LLM activity observer cleanup: {e}")

    # Close Redis Streams publisher (before other services)
    try:
        publisher = getattr(app.state, "stream_publisher", None)
        if publisher is not None:
            await publisher._redis.aclose()
            app.state.stream_publisher = None
            logger.debug("Redis Streams publisher closed")
    except Exception as e:
        logger.debug(f"Redis Streams publisher cleanup: {e}")

    # Stop config polling service first (before other services)
    try:
        from integrations.config_polling import stop_config_polling
        await stop_config_polling()
        logger.debug("Config polling service stopped")
    except Exception as e:
        logger.debug(f"Config polling cleanup: {e}")

    # Register cleanup callbacks with the shutdown coordinator
    # These will be called during shutdown and will wait for in-flight requests
    # Note: capture_retry_service is cleaned up first to flush pending retries
    cleanup_tasks = [
        ("capture_retry_service", _cleanup_capture_retry_service),
        ("health_monitor", _cleanup_health_monitor),
        ("production_optimizer", _cleanup_production_optimizer),
        ("scheduler_service", _cleanup_scheduler_service),
        ("quality_predictor", _cleanup_quality_predictor),
        ("adaptive_learning", _cleanup_adaptive_learning),
        ("proxy_service", _cleanup_proxy_service),
        ("llm_client", _cleanup_llm_transport),
        ("vector_service", _cleanup_vector_service)
    ]

    # Register all cleanup callbacks
    for service_name, cleanup_func in cleanup_tasks:
        if service_status.get(service_name, False):
            _shutdown_coordinator.register_callback(cleanup_func)

    # Initiate graceful shutdown - this will:
    # 1. Set the shutdown flag (new requests will be rejected)
    # 2. Run all registered cleanup callbacks
    # 3. Wait for in-flight requests to complete (with timeout)
    await _shutdown_coordinator.initiate_shutdown()

    # Additional cleanup logging
    shutdown_status = _shutdown_coordinator.get_status()
    if shutdown_status['in_flight_count'] > 0:
        logger.warning(f"Shutdown completed with {shutdown_status['in_flight_count']} requests still in-flight")
    else:
        logger.debug("All in-flight requests completed")

    logger.info("=" * 60)
    logger.info("Python Scraper Service shut down successfully.")
    logger.info("=" * 60)

# Create FastAPI app
app = FastAPI(
    title="Python Scraper Service",
    description="Microservice for web scraping and data extraction.",
    version="2.0.0",
    lifespan=lifespan
)

# Add middleware stack (order matters - tracing should be first, then security)
app.add_middleware(ErrorHandlingMiddleware)
app.add_middleware(RequestTracingMiddleware)
app.add_middleware(SecurityHeadersMiddleware)
app.add_middleware(InputValidationMiddleware)
app.add_middleware(RateLimitMiddleware)
app.add_middleware(APIKeyAuthMiddleware)
# CORS: Restrict origins in production, allow all in development
_cors_origins = ["*"]
if is_production_mode():
    # In production, only allow requests from the .NET backend
    _aspnet_base = os.environ.get(ConfigKeys.ASPNET_BASE_URL, "").rstrip("/")
    _cors_origins = [_aspnet_base] if _aspnet_base else []
    logger.info(f"CORS restricted to: {_cors_origins}")

app.add_middleware(
    CORSMiddleware,
    allow_origins=_cors_origins,
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

# Include health check API first (critical for service monitoring)
try:
    from api.health_check_api import router as health_router
    app.include_router(health_router, tags=["health"])
    logger.debug("Health check API loaded")
except ImportError as e:
    logger.warning(f"Health check API not available: {e} - using fallback")
except Exception as e:
    logger.error(f"Failed to load health check API: {e} - using fallback")

# Include API routers
app.include_router(crawl4ai_router, tags=["crawl4ai"])  # Already has prefix in router
app.include_router(llm_router, prefix="/api/v1/llm")
app.include_router(vision_router, prefix="/api/v1")  # Vision endpoints for image analysis
app.include_router(log_router, prefix="/api/v1/service")
app.include_router(monitoring_router, prefix="/api/v1")
app.include_router(optimization_router, prefix="/api/v1")
app.include_router(n8n_router, tags=["n8n-workflows"])  # Already has prefix in router
app.include_router(semantic_router, tags=["semantic"])  # Already has prefix in router
app.include_router(analysis_lifecycle_router, tags=["analysis-lifecycle"])  # Already has prefix in router
app.include_router(semantic_cf_router, tags=["semantic-cf"])  # Collaborative filtering routes - already has prefix
app.include_router(admin_router, tags=["admin"])  # Already has prefix in router
app.include_router(adaptive_learning_router, tags=["adaptive-learning"])  # Already has prefix in router
app.include_router(moderation_webhooks_router, tags=["moderation-webhooks"])  # Already has prefix in router
app.include_router(fixture_pipeline_router, tags=["fixture-pipeline"])  # Already has prefix in router
app.include_router(image_download_router, tags=["image-download"])  # Already has prefix in router
app.include_router(scraper_health_router, tags=["scraper-health"])  # Per-scraper reachability via real stack
app.include_router(anti_bot_router, tags=["anti-bot"])  # Anti-bot pipeline observability
app.include_router(atlas_router, tags=["atlas"])  # Atlas codex embedding + Bosun RAG - already has prefix

# Price-prediction ML endpoints (/ml/price-predict, /ml/price-model/retrain)
try:
    from ml.price_model.api import router as price_model_router
    app.include_router(price_model_router, prefix="/api/v1", tags=["ml-price"])
    logger.debug("Price-model ML router loaded")
except Exception as e:
    logger.warning(f"Price-model ML router unavailable: {e}")

# Add validation endpoints
@app.get("/api/v1/validation/status")
async def get_validation_status():
    """Get current validation status and service health"""
    try:
        health_monitor = get_health_monitor()
        health_status = await health_monitor.get_health_status("detailed")
        
        return {
            "validation_available": True,
            "health_status": health_status,
            "service_status": service_status,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Failed to get validation status: {e}")
        raise HTTPException(status_code=500, detail=f"Validation status error: {e}")

@app.post("/api/v1/validation/run")
async def run_end_to_end_validation():
    """Run end-to-end validation"""
    try:
        from validators.end_to_end_validator import run_validation
        
        logger.debug("Starting end-to-end validation via API")
        validation_report = await run_validation()
        
        # Convert to dict for JSON serialization
        report_dict = {
            "test_run_id": validation_report.test_run_id,
            "start_time": validation_report.start_time.isoformat(),
            "end_time": validation_report.end_time.isoformat() if validation_report.end_time else None,
            "total_duration_ms": validation_report.total_duration_ms,
            "total_tests": validation_report.total_tests,
            "passed_tests": validation_report.passed_tests,
            "failed_tests": validation_report.failed_tests,
            "warning_tests": validation_report.warning_tests,
            "skipped_tests": validation_report.skipped_tests,
            "overall_status": validation_report.overall_status.value,
            "results": [
                {
                    "test_name": r.test_name,
                    "category": r.category.value,
                    "status": r.status.value,
                    "duration_ms": r.duration_ms,
                    "message": r.message,
                    "details": r.details,
                    "timestamp": r.timestamp.isoformat(),
                    "error": r.error
                }
                for r in validation_report.results
            ],
            "summary": validation_report.summary
        }
        
        return report_dict
        
    except ImportError as e:
        logger.warning(f"End-to-end validation not available: {e}")
        raise HTTPException(status_code=501, detail="End-to-end validation not implemented")
    except Exception as e:
        logger.error(f"End-to-end validation failed: {e}")
        raise HTTPException(status_code=500, detail=f"Validation failed: {e}")

@app.get("/api/v1/validation/health-monitor")
async def get_health_monitor_status():
    """Get detailed health monitor status"""
    try:
        health_monitor = get_health_monitor()
        
        # Get health data
        basic_health = await health_monitor.get_health_status("basic")
        detailed_health = await health_monitor.get_health_status("detailed")
        performance_metrics = await health_monitor.get_performance_metrics(hours=1)
        recent_alerts = await health_monitor.get_alerts(hours=24)
        
        return {
            "basic_health": basic_health,
            "detailed_health": detailed_health,
            "performance_metrics": performance_metrics,
            "recent_alerts": recent_alerts,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
        
    except Exception as e:
        logger.error(f"Failed to get health monitor status: {e}")
        raise HTTPException(status_code=500, detail=f"Health monitor error: {e}")

@app.post("/api/v1/validation/force-recovery/{service_name}")
async def force_service_recovery(service_name: str):
    """Force recovery attempt for a specific service"""
    try:
        health_monitor = get_health_monitor()
        recovery_result = await health_monitor.force_service_recovery(service_name)
        
        return {
            "recovery_result": recovery_result,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
        
    except Exception as e:
        logger.error(f"Failed to force recovery for {service_name}: {e}")
        raise HTTPException(status_code=500, detail=f"Recovery failed: {e}")

@app.get("/api/v1/validation/error-statistics")
async def get_error_statistics():
    """Get error statistics from error handling service"""
    try:
        from utils.error_handling import get_error_statistics
        
        error_stats = get_error_statistics()
        
        return {
            "error_statistics": error_stats,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
        
    except Exception as e:
        logger.error(f"Failed to get error statistics: {e}")
        raise HTTPException(status_code=500, detail=f"Error statistics failed: {e}")

@app.get("/api/v1/shutdown/status")
async def get_shutdown_status_endpoint():
    """Get current shutdown status and in-flight request count"""
    return {
        "shutdown_status": get_shutdown_status(),
        "timestamp": datetime.now(timezone.utc).isoformat()
    }


@app.get("/api/v1/embeddings/health")
async def embedding_health():
    """
    Check health of the embedding service specifically.

    Tests that LLM service is available and can generate embeddings.
    Useful for diagnosing enrichment failures due to embedding timeouts.
    """
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()

        if vector_service._mode == 'uninitialized':
            return {
                "status": health_status.Unhealthy,
                "error": "Vector service not initialized",
                "timestamp": datetime.now(timezone.utc).isoformat()
            }

        health_result = await vector_service.embedding_health_check()
        health_result["timestamp"] = datetime.now(timezone.utc).isoformat()
        return health_result

    except Exception as e:
        logger.error(f"Embedding health check failed: {e}")
        return {
            "status": health_status.Unhealthy,
            "error": str(e),
            "timestamp": datetime.now(timezone.utc).isoformat()
        }


@app.get("/")
async def root():
    return {"message": "Python Scraper Service is running"}


@app.get("/metrics")
async def prometheus_metrics():
    """Prometheus exposition for the default registry.

    Importing `integrations.anti_bot.session_pool` (which happens during
    normal app startup via the anti-bot pipeline) registers the session
    cache hit/miss counters on the default registry. Other modules can
    register additional metrics on the same default registry and they
    will be exposed here.
    """
    from prometheus_client import CONTENT_TYPE_LATEST, generate_latest
    from fastapi import Response

    # Touch the session_pool module to guarantee its module-level Counters
    # are registered even if no fetch has happened yet (so /metrics emits
    # the metric names with zero values rather than 404-shaped silence).
    import integrations.anti_bot.session_pool  # noqa: F401

    return Response(content=generate_latest(), media_type=CONTENT_TYPE_LATEST)


if __name__ == "__main__":
    import uvicorn
    uvicorn.run(app, host="0.0.0.0", port=8001)
