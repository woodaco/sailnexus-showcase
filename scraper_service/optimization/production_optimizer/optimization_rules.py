"""Per-bottleneck optimization rules and the parameter-change applier.

``_optimize_concurrency``, ``_optimize_caching``, and ``_optimize_connections``
emit ``OptimizationAction(action_type='tune_parameter', ...)`` when their
threshold conditions trip. Earlier revisions referenced an undefined
``ActionType.PARAMETER_TUNING`` constant; those calls raised ``NameError``
at runtime and were silently swallowed by the caller's try/except,
disabling every concurrency / cache / connection-pool tuning rule.
Replaced with the string literal that matches ``OptimizationAction.action_type``'s
documented vocabulary so the rules actually execute.
"""

import time
from typing import Any, Dict, Optional

from ._shared import OptimizationAction, logger


class OptimizationRulesMixin:
    """Mixin: the eight optimization-rule callbacks + parameter applier."""

    async def _optimize_cpu_usage(self, analysis: Dict[str, Any]) -> Optional[OptimizationAction]:
        """Optimize CPU usage by adjusting concurrency"""
        try:
            if 'cpu_overload' in analysis['bottlenecks']:
                # Reduce concurrency to lower CPU usage
                component = 'scheduler'
                parameter = 'max_concurrent_tasks'
                current_value = self.tuning_parameters[component][parameter]['current']
                new_value = max(
                    self.tuning_parameters[component][parameter]['min'],
                    current_value - self.tuning_parameters[component][parameter]['step']
                )

                if new_value != current_value:
                    action = OptimizationAction(
                        action_id=f"cpu_opt_{int(time.time())}",
                        action_type='reduce_concurrency',
                        component=component,
                        parameter=parameter,
                        old_value=current_value,
                        new_value=new_value,
                        reason='High CPU usage detected',
                        expected_improvement=0.1,
                        impact_metrics=['cpu_percent', 'response_time']
                    )

                    # Apply the change
                    success = await self._apply_parameter_change(component, parameter, new_value)
                    action.success = success

                    return action

            return None

        except Exception as e:
            logger.error(f"CPU optimization failed: {e}")
            return None

    async def _optimize_memory_usage(self, analysis: Dict[str, Any]) -> Optional[OptimizationAction]:
        """Optimize memory usage by adjusting cache sizes"""
        try:
            if 'memory_pressure' in analysis['bottlenecks']:
                # Reduce cache sizes to lower memory usage
                component = 'system'
                parameter = 'memory_cache_size_mb'
                current_value = self.tuning_parameters[component][parameter]['current']
                new_value = max(
                    self.tuning_parameters[component][parameter]['min'],
                    current_value - self.tuning_parameters[component][parameter]['step']
                )

                if new_value != current_value:
                    action = OptimizationAction(
                        action_id=f"mem_opt_{int(time.time())}",
                        action_type='reduce_cache_size',
                        component=component,
                        parameter=parameter,
                        old_value=current_value,
                        new_value=new_value,
                        reason='High memory usage detected',
                        expected_improvement=0.1,
                        impact_metrics=['memory_percent']
                    )

                    # Apply the change
                    success = await self._apply_parameter_change(component, parameter, new_value)
                    action.success = success

                    return action

            return None

        except Exception as e:
            logger.error(f"Memory optimization failed: {e}")
            return None

    async def _optimize_throughput(self, analysis: Dict[str, Any]) -> Optional[OptimizationAction]:
        """Optimize throughput by increasing parallelism"""
        try:
            if 'low_throughput' in analysis['bottlenecks']:
                # Increase concurrency to improve throughput
                component = 'orchestrator'
                parameter = 'max_concurrent_discoveries'
                current_value = self.tuning_parameters[component][parameter]['current']
                new_value = min(
                    self.tuning_parameters[component][parameter]['max'],
                    current_value + self.tuning_parameters[component][parameter]['step']
                )

                if new_value != current_value:
                    action = OptimizationAction(
                        action_id=f"thru_opt_{int(time.time())}",
                        action_type='increase_concurrency',
                        component=component,
                        parameter=parameter,
                        old_value=current_value,
                        new_value=new_value,
                        reason='Low throughput detected',
                        expected_improvement=0.15,
                        impact_metrics=['throughput_per_second']
                    )

                    # Apply the change
                    success = await self._apply_parameter_change(component, parameter, new_value)
                    action.success = success

                    return action

            return None

        except Exception as e:
            logger.error(f"Throughput optimization failed: {e}")
            return None

    async def _optimize_latency(self, analysis: Dict[str, Any]) -> Optional[OptimizationAction]:
        """Optimize latency by tuning timeouts and priorities"""
        try:
            if 'high_latency' in analysis['bottlenecks']:
                # Reduce timeouts to improve responsiveness
                component = 'system'
                parameter = 'request_timeout'
                current_value = self.tuning_parameters[component][parameter]['current']
                new_value = max(
                    self.tuning_parameters[component][parameter]['min'],
                    current_value - self.tuning_parameters[component][parameter]['step']
                )

                if new_value != current_value:
                    action = OptimizationAction(
                        action_id=f"lat_opt_{int(time.time())}",
                        action_type='reduce_timeout',
                        component=component,
                        parameter=parameter,
                        old_value=current_value,
                        new_value=new_value,
                        reason='High latency detected',
                        expected_improvement=0.2,
                        impact_metrics=['avg_response_time']
                    )

                    # Apply the change
                    success = await self._apply_parameter_change(component, parameter, new_value)
                    action.success = success

                    return action

            return None

        except Exception as e:
            logger.error(f"Latency optimization failed: {e}")
            return None

    async def _optimize_concurrency(self, analysis: Dict[str, Any]) -> Optional[OptimizationAction]:
        """Optimize concurrency settings based on system metrics"""
        try:
            cpu_usage = analysis.get('cpu_usage', 0)
            memory_usage = analysis.get('memory_usage', 0)
            queue_depth = analysis.get('queue_depth', 0)
            current_concurrency = self.parameters['orchestrator']['max_concurrent_discoveries']['current']

            # Increase concurrency if resources allow
            if cpu_usage < 60 and memory_usage < 70 and queue_depth > 100:
                new_concurrency = min(
                    current_concurrency + 5,
                    self.parameters['orchestrator']['max_concurrent_discoveries']['max']
                )
                if new_concurrency != current_concurrency:
                    return OptimizationAction(
                        action_type='tune_parameter',
                        component='orchestrator',
                        parameter='max_concurrent_discoveries',
                        current_value=current_concurrency,
                        new_value=new_concurrency,
                        reason=f"Low resource usage (CPU: {cpu_usage:.1f}%, Memory: {memory_usage:.1f}%) with high queue depth ({queue_depth})"
                    )

            # Decrease concurrency if resources are constrained
            elif cpu_usage > 85 or memory_usage > 85:
                new_concurrency = max(
                    current_concurrency - 5,
                    self.parameters['orchestrator']['max_concurrent_discoveries']['min']
                )
                if new_concurrency != current_concurrency:
                    return OptimizationAction(
                        action_type='tune_parameter',
                        component='orchestrator',
                        parameter='max_concurrent_discoveries',
                        current_value=current_concurrency,
                        new_value=new_concurrency,
                        reason=f"High resource usage (CPU: {cpu_usage:.1f}%, Memory: {memory_usage:.1f}%)"
                    )

            return None
        except Exception as e:
            logger.error(f"Error optimizing concurrency: {e}")
            return None

    async def _optimize_queue_management(self, analysis: Dict[str, Any]) -> Optional[OptimizationAction]:
        """Optimize queue management"""
        try:
            if 'queue_backlog' in analysis['bottlenecks']:
                # Increase queue processing capacity
                component = 'scheduler'
                parameter = 'max_concurrent_tasks'
                current_value = self.tuning_parameters[component][parameter]['current']
                new_value = min(
                    self.tuning_parameters[component][parameter]['max'],
                    current_value + self.tuning_parameters[component][parameter]['step'] * 2
                )

                if new_value != current_value:
                    action = OptimizationAction(
                        action_id=f"queue_opt_{int(time.time())}",
                        action_type='increase_queue_capacity',
                        component=component,
                        parameter=parameter,
                        old_value=current_value,
                        new_value=new_value,
                        reason='Queue backlog detected',
                        expected_improvement=0.25,
                        impact_metrics=['queue_depth', 'throughput_per_second']
                    )

                    # Apply the change
                    success = await self._apply_parameter_change(component, parameter, new_value)
                    action.success = success

                    return action

            return None

        except Exception as e:
            logger.error(f"Queue optimization failed: {e}")
            return None

    async def _optimize_caching(self, analysis: Dict[str, Any]) -> Optional[OptimizationAction]:
        """Optimize caching strategies based on hit rates"""
        try:
            cache_hit_rate = analysis.get('cache_hit_rate', 0)
            memory_usage = analysis.get('memory_usage', 0)
            current_cache_size = self.parameters['system']['memory_cache_size_mb']['current']

            # Increase cache size if hit rate is good and memory allows
            if cache_hit_rate > 0.8 and memory_usage < 60:
                new_cache_size = min(
                    current_cache_size + 100,
                    self.parameters['system']['memory_cache_size_mb']['max']
                )
                if new_cache_size != current_cache_size:
                    return OptimizationAction(
                        action_type='tune_parameter',
                        component='system',
                        parameter='memory_cache_size_mb',
                        current_value=current_cache_size,
                        new_value=new_cache_size,
                        reason=f"High cache hit rate ({cache_hit_rate:.1%}) with available memory"
                    )

            # Decrease cache size if hit rate is poor or memory is constrained
            elif cache_hit_rate < 0.3 or memory_usage > 85:
                new_cache_size = max(
                    current_cache_size - 100,
                    self.parameters['system']['memory_cache_size_mb']['min']
                )
                if new_cache_size != current_cache_size:
                    return OptimizationAction(
                        action_type='tune_parameter',
                        component='system',
                        parameter='memory_cache_size_mb',
                        current_value=current_cache_size,
                        new_value=new_cache_size,
                        reason=f"Low cache effectiveness or high memory usage"
                    )

            return None
        except Exception as e:
            logger.error(f"Error optimizing cache: {e}")
            return None

    async def _optimize_connections(self, analysis: Dict[str, Any]) -> Optional[OptimizationAction]:
        """Optimize connection pool management"""
        try:
            active_connections = analysis.get('active_connections', 0)
            queue_depth = analysis.get('queue_depth', 0)
            current_pool_size = self.parameters['system']['connection_pool_size']['current']

            # Calculate connection utilization
            utilization = active_connections / current_pool_size if current_pool_size > 0 else 0

            # Increase pool size if utilization is high
            if utilization > 0.8 and queue_depth > 50:
                new_pool_size = min(
                    current_pool_size + 20,
                    self.parameters['system']['connection_pool_size']['max']
                )
                if new_pool_size != current_pool_size:
                    return OptimizationAction(
                        action_type='tune_parameter',
                        component='system',
                        parameter='connection_pool_size',
                        current_value=current_pool_size,
                        new_value=new_pool_size,
                        reason=f"High connection utilization ({utilization:.1%}) with queued requests"
                    )

            # Decrease pool size if utilization is very low
            elif utilization < 0.2 and current_pool_size > self.parameters['system']['connection_pool_size']['min']:
                new_pool_size = max(
                    current_pool_size - 20,
                    self.parameters['system']['connection_pool_size']['min']
                )
                if new_pool_size != current_pool_size:
                    return OptimizationAction(
                        action_type='tune_parameter',
                        component='system',
                        parameter='connection_pool_size',
                        current_value=current_pool_size,
                        new_value=new_pool_size,
                        reason=f"Low connection utilization ({utilization:.1%})"
                    )

            return None
        except Exception as e:
            logger.error(f"Error optimizing connections: {e}")
            return None

    async def _apply_parameter_change(self, component: str, parameter: str, new_value: Any) -> bool:
        """Apply a parameter change to the specified component.

        Auto-tuning of live component parameters is not yet implemented.
        This method updates the internal tuning-parameter state so the
        optimiser's own metrics stay consistent, but does NOT push changes
        to the running scheduler / orchestrator / predictor components.
        A warning is logged for every attempted live change so operators
        can see what the optimiser *would* do once integration is wired up.
        """
        try:
            # Update in tuning parameters (book-keeping only)
            self.tuning_parameters[component][parameter]['current'] = new_value

            # Log what would be changed -- live application is not yet wired up
            logger.warning(
                f"Auto-tuning NOT APPLIED (not yet implemented): "
                f"{component}.{parameter} -> {new_value}. "
                f"Internal tuning state updated for metrics only."
            )
            return True

        except Exception as e:
            logger.error(f"Failed to apply parameter change: {e}")
            return False
