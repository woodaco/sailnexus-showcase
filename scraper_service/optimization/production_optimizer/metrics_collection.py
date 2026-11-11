"""Resource metrics collection, performance analysis, baselines, and status logging."""

import json
import statistics
import threading
from datetime import datetime, timezone
from typing import Any, Dict

import psutil

from ._shared import ResourceMetrics, logger


class MetricsCollectionMixin:
    """Mixin: collect metrics, analyze, log, and update baselines."""

    async def _collect_resource_metrics(self) -> ResourceMetrics:
        """Collect current system resource metrics"""
        try:
            # System metrics
            cpu_percent = psutil.cpu_percent(interval=1)
            memory = psutil.virtual_memory()
            network = psutil.net_io_counters()

            # Application metrics
            avg_response_time = await self._get_average_response_time()
            throughput = await self._get_current_throughput()
            error_rate = await self._get_error_rate()
            queue_depth = await self._get_queue_depth()

            metrics = ResourceMetrics(
                cpu_percent=cpu_percent,
                memory_percent=memory.percent,
                disk_io_rate=0.0,  # Simplified for now
                network_io_rate=network.bytes_sent + network.bytes_recv,
                active_connections=await self._get_active_connections(),
                thread_count=threading.active_count(),
                avg_response_time=avg_response_time,
                throughput_per_second=throughput,
                error_rate=error_rate,
                queue_depth=queue_depth
            )

            return metrics

        except Exception as e:
            logger.debug(f"Failed to collect resource metrics: {e}")
            return ResourceMetrics()

    async def _get_average_response_time(self) -> float:
        """Get average response time from recent operations"""
        try:
            if self.monitor and hasattr(self.monitor, 'get_performance_summary'):
                summary = self.monitor.get_performance_summary()
                components = summary.get('component_profiles', {})

                response_times = []
                for component_data in components.values():
                    if isinstance(component_data, dict) and 'average_response_time' in component_data:
                        response_times.append(component_data['average_response_time'])

                return statistics.mean(response_times) if response_times else 2.0

            return 2.0  # Default

        except Exception as e:
            logger.debug(f"Failed to get average response time: {e}")
            return 2.0

    async def _get_current_throughput(self) -> float:
        """Get current system throughput"""
        try:
            if self.scheduler and hasattr(self.scheduler, 'get_scheduler_status'):
                status = await self.scheduler.get_scheduler_status()
                metrics = status.get('metrics', {})
                return metrics.get('throughput_per_hour', 0.0) / 3600  # Convert to per second

            return 10.0  # Default

        except Exception as e:
            logger.debug(f"Failed to get current throughput: {e}")
            return 10.0

    async def _get_error_rate(self) -> float:
        """Get current error rate"""
        try:
            if self.monitor and hasattr(self.monitor, 'get_performance_summary'):
                summary = self.monitor.get_performance_summary()
                # Calculate error rate from monitoring data
                total_requests = summary.get('total_requests', 0)
                error_count = summary.get('error_count', 0)

                if total_requests > 0:
                    return error_count / total_requests
                return 0.0

            return 0.0  # Default when no monitoring available

        except Exception as e:
            logger.debug(f"Failed to get error rate: {e}")
            return 0.05

    async def _get_queue_depth(self) -> int:
        """Get current queue depth"""
        try:
            if self.scheduler and hasattr(self.scheduler, 'get_scheduler_status'):
                status = await self.scheduler.get_scheduler_status()
                queue_status = status.get('queue_status', {})
                return queue_status.get('pending_tasks', 0)

            return 0

        except Exception as e:
            logger.debug(f"Failed to get queue depth: {e}")
            return 0

    async def _get_active_connections(self) -> int:
        """Get number of active connections"""
        try:
            # Get from connection pool or system stats
            try:
                active_connections = len(psutil.net_connections())
            except (psutil.AccessDenied, AttributeError):
                active_connections = 0
            return active_connections

        except Exception as e:
            logger.debug(f"Failed to get active connections: {e}")
            return 0

    async def _analyze_performance(self, metrics: ResourceMetrics) -> Dict[str, Any]:
        """Analyze current performance against baselines and targets"""
        try:
            analysis = {
                'needs_optimization': False,
                'bottlenecks': [],
                'recommendations': [],
                'performance_score': 0.0
            }

            # CPU analysis
            if metrics.cpu_percent > self.current_config.max_cpu_percent:
                analysis['bottlenecks'].append('cpu_overload')
                analysis['recommendations'].append('reduce_concurrency')
                analysis['needs_optimization'] = True

            # Memory analysis
            if metrics.memory_percent > self.current_config.max_memory_percent:
                analysis['bottlenecks'].append('memory_pressure')
                analysis['recommendations'].append('optimize_memory_usage')
                analysis['needs_optimization'] = True

            # Response time analysis
            if metrics.avg_response_time > self.current_config.target_response_time:
                analysis['bottlenecks'].append('high_latency')
                analysis['recommendations'].append('optimize_latency')
                analysis['needs_optimization'] = True

            # Throughput analysis
            if metrics.throughput_per_second < self.current_config.target_throughput:
                analysis['bottlenecks'].append('low_throughput')
                analysis['recommendations'].append('optimize_throughput')
                analysis['needs_optimization'] = True

            # Error rate analysis
            if metrics.error_rate > self.current_config.target_error_rate:
                analysis['bottlenecks'].append('high_error_rate')
                analysis['recommendations'].append('improve_reliability')
                analysis['needs_optimization'] = True

            # Queue depth analysis
            if metrics.queue_depth > 100:  # High queue depth
                analysis['bottlenecks'].append('queue_backlog')
                analysis['recommendations'].append('increase_processing_capacity')
                analysis['needs_optimization'] = True

            # Calculate overall performance score
            score_components = [
                1.0 - min(metrics.cpu_percent / 100, 1.0),
                1.0 - min(metrics.memory_percent / 100, 1.0),
                max(0.0, 1.0 - metrics.avg_response_time / 10.0),
                min(metrics.throughput_per_second / self.current_config.target_throughput, 1.0),
                max(0.0, 1.0 - metrics.error_rate / 0.1)
            ]

            analysis['performance_score'] = statistics.mean(score_components)

            return analysis

        except Exception as e:
            logger.error(f"Performance analysis failed: {e}")
            # Return degraded performance score based on available metrics
            try:
                fallback_score = 0.5
                if hasattr(metrics, 'cpu_percent') and hasattr(metrics, 'memory_percent'):
                    cpu_score = max(0.0, 1.0 - metrics.cpu_percent / 100.0)
                    memory_score = max(0.0, 1.0 - metrics.memory_percent / 100.0)
                    fallback_score = (cpu_score + memory_score) / 2.0
            except (AttributeError, TypeError, ZeroDivisionError) as e:
                logger.debug(f"Fallback performance score calculation failed: {e}")
                fallback_score = 0.5
            return {'needs_optimization': False, 'bottlenecks': [], 'recommendations': [], 'performance_score': fallback_score}

    async def _update_baselines(self, metrics: ResourceMetrics):
        """Update performance baselines based on recent performance"""
        try:
            # Use exponential moving average to update baselines
            alpha = 0.1  # Learning rate

            # Update baselines
            self.performance_baselines['response_time'] = (
                self.performance_baselines['response_time'] * (1 - alpha) +
                metrics.avg_response_time * alpha
            )

            self.performance_baselines['throughput'] = (
                self.performance_baselines['throughput'] * (1 - alpha) +
                metrics.throughput_per_second * alpha
            )

            self.performance_baselines['cpu_usage'] = (
                self.performance_baselines['cpu_usage'] * (1 - alpha) +
                metrics.cpu_percent * alpha
            )

            self.performance_baselines['memory_usage'] = (
                self.performance_baselines['memory_usage'] * (1 - alpha) +
                metrics.memory_percent * alpha
            )

        except Exception as e:
            logger.debug(f"Failed to update baselines: {e}")

    async def _log_optimization_status(self):
        """Log current optimization status"""
        try:
            if self.resource_history:
                latest_metrics = self.resource_history[-1]

                status = {
                    'cpu_percent': latest_metrics.cpu_percent,
                    'memory_percent': latest_metrics.memory_percent,
                    'avg_response_time': latest_metrics.avg_response_time,
                    'throughput': latest_metrics.throughput_per_second,
                    'error_rate': latest_metrics.error_rate,
                    'queue_depth': latest_metrics.queue_depth,
                    'optimization_metrics': self.optimization_metrics,
                    'recent_actions': len([a for a in self.optimization_actions
                                         if (datetime.now(timezone.utc) - a.executed_at).hours < 1])
                }

                logger.debug(f"📊 Optimization Status: {json.dumps(status, indent=2)}")

        except Exception as e:
            logger.debug(f"Failed to log optimization status: {e}")
