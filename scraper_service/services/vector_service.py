"""
Vector Database Service for Local Embeddings and Semantic Search
Integrates with Qdrant for vector storage and LLM for local embeddings

DUAL-MODE OPERATION:
- Primary Mode: Full Qdrant vector database with persistent storage
- Fallback Mode: In-memory numpy-based similarity search with JSON persistence
- Automatic reconnection and migration when Qdrant becomes available

This module is the public entry point. The implementation is split across
the ``services.vector`` subpackage (memory_backend, embeddings,
index_manager, domain_writers); ``VectorService`` composes those mixins
here so existing import paths
(``from services.vector_service import VectorService, ...``) keep working
unchanged.
"""

import asyncio
import logging
import os
from typing import Dict, Optional, Any

try:
    from qdrant_client import AsyncQdrantClient
    QDRANT_AVAILABLE = True
except ImportError:
    QDRANT_AVAILABLE = False
    AsyncQdrantClient = None

try:
    import numpy as np  # noqa: F401  -- presence check for memory mode
    from sklearn.neighbors import NearestNeighbors  # noqa: F401
    NUMPY_AVAILABLE = True
except ImportError:
    NUMPY_AVAILABLE = False

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from config import config, get_config, ConfigLoaderError as LlmConfigurationError
from config import health_status as hs_values
from utils.resilience import (
    ResilientExecutor,
    CircuitBreaker,
    CircuitBreakerConfig,
    RetryPolicy,
    RetryConfig,
    RequestContext,
)

from services.vector.memory_backend import InMemoryVectorService
from services.vector.embeddings import EmbeddingsMixin
from services.vector.index_manager import IndexManagerMixin
from services.vector.domain_writers import DomainWritersMixin


class VectorService(EmbeddingsMixin, IndexManagerMixin, DomainWritersMixin):
    """Local vector database service using Qdrant and LLM embeddings

    DUAL-MODE OPERATION:
    - Attempts to use Qdrant for full vector database features
    - Falls back to in-memory numpy-based search if Qdrant unavailable
    - Automatically reconnects and migrates data when Qdrant comes online
    """

    def __init__(self):
        self.qdrant_client: Optional[AsyncQdrantClient] = None
        self.memory_service: Optional[InMemoryVectorService] = None
        # URLs are loaded lazily in initialize() after database config is loaded
        self.llm_base_url: Optional[str] = None
        self.qdrant_url: Optional[str] = None
        self.embedding_model = 'nomic-embed-text'  # Default, updated in initialize()
        self.embedding_dimension = 768  # Default for nomic-embed-text
        self.embedding_timeout_seconds = 300  # Increased from 120s to allow model loading on first request

        # Operating mode: 'qdrant' or 'memory'
        self._mode = 'uninitialized'
        self._qdrant_reconnect_task: Optional[asyncio.Task] = None
        self._reconnect_interval = 60  # Check every 60 seconds
        self._last_qdrant_check = 0

        # Collections for different data types
        self.collections = {
            'sailboat_listings': 'sailboat_listings_embeddings',
            'boat_specifications': 'boat_specs_embeddings',
            'website_content': 'website_content_embeddings',
            'url_patterns': 'url_patterns_embeddings',
            'extraction_patterns': 'extraction_patterns_embeddings',  # For pattern learning
            'visited_urls': 'visited_urls',  # For persistent URL tracking (key-value, no embeddings)
            'atlas_codex': 'atlas_codex_embeddings',  # Atlas codex entries for Bosun RAG Q&A
        }

        # Route chain reordering counters
        self._rr_counter = 0
        self._wrr_counter = 0

        # Enhanced Qdrant resilience with retry, circuit breaker, and timeout.
        # (LLM-side resilience lives in the transport router — retries,
        # failover, and circuit-breaking for embedding calls are all
        # handled by QueuedServerWorker + LlmRouter. Don't duplicate.)
        #
        # The executor is constructed lazily — Qdrant timeouts come from
        # ``cfg.qdrant.operation_timeout`` / ``cfg.qdrant.recovery_timeout``
        # and the config snapshot is only guaranteed to be loaded after
        # ``ConfigLoader.startup_load`` (post-import). This module's
        # singleton is created at import time.
        self._qdrant_resilient_executor_instance: Optional[ResilientExecutor] = None

    @property
    def _qdrant_resilient_executor(self) -> ResilientExecutor:
        """Lazy-build the Qdrant resilient executor using config-driven timeouts.

        Reads :func:`config.service_timeouts.get_service_timeouts` on first
        access so the operation/recovery timeouts come from
        ``QdrantConfigSchema`` rather than hard-coded literals.
        """
        if self._qdrant_resilient_executor_instance is None:
            from config.service_timeouts import get_service_timeouts

            timeouts = get_service_timeouts()
            self._qdrant_resilient_executor_instance = ResilientExecutor(
                circuit_breaker=CircuitBreaker(
                    CircuitBreakerConfig(
                        name="qdrant",
                        failure_threshold=5,
                        success_threshold=2,
                        recovery_timeout=timeouts.qdrant_recovery_seconds,
                        timeout=timeouts.qdrant_operation_seconds,
                    )
                ),
                retry_policy=RetryPolicy(
                    RetryConfig(
                        max_retries=3,
                        base_delay=1.0,
                        max_delay=15.0,
                        exponential_base=2.0,
                        jitter=0.1,
                    )
                ),
                timeout=timeouts.qdrant_operation_seconds,
                name="qdrant",
            )
        return self._qdrant_resilient_executor_instance

    @classmethod
    def get_instance(cls) -> Optional['VectorService']:
        """Get the global VectorService singleton instance"""
        return _global_vector_service

    @property
    def mode(self) -> str:
        """Get current operating mode: 'qdrant', 'memory', or 'uninitialized'"""
        return self._mode

    @property
    def is_initialized(self) -> bool:
        """Check if the vector service has been initialized"""
        return self._mode != 'uninitialized'

    @property
    def is_using_qdrant(self) -> bool:
        """Check if currently using Qdrant (not fallback mode)"""
        return self._mode == 'qdrant'

    async def initialize(self) -> bool:
        """Initialize vector database connections and collections

        Attempts to connect to Qdrant first. If that fails, falls back to in-memory mode.
        Always succeeds unless LLM embeddings are unavailable.

        This method is idempotent: if the service is already initialized (qdrant or memory mode),
        it returns immediately without re-running initialization. This prevents the embedding
        test from hanging when the LLM server is busy with other model requests.
        """
        # Idempotency guard: skip re-initialization if already in a working mode
        if self._mode in ('qdrant', 'memory'):
            logger.debug(f"Vector service already initialized in {self._mode} mode, skipping re-initialization")
            return True

        # Load embedding settings from database LLM configuration
        try:
            llm_config = get_config().llm
            self.llm_base_url = llm_config.llm_url
            self.embedding_model = llm_config.embedding_model_name
            # Per-model dimension map takes precedence over the global default.
            # Lets a managed nomic-embed (768) and a managed bge-small (384)
            # both register without clobbering each other's Qdrant collection.
            per_model_dim = llm_config.embedding_dimensions.get(self.embedding_model)
            self.embedding_dimension = per_model_dim if per_model_dim is not None else llm_config.embedding_dimension
            self.embedding_timeout_seconds = llm_config.embedding_timeout_seconds
            logger.info(
                f"Loaded embedding config from database: "
                f"model={self.embedding_model}, dim={self.embedding_dimension}"
                f"{' (per-model)' if per_model_dim is not None else ' (global)'}, "
                f"timeout={self.embedding_timeout_seconds}s"
            )
        except LlmConfigurationError as e:
            logger.warning(f"Could not load LLM config from database, using defaults: {e}")
            # Fallback to old config module for backwards compatibility
            self.llm_base_url = config.get('LLM_URL')  # Fallback to config module
            self.embedding_model = config.get('EMBEDDING_MODEL', 'nomic-embed-text')
        # Keep default timeout of 120 seconds

        # Qdrant URL still from old config (not in LlmConfiguration)
        self.qdrant_url = config.get('QDRANT_URL')

        # Try Qdrant first. CRITICAL: do NOT set ``self._mode='qdrant'``
        # until everything Qdrant needs is wired up and tested. The old
        # code set the mode before ``_test_llm_embeddings`` / collection
        # creation, so a boot that failed LLM connectivity or collection
        # creation left the service in a half-dead state — ``_mode`` said
        # 'qdrant' but ``qdrant_client`` and collection state were
        # unusable, causing the ``'NoneType' has no attribute 'query_points'``
        # crashes seen in prod semantic search.
        qdrant_success = await self._try_initialize_qdrant()

        if qdrant_success:
            # Test LLM embeddings BEFORE creating collections so we know
            # the actual model dimension.
            embedding_available = await self._test_llm_embeddings()
            if not embedding_available:
                logger.error(
                    "LLM embedding model not available — falling back to "
                    "in-memory mode so atlas indexing / semantic search "
                    "don't 503 on every request."
                )
                try:
                    await self.qdrant_client.close()
                except Exception as close_exc:
                    logger.debug("qdrant client close during fallback failed: %s", close_exc)
                self.qdrant_client = None
                return await self._initialize_memory_mode()

            # Collections with the confirmed dimension
            try:
                await self._ensure_collections_exist()
            except Exception as exc:
                logger.error(
                    "Qdrant collection setup failed (%s) — falling back "
                    "to in-memory mode.", exc,
                )
                try:
                    await self.qdrant_client.close()
                except Exception as close_exc:
                    logger.debug("qdrant client close during fallback failed: %s", close_exc)
                self.qdrant_client = None
                return await self._initialize_memory_mode()

            self._mode = 'qdrant'
            logger.info("Vector service initialized in QDRANT mode")
            return True

        # Qdrant unreachable. Audit D5: this used to be a quiet warning; the
        # fallback is operationally significant (O(n^2) search, no durability,
        # capacity bounded by process RAM) so it needs to be loud. Production
        # operators have QDRANT_REQUIRED=true set to refuse the fallback entirely.
        if os.environ.get("QDRANT_REQUIRED", "").lower() in ("1", "true", "yes"):
            logger.error(
                "Qdrant unavailable and QDRANT_REQUIRED=true — refusing to start "
                "with in-memory fallback. Vector service initialization aborted."
            )
            return False

        logger.error(
            "Qdrant unavailable — DEGRADED FALLBACK to in-memory mode. "
            "Vector search will be O(n^2) and non-durable. Operators: set "
            "QDRANT_REQUIRED=true in production to refuse this fallback."
        )
        return await self._initialize_memory_mode()

    async def _initialize_memory_mode(self) -> bool:
        """Initialize in-memory fallback mode"""
        try:
            if not NUMPY_AVAILABLE:
                logger.error("NumPy and sklearn not available - cannot use in-memory mode")
                return False

            # Initialize in-memory service
            storage_dir = config.get('VECTOR_STORAGE_DIR', './data/vector_storage')
            self.memory_service = InMemoryVectorService(storage_dir=storage_dir)

            # Load existing collections from disk
            for data_type, collection_name in self.collections.items():
                await self.memory_service.load_collection(collection_name)

            self._mode = 'memory'
            logger.info("Vector service initialized in IN-MEMORY mode with JSON persistence")

            # Start background reconnection task
            self._start_reconnect_task()

            # Test LLM
            embedding_available = await self._test_llm_embeddings()
            if not embedding_available:
                logger.error("LLM embedding model not available")
                return False

            return True

        except (ValueError, OSError, RuntimeError) as e:
            logger.error(f"Failed to initialize in-memory mode: {e}")
            return False

    async def health_check(self, embedding_timeout: float = 15.0) -> Dict[str, Any]:
        """Check health of vector database service.

        Args:
        embedding_timeout: Max time for embedding test. Default 15s to fail fast
        when primary GPU server is busy (prevents 110s+ hangs).
        """
        correlation_id = RequestContext.get_correlation_id()

        health_result = {
            'status': hs_values.Unhealthy,
            'mode': self._mode,
            'qdrant_available': QDRANT_AVAILABLE,
            'numpy_available': NUMPY_AVAILABLE,
            'qdrant_client_initialized': self.qdrant_client is not None,
            'memory_service_initialized': self.memory_service is not None,
            'collections': [],
            'error': None,
            'is_using_qdrant': self.is_using_qdrant,
            'correlation_id': correlation_id
        }

        try:
            if self._mode == 'uninitialized':
                health_result['error'] = 'Vector service not initialized'
                return health_result

            # Test connection by listing collections
            collections = await self.list_collections()
            health_result['collections'] = collections

            # Test embedding generation with timeout protection
            try:
                test_embedding = await asyncio.wait_for(
                    self._get_embedding("health check test"),
                    timeout=embedding_timeout
                )
                health_result['embedding_available'] = test_embedding is not None
            except asyncio.TimeoutError:
                logger.warning(f"Embedding test timed out after {embedding_timeout}s during health check")
                health_result['embedding_available'] = False
                health_result['embedding_timeout'] = True

            if health_result.get('embedding_available'):
                health_result['status'] = hs_values.Healthy
            elif collections:
                # Qdrant is reachable but embedding server is slow/busy
                health_result['status'] = 'degraded'

            # Add mode-specific details
            if self._mode == 'memory':
                health_result['reconnect_task_running'] = (
                    self._qdrant_reconnect_task is not None and
                    not self._qdrant_reconnect_task.done()
                )

            # Add enhanced resilience metrics
            health_result['resilience'] = self.get_resilience_metrics()

        except Exception as e:
            # Intentional: health check must catch all errors to report status
            health_result['error'] = str(e)

        return health_result

    def get_resilience_metrics(self) -> Dict[str, Any]:
        """Get resilience metrics for all circuit breakers and executors"""
        return {
            'qdrant': {
                'circuit_breaker': self._qdrant_resilient_executor.circuit_breaker.get_metrics(),
                'timeout': self._qdrant_resilient_executor.timeout,
                'retry_config': {
                    'max_retries': self._qdrant_resilient_executor.retry_policy.config.max_retries,
                    'base_delay': self._qdrant_resilient_executor.retry_policy.config.base_delay,
                    'max_delay': self._qdrant_resilient_executor.retry_policy.config.max_delay
                }
            },
            # LLM-side resilience is the transport router's responsibility
            # now. Per-worker circuit breakers and retry policy are
            # introspectable via the router status endpoint
            # (``GET /api/v1/llm/router/status``).
            'simple_circuit_breakers': {}
        }

    async def cleanup(self) -> bool:
        """Clean up vector service resources"""
        try:
            # Cancel reconnect task if running
            if self._qdrant_reconnect_task and not self._qdrant_reconnect_task.done():
                self._qdrant_reconnect_task.cancel()
                try:
                    await self._qdrant_reconnect_task
                except asyncio.CancelledError:
                    pass

            # Clean up Qdrant client
            if self.qdrant_client:
                await self.qdrant_client.close()
                self.qdrant_client = None

            # Clean up memory service
            if self.memory_service:
                await self.memory_service.cleanup()
                self.memory_service = None

            # (Embedding response cache lives in the transport's
            # CachingMiddleware and is cleaned up with the transport.)

            logger.info(f"Vector service cleaned up successfully (was in {self._mode} mode)")
            return True

        except Exception as e:
            # Intentional: cleanup must catch all errors to ensure graceful shutdown
            logger.error(f"Error during vector service cleanup: {e}", exc_info=True)
            return False

    async def get_performance_metrics(self) -> Dict[str, Any]:
        """Get performance metrics for the vector service.

        Embedding response caching is owned by the transport's
        ``CachingMiddleware``; its hit/miss counters are exposed
        separately via the transport stats endpoint.
        """
        metrics = {
            'collections_count': 0,
            'total_points': 0
        }

        try:
            # Get collection statistics
            collections = await self.list_collections()
            metrics['collections_count'] = len(collections)

            total_points = 0
            for collection_name in collections:
                info = await self.get_collection_info(collection_name)
                total_points += info.get('points_count', 0)

            metrics['total_points'] = total_points

        except Exception as e:
            logger.error(f"Error getting performance metrics: {e}")

        return metrics


# Global vector service instance
_global_vector_service = VectorService()

# Backwards-compatible alias
vector_service = _global_vector_service


def get_vector_service() -> VectorService:
    """Get the global vector service instance"""
    return _global_vector_service


async def initialize_vector_service() -> bool:
    """Initialize the vector service at startup"""
    return await _global_vector_service.initialize()
