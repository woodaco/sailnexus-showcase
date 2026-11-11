"""Worker loop + per-task-type processors (discovery, extraction, enrichment, quality)."""
from __future__ import annotations

import asyncio
import logging
import time
from typing import Any, Dict, List, Tuple
from urllib.parse import urlparse

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from config import config
from .base import AdaptiveLearningTask


class _TaskProcessingMixin:
    async def _adaptive_learning_worker(self, worker_id: str):
        """Worker that processes adaptive learning tasks"""
        logger.info(f"🔧 Adaptive learning worker {worker_id} started")

        while self._running:
            try:
                task = await asyncio.wait_for(self.processing_queue.get(), timeout=30.0)

                if await self._is_task_run_cancelled(task):
                    logger.info(f"⏭️ Skipping task {task.task_id} - run {task.run_id} was cancelled")
                    self.processing_queue.task_done()
                    continue

                logger.debug(f"🔄 Worker {worker_id} processing task {task.task_id} ({task.task_type})")

                success = False
                if task.task_type == 'discovery':
                    success = await self._process_discovery_task(task)
                elif task.task_type == 'extraction':
                    success = await self._process_extraction_task(task)
                elif task.task_type == 'enrichment':
                    success = await self._process_enrichment_task(task)
                elif task.task_type == 'quality_analysis':
                    success = await self._process_quality_analysis_task(task)

                if await self._is_task_run_cancelled(task):
                    logger.info(f"⏭️ Task {task.task_id} - run {task.run_id} cancelled during processing")
                    self.processing_queue.task_done()
                    continue

                if success:
                    logger.debug(f"✅ Task {task.task_id} completed successfully")
                    self.performance_metrics['total_learning_cycles'] += 1
                else:
                    task.attempts += 1
                    if task.attempts < task.max_attempts:
                        await asyncio.sleep(2 ** task.attempts)
                        await self.processing_queue.put(task)
                        logger.debug(f"🔄 Retrying task {task.task_id} (attempt {task.attempts})")
                    else:
                        logger.warning(f"❌ Task {task.task_id} failed after {task.max_attempts} attempts")

                self.processing_queue.task_done()

            except asyncio.TimeoutError:
                continue
            except Exception as e:
                logger.error(f"Worker {worker_id} error: {e}")
                await asyncio.sleep(5)

    async def _process_discovery_task(self, task: AdaptiveLearningTask) -> bool:
        """Process URL discovery task with adaptive learning"""
        try:
            url = task.url
            current_depth = task.metadata.get('depth', 0)
            max_depth = task.metadata.get('max_depth', 3)

            logger.debug(f"🔍 Discovering URLs from {url} (depth {current_depth}/{max_depth})")

            if not self.site_analyzer:
                logger.error(f"Site analyzer not available for discovery task: {url}")
                task.last_error = "Site analyzer component not initialized"
                return False

            if not self.url_discovery:
                logger.error(f"URL discovery service not available for task: {url}")
                task.last_error = "URL discovery component not initialized"
                return False

            site_analysis = await self.site_analyzer.analyze_site(url)
            self.global_metrics.total_sites_analyzed += 1

            discovery_result = await self.url_discovery.discover_urls(
                url,
                content_type='sailboat_listing',
                max_urls=50,
                use_adaptive_patterns=True
            )

            discovered_urls = []
            if isinstance(discovery_result, dict):
                discovered_urls = discovery_result.get('discovered_urls', []) or []
            elif isinstance(discovery_result, list):
                discovered_urls = discovery_result

            prioritized_urls = await self._prioritize_discovered_urls(discovered_urls, site_analysis)

            extraction_tasks = []
            for discovered_url, priority in prioritized_urls[:20]:
                if discovered_url not in [t.url for t in self.discovery_queue]:
                    extraction_task = AdaptiveLearningTask(
                        task_id=f"extraction_{len(extraction_tasks)}_{int(time.time())}",
                        task_type='extraction',
                        priority=priority,
                        url=discovered_url,
                        metadata={'source_url': url, 'depth': current_depth}
                    )
                    extraction_tasks.append(extraction_task)

            for extraction_task in extraction_tasks:
                await self.processing_queue.put(extraction_task)

            if current_depth < max_depth:
                for discovered_url, priority in prioritized_urls[:10]:
                    domain = urlparse(discovered_url).netloc
                    if domain not in self.discovered_domains:
                        self.discovered_domains.add(domain)
                        self.global_metrics.total_domains_discovered += 1

                        deeper_task = AdaptiveLearningTask(
                            task_id=f"discovery_{domain}_{int(time.time())}",
                            task_type='discovery',
                            priority=max(priority - 2, 1),
                            url=discovered_url,
                            metadata={'depth': current_depth + 1, 'max_depth': max_depth}
                        )
                        await self.processing_queue.put(deeper_task)

            logger.debug(f"✅ Discovery task completed: {len(prioritized_urls)} URLs found, {len(extraction_tasks)} extraction tasks created")
            return True

        except Exception as e:
            logger.error(f"Discovery task failed for {task.url}: {e}")
            task.last_error = str(e)
            return False

    async def _process_extraction_task(self, task: AdaptiveLearningTask) -> bool:
        """Process sailboat extraction task with adaptive learning"""
        try:
            url = task.url
            logger.debug(f"⚡ Extracting sailboat data from {url}")

            if not self.scraping_orchestrator:
                logger.error(f"Scraping orchestrator not available for extraction task: {url}")
                task.last_error = "Scraping orchestrator component not initialized"
                return False

            from engines.scraping_orchestrator import ScrapingRequest

            scraping_request = ScrapingRequest(
                urls=[url],
                extraction_config={
                    'instruction': 'Extract comprehensive sailboat listing data including make, model, year, price, specifications, and contact information',
                    'content_type': 'sailboat_listing'
                },
                quality_threshold=config.get_sailboat_threshold(),
                anti_bot_strategy="auto",
                content_filter='sailboat'
            )

            scraping_request.start_time = time.time()

            extraction_result = await self.scraping_orchestrator.scrape(scraping_request)

            if extraction_result.success and extraction_result.extracted_data:
                self.global_metrics.total_boats_extracted += len(extraction_result.extracted_data)

                avg_quality = sum(item.get('quality_score', 70) for item in extraction_result.extracted_data) / len(extraction_result.extracted_data)
                current_avg = self.global_metrics.average_extraction_quality
                total_boats = self.global_metrics.total_boats_extracted
                new_avg = ((current_avg * (total_boats - len(extraction_result.extracted_data))) + (avg_quality * len(extraction_result.extracted_data))) / total_boats
                self.global_metrics.average_extraction_quality = new_avg

                await self._create_enrichment_tasks(extraction_result.extracted_data, url)

                logger.debug(f"✅ Extracted {len(extraction_result.extracted_data)} boats from {url} (avg quality: {avg_quality:.1f})")
                return True
            else:
                logger.debug(f"⚠️ No boats extracted from {url}")
                return False

        except Exception as e:
            logger.error(f"Extraction task failed for {task.url}: {e}")
            task.last_error = str(e)
            return False

    async def _process_enrichment_task(self, task: AdaptiveLearningTask) -> bool:
        """Process boat data enrichment task"""
        try:
            boat_data = task.metadata.get('boat_data', {})
            source_url = task.metadata.get('source_url', task.url)

            logger.debug(f"🔍 Enriching boat data: {boat_data.get('make', 'Unknown')} {boat_data.get('model', 'Unknown')}")

            if self.vector_service and boat_data.get('make') and boat_data.get('model'):
                specifications = await self.vector_service.find_boat_specifications(
                    boat_data['make'],
                    boat_data['model'],
                    boat_data.get('year')
                )

                if specifications:
                    enriched_data = await self._enrich_boat_with_specifications(boat_data, specifications)

                    if self.knowledge_graph:
                        await self.knowledge_graph.add_boat_entity(enriched_data, source_url)

                    logger.debug(f"✅ Enriched boat data with {len(specifications)} specifications")
                    return True

            return False

        except Exception as e:
            logger.error(f"Enrichment task failed: {e}")
            task.last_error = str(e)
            return False

    async def _process_quality_analysis_task(self, task: AdaptiveLearningTask) -> bool:
        """Process quality analysis and improvement task"""
        try:
            quality_trends = await self._analyze_quality_trends()

            improvement_opportunities = await self._identify_improvement_opportunities(quality_trends)

            improvements_applied = 0
            for opportunity in improvement_opportunities:
                if await self._apply_quality_improvement(opportunity):
                    improvements_applied += 1

            if improvements_applied > 0:
                self.performance_metrics['quality_improvements_detected'] += improvements_applied
                self.global_metrics.quality_improvements += improvements_applied
                logger.info(f"🚀 Applied {improvements_applied} quality improvements")

            return True

        except Exception as e:
            logger.error(f"Quality analysis task failed: {e}")
            task.last_error = str(e)
            return False

    async def _prioritize_discovered_urls(
        self, urls: List[str], site_analysis: Dict[str, Any]
    ) -> List[Tuple[str, int]]:
        """Prioritize discovered URLs based on potential sailboat content"""
        prioritized = []

        for url in urls:
            priority = 5

            url_lower = url.lower()
            if any(term in url_lower for term in ['boat', 'yacht', 'sail', 'marine']):
                priority += 3
            if any(term in url_lower for term in ['for-sale', 'listing', 'classified']):
                priority += 2
            if any(term in url_lower for term in ['specifications', 'spec', 'details']):
                priority += 1

            domain = urlparse(url).netloc.lower()
            if any(term in domain for term in ['boat', 'yacht', 'marine', 'sail']):
                priority += 2

            if site_analysis.get('sailboat_indicators', 0) > 5:
                priority += 2

            prioritized.append((url, min(priority, 10)))

        prioritized.sort(key=lambda x: x[1], reverse=True)
        return prioritized

    async def _create_enrichment_tasks(self, extracted_boats: List[Dict[str, Any]], source_url: str):
        """Create enrichment tasks for extracted boat data"""
        for boat in extracted_boats:
            if boat.get('make') and boat.get('model'):
                enrichment_task = AdaptiveLearningTask(
                    task_id=f"enrichment_{boat.get('make', '')}_{boat.get('model', '')}_{int(time.time())}",
                    task_type='enrichment',
                    priority=6,
                    url='',
                    metadata={'boat_data': boat, 'source_url': source_url}
                )
                await self.processing_queue.put(enrichment_task)

    async def _enrich_boat_with_specifications(
        self, boat_data: Dict[str, Any], specifications: List[Dict[str, Any]]
    ) -> Dict[str, Any]:
        """Enrich boat data with found specifications"""
        from datetime import datetime, timezone

        enriched = boat_data.copy()

        for spec in specifications:
            spec_data = spec.get('spec_data', {})
            for key, value in spec_data.items():
                if key not in enriched or not enriched[key]:
                    enriched[key] = value

        enriched['enrichment_sources'] = [spec.get('boat_id', '') for spec in specifications]
        enriched['enrichment_timestamp'] = datetime.now(timezone.utc).isoformat()

        return enriched
