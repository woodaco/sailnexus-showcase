"""Initialization, shutdown, performance metrics, status reporting.

Auto-extracted from scraping_orchestrator.py during the orchestrator split.
Behavior unchanged. State (self.* attributes) lives on ScrapingOrchestrator.
"""

import asyncio
from typing import Any, Dict, TYPE_CHECKING

if TYPE_CHECKING:
    # ScrapingResult is defined in engines.scraping_orchestrator, which
    # imports from this module; importing concretely would create a
    # cycle. Forward-reference only — used in type hints below.
    from engines.scraping_orchestrator import ScrapingResult

import structlog

logger = structlog.get_logger(__name__)

from engines.progress_tracker import ProgressTracker
from models.progress_events import DetailedProgressEvent

# SimilarityMethod is re-exported here for downstream callers that import
# it via ``engines.orchestrator.lifecycle``; the try/except gives a usable
# fallback if quality.duplicate_detector is unimportable in a stripped
# environment.
try:
    from quality.duplicate_detector import SimilarityMethod  # noqa: F401
except ImportError:
    from enum import Enum
    class SimilarityMethod(Enum):  # noqa: F811
        COSINE = "cosine"
        JACCARD = "jaccard"
        COMPOSITE = "composite"


def __getattr__(name):
    # Forward attribute lookup to engines.scraping_orchestrator so
    # mock.patch('engines.scraping_orchestrator.NAME', ...) reaches
    # mixin call sites (config, get_component, ...). Falls back to
    # ImportError-equivalent AttributeError for unknown names.
    if name in ('config', 'get_component'):
        from engines import scraping_orchestrator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class LifecycleMixin:
    async def initialize(self) -> bool:
        """Initialize all components with detailed logging."""
        try:
            logger.info("[START] Initializing Intelligent Scraping Orchestrator")
            initialization_status = {}

            # Vector service
            try:
                if self.vector_service:
                    try:
                        await asyncio.wait_for(self.vector_service.initialize(), timeout=60)
                        initialization_status['vector_service'] = True
                    except asyncio.TimeoutError:
                        initialization_status['vector_service'] = False
                    if initialization_status.get('vector_service') and self.qdrant_integration:
                        success = await self.qdrant_integration.initialize()
                        initialization_status['qdrant'] = success
                    else:
                        initialization_status['qdrant'] = False
                else:
                    initialization_status['vector_service'] = False
            except Exception as e:
                initialization_status['vector_service'] = False
                initialization_status['qdrant'] = False
                logger.warning(f"Vector service initialization failed: {e}")

            # URL tracking
            try:
                if self.visited_url_service:
                    await self.visited_url_service.initialize()
                    initialization_status['url_tracking'] = True
                else:
                    initialization_status['url_tracking'] = False
            except Exception as e:
                initialization_status['url_tracking'] = False
                logger.warning(f"URL tracking initialization failed: {e}")

            # Anti-bot fetcher (composes FlareSolverr client, session pool,
            # strategy learner, circuit breaker, rate limiter, and classifier).
            # Builder pulls config from DB, starts the session pool cleanup
            # loop, and preloads the strategy learner from persisted
            # DomainStrategyCaches. Once built, PageNavigator uses this
            # for every fetch via a single entry point.
            try:
                await self.get_anti_bot_fetcher()
                initialization_status['anti_bot_fetcher'] = True
            except Exception as e:
                initialization_status['anti_bot_fetcher'] = False
                logger.warning(f"Anti-bot fetcher initialization failed: {e}")

            # Resource optimizer
            try:
                if self.resource_optimizer:
                    await self.resource_optimizer.start_monitoring()
                    initialization_status['resource_optimizer'] = True
                else:
                    initialization_status['resource_optimizer'] = False
            except Exception as e:
                initialization_status['resource_optimizer'] = False
                logger.warning(f"Resource optimizer initialization failed: {e}")

            # Pattern learning
            try:
                if self.pattern_learning:
                    await self.pattern_learning.initialize()
                    initialization_status['pattern_learning'] = True
                else:
                    initialization_status['pattern_learning'] = False
            except Exception as e:
                initialization_status['pattern_learning'] = False
                logger.warning(f"Pattern learning initialization failed: {e}")

            # Knowledge graph
            try:
                if self.knowledge_graph:
                    await self.knowledge_graph.initialize()
                    initialization_status['knowledge_graph'] = True
                else:
                    initialization_status['knowledge_graph'] = False
            except Exception as e:
                initialization_status['knowledge_graph'] = False
                logger.warning(f"Knowledge graph initialization failed: {e}")

            # Eagerly load discovery components
            for comp_name, comp_getter in [
                ('site_analyzer', lambda: self.site_analyzer),
                ('url_discovery', lambda: self.url_discovery),
                ('duplicate_detector', lambda: self.duplicate_detector),
                ('content_analyzer', lambda: self.content_analyzer),
            ]:
                try:
                    initialization_status[comp_name] = comp_getter() is not None
                except Exception as e:
                    initialization_status[comp_name] = False
                    logger.warning(f"{comp_name} initialization failed: {e}")

            # ASP.NET client
            try:
                initialization_status['aspnet_client'] = self.aspnet_client is not None
            except Exception as e:
                initialization_status['aspnet_client'] = False
                logger.warning(f"ASP.NET client initialization failed: {e}")

            # Wire ASP.NET client into session manager
            if self.aspnet_client:
                self.session.set_aspnet_client(self.aspnet_client)

            # Robots.txt service
            robots_status = await self.robots.initialize()
            initialization_status.update(robots_status)

            # Configure URL discovery for robots.txt
            if self.url_discovery:
                self.robots.configure_url_discovery(self.url_discovery)

            self.is_initialized = True

            successful = sum(1 for v in initialization_status.values() if v)
            total = len(initialization_status)
            logger.info(f"[OK] Orchestrator initialization complete: {successful}/{total} components")

            failed_components = [k for k, v in initialization_status.items() if not v]
            if failed_components:
                logger.warning(f"DEGRADED: {len(failed_components)} components failed: {', '.join(failed_components)}")

            return True

        except Exception as e:
            logger.error(f"Critical initialization failure: {e}", exc_info=True)
            self.is_initialized = False
            return False

    # Helpers

    def _bump_dom_drop_counter(self) -> None:
        """Record a dropped DOM capture for metrics.

        A dropped capture means the pipeline-capture POST returned no id after
        synchronous retries (in PageNavigator._report_pipeline_capture) or the
        DOM replay upload itself failed. Either way the scrape can no longer
        be promoted to the fixture library. Surfaced via
        ``performance_metrics['dom_captures_dropped']`` on the orchestrator
        status endpoint.
        """
        self.performance_metrics['dom_captures_dropped'] = (
            self.performance_metrics.get('dom_captures_dropped', 0) + 1
        )

    def _create_progress_tracker(self, run_id: int, scraper_id: int) -> ProgressTracker:
        async def report_callback(event: DetailedProgressEvent):
            if self.aspnet_client:
                await self.aspnet_client.report_detailed_progress(event)
        return ProgressTracker(run_id=run_id, scraper_id=scraper_id, report_callback=report_callback, report_interval_ms=500)

    async def _get_performance_metrics(self) -> Dict[str, Any]:
        anti_bot_metrics = {}
        if self.anti_bot_fetcher is not None:
            try:
                # AntiBotFetcher exposes snapshot dicts from each component;
                # aggregate whatever is available without raising.
                anti_bot_metrics = {
                    "circuit_breakers": self.anti_bot_fetcher._circuit.snapshot(),
                    "rate_limiter": self.anti_bot_fetcher._rate_limiter.snapshot(),
                    "session_pool": self.anti_bot_fetcher._pool.snapshot(),
                    "strategy_learner": self.anti_bot_fetcher._learner.snapshot(),
                }
            except Exception as e:
                logger.debug(f"anti_bot_fetcher snapshot failed: {e}")
        return {
            'orchestrator_metrics': self.performance_metrics,
            'anti_bot_metrics': anti_bot_metrics,
            'vector_metrics': await self.vector_service.get_performance_metrics() if self.vector_service else {},
            'resource_metrics': self.resource_optimizer.get_resource_status() if self.resource_optimizer else {}
        }

    async def _update_metrics(self, result: "ScrapingResult", processing_time_ms: float):
        self.performance_metrics['total_requests'] += 1
        if result.success:
            self.performance_metrics['successful_requests'] += 1
        else:
            self.performance_metrics['failed_requests'] += 1

        total = self.performance_metrics['total_requests']
        current_avg = self.performance_metrics['avg_processing_time_ms']
        self.performance_metrics['avg_processing_time_ms'] = ((current_avg * (total - 1)) + processing_time_ms) / total
        self.performance_metrics['total_pages_scraped'] += len(result.extracted_data)

        if result.quality_scores.get('avg_quality_score'):
            current_quality = self.performance_metrics['avg_quality_score']
            self.performance_metrics['avg_quality_score'] = ((current_quality * (total - 1)) + result.quality_scores['avg_quality_score']) / total

        result.processing_time_ms = processing_time_ms

    async def get_orchestrator_status(self) -> Dict[str, Any]:
        return {
            'is_initialized': self.is_initialized,
            'active_sessions': len(self.active_sessions),
            'performance_metrics': self.performance_metrics,
        }

    async def shutdown(self):
        """Graceful shutdown of all components."""
        try:
            logger.info("Shutting down Scraping Orchestrator")
            if self.resource_optimizer:
                await self.resource_optimizer.stop_monitoring()
            if self.anti_bot_fetcher is not None:
                try:
                    # SessionPool + FlareSolverrClient both have graceful
                    # shutdown paths. Shut them down so pending FlareSolverr
                    # sessions get destroyed rather than leaked.
                    await self.anti_bot_fetcher._pool.stop()
                    await self.anti_bot_fetcher._flaresolverr.close()
                except Exception as e:
                    logger.warning(f"anti_bot_fetcher shutdown warning: {e}")
            if self.vector_service:
                await self.vector_service.cleanup()
            self.is_initialized = False
        except Exception as e:
            logger.error(f"Error during shutdown: {e}")
