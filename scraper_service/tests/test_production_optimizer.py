"""
tests for the ProductionOptimizer and supporting classes.

Covers: ProductionOptimizer initialization, optimization loop, performance analysis,
parameter tuning, resource metrics, LoadBalancer, ConnectionPool, CacheManager,
and global initialization functions.
"""

import asyncio
import pytest
from datetime import datetime
from unittest.mock import Mock, AsyncMock, patch
from collections import deque

import sys
import os

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from optimization.production_optimizer import (
    OptimizationStrategy,
    ResourceType,
    PerformanceMode,
    ResourceMetrics,
    OptimizationConfig,
    OptimizationAction,
    ProductionOptimizer,
    initialize_production_optimizer,
    get_production_optimizer,
)


# Enum Tests

class TestOptimizationStrategy:
    """Tests for the OptimizationStrategy enum."""

    def test_all_strategies_defined(self):
        """Verify all expected optimization strategies exist."""
        expected = {
            'THROUGHPUT_FOCUSED', 'LATENCY_FOCUSED',
            'RESOURCE_CONSERVATIVE', 'QUALITY_FOCUSED', 'BALANCED'
        }
        assert set(s.name for s in OptimizationStrategy) == expected

    def test_strategy_values_are_strings(self):
        """Verify strategy values are lowercase string identifiers."""
        assert OptimizationStrategy.BALANCED.value == "balanced"
        assert OptimizationStrategy.THROUGHPUT_FOCUSED.value == "throughput_focused"


class TestResourceType:
    """Tests for the ResourceType enum."""

    def test_all_resource_types_defined(self):
        """Verify all resource types exist."""
        expected = {'CPU', 'MEMORY', 'NETWORK', 'DISK_IO', 'CONNECTIONS', 'THREADS'}
        assert set(r.name for r in ResourceType) == expected


class TestPerformanceMode:
    """Tests for the PerformanceMode enum."""

    def test_all_modes_defined(self):
        """Verify all performance modes exist."""
        expected = {'DEVELOPMENT', 'TESTING', 'STAGING', 'PRODUCTION', 'HIGH_LOAD'}
        assert set(m.name for m in PerformanceMode) == expected

    def test_mode_values(self):
        """Verify mode string values match expected."""
        assert PerformanceMode.PRODUCTION.value == "production"
        assert PerformanceMode.HIGH_LOAD.value == "high_load"


# Dataclass Tests

class TestResourceMetrics:
    """Tests for the ResourceMetrics dataclass."""

    def test_default_values(self):
        """Verify ResourceMetrics initializes with expected defaults."""
        m = ResourceMetrics()
        assert m.cpu_percent == 0.0
        assert m.memory_percent == 0.0
        assert m.disk_io_rate == 0.0
        assert m.network_io_rate == 0.0
        assert m.active_connections == 0
        assert m.thread_count == 0
        assert m.avg_response_time == 0.0
        assert m.throughput_per_second == 0.0
        assert m.error_rate == 0.0
        assert m.queue_depth == 0
        assert isinstance(m.timestamp, datetime)

    def test_custom_values(self):
        """Verify ResourceMetrics stores custom values correctly."""
        m = ResourceMetrics(cpu_percent=75.5, memory_percent=60.0, error_rate=0.02)
        assert m.cpu_percent == 75.5
        assert m.memory_percent == 60.0
        assert m.error_rate == 0.02


class TestOptimizationConfig:
    """Tests for the OptimizationConfig dataclass."""

    def test_required_fields(self):
        """Verify OptimizationConfig requires strategy and performance_mode."""
        config = OptimizationConfig(
            strategy=OptimizationStrategy.BALANCED,
            performance_mode=PerformanceMode.PRODUCTION
        )
        assert config.strategy == OptimizationStrategy.BALANCED
        assert config.performance_mode == PerformanceMode.PRODUCTION

    def test_default_resource_limits(self):
        """Verify default resource limits are sensible production values."""
        config = OptimizationConfig(
            strategy=OptimizationStrategy.BALANCED,
            performance_mode=PerformanceMode.PRODUCTION
        )
        assert config.max_cpu_percent == 80.0
        assert config.max_memory_percent == 85.0
        assert config.max_concurrent_tasks == 50
        assert config.max_requests_per_second == 100

    def test_quality_performance_weights_sum(self):
        """Verify quality and performance weights sum to 1.0."""
        config = OptimizationConfig(
            strategy=OptimizationStrategy.BALANCED,
            performance_mode=PerformanceMode.PRODUCTION
        )
        assert config.quality_weight + config.performance_weight == pytest.approx(1.0)


class TestOptimizationAction:
    """Tests for the OptimizationAction dataclass."""

    def test_action_creation(self):
        """Verify OptimizationAction stores all fields."""
        action = OptimizationAction(
            action_id="test_1",
            action_type="scale_up",
            component="scheduler",
            parameter="max_concurrent_tasks",
            old_value=50,
            new_value=60,
            reason="Low throughput",
            expected_improvement=0.15,
            impact_metrics=['throughput_per_second']
        )
        assert action.action_id == "test_1"
        assert action.success is False
        assert action.actual_improvement is None

    def test_action_defaults(self):
        """Verify default fields on OptimizationAction."""
        action = OptimizationAction(
            action_id="x", action_type="t", component="c",
            parameter="p", old_value=1, new_value=2,
            reason="r", expected_improvement=0.1,
            impact_metrics=[]
        )
        assert isinstance(action.executed_at, datetime)
        assert action.success is False


# ProductionOptimizer Tests

class TestProductionOptimizerInit:
    """Tests for ProductionOptimizer initialization."""

    def test_init_defaults(self):
        """Verify optimizer initializes with balanced strategy and production mode."""
        opt = ProductionOptimizer()
        assert opt.current_config.strategy == OptimizationStrategy.BALANCED
        assert opt.current_config.performance_mode == PerformanceMode.PRODUCTION
        assert opt._optimizing is False

    def test_init_with_components(self):
        """Verify optimizer stores component references."""
        orch = Mock()
        sched = Mock()
        pred = Mock()
        mon = Mock()
        opt = ProductionOptimizer(orchestrator=orch, scheduler=sched, predictor=pred, monitor=mon)
        assert opt.orchestrator is orch
        assert opt.scheduler is sched
        assert opt.predictor is pred
        assert opt.monitor is mon

    def test_optimization_rules_initialized(self):
        """Verify optimization rules are populated."""
        opt = ProductionOptimizer()
        expected_rules = {
            'cpu_optimization', 'memory_optimization', 'throughput_optimization',
            'latency_optimization', 'concurrency_optimization', 'queue_optimization',
            'cache_optimization', 'connection_optimization'
        }
        assert set(opt.optimization_rules.keys()) == expected_rules

    def test_tuning_parameters_structure(self):
        """Verify tuning parameters have all expected components."""
        opt = ProductionOptimizer()
        assert 'orchestrator' in opt.tuning_parameters
        assert 'scheduler' in opt.tuning_parameters
        assert 'predictor' in opt.tuning_parameters
        assert 'system' in opt.tuning_parameters

    def test_tuning_parameter_bounds(self):
        """Verify each tuning parameter has min, max, current, step."""
        opt = ProductionOptimizer()
        for component, params in opt.tuning_parameters.items():
            for param_name, param_config in params.items():
                assert 'current' in param_config, f"Missing 'current' in {component}.{param_name}"
                assert 'min' in param_config, f"Missing 'min' in {component}.{param_name}"
                assert 'max' in param_config, f"Missing 'max' in {component}.{param_name}"
                assert 'step' in param_config, f"Missing 'step' in {component}.{param_name}"
                assert param_config['min'] <= param_config['current'] <= param_config['max'], \
                    f"Bounds violated for {component}.{param_name}"

    def test_performance_baselines_initialized(self):
        """Verify performance baselines are set."""
        opt = ProductionOptimizer()
        assert opt.performance_baselines['response_time'] == 2.0
        assert opt.performance_baselines['throughput'] == 10.0
        assert opt.performance_baselines['error_rate'] == 0.05

    def test_metrics_tracking_initialized(self):
        """Verify optimization metrics start at zero."""
        opt = ProductionOptimizer()
        assert opt.optimization_metrics['total_optimizations'] == 0
        assert opt.optimization_metrics['successful_optimizations'] == 0

    def test_resource_history_is_bounded(self):
        """Verify resource history is a bounded deque."""
        opt = ProductionOptimizer()
        assert isinstance(opt.resource_history, deque)
        assert opt.resource_history.maxlen == 1000

    def test_optimization_actions_is_bounded(self):
        """Verify optimization actions deque is bounded."""
        opt = ProductionOptimizer()
        assert isinstance(opt.optimization_actions, deque)
        assert opt.optimization_actions.maxlen == 500


# Performance Analysis Tests

class TestPerformanceAnalysis:
    """Tests for _analyze_performance method."""

    @pytest.mark.asyncio
    async def test_healthy_metrics_no_optimization(self):
        """Verify no optimization needed when all metrics are within targets."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=50.0,
            memory_percent=60.0,
            avg_response_time=1.0,
            throughput_per_second=15.0,
            error_rate=0.01,
            queue_depth=10
        )
        analysis = await opt._analyze_performance(metrics)
        assert analysis['needs_optimization'] is False
        assert len(analysis['bottlenecks']) == 0

    @pytest.mark.asyncio
    async def test_cpu_overload_detected(self):
        """Verify CPU overload bottleneck is detected above threshold."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=95.0,
            memory_percent=50.0,
            avg_response_time=1.0,
            throughput_per_second=15.0,
            error_rate=0.01,
            queue_depth=10
        )
        analysis = await opt._analyze_performance(metrics)
        assert analysis['needs_optimization'] is True
        assert 'cpu_overload' in analysis['bottlenecks']
        assert 'reduce_concurrency' in analysis['recommendations']

    @pytest.mark.asyncio
    async def test_memory_pressure_detected(self):
        """Verify memory pressure bottleneck is detected above threshold."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=50.0,
            memory_percent=90.0,
            avg_response_time=1.0,
            throughput_per_second=15.0,
            error_rate=0.01,
            queue_depth=10
        )
        analysis = await opt._analyze_performance(metrics)
        assert analysis['needs_optimization'] is True
        assert 'memory_pressure' in analysis['bottlenecks']

    @pytest.mark.asyncio
    async def test_high_latency_detected(self):
        """Verify high latency bottleneck when response time exceeds target."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=50.0,
            memory_percent=50.0,
            avg_response_time=5.0,
            throughput_per_second=15.0,
            error_rate=0.01,
            queue_depth=10
        )
        analysis = await opt._analyze_performance(metrics)
        assert 'high_latency' in analysis['bottlenecks']

    @pytest.mark.asyncio
    async def test_low_throughput_detected(self):
        """Verify low throughput bottleneck when below target."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=50.0,
            memory_percent=50.0,
            avg_response_time=1.0,
            throughput_per_second=2.0,
            error_rate=0.01,
            queue_depth=10
        )
        analysis = await opt._analyze_performance(metrics)
        assert 'low_throughput' in analysis['bottlenecks']

    @pytest.mark.asyncio
    async def test_high_error_rate_detected(self):
        """Verify high error rate bottleneck when above threshold."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=50.0,
            memory_percent=50.0,
            avg_response_time=1.0,
            throughput_per_second=15.0,
            error_rate=0.1,
            queue_depth=10
        )
        analysis = await opt._analyze_performance(metrics)
        assert 'high_error_rate' in analysis['bottlenecks']

    @pytest.mark.asyncio
    async def test_queue_backlog_detected(self):
        """Verify queue backlog bottleneck at high queue depth."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=50.0,
            memory_percent=50.0,
            avg_response_time=1.0,
            throughput_per_second=15.0,
            error_rate=0.01,
            queue_depth=200
        )
        analysis = await opt._analyze_performance(metrics)
        assert 'queue_backlog' in analysis['bottlenecks']

    @pytest.mark.asyncio
    async def test_multiple_bottlenecks_detected(self):
        """Verify multiple bottlenecks can be detected simultaneously."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=95.0,
            memory_percent=90.0,
            avg_response_time=5.0,
            throughput_per_second=2.0,
            error_rate=0.1,
            queue_depth=200
        )
        analysis = await opt._analyze_performance(metrics)
        assert analysis['needs_optimization'] is True
        assert len(analysis['bottlenecks']) >= 5

    @pytest.mark.asyncio
    async def test_performance_score_perfect_system(self):
        """Verify performance score is high for a perfectly healthy system."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=10.0,
            memory_percent=20.0,
            avg_response_time=0.5,
            throughput_per_second=20.0,
            error_rate=0.0,
            queue_depth=0
        )
        analysis = await opt._analyze_performance(metrics)
        assert analysis['performance_score'] > 0.7

    @pytest.mark.asyncio
    async def test_performance_score_degraded_system(self):
        """Verify performance score is low for a stressed system."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            cpu_percent=95.0,
            memory_percent=95.0,
            avg_response_time=9.0,
            throughput_per_second=1.0,
            error_rate=0.09,
            queue_depth=500
        )
        analysis = await opt._analyze_performance(metrics)
        assert analysis['performance_score'] < 0.3


# Optimization Action Tests

class TestCpuOptimization:
    """Tests for _optimize_cpu_usage."""

    @pytest.mark.asyncio
    async def test_reduces_concurrency_on_cpu_overload(self):
        """Verify CPU optimization reduces scheduler concurrency."""
        opt = ProductionOptimizer()
        analysis = {'bottlenecks': ['cpu_overload'], 'recommendations': ['reduce_concurrency']}
        action = await opt._optimize_cpu_usage(analysis)
        assert action is not None
        assert action.action_type == 'reduce_concurrency'
        assert action.component == 'scheduler'
        assert action.new_value < action.old_value

    @pytest.mark.asyncio
    async def test_no_action_without_cpu_overload(self):
        """Verify no action when CPU is not overloaded."""
        opt = ProductionOptimizer()
        analysis = {'bottlenecks': ['memory_pressure'], 'recommendations': []}
        action = await opt._optimize_cpu_usage(analysis)
        assert action is None

    @pytest.mark.asyncio
    async def test_cpu_optimization_respects_minimum(self):
        """Verify CPU optimization does not go below minimum value."""
        opt = ProductionOptimizer()
        # Set current to minimum
        opt.tuning_parameters['scheduler']['max_concurrent_tasks']['current'] = \
            opt.tuning_parameters['scheduler']['max_concurrent_tasks']['min']
        analysis = {'bottlenecks': ['cpu_overload'], 'recommendations': ['reduce_concurrency']}
        action = await opt._optimize_cpu_usage(analysis)
        # When already at min, new_value == current, so no action taken
        assert action is None


class TestMemoryOptimization:
    """Tests for _optimize_memory_usage."""

    @pytest.mark.asyncio
    async def test_reduces_cache_on_memory_pressure(self):
        """Verify memory optimization reduces cache size."""
        opt = ProductionOptimizer()
        analysis = {'bottlenecks': ['memory_pressure'], 'recommendations': ['optimize_memory_usage']}
        action = await opt._optimize_memory_usage(analysis)
        assert action is not None
        assert action.action_type == 'reduce_cache_size'
        assert action.new_value < action.old_value

    @pytest.mark.asyncio
    async def test_no_action_without_memory_pressure(self):
        """Verify no action when memory is fine."""
        opt = ProductionOptimizer()
        analysis = {'bottlenecks': ['cpu_overload'], 'recommendations': []}
        action = await opt._optimize_memory_usage(analysis)
        assert action is None


class TestThroughputOptimization:
    """Tests for _optimize_throughput."""

    @pytest.mark.asyncio
    async def test_increases_concurrency_on_low_throughput(self):
        """Verify throughput optimization increases orchestrator concurrency."""
        opt = ProductionOptimizer()
        analysis = {'bottlenecks': ['low_throughput'], 'recommendations': ['optimize_throughput']}
        action = await opt._optimize_throughput(analysis)
        assert action is not None
        assert action.action_type == 'increase_concurrency'
        assert action.new_value > action.old_value

    @pytest.mark.asyncio
    async def test_throughput_respects_maximum(self):
        """Verify throughput optimization does not exceed maximum."""
        opt = ProductionOptimizer()
        opt.tuning_parameters['orchestrator']['max_concurrent_discoveries']['current'] = \
            opt.tuning_parameters['orchestrator']['max_concurrent_discoveries']['max']
        analysis = {'bottlenecks': ['low_throughput'], 'recommendations': ['optimize_throughput']}
        action = await opt._optimize_throughput(analysis)
        assert action is None


class TestLatencyOptimization:
    """Tests for _optimize_latency."""

    @pytest.mark.asyncio
    async def test_reduces_timeout_on_high_latency(self):
        """Verify latency optimization reduces request timeouts."""
        opt = ProductionOptimizer()
        analysis = {'bottlenecks': ['high_latency'], 'recommendations': ['optimize_latency']}
        action = await opt._optimize_latency(analysis)
        assert action is not None
        assert action.action_type == 'reduce_timeout'
        assert action.new_value < action.old_value


class TestQueueOptimization:
    """Tests for _optimize_queue_management."""

    @pytest.mark.asyncio
    async def test_increases_capacity_on_queue_backlog(self):
        """Verify queue optimization increases processing capacity."""
        opt = ProductionOptimizer()
        analysis = {'bottlenecks': ['queue_backlog'], 'recommendations': ['increase_processing_capacity']}
        action = await opt._optimize_queue_management(analysis)
        assert action is not None
        assert action.action_type == 'increase_queue_capacity'
        assert action.new_value > action.old_value


# Parameter Change Application Tests

class TestApplyParameterChange:
    """Tests for _apply_parameter_change."""

    @pytest.mark.asyncio
    async def test_updates_tuning_parameters(self):
        """Verify parameter change updates the internal state."""
        opt = ProductionOptimizer()
        old_val = opt.tuning_parameters['scheduler']['max_concurrent_tasks']['current']
        success = await opt._apply_parameter_change('scheduler', 'max_concurrent_tasks', old_val + 10)
        assert success is True
        assert opt.tuning_parameters['scheduler']['max_concurrent_tasks']['current'] == old_val + 10

    @pytest.mark.asyncio
    async def test_apply_scheduler_parameter_with_scheduler(self):
        """Verify parameter change is attempted on scheduler component."""
        scheduler_mock = Mock()
        opt = ProductionOptimizer(scheduler=scheduler_mock)
        success = await opt._apply_parameter_change('scheduler', 'max_concurrent_tasks', 100)
        assert success is True

    @pytest.mark.asyncio
    async def test_apply_orchestrator_parameter(self):
        """Verify parameter change works for orchestrator component."""
        orch_mock = Mock()
        opt = ProductionOptimizer(orchestrator=orch_mock)
        success = await opt._apply_parameter_change('orchestrator', 'max_concurrent_discoveries', 50)
        assert success is True

    @pytest.mark.asyncio
    async def test_apply_predictor_parameter(self):
        """Verify parameter change works for predictor component."""
        pred_mock = Mock()
        opt = ProductionOptimizer(predictor=pred_mock)
        success = await opt._apply_parameter_change('predictor', 'cache_size', 2000)
        assert success is True


# Baseline Update Tests

class TestBaselineUpdates:
    """Tests for _update_baselines."""

    @pytest.mark.asyncio
    async def test_baselines_update_with_ema(self):
        """Verify baselines are updated using exponential moving average."""
        opt = ProductionOptimizer()
        old_rt = opt.performance_baselines['response_time']
        metrics = ResourceMetrics(
            avg_response_time=5.0,
            throughput_per_second=20.0,
            cpu_percent=40.0,
            memory_percent=30.0
        )
        await opt._update_baselines(metrics)
        new_rt = opt.performance_baselines['response_time']
        # EMA: new = old * 0.9 + new_value * 0.1
        expected = old_rt * 0.9 + 5.0 * 0.1
        assert new_rt == pytest.approx(expected, abs=0.001)

    @pytest.mark.asyncio
    async def test_baselines_converge_over_iterations(self):
        """Verify baselines converge towards actual metrics over multiple updates."""
        opt = ProductionOptimizer()
        metrics = ResourceMetrics(
            avg_response_time=10.0,
            throughput_per_second=50.0,
            cpu_percent=30.0,
            memory_percent=25.0
        )
        for _ in range(100):
            await opt._update_baselines(metrics)
        assert opt.performance_baselines['response_time'] == pytest.approx(10.0, abs=0.5)


# Get Metrics Helper Tests

class TestMetricsHelpers:
    """Tests for _get_average_response_time, _get_current_throughput, etc."""

    @pytest.mark.asyncio
    async def test_avg_response_time_no_monitor(self):
        """Verify default response time returned when no monitor available."""
        opt = ProductionOptimizer()
        result = await opt._get_average_response_time()
        assert result == 2.0

    @pytest.mark.asyncio
    async def test_avg_response_time_with_monitor(self):
        """Verify response time is computed from monitor data."""
        monitor = Mock()
        monitor.get_performance_summary.return_value = {
            'component_profiles': {
                'comp1': {'average_response_time': 1.5},
                'comp2': {'average_response_time': 2.5}
            }
        }
        opt = ProductionOptimizer(monitor=monitor)
        result = await opt._get_average_response_time()
        assert result == pytest.approx(2.0, abs=0.01)

    @pytest.mark.asyncio
    async def test_throughput_no_scheduler(self):
        """Verify default throughput returned when no scheduler available."""
        opt = ProductionOptimizer()
        result = await opt._get_current_throughput()
        assert result == 10.0

    @pytest.mark.asyncio
    async def test_throughput_with_scheduler(self):
        """Verify throughput is computed from scheduler data."""
        scheduler = AsyncMock()
        scheduler.get_scheduler_status.return_value = {
            'metrics': {'throughput_per_hour': 36000}
        }
        opt = ProductionOptimizer(scheduler=scheduler)
        result = await opt._get_current_throughput()
        assert result == pytest.approx(10.0, abs=0.01)

    @pytest.mark.asyncio
    async def test_error_rate_no_monitor(self):
        """Verify zero error rate when no monitor available."""
        opt = ProductionOptimizer()
        result = await opt._get_error_rate()
        assert result == 0.0

    @pytest.mark.asyncio
    async def test_error_rate_with_monitor(self):
        """Verify error rate computed from monitor data."""
        monitor = Mock()
        monitor.get_performance_summary.return_value = {
            'total_requests': 100,
            'error_count': 5
        }
        opt = ProductionOptimizer(monitor=monitor)
        result = await opt._get_error_rate()
        assert result == pytest.approx(0.05, abs=0.001)

    @pytest.mark.asyncio
    async def test_queue_depth_no_scheduler(self):
        """Verify zero queue depth when no scheduler available."""
        opt = ProductionOptimizer()
        result = await opt._get_queue_depth()
        assert result == 0


# Optimization Status Tests

class TestGetOptimizationStatus:
    """Tests for get_optimization_status."""

    def test_status_without_metrics(self):
        """Verify status returns zeros when no metrics collected."""
        opt = ProductionOptimizer()
        status = opt.get_optimization_status()
        assert status['is_optimizing'] is False
        assert status['current_metrics']['cpu_percent'] == 0
        assert status['current_config']['strategy'] == 'balanced'

    def test_status_with_metrics(self):
        """Verify status returns latest metrics when available."""
        opt = ProductionOptimizer()
        opt.resource_history.append(ResourceMetrics(cpu_percent=55.0, memory_percent=40.0))
        status = opt.get_optimization_status()
        assert status['current_metrics']['cpu_percent'] == 55.0

    def test_status_includes_recent_actions(self):
        """Verify status includes recent optimization actions."""
        opt = ProductionOptimizer()
        action = OptimizationAction(
            action_id="t1", action_type="scale_up", component="scheduler",
            parameter="tasks", old_value=10, new_value=20,
            reason="test", expected_improvement=0.1, impact_metrics=['throughput']
        )
        action.success = True
        opt.optimization_actions.append(action)
        status = opt.get_optimization_status()
        assert len(status['recent_actions']) == 1
        assert status['recent_actions'][0]['success'] is True

    def test_status_includes_tuning_parameters(self):
        """Verify status includes current tuning parameter values."""
        opt = ProductionOptimizer()
        status = opt.get_optimization_status()
        assert 'tuning_parameters' in status
        assert 'orchestrator' in status['tuning_parameters']


# Apply Optimizations Tests

class TestApplyOptimizations:
    """Tests for _apply_optimizations."""

    @pytest.mark.asyncio
    async def test_applies_known_recommendations(self):
        """Verify known recommendations trigger optimization rules."""
        opt = ProductionOptimizer()
        analysis = {
            'bottlenecks': ['cpu_overload'],
            'recommendations': ['cpu_optimization']
        }
        await opt._apply_optimizations(analysis)
        assert opt.optimization_metrics['total_optimizations'] >= 1

    @pytest.mark.asyncio
    async def test_ignores_unknown_recommendations(self):
        """Verify unknown recommendations are silently ignored."""
        opt = ProductionOptimizer()
        analysis = {
            'bottlenecks': [],
            'recommendations': ['unknown_rule']
        }
        await opt._apply_optimizations(analysis)
        assert opt.optimization_metrics['total_optimizations'] == 0


# Start/Stop Optimization Tests

class TestStartStopOptimization:
    """Tests for start_optimization and stop_optimization."""

    @pytest.mark.asyncio
    async def test_start_optimization_sets_flag(self):
        """Verify start_optimization sets the _optimizing flag."""
        opt = ProductionOptimizer()
        with patch.object(opt.load_balancer, 'initialize', new_callable=AsyncMock), \
             patch.object(opt.connection_pool, 'initialize', new_callable=AsyncMock), \
             patch.object(opt.cache_manager, 'initialize', new_callable=AsyncMock):
            result = await opt.start_optimization()
            assert result is True
            assert opt._optimizing is True
            # Cleanup: stop so the background task doesn't leak
            opt._optimizing = False
            if opt._optimization_task:
                opt._optimization_task.cancel()
                try:
                    await opt._optimization_task
                except asyncio.CancelledError:
                    pass

    @pytest.mark.asyncio
    async def test_start_optimization_idempotent(self):
        """Verify calling start when already running returns True."""
        opt = ProductionOptimizer()
        opt._optimizing = True
        result = await opt.start_optimization()
        assert result is True

    @pytest.mark.asyncio
    async def test_stop_optimization_clears_flag(self):
        """Verify stop_optimization clears the _optimizing flag."""
        opt = ProductionOptimizer()
        opt._optimizing = True
        with patch.object(opt.load_balancer, 'cleanup', new_callable=AsyncMock), \
             patch.object(opt.connection_pool, 'cleanup', new_callable=AsyncMock), \
             patch.object(opt.cache_manager, 'cleanup', new_callable=AsyncMock):
            await opt.stop_optimization()
            assert opt._optimizing is False

    @pytest.mark.asyncio
    async def test_start_optimization_failure(self):
        """Verify start returns False when initialization fails."""
        opt = ProductionOptimizer()
        with patch.object(opt.load_balancer, 'initialize', new_callable=AsyncMock, side_effect=Exception("Redis down")), \
             patch.object(opt.connection_pool, 'initialize', new_callable=AsyncMock), \
             patch.object(opt.cache_manager, 'initialize', new_callable=AsyncMock):
            result = await opt.start_optimization()
            assert result is False
            assert opt._optimizing is False


# Cleanup Tests

class TestCleanup:
    """Tests for optimizer cleanup."""

    @pytest.mark.asyncio
    async def test_cleanup_clears_state(self):
        """Verify cleanup clears resource history and actions."""
        opt = ProductionOptimizer()
        opt.resource_history.append(ResourceMetrics())
        opt.optimization_actions.append(
            OptimizationAction(
                action_id="x", action_type="t", component="c",
                parameter="p", old_value=1, new_value=2,
                reason="r", expected_improvement=0.1, impact_metrics=[]
            )
        )
        with patch.object(opt, 'stop_optimization', new_callable=AsyncMock):
            await opt.cleanup()
        assert len(opt.resource_history) == 0
        assert len(opt.optimization_actions) == 0


# Global Function Tests

class TestGlobalFunctions:
    """Tests for module-level functions."""

    def test_get_production_optimizer_returns_instance(self):
        """Verify get_production_optimizer returns a ProductionOptimizer."""
        result = get_production_optimizer()
        assert isinstance(result, ProductionOptimizer)

    @pytest.mark.asyncio
    async def test_initialize_production_optimizer(self):
        """Verify initialize_production_optimizer creates new instance."""
        with patch('optimization.production_optimizer.optimizer.ProductionOptimizer') as MockOpt:
            mock_instance = MockOpt.return_value
            mock_instance.start_optimization = AsyncMock(return_value=True)
            result = await initialize_production_optimizer(
                orchestrator=Mock(), scheduler=Mock()
            )
            assert result is True
