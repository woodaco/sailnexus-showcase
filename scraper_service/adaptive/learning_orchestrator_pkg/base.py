"""Init, initialize(), state loading, worker bootstrap/shutdown, status reporting, dataclasses."""
from __future__ import annotations

import asyncio
import logging
import os
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional, Set
from dataclasses import dataclass, field
from urllib.parse import urlparse

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from config import config
from constants.config_keys import ConfigKeys

# Import centralized cancellation registry for checking run cancellations
try:
    from services.cancellation_registry import is_run_cancelled
    CANCELLATION_REGISTRY_AVAILABLE = True
except ImportError:
    CANCELLATION_REGISTRY_AVAILABLE = False
    logger.warning("cancellation_registry not available - background workers won't respect run cancellations")


def _get_ssl_verify_setting() -> bool:
    """Get SSL verification setting based on environment."""
    environment = os.environ.get('ENVIRONMENT', 'development').lower()
    is_development = environment in ('development', 'dev', 'local')

    if not is_development:
        return True

    ssl_verify_override = os.environ.get('SSL_VERIFY', '').lower()
    if ssl_verify_override in ('true', '1', 'yes'):
        return True

    return False


@dataclass
class GlobalDiscoveryMetrics:
    """Metrics for global sailboat discovery"""
    total_domains_discovered: int = 0
    total_sites_analyzed: int = 0
    total_boats_extracted: int = 0
    total_duplicates_detected: int = 0
    quality_improvements: int = 0
    successful_adaptations: int = 0
    average_extraction_quality: float = 0.0
    domains_learned: Set[str] = field(default_factory=set)
    discovery_rate_per_hour: float = 0.0
    start_time: datetime = field(default_factory=lambda: datetime.now(timezone.utc))


@dataclass
class AdaptiveLearningTask:
    """Task for adaptive learning processing"""
    task_id: str
    task_type: str  # 'discovery', 'extraction', 'enrichment', 'quality_analysis'
    priority: int  # 1-10, higher = more important
    url: str
    metadata: Dict[str, Any] = field(default_factory=dict)
    created_at: datetime = field(default_factory=lambda: datetime.now(timezone.utc))
    attempts: int = 0
    max_attempts: int = 3
    last_error: Optional[str] = None
    run_id: Optional[int] = None


class _OrchestratorBase:
    """Init, lifecycle, state, status."""

    def __init__(self):
        self.pattern_learning = None
        self.crawling_strategy = None
        self.site_analyzer = None
        self.url_discovery = None
        self.knowledge_graph = None
        self.similarity_engine = None
        self.vector_service = None
        self.quality_scorer = None
        self.scraping_orchestrator = None

        self.global_metrics = GlobalDiscoveryMetrics()
        self.discovery_queue: List[AdaptiveLearningTask] = []
        self.processing_queue: asyncio.Queue = asyncio.Queue()
        self.discovered_domains: Set[str] = set()
        self.learning_sessions_active: Dict[str, Dict[str, Any]] = {}

        self.max_concurrent_tasks = config.get_int('MAX_CONCURRENT_ADAPTIVE_TASKS', 5)
        self.discovery_batch_size = config.get_int('DISCOVERY_BATCH_SIZE', 20)
        self.quality_improvement_threshold = config.get_float('QUALITY_IMPROVEMENT_THRESHOLD', 0.05)
        self.adaptive_learning_enabled = config.get_bool('ADAPTIVE_LEARNING_ENABLED', True)

        self.aspnet_base_url = config.get(ConfigKeys.ASPNET_BASE_URL)
        self.python_api_key = config.get(ConfigKeys.PYTHON_SCRAPER_API_KEY)

        self.performance_metrics = {
            'total_learning_cycles': 0,
            'successful_adaptations': 0,
            'quality_improvements_detected': 0,
            'domains_mastered': 0,
            'average_processing_time': 0.0,
            'error_rate': 0.0
        }

        self._running = False
        self._worker_tasks: List[asyncio.Task] = []

    async def initialize(
        self,
        pattern_learning=None,
        crawling_strategy=None,
        site_analyzer=None,
        url_discovery=None,
        vector_service=None,
        similarity_engine=None,
        knowledge_graph=None,
        scraping_orchestrator=None
    ) -> bool:
        """Initialize the adaptive learning orchestrator with existing components"""
        try:
            logger.info("🚀 Initializing Adaptive Learning Orchestrator for global sailboat discovery")

            self.pattern_learning = pattern_learning
            self.crawling_strategy = crawling_strategy
            self.site_analyzer = site_analyzer
            self.url_discovery = url_discovery
            self.vector_service = vector_service
            self.similarity_engine = similarity_engine
            self.knowledge_graph = knowledge_graph
            self.scraping_orchestrator = scraping_orchestrator

            if not self.vector_service:
                from services.vector_service import get_vector_service
                self.vector_service = get_vector_service()

            if not self.scraping_orchestrator:
                from engines.scraping_orchestrator import get_scraping_orchestrator
                self.scraping_orchestrator = get_scraping_orchestrator()

            if not self.site_analyzer:
                try:
                    from adaptive.site_analyzer import SiteAnalyzer
                    self.site_analyzer = SiteAnalyzer(vector_service=self.vector_service)
                    logger.info("✅ Site analyzer created during initialization")
                except Exception as e:
                    logger.warning(f"Could not create site analyzer: {e}")

            if not self.url_discovery:
                try:
                    from adaptive.url_discovery_service import URLDiscoveryService
                    self.url_discovery = URLDiscoveryService(
                        vector_service=self.vector_service,
                        pattern_learning=self.pattern_learning
                    )
                    logger.info("✅ URL discovery service created during initialization")
                except Exception as e:
                    logger.warning(f"Could not create URL discovery service: {e}")

            await self._load_learning_state()

            if self.adaptive_learning_enabled:
                await self._start_adaptive_workers()

            logger.info("✅ Adaptive Learning Orchestrator initialized successfully")
            logger.info("🎯 Target: Global sailboat discovery with existing component integration")
            logger.info(f"⚡ Concurrent tasks: {self.max_concurrent_tasks}")
            logger.info(f"📊 Discovery batch size: {self.discovery_batch_size}")

            return True

        except Exception as e:
            logger.error(f"❌ Failed to initialize Adaptive Learning Orchestrator: {e}")
            return False

    async def _load_learning_state(self):
        """Load existing learning state from persistent storage"""
        try:
            if self.vector_service and self.vector_service.qdrant_client:
                collections = await self.vector_service.list_collections()
                if 'url_patterns_embeddings' in collections:
                    url_patterns = await self.vector_service.qdrant_client.scroll(
                        collection_name='url_patterns_embeddings',
                        limit=1000,
                        with_payload=True
                    )

                    for pattern in url_patterns[0]:
                        if pattern.payload.get('url'):
                            domain = urlparse(pattern.payload['url']).netloc
                            self.discovered_domains.add(domain)

                    logger.info(f"📚 Loaded {len(self.discovered_domains)} previously discovered domains")

            self.global_metrics.total_domains_discovered = len(self.discovered_domains)
            self.global_metrics.domains_learned = self.discovered_domains.copy()

        except Exception as e:
            logger.warning(f"Could not load previous learning state: {e}")

    async def _start_adaptive_workers(self):
        """Start background workers for adaptive learning"""
        try:
            missing_components = []
            if not self.scraping_orchestrator:
                missing_components.append('scraping_orchestrator')
            if not self.site_analyzer:
                missing_components.append('site_analyzer')
            if not self.url_discovery:
                missing_components.append('url_discovery')

            if missing_components:
                logger.warning(f"⚠️ Starting adaptive workers with missing components: {missing_components}")
                logger.warning("Some task types may fail until components are initialized")
            else:
                logger.info("✅ All required components available for adaptive workers")

            self._running = True

            for i in range(self.max_concurrent_tasks):
                worker_task = asyncio.create_task(self._adaptive_learning_worker(f"worker_{i}"))
                self._worker_tasks.append(worker_task)

            discovery_task = asyncio.create_task(self._global_discovery_scheduler())
            self._worker_tasks.append(discovery_task)

            monitor_task = asyncio.create_task(self._performance_monitor())
            self._worker_tasks.append(monitor_task)

            logger.info(f"🚀 Started {len(self._worker_tasks)} adaptive learning workers")

        except Exception as e:
            logger.error(f"Failed to start adaptive workers: {e}")
            raise

    async def _is_task_run_cancelled(self, task: AdaptiveLearningTask) -> bool:
        """Check if the run associated with this task has been cancelled."""
        if not task.run_id or not CANCELLATION_REGISTRY_AVAILABLE:
            return False

        try:
            return await is_run_cancelled(task.run_id)
        except Exception as e:
            logger.debug(f"Error checking cancellation for run {task.run_id}: {e}")
            return False

    async def clear_cancelled_run_tasks(self, run_id: int) -> int:
        """Clear all pending tasks associated with a cancelled run."""
        cleared = 0
        try:
            remaining_tasks = []
            while not self.processing_queue.empty():
                try:
                    task = self.processing_queue.get_nowait()
                    if task.run_id == run_id:
                        cleared += 1
                        self.processing_queue.task_done()
                    else:
                        remaining_tasks.append(task)
                except asyncio.QueueEmpty:
                    break

            for task in remaining_tasks:
                await self.processing_queue.put(task)

            if cleared > 0:
                logger.info(f"🧹 Cleared {cleared} pending tasks for cancelled run {run_id}")

        except Exception as e:
            logger.error(f"Error clearing tasks for run {run_id}: {e}")

        return cleared

    async def get_global_discovery_status(self) -> Dict[str, Any]:
        """Get current status of global sailboat discovery"""
        uptime = datetime.now(timezone.utc) - self.global_metrics.start_time

        return {
            'status': 'running' if self._running else 'stopped',
            'uptime_hours': uptime.total_seconds() / 3600,
            'global_metrics': {
                'domains_discovered': len(self.discovered_domains),
                'sites_analyzed': self.global_metrics.total_sites_analyzed,
                'boats_extracted': self.global_metrics.total_boats_extracted,
                'average_quality': self.global_metrics.average_extraction_quality,
                'discovery_rate_per_hour': self.global_metrics.discovery_rate_per_hour,
                'successful_adaptations': self.global_metrics.successful_adaptations
            },
            'performance_metrics': self.performance_metrics,
            'queue_status': {
                'pending_tasks': self.processing_queue.qsize(),
                'active_workers': len([t for t in self._worker_tasks if not t.done()]),
                'total_workers': len(self._worker_tasks)
            },
            'discovered_domains': list(self.discovered_domains)[:20]
        }

    async def shutdown(self):
        """Shutdown the adaptive learning orchestrator"""
        try:
            logger.info("🛑 Shutting down Adaptive Learning Orchestrator")

            self._running = False

            for task in self._worker_tasks:
                task.cancel()

            if self._worker_tasks:
                await asyncio.gather(*self._worker_tasks, return_exceptions=True)

            if self.pattern_learning:
                await self.pattern_learning.cleanup()
            if self.similarity_engine:
                await self.similarity_engine.cleanup()
            if self.vector_service:
                await self.vector_service.cleanup()

            logger.info("✅ Learning Orchestrator shutdown complete")

        except Exception as e:
            logger.error(f"Error during shutdown: {e}")
