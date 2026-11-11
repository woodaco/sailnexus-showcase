"""Tests for _TaskProcessingMixin._create_enrichment_tasks.

Tests the bare mixin (not the composed LearningOrchestrator) using a minimal
_Host class that supplies only the attributes _create_enrichment_tasks touches.

Tests cover:
1. Two extracted boats -> exactly two enrichment tasks on queue
2. Each task has task_type == 'enrichment'
3. Each task's metadata contains the source boat data and source_url
4. task_id format encodes make and model
5. priority == 6, url == ''
6. Boats missing make or model are skipped

_skipped: _adaptive_learning_worker (infinite while-loop, no separable helper)
"""

import asyncio
import sys
import os
import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from adaptive.learning_orchestrator_pkg.task_processing import _TaskProcessingMixin
from adaptive.learning_orchestrator_pkg.base import AdaptiveLearningTask


# _Host: minimal class inheriting ONLY from _TaskProcessingMixin
class _Host(_TaskProcessingMixin):
    """Minimal host for testing _TaskProcessingMixin in isolation."""
    def __init__(self):
        self.processing_queue = asyncio.Queue()


# Fixtures

@pytest.fixture
def host():
    """Create a fresh _Host with an empty processing_queue."""
    return _Host()


@pytest.fixture
def two_boats():
    """Two valid extracted-boat dicts (ticket specifies exactly 2)."""
    return [
        {'make': 'Catalina', 'model': '30', 'year': 1985, 'price': 25000},
        {'make': 'Hunter', 'model': '33', 'year': 1990, 'price': 32000},
    ]


# Core ticket assertion: 2 boats -> 2 enrichment tasks

class TestTwoBoatsTwoEnrichmentTasks:
    """Verify the ticket's primary assertion: _create_enrichment_tasks queues one task per boat."""

    @pytest.mark.asyncio
    async def test_two_boats_produce_two_tasks(self, host, two_boats):
        """2 extracted boats -> exactly 2 items on processing_queue."""
        source = 'https://yachtworld.com/example'
        await host._create_enrichment_tasks(two_boats, source)
        assert host.processing_queue.qsize() == 2

    @pytest.mark.asyncio
    async def test_first_task_type_is_enrichment(self, host, two_boats):
        """First queued task has task_type == 'enrichment'."""
        await host._create_enrichment_tasks(two_boats, 'https://example.com/')
        task = host.processing_queue.get_nowait()
        assert task.task_type == 'enrichment'

    @pytest.mark.asyncio
    async def test_second_task_type_is_enrichment(self, host, two_boats):
        """Second queued task has task_type == 'enrichment'."""
        await host._create_enrichment_tasks(two_boats, 'https://example.com/')
        host.processing_queue.get_nowait()  # discard first
        task = host.processing_queue.get_nowait()
        assert task.task_type == 'enrichment'

    @pytest.mark.asyncio
    async def test_first_task_metadata_contains_boat(self, host, two_boats):
        """First task's metadata.boat_data matches the first boat dict."""
        await host._create_enrichment_tasks(two_boats, 'https://example.com/')
        task = host.processing_queue.get_nowait()
        assert task.metadata['boat_data'] == two_boats[0]

    @pytest.mark.asyncio
    async def test_second_task_metadata_contains_boat(self, host, two_boats):
        """Second task's metadata.boat_data matches the second boat dict."""
        await host._create_enrichment_tasks(two_boats, 'https://example.com/')
        host.processing_queue.get_nowait()  # discard first
        task = host.processing_queue.get_nowait()
        assert task.metadata['boat_data'] == two_boats[1]

    @pytest.mark.asyncio
    async def test_both_tasks_share_source_url(self, host, two_boats):
        """Both tasks carry the same source_url from metadata."""
        source = 'https://sailboatlistings.com/view/999'
        await host._create_enrichment_tasks(two_boats, source)
        for _ in range(2):
            task = host.processing_queue.get_nowait()
            assert task.metadata['source_url'] == source

    @pytest.mark.asyncio
    async def test_task_ids_contain_make_and_model(self, host, two_boats):
        """Each task_id encodes its boat's make and model."""
        await host._create_enrichment_tasks(two_boats, 'https://example.com/')
        for i in range(2):
            task = host.processing_queue.get_nowait()
            assert two_boats[i]['make'] in task.task_id
            assert two_boats[i]['model'] in task.task_id
            assert task.task_id.startswith('enrichment_')

    @pytest.mark.asyncio
    async def test_all_tasks_have_priority_six(self, host, two_boats):
        """All enrichment tasks have priority 6."""
        await host._create_enrichment_tasks(two_boats, 'https://example.com/')
        for _ in range(2):
            task = host.processing_queue.get_nowait()
            assert task.priority == 6

    @pytest.mark.asyncio
    async def test_all_tasks_have_empty_url(self, host, two_boats):
        """All enrichment tasks have url == ''."""
        await host._create_enrichment_tasks(two_boats, 'https://example.com/')
        for _ in range(2):
            task = host.processing_queue.get_nowait()
            assert task.url == ''

    @pytest.mark.asyncio
    async def test_tasks_are_adaptive_learning_task_instances(self, host, two_boats):
        """Each queued item is an AdaptiveLearningTask instance."""
        await host._create_enrichment_tasks(two_boats, 'https://example.com/')
        for _ in range(2):
            task = host.processing_queue.get_nowait()
            assert isinstance(task, AdaptiveLearningTask)


# Boundary: boats missing make or model are skipped

class TestSkippedBoats:
    """Verify boats without make or model produce no task."""

    @pytest.mark.asyncio
    async def test_missing_make_skipped(self, host):
        """Boat without make -> no task on queue."""
        await host._create_enrichment_tasks([{'model': 'Solo', 'year': 2000}], 'https://example.com/')
        assert host.processing_queue.empty()

    @pytest.mark.asyncio
    async def test_missing_model_skipped(self, host):
        """Boat without model -> no task on queue."""
        await host._create_enrichment_tasks([{'make': 'Hunter'}], 'https://example.com/')
        assert host.processing_queue.empty()

    @pytest.mark.asyncio
    async def test_empty_dict_skipped(self, host):
        """Empty dict -> no task on queue."""
        await host._create_enrichment_tasks([{}], 'https://example.com/')
        assert host.processing_queue.empty()


# Mutation-proofing: revert the enrichment task creation line and verify test goes red

class TestMutationProof:
    """Verify the test can actually fail when the guarded code is removed."""

    @pytest.mark.asyncio
    async def test_reverts_when_put_line_removed(self, host):
        """If processing_queue.put is removed, qsize stays 0 and this test fails."""
        boats = [{'make': 'Catalina', 'model': '30'}]
        await host._create_enrichment_tasks(boats, 'https://example.com/')
        assert host.processing_queue.qsize() == 1
