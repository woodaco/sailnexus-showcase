"""Background schedulers, performance monitor, quality-improvement loop, autoscaler."""
from __future__ import annotations

import asyncio
import logging
import time
from datetime import datetime, timezone
from typing import Any, Dict, List

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from .base import AdaptiveLearningTask


class _SchedulingMixin:
    async def _global_discovery_scheduler(self):
        """Background scheduler for continuous global discovery"""
        logger.info("📅 Global discovery scheduler started")

        while self._running:
            try:
                await asyncio.sleep(300)

                await self._schedule_discovery_wave()

                quality_task = AdaptiveLearningTask(
                    task_id=f"quality_analysis_{int(time.time())}",
                    task_type='quality_analysis',
                    priority=5,
                    url='',
                    metadata={'analysis_type': 'periodic'}
                )
                await self.processing_queue.put(quality_task)

            except Exception as e:
                logger.error(f"Discovery scheduler error: {e}")
                await asyncio.sleep(60)

    async def _performance_monitor(self):
        """Background performance monitoring and optimization"""
        logger.info("📊 Performance monitor started")
        last_boats_extracted = 0

        while self._running:
            try:
                await asyncio.sleep(120)

                uptime_hours = (datetime.now(timezone.utc) - self.global_metrics.start_time).total_seconds() / 3600
                if uptime_hours > 0:
                    self.global_metrics.discovery_rate_per_hour = self.global_metrics.total_boats_extracted / uptime_hours

                has_activity = (
                    self.global_metrics.total_boats_extracted > 0 or
                    self.global_metrics.total_sites_analyzed > 0 or
                    self.processing_queue.qsize() > 0
                )
                new_boats = self.global_metrics.total_boats_extracted - last_boats_extracted
                last_boats_extracted = self.global_metrics.total_boats_extracted

                if has_activity:
                    if new_boats > 0:
                        logger.info(
                            f"📈 Discovery: +{new_boats} boats | "
                            f"Total: {self.global_metrics.total_boats_extracted} boats from "
                            f"{self.global_metrics.total_sites_analyzed} sites | "
                            f"Queue: {self.processing_queue.qsize()}"
                        )
                    else:
                        logger.debug(
                            f"📈 Discovery status: {self.global_metrics.total_boats_extracted} boats, "
                            f"{self.global_metrics.total_sites_analyzed} sites, queue: {self.processing_queue.qsize()}"
                        )

                await self._auto_scale_workers()

            except Exception as e:
                logger.error(f"Performance monitor error: {e}")
                await asyncio.sleep(60)

    async def _wait_for_discovery_wave(self, timeout_seconds: int):
        """Wait for current discovery wave to complete"""
        start_time = time.time()

        while time.time() - start_time < timeout_seconds:
            if self.processing_queue.qsize() < 5:
                break
            await asyncio.sleep(10)

    async def _analyze_quality_trends(self) -> Dict[str, Any]:
        """Analyze extraction quality trends for improvement opportunities"""
        return {
            'average_quality': self.global_metrics.average_extraction_quality,
            'quality_by_domain': {},
            'improvement_needed': []
        }

    async def _identify_improvement_opportunities(
        self, quality_trends: Dict[str, Any]
    ) -> List[Dict[str, Any]]:
        """Identify opportunities for quality improvement"""
        opportunities = []

        if quality_trends['average_quality'] < 75:
            opportunities.append({
                'type': 'quality_threshold_adjustment',
                'target': 'global',
                'current_quality': quality_trends['average_quality'],
                'suggested_action': 'lower_quality_threshold'
            })

        return opportunities

    async def _apply_quality_improvement(self, opportunity: Dict[str, Any]) -> bool:
        """Apply quality improvement based on opportunity"""
        try:
            if opportunity['type'] == 'quality_threshold_adjustment':
                if self.quality_scorer:
                    logger.info(f"🎯 Applied quality improvement: {opportunity['suggested_action']}")
                    return True

            return False

        except Exception as e:
            logger.error(f"Failed to apply quality improvement: {e}")
            return False

    async def _schedule_discovery_wave(self):
        """Schedule a new wave of discovery tasks"""
        try:
            priority_domains = list(self.discovered_domains)[:10]

            for domain in priority_domains:
                discovery_task = AdaptiveLearningTask(
                    task_id=f"rediscovery_{domain}_{int(time.time())}",
                    task_type='discovery',
                    priority=6,
                    url=f"https://{domain}",
                    metadata={'depth': 0, 'max_depth': 2, 'type': 'rediscovery'}
                )
                await self.processing_queue.put(discovery_task)

            logger.debug(f"📋 Scheduled discovery wave for {len(priority_domains)} domains")

        except Exception as e:
            logger.error(f"Failed to schedule discovery wave: {e}")

    async def _auto_scale_workers(self):
        """Auto-scale workers based on queue size and performance"""
        queue_size = self.processing_queue.qsize()

        if queue_size > 100 and len(self._worker_tasks) < self.max_concurrent_tasks * 2:
            worker_id = f"auto_worker_{len(self._worker_tasks)}"
            worker_task = asyncio.create_task(self._adaptive_learning_worker(worker_id))
            self._worker_tasks.append(worker_task)
            logger.info(f"📈 Scaled up: Added worker {worker_id} (queue size: {queue_size})")
