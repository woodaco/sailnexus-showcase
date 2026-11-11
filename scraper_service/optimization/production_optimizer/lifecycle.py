"""Lifecycle: start/stop, optimization loop, action dispatch, status, cleanup."""

import asyncio
from typing import Any, Dict

from ._shared import logger


class LifecycleMixin:
    """Mixin: start/stop loop, ``_apply_optimizations``, status reporter, cleanup."""

    async def start_optimization(self) -> bool:
        """Start the production optimization system"""
        try:
            if self._optimizing:
                logger.warning("Production optimizer is already running")
                return True

            logger.info("🚀 Starting Production Optimization System")

            self._optimizing = True

            # Start optimization task
            self._optimization_task = asyncio.create_task(self._optimization_loop())

            # Initialize optimization components
            await self.load_balancer.initialize()
            await self.connection_pool.initialize()
            await self.cache_manager.initialize()

            logger.info("✅ Production Optimization System started successfully")
            return True

        except Exception as e:
            logger.error(f"Failed to start production optimizer: {e}")
            self._optimizing = False
            return False

    async def stop_optimization(self):
        """Stop the production optimization system"""
        try:
            logger.info("🛑 Stopping Production Optimization System")

            self._optimizing = False

            # Cancel optimization task
            if self._optimization_task:
                self._optimization_task.cancel()

            # Cleanup optimization components
            await self.load_balancer.cleanup()
            await self.connection_pool.cleanup()
            await self.cache_manager.cleanup()

            # Wait for task completion
            await asyncio.sleep(1)

            logger.info("✅ Production Optimization System stopped")

        except Exception as e:
            logger.error(f"Error stopping production optimizer: {e}")

    async def _optimization_loop(self):
        """Main optimization loop"""
        logger.info("⚡ Production optimization loop started")

        while self._optimizing:
            try:
                # Collect current metrics
                current_metrics = await self._collect_resource_metrics()
                self.resource_history.append(current_metrics)

                # Analyze performance against baselines
                performance_analysis = await self._analyze_performance(current_metrics)

                # Apply optimization rules if needed
                if performance_analysis['needs_optimization']:
                    await self._apply_optimizations(performance_analysis)

                # Update performance baselines
                await self._update_baselines(current_metrics)

                # Log optimization status
                if len(self.resource_history) % 10 == 0:  # Every 10 iterations
                    await self._log_optimization_status()

                # Wait for next optimization cycle
                await asyncio.sleep(self.current_config.optimization_interval)

            except Exception as e:
                logger.error(f"Optimization loop error: {e}")
                await asyncio.sleep(self.current_config.optimization_interval)

    async def _apply_optimizations(self, analysis: Dict[str, Any]):
        """Apply optimizations based on performance analysis"""
        try:
            for recommendation in analysis['recommendations']:
                optimization_rule = self.optimization_rules.get(recommendation)
                if optimization_rule:
                    try:
                        action = await optimization_rule(analysis)
                        if action:
                            self.optimization_actions.append(action)
                            self.optimization_metrics['total_optimizations'] += 1

                            if action.success:
                                self.optimization_metrics['successful_optimizations'] += 1

                            logger.info(f"⚡ Applied optimization: {action.action_type} for {action.component}")
                    except Exception as e:
                        logger.error(f"Optimization rule {recommendation} failed: {e}")
                        continue

        except Exception as e:
            logger.error(f"Failed to apply optimizations: {e}")

    def get_optimization_status(self) -> Dict[str, Any]:
        """Get current optimization status and metrics"""
        try:
            latest_metrics = self.resource_history[-1] if self.resource_history else None

            return {
                'is_optimizing': self._optimizing,
                'current_config': {
                    'strategy': self.current_config.strategy.value,
                    'performance_mode': self.current_config.performance_mode.value,
                    'max_cpu_percent': self.current_config.max_cpu_percent,
                    'max_memory_percent': self.current_config.max_memory_percent,
                    'target_response_time': self.current_config.target_response_time
                },
                'current_metrics': {
                    'cpu_percent': latest_metrics.cpu_percent if latest_metrics else 0,
                    'memory_percent': latest_metrics.memory_percent if latest_metrics else 0,
                    'avg_response_time': latest_metrics.avg_response_time if latest_metrics else 0,
                    'throughput': latest_metrics.throughput_per_second if latest_metrics else 0,
                    'error_rate': latest_metrics.error_rate if latest_metrics else 0
                },
                'optimization_metrics': self.optimization_metrics,
                'performance_baselines': self.performance_baselines,
                'tuning_parameters': {
                    component: {param: config['current'] for param, config in params.items()}
                    for component, params in self.tuning_parameters.items()
                },
                'recent_actions': [
                    {
                        'action_type': action.action_type,
                        'component': action.component,
                        'parameter': action.parameter,
                        'new_value': action.new_value,
                        'success': action.success,
                        'executed_at': action.executed_at.isoformat()
                    }
                    for action in list(self.optimization_actions)[-10:]  # Last 10 actions
                ]
            }

        except Exception as e:
            logger.error(f"Failed to get optimization status: {e}")
            return {'error': str(e)}

    async def cleanup(self):
        """Cleanup optimization resources"""
        try:
            await self.stop_optimization()
            self.resource_history.clear()
            self.optimization_actions.clear()
            logger.info("✅ Production Optimizer cleaned up successfully")
        except Exception as e:
            logger.error(f"Error during optimizer cleanup: {e}")
