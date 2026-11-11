"""Tests for _SchedulingMixin quality-improvement and discovery-wave methods.

Tests the bare mixin (not the composed LearningOrchestrator) using a minimal
_Host class that supplies only the bare attributes each method under test
reads.

Methods covered (per ticket):
1. _analyze_quality_trends() -> dict carrying average_quality from
   self.global_metrics.average_extraction_quality
2. _identify_improvement_opportunities() -> 'quality_threshold_adjustment'
   when average_quality < 75, empty list when >= 75 (both branches)
3. _apply_quality_improvement() -> True for the quality_threshold_adjustment
   type when self.quality_scorer is truthy, False for any other type
4. _schedule_discovery_wave() -> one discovery task per discovered domain,
   task_type == 'discovery', priority == 6

_skipped: _global_discovery_scheduler / _performance_monitor /
_wait_for_discovery_wave (infinite while-loops needing a running event loop
and self._running teardown, out of scope for a unit test)
"""

import asyncio
import os
import sys
from types import SimpleNamespace

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from adaptive.learning_orchestrator_pkg.scheduling import _SchedulingMixin
from adaptive.learning_orchestrator_pkg.base import AdaptiveLearningTask


# _Host: minimal class inheriting ONLY from _SchedulingMixin
class _Host(_SchedulingMixin):
    """Minimal host for testing _SchedulingMixin in isolation.

    Each test sets only the bare attributes the method under test reads.
    """


# Fixtures

@pytest.fixture
def host():
    """Create a fresh _Host with the attributes scheduling methods read."""
    h = _Host()
    h.global_metrics = SimpleNamespace(average_extraction_quality=82.0)
    h.quality_scorer = object()  # any truthy object
    h.discovered_domains = set()
    h.processing_queue = asyncio.Queue()
    return h


# 1. _analyze_quality_trends

class TestAnalyzeQualityTrends:
    @pytest.mark.asyncio
    async def test_average_quality_matches_global_metrics(self, host):
        """Returned dict carries average_quality straight from global_metrics."""
        host.global_metrics.average_extraction_quality = 71.5
        trends = await host._analyze_quality_trends()
        assert trends['average_quality'] == host.global_metrics.average_extraction_quality
        assert trends['average_quality'] == 71.5

    @pytest.mark.asyncio
    async def test_returns_expected_keys(self, host):
        """Returned dict contains the documented keys."""
        trends = await host._analyze_quality_trends()
        assert set(trends.keys()) == {'average_quality', 'quality_by_domain', 'improvement_needed'}


# 2. _identify_improvement_opportunities (both branches of the 75-point threshold)

class TestIdentifyImprovementOpportunities:
    @pytest.mark.asyncio
    async def test_below_seventy_five_yields_threshold_adjustment(self, host):
        """average_quality < 75 -> one quality_threshold_adjustment opportunity."""
        opportunities = await host._identify_improvement_opportunities({'average_quality': 60})
        assert len(opportunities) == 1
        assert opportunities[0]['type'] == 'quality_threshold_adjustment'

    @pytest.mark.asyncio
    async def test_above_seventy_five_yields_none(self, host):
        """average_quality >= 75 -> empty list."""
        opportunities = await host._identify_improvement_opportunities({'average_quality': 90})
        assert opportunities == []

    @pytest.mark.asyncio
    async def test_opportunity_carries_context(self, host):
        """The emitted opportunity records the offending quality value and action."""
        opportunities = await host._identify_improvement_opportunities({'average_quality': 60})
        assert opportunities[0]['current_quality'] == 60
        assert opportunities[0]['suggested_action'] == 'lower_quality_threshold'


# 3. _apply_quality_improvement

class TestApplyQualityImprovement:
    @pytest.mark.asyncio
    async def test_returns_true_for_threshold_adjustment_with_truthy_scorer(self, host):
        """quality_threshold_adjustment + truthy quality_scorer -> True."""
        host.quality_scorer = object()
        opportunity = {
            'type': 'quality_threshold_adjustment',
            'current_quality': 60,
            'suggested_action': 'lower_quality_threshold',
        }
        result = await host._apply_quality_improvement(opportunity)
        assert result is True

    @pytest.mark.asyncio
    async def test_returns_false_for_unknown_type(self, host):
        """A different opportunity type -> False (no scorer path taken)."""
        result = await host._apply_quality_improvement({'type': 'something_else'})
        assert result is False


# 4. _schedule_discovery_wave

class TestScheduleDiscoveryWave:
    @pytest.mark.asyncio
    async def test_two_domains_queue_two_discovery_tasks(self, host):
        """2 discovered domains -> exactly 2 tasks on processing_queue."""
        host.discovered_domains = {'a.com', 'b.com'}
        await host._schedule_discovery_wave()
        assert host.processing_queue.qsize() == 2

    @pytest.mark.asyncio
    async def test_queued_tasks_are_discovery_with_priority_six(self, host):
        """Every queued task has task_type == 'discovery' and priority == 6."""
        host.discovered_domains = {'a.com', 'b.com'}
        await host._schedule_discovery_wave()
        for _ in range(2):
            task = host.processing_queue.get_nowait()
            assert isinstance(task, AdaptiveLearningTask)
            assert task.task_type == 'discovery'
            assert task.priority == 6

    @pytest.mark.asyncio
    async def test_empty_domains_queue_nothing(self, host):
        """No discovered domains -> empty queue."""
        host.discovered_domains = set()
        await host._schedule_discovery_wave()
        assert host.processing_queue.empty()
