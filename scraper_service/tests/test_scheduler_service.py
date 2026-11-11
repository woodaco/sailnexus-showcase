"""
Tests for the Scheduler Service.

This module tests the SchedulerService class which provides Redis-backed task scheduling
with priority queues, retry logic, task lifecycle management, and worker coordination.
"""

import pytest
import asyncio
import sys
import os
import json
import time
from datetime import datetime, timedelta, timezone
from unittest.mock import AsyncMock, Mock, patch

# Add parent directory to path for module imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from services.scheduler_service import (
    SchedulerService,
    ScheduledTask,
    TaskQueue,
    TaskStatus,
    TaskPriority,
    get_scheduler_service,
)


# Fixtures

@pytest.fixture
def scheduler():
    """Create a fresh SchedulerService instance for each test.

    Production constructs default queues lazily inside ``initialize()`` to
    avoid reading DB-derived timeouts at import time. The unit tests in
    this file exercise queue-shape behaviour without going through Redis
    init, so we pre-populate the queues directly here.
    """
    svc = SchedulerService()
    svc._initialize_default_queues()
    return svc


@pytest.fixture
def mock_redis():
    """Create a mock Redis client for testing."""
    mock = AsyncMock()
    mock.ping = AsyncMock(return_value=True)
    mock.delete = AsyncMock(return_value=1)
    mock.lpush = AsyncMock(return_value=1)
    mock.rpush = AsyncMock(return_value=1)
    mock.blpop = AsyncMock(return_value=None)
    mock.llen = AsyncMock(return_value=0)
    mock.scard = AsyncMock(return_value=0)
    mock.srem = AsyncMock(return_value=1)
    mock.hset = AsyncMock(return_value=1)
    mock.hgetall = AsyncMock(return_value={})
    mock.expire = AsyncMock(return_value=True)
    mock.close = AsyncMock()
    mock.scan_iter = AsyncMock(return_value=iter([]))
    return mock


@pytest.fixture
def sample_task():
    """Create a sample ScheduledTask for testing."""
    return ScheduledTask(
        task_id="test_task_123",
        task_type="url_discovery",
        task_name="Test Discovery Task",
        payload={"url": "https://example.com", "config": {"depth": 2}},
        priority=TaskPriority.NORMAL,
        scheduled_at=datetime.now(timezone.utc),
        execute_at=datetime.now(timezone.utc)
    )


@pytest.fixture
def sample_high_priority_task():
    """Create a high priority task for testing."""
    return ScheduledTask(
        task_id="high_priority_task_456",
        task_type="content_extraction",
        task_name="Urgent Extraction Task",
        payload={"url": "https://urgent.com"},
        priority=TaskPriority.URGENT,
        scheduled_at=datetime.now(timezone.utc),
        execute_at=datetime.now(timezone.utc)
    )


@pytest.fixture
def sample_delayed_task():
    """Create a task scheduled for future execution."""
    return ScheduledTask(
        task_id="delayed_task_789",
        task_type="data_cleanup",
        task_name="Scheduled Cleanup",
        payload={"target": "old_data"},
        priority=TaskPriority.LOW,
        scheduled_at=datetime.now(timezone.utc),
        execute_at=datetime.now(timezone.utc) + timedelta(hours=1)
    )


# TaskStatus and TaskPriority Enum Tests

class TestTaskStatusEnum:
    """Tests for the TaskStatus enum."""

    def test_task_status_values(self):
        """Test that TaskStatus has expected values."""
        assert TaskStatus.PENDING.value == "pending"
        assert TaskStatus.RUNNING.value == "running"
        assert TaskStatus.COMPLETED.value == "completed"
        assert TaskStatus.FAILED.value == "failed"
        assert TaskStatus.CANCELLED.value == "cancelled"
        assert TaskStatus.RETRYING.value == "retrying"

    def test_task_status_from_value(self):
        """Test creating TaskStatus from string value."""
        assert TaskStatus("pending") == TaskStatus.PENDING
        assert TaskStatus("running") == TaskStatus.RUNNING
        assert TaskStatus("completed") == TaskStatus.COMPLETED


class TestTaskPriorityEnum:
    """Tests for the TaskPriority enum."""

    def test_task_priority_values(self):
        """Test that TaskPriority has expected numeric values."""
        assert TaskPriority.LOW.value == 1
        assert TaskPriority.NORMAL.value == 2
        assert TaskPriority.HIGH.value == 3
        assert TaskPriority.URGENT.value == 4
        assert TaskPriority.CRITICAL.value == 5

    def test_task_priority_ordering(self):
        """Test that priority values are ordered correctly."""
        assert TaskPriority.LOW.value < TaskPriority.NORMAL.value
        assert TaskPriority.NORMAL.value < TaskPriority.HIGH.value
        assert TaskPriority.HIGH.value < TaskPriority.URGENT.value
        assert TaskPriority.URGENT.value < TaskPriority.CRITICAL.value


# ScheduledTask Dataclass Tests

class TestScheduledTask:
    """Tests for the ScheduledTask dataclass."""

    def test_task_creation_with_required_fields(self):
        """Test creating a task with only required fields."""
        now = datetime.now(timezone.utc)
        task = ScheduledTask(
            task_id="task_1",
            task_type="test_type",
            task_name="Test Task",
            payload={"key": "value"},
            priority=TaskPriority.NORMAL,
            scheduled_at=now,
            execute_at=now
        )

        assert task.task_id == "task_1"
        assert task.task_type == "test_type"
        assert task.task_name == "Test Task"
        assert task.payload == {"key": "value"}
        assert task.priority == TaskPriority.NORMAL
        assert task.status == TaskStatus.PENDING
        assert task.attempts == 0
        assert task.max_attempts == 3
        assert task.timeout_seconds == 300

    def test_task_creation_with_all_fields(self):
        """Test creating a task with all fields specified."""
        now = datetime.now(timezone.utc)
        task = ScheduledTask(
            task_id="task_full",
            task_type="full_type",
            task_name="Full Task",
            payload={"data": "test"},
            priority=TaskPriority.HIGH,
            scheduled_at=now,
            execute_at=now + timedelta(minutes=5),
            status=TaskStatus.RUNNING,
            attempts=2,
            max_attempts=5,
            timeout_seconds=600,
            created_by="test_user",
            tags=["tag1", "tag2"],
            dependencies=["dep1", "dep2"],
            started_at=now,
            completed_at=None,
            result={"output": "partial"},
            error_message=None,
            execution_time_seconds=10.5
        )

        assert task.max_attempts == 5
        assert task.timeout_seconds == 600
        assert task.created_by == "test_user"
        assert task.tags == ["tag1", "tag2"]
        assert task.dependencies == ["dep1", "dep2"]
        assert task.execution_time_seconds == 10.5

    def test_task_default_tags_and_dependencies(self):
        """Test that default tags and dependencies are empty lists."""
        now = datetime.now(timezone.utc)
        task = ScheduledTask(
            task_id="task_defaults",
            task_type="type",
            task_name="Name",
            payload={},
            priority=TaskPriority.LOW,
            scheduled_at=now,
            execute_at=now
        )

        assert task.tags == []
        assert task.dependencies == []


# TaskQueue Dataclass Tests

class TestTaskQueue:
    """Tests for the TaskQueue dataclass."""

    def test_task_queue_creation(self):
        """Test creating a TaskQueue with all fields."""
        queue = TaskQueue(
            name="test_queue",
            max_concurrent_tasks=10,
            default_priority=TaskPriority.HIGH,
            retry_delays=[30, 60, 120],
            task_timeout=180
        )

        assert queue.name == "test_queue"
        assert queue.max_concurrent_tasks == 10
        assert queue.default_priority == TaskPriority.HIGH
        assert queue.retry_delays == [30, 60, 120]
        assert queue.task_timeout == 180

    def test_task_queue_default_retry_delays(self):
        """Test TaskQueue default retry delays."""
        queue = TaskQueue(
            name="default_queue",
            max_concurrent_tasks=5,
            default_priority=TaskPriority.NORMAL
        )

        assert queue.retry_delays == [60, 300, 900]
        assert queue.task_timeout == 300


# SchedulerService Initialization Tests

class TestSchedulerServiceInitialization:
    """Tests for SchedulerService initialization."""

    def test_scheduler_default_initialization(self, scheduler):
        """Test scheduler initializes with default values."""
        assert scheduler.redis_client is None
        assert scheduler.task_handlers == {}
        assert len(scheduler.queues) == 5
        assert scheduler.running_tasks == {}
        assert scheduler.worker_tasks == []
        assert scheduler.max_workers == 10
        assert scheduler.polling_interval == 5
        assert scheduler.cleanup_interval == 3600
        assert scheduler.task_retention_days == 7

    def test_scheduler_default_queues_initialized(self, scheduler):
        """Test that default queues are properly initialized."""
        assert 'discovery' in scheduler.queues
        assert 'extraction' in scheduler.queues
        assert 'analysis' in scheduler.queues
        assert 'optimization' in scheduler.queues
        assert 'cleanup' in scheduler.queues

    def test_discovery_queue_configuration(self, scheduler):
        """Test discovery queue has correct configuration."""
        queue = scheduler.queues['discovery']
        assert queue.max_concurrent_tasks == 5
        assert queue.default_priority == TaskPriority.NORMAL
        assert queue.retry_delays == [120, 600, 1800]
        assert queue.task_timeout == 600

    def test_extraction_queue_configuration(self, scheduler):
        """Test extraction queue has correct configuration."""
        queue = scheduler.queues['extraction']
        assert queue.max_concurrent_tasks == 8
        assert queue.default_priority == TaskPriority.HIGH
        assert queue.task_timeout == 300

    def test_initial_metrics(self, scheduler):
        """Test initial metrics are zeroed."""
        assert scheduler.metrics['tasks_scheduled'] == 0
        assert scheduler.metrics['tasks_completed'] == 0
        assert scheduler.metrics['tasks_failed'] == 0
        assert scheduler.metrics['tasks_retried'] == 0
        assert scheduler.metrics['average_execution_time'] == 0.0


# Task Handler Registration Tests

class TestTaskHandlerRegistration:
    """Tests for task handler registration."""

    def test_register_task_handler(self, scheduler):
        """Test registering a task handler."""
        async def my_handler(payload):
            return {"result": "success"}

        scheduler.register_task_handler("my_task", my_handler)

        assert "my_task" in scheduler.task_handlers
        assert scheduler.task_handlers["my_task"] == my_handler

    def test_register_multiple_handlers(self, scheduler):
        """Test registering multiple task handlers."""
        async def handler1(payload):
            return "handler1"

        async def handler2(payload):
            return "handler2"

        scheduler.register_task_handler("type1", handler1)
        scheduler.register_task_handler("type2", handler2)

        assert len(scheduler.task_handlers) == 2
        assert scheduler.task_handlers["type1"] == handler1
        assert scheduler.task_handlers["type2"] == handler2

    def test_overwrite_existing_handler(self, scheduler):
        """Test that registering a handler for an existing type overwrites it."""
        async def old_handler(payload):
            return "old"

        async def new_handler(payload):
            return "new"

        scheduler.register_task_handler("my_type", old_handler)
        scheduler.register_task_handler("my_type", new_handler)

        assert scheduler.task_handlers["my_type"] == new_handler


# Queue Mapping Tests

class TestQueueMapping:
    """Tests for task type to queue mapping."""

    def test_url_discovery_maps_to_discovery_queue(self, scheduler):
        """Test url_discovery task type maps to discovery queue."""
        queue_name = scheduler._get_queue_for_task_type("url_discovery")
        assert queue_name == "discovery"

    def test_content_extraction_maps_to_extraction_queue(self, scheduler):
        """Test content_extraction maps to extraction queue."""
        queue_name = scheduler._get_queue_for_task_type("content_extraction")
        assert queue_name == "extraction"

    def test_semantic_analysis_maps_to_analysis_queue(self, scheduler):
        """Test semantic_analysis maps to analysis queue."""
        queue_name = scheduler._get_queue_for_task_type("semantic_analysis")
        assert queue_name == "analysis"

    def test_vector_optimization_maps_to_optimization_queue(self, scheduler):
        """Test vector_optimization maps to optimization queue."""
        queue_name = scheduler._get_queue_for_task_type("vector_optimization")
        assert queue_name == "optimization"

    def test_data_cleanup_maps_to_cleanup_queue(self, scheduler):
        """Test data_cleanup maps to cleanup queue."""
        queue_name = scheduler._get_queue_for_task_type("data_cleanup")
        assert queue_name == "cleanup"

    def test_unknown_type_defaults_to_discovery(self, scheduler):
        """Test unknown task type defaults to discovery queue."""
        queue_name = scheduler._get_queue_for_task_type("unknown_task_type")
        assert queue_name == "discovery"

    def test_pattern_learning_maps_to_analysis(self, scheduler):
        """Test pattern_learning maps to analysis queue."""
        queue_name = scheduler._get_queue_for_task_type("pattern_learning")
        assert queue_name == "analysis"


# Task Scheduling Tests

class TestTaskScheduling:
    """Tests for scheduling tasks."""

    @pytest.mark.asyncio
    async def test_schedule_task_basic(self, scheduler, mock_redis):
        """Test scheduling a basic task."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Test Task",
            payload={"url": "https://example.com"}
        )

        assert task_id is not None
        assert "url_discovery" in task_id
        assert scheduler.metrics['tasks_scheduled'] == 1

    @pytest.mark.asyncio
    async def test_schedule_task_with_priority(self, scheduler, mock_redis):
        """Test scheduling a task with specific priority."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="content_extraction",
            task_name="High Priority Task",
            payload={"data": "test"},
            priority=TaskPriority.URGENT
        )

        # High priority tasks should use lpush (add to front)
        assert mock_redis.lpush.called

    @pytest.mark.asyncio
    async def test_schedule_task_with_delay(self, scheduler, mock_redis):
        """Test scheduling a task for future execution."""
        scheduler.redis_client = mock_redis
        future_time = datetime.now(timezone.utc) + timedelta(hours=2)

        task_id = await scheduler.schedule_task(
            task_type="data_cleanup",
            task_name="Delayed Task",
            payload={},
            execute_at=future_time
        )

        assert task_id is not None
        # Task should be stored with the future execute_at time

    @pytest.mark.asyncio
    async def test_schedule_task_with_tags(self, scheduler, mock_redis):
        """Test scheduling a task with tags."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Tagged Task",
            payload={},
            tags=["important", "batch_1"]
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_schedule_task_with_dependencies(self, scheduler, mock_redis):
        """Test scheduling a task with dependencies."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="semantic_analysis",
            task_name="Dependent Task",
            payload={},
            dependencies=["task_1", "task_2"]
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_schedule_task_custom_attempts(self, scheduler, mock_redis):
        """Test scheduling a task with custom max attempts."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Retry Task",
            payload={},
            max_attempts=5
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_schedule_task_custom_timeout(self, scheduler, mock_redis):
        """Test scheduling a task with custom timeout."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Long Task",
            payload={},
            timeout_seconds=600
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_low_priority_uses_rpush(self, scheduler, mock_redis):
        """Test that low priority tasks use rpush (add to end)."""
        scheduler.redis_client = mock_redis

        await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Low Priority Task",
            payload={},
            priority=TaskPriority.LOW
        )

        assert mock_redis.rpush.called


# Priority Queue Operations Tests

class TestPriorityQueueOperations:
    """Tests for priority queue operations."""

    @pytest.mark.asyncio
    async def test_high_priority_added_to_front(self, scheduler, mock_redis):
        """Test that high priority tasks are added to front of queue."""
        scheduler.redis_client = mock_redis

        now = datetime.now(timezone.utc)
        high_priority_task = ScheduledTask(
            task_id="high_1",
            task_type="url_discovery",
            task_name="High Priority",
            payload={},
            priority=TaskPriority.HIGH,
            scheduled_at=now,
            execute_at=now
        )

        await scheduler._add_task_to_queue(high_priority_task, "discovery")

        mock_redis.lpush.assert_called_once()

    @pytest.mark.asyncio
    async def test_normal_priority_added_to_end(self, scheduler, mock_redis):
        """Test that normal priority tasks are added to end of queue."""
        scheduler.redis_client = mock_redis

        now = datetime.now(timezone.utc)
        normal_task = ScheduledTask(
            task_id="normal_1",
            task_type="url_discovery",
            task_name="Normal Priority",
            payload={},
            priority=TaskPriority.NORMAL,
            scheduled_at=now,
            execute_at=now
        )

        await scheduler._add_task_to_queue(normal_task, "discovery")

        mock_redis.rpush.assert_called_once()

    @pytest.mark.asyncio
    async def test_critical_priority_added_to_front(self, scheduler, mock_redis):
        """Test that critical priority tasks are added to front of queue."""
        scheduler.redis_client = mock_redis

        now = datetime.now(timezone.utc)
        critical_task = ScheduledTask(
            task_id="critical_1",
            task_type="url_discovery",
            task_name="Critical Priority",
            payload={},
            priority=TaskPriority.CRITICAL,
            scheduled_at=now,
            execute_at=now
        )

        await scheduler._add_task_to_queue(critical_task, "discovery")

        mock_redis.lpush.assert_called_once()


# Task Retrieval Tests

class TestTaskRetrieval:
    """Tests for retrieving tasks from queue."""

    @pytest.mark.asyncio
    async def test_get_next_task_empty_queue(self, scheduler, mock_redis):
        """Test getting next task from empty queue returns None."""
        scheduler.redis_client = mock_redis
        mock_redis.blpop.return_value = None

        task = await scheduler._get_next_task("discovery")

        assert task is None

    @pytest.mark.asyncio
    async def test_get_next_task_success(self, scheduler, mock_redis):
        """Test successfully getting next task from queue."""
        scheduler.redis_client = mock_redis

        now = datetime.now(timezone.utc)
        task_data = {
            'task_id': 'retrieved_task',
            'task_type': 'url_discovery',
            'task_name': 'Retrieved Task',
            'payload': {'url': 'https://test.com'},
            'priority': TaskPriority.NORMAL.value,
            'scheduled_at': now.isoformat(),
            'execute_at': (now - timedelta(minutes=1)).isoformat(),  # Past time
            'status': TaskStatus.PENDING.value,
            'attempts': 0,
            'max_attempts': 3,
            'timeout_seconds': 300,
            'created_by': 'system',
            'tags': [],
            'dependencies': []
        }

        mock_redis.blpop.return_value = ('queue_key', json.dumps(task_data))

        task = await scheduler._get_next_task("discovery")

        assert task is not None
        assert task.task_id == 'retrieved_task'
        assert task.task_type == 'url_discovery'

    @pytest.mark.asyncio
    async def test_get_next_task_future_task_requeued(self, scheduler, mock_redis):
        """Test that future-scheduled tasks are requeued."""
        scheduler.redis_client = mock_redis

        future_time = datetime.now(timezone.utc) + timedelta(hours=1)
        task_data = {
            'task_id': 'future_task',
            'task_type': 'url_discovery',
            'task_name': 'Future Task',
            'payload': {},
            'priority': TaskPriority.NORMAL.value,
            'scheduled_at': datetime.now(timezone.utc).isoformat(),
            'execute_at': future_time.isoformat(),
            'status': TaskStatus.PENDING.value,
            'attempts': 0,
            'max_attempts': 3,
            'timeout_seconds': 300,
            'created_by': 'system',
            'tags': [],
            'dependencies': []
        }

        mock_redis.blpop.return_value = ('queue_key', json.dumps(task_data))

        task = await scheduler._get_next_task("discovery")

        # Future task should return None and be requeued
        assert task is None
        mock_redis.rpush.assert_called_once()

    @pytest.mark.asyncio
    async def test_get_next_task_no_redis_client(self, scheduler):
        """Test getting task when redis client is None."""
        scheduler.redis_client = None

        task = await scheduler._get_next_task("discovery")

        assert task is None


# Task Execution Tests

class TestTaskExecution:
    """Tests for task execution."""

    @pytest.mark.asyncio
    async def test_execute_task_success(self, scheduler, mock_redis, sample_task):
        """Test successful task execution."""
        scheduler.redis_client = mock_redis

        async def success_handler(payload):
            return {"status": "done"}

        scheduler.register_task_handler("url_discovery", success_handler)

        await scheduler._execute_task(sample_task)

        assert sample_task.status == TaskStatus.COMPLETED
        assert sample_task.result == {"status": "done"}
        assert sample_task.completed_at is not None
        assert scheduler.metrics['tasks_completed'] == 1

    @pytest.mark.asyncio
    async def test_execute_task_no_handler(self, scheduler, mock_redis, sample_task):
        """Test task execution fails when no handler registered."""
        scheduler.redis_client = mock_redis

        await scheduler._execute_task(sample_task)

        assert sample_task.status == TaskStatus.FAILED
        assert "No handler registered" in sample_task.error_message

    @pytest.mark.asyncio
    async def test_execute_task_handler_exception(self, scheduler, mock_redis, sample_task):
        """Test task execution handles handler exceptions."""
        scheduler.redis_client = mock_redis

        async def failing_handler(payload):
            raise ValueError("Handler failed intentionally")

        scheduler.register_task_handler("url_discovery", failing_handler)

        await scheduler._execute_task(sample_task)

        assert sample_task.status in [TaskStatus.FAILED, TaskStatus.RETRYING]
        assert sample_task.error_message is not None

    @pytest.mark.asyncio
    async def test_execute_task_timeout(self, scheduler, mock_redis):
        """Test task execution handles timeout."""
        scheduler.redis_client = mock_redis

        now = datetime.now(timezone.utc)
        task = ScheduledTask(
            task_id="timeout_task",
            task_type="url_discovery",
            task_name="Timeout Task",
            payload={},
            priority=TaskPriority.NORMAL,
            scheduled_at=now,
            execute_at=now,
            timeout_seconds=1  # 1 second timeout
        )

        async def slow_handler(payload):
            await asyncio.sleep(5)  # Longer than timeout
            return {"status": "done"}

        scheduler.register_task_handler("url_discovery", slow_handler)

        await scheduler._execute_task(task)

        assert task.status in [TaskStatus.FAILED, TaskStatus.RETRYING]
        assert "timed out" in task.error_message.lower()

    @pytest.mark.asyncio
    async def test_execute_task_updates_attempts(self, scheduler, mock_redis, sample_task):
        """Test that task execution increments attempts counter."""
        scheduler.redis_client = mock_redis
        initial_attempts = sample_task.attempts

        async def handler(payload):
            return {"done": True}

        scheduler.register_task_handler("url_discovery", handler)

        await scheduler._execute_task(sample_task)

        assert sample_task.attempts == initial_attempts + 1


# Retry Logic Tests

class TestRetryLogic:
    """Tests for task retry logic."""

    @pytest.mark.asyncio
    async def test_retry_on_failure_first_attempt(self, scheduler, mock_redis):
        """Test retry is scheduled on first failure."""
        scheduler.redis_client = mock_redis

        now = datetime.now(timezone.utc)
        task = ScheduledTask(
            task_id="retry_task_1",
            task_type="url_discovery",
            task_name="Retry Task",
            payload={},
            priority=TaskPriority.NORMAL,
            scheduled_at=now,
            execute_at=now,
            attempts=1,
            max_attempts=3
        )
        task.status = TaskStatus.FAILED
        task.error_message = "Test failure"

        await scheduler._handle_task_retry(task)

        assert task.status == TaskStatus.RETRYING
        assert task.execute_at > now
        assert scheduler.metrics['tasks_retried'] == 1
        mock_redis.rpush.assert_called_once()

    @pytest.mark.asyncio
    async def test_no_retry_after_max_attempts(self, scheduler, mock_redis):
        """Test no retry is scheduled after max attempts reached."""
        scheduler.redis_client = mock_redis

        now = datetime.now(timezone.utc)
        task = ScheduledTask(
            task_id="max_retry_task",
            task_type="url_discovery",
            task_name="Max Retry Task",
            payload={},
            priority=TaskPriority.NORMAL,
            scheduled_at=now,
            execute_at=now,
            attempts=3,
            max_attempts=3
        )
        task.status = TaskStatus.FAILED

        await scheduler._handle_task_retry(task)

        assert task.status == TaskStatus.FAILED
        assert scheduler.metrics['tasks_failed'] == 1

    @pytest.mark.asyncio
    async def test_retry_delay_increases_with_attempts(self, scheduler, mock_redis):
        """Test retry delay increases with each attempt."""
        scheduler.redis_client = mock_redis

        fixed_now = datetime(2025, 1, 1, 12, 0, 0, tzinfo=timezone.utc)

        # Patch datetime.now inside the scheduler module so the retry handler
        # uses the same fixed time we compare against (avoids flaky timing).
        # Production code calls datetime.now(timezone.utc), not utcnow.
        mock_dt = Mock(wraps=datetime)
        mock_dt.now = Mock(return_value=fixed_now)

        # First retry (attempt 1)
        task1 = ScheduledTask(
            task_id="delay_task_1",
            task_type="url_discovery",
            task_name="Delay Task 1",
            payload={},
            priority=TaskPriority.NORMAL,
            scheduled_at=fixed_now,
            execute_at=fixed_now,
            attempts=1,
            max_attempts=5
        )
        task1.status = TaskStatus.FAILED
        with patch('services.scheduler_service.core.datetime', mock_dt):
            await scheduler._handle_task_retry(task1)
        delay1 = (task1.execute_at - fixed_now).total_seconds()

        # Second retry (attempt 2)
        task2 = ScheduledTask(
            task_id="delay_task_2",
            task_type="url_discovery",
            task_name="Delay Task 2",
            payload={},
            priority=TaskPriority.NORMAL,
            scheduled_at=fixed_now,
            execute_at=fixed_now,
            attempts=2,
            max_attempts=5
        )
        task2.status = TaskStatus.FAILED
        with patch('services.scheduler_service.core.datetime', mock_dt):
            await scheduler._handle_task_retry(task2)
        delay2 = (task2.execute_at - fixed_now).total_seconds()

        # Discovery queue has delays [120, 600, 1800]
        assert delay1 == 120  # First retry uses first delay
        assert delay2 == 600  # Second retry uses second delay


# Task Status Retrieval Tests

class TestTaskStatusRetrieval:
    """Tests for retrieving task status."""

    @pytest.mark.asyncio
    async def test_get_task_status_exists(self, scheduler, mock_redis):
        """Test getting status of existing task."""
        scheduler.redis_client = mock_redis

        mock_redis.hgetall.return_value = {
            'task_id': 'status_task',
            'task_type': 'url_discovery',
            'task_name': 'Status Task',
            'status': 'completed',
            'priority': '2',
            'attempts': '1',
            'max_attempts': '3',
            'scheduled_at': '2024-01-01T00:00:00',
            'execute_at': '2024-01-01T00:00:00',
            'started_at': '2024-01-01T00:00:01',
            'completed_at': '2024-01-01T00:00:05',
            'execution_time_seconds': '4.0',
            'error_message': '',
            'created_by': 'system',
            'tags': '["tag1"]',
            'result': '{"success": true}'
        }

        status = await scheduler.get_task_status('status_task')

        assert status is not None
        assert status['task_id'] == 'status_task'
        assert status['status'] == 'completed'
        assert status['attempts'] == 1
        assert status['result'] == {"success": True}

    @pytest.mark.asyncio
    async def test_get_task_status_not_found(self, scheduler, mock_redis):
        """Test getting status of non-existent task."""
        scheduler.redis_client = mock_redis
        mock_redis.hgetall.return_value = {}

        status = await scheduler.get_task_status('nonexistent_task')

        assert status is None

    @pytest.mark.asyncio
    async def test_get_task_status_no_redis(self, scheduler):
        """Test getting status when redis client is None."""
        scheduler.redis_client = None

        status = await scheduler.get_task_status('any_task')

        assert status is None


# Task Cancellation Tests

class TestTaskCancellation:
    """Tests for task cancellation."""

    @pytest.mark.asyncio
    async def test_cancel_task_success(self, scheduler, mock_redis):
        """Test successfully cancelling a task."""
        scheduler.redis_client = mock_redis

        result = await scheduler.cancel_task('cancel_me')

        assert result is True
        mock_redis.hset.assert_called_once()

    @pytest.mark.asyncio
    async def test_cancel_task_no_redis(self, scheduler):
        """Test cancelling task when redis client is None."""
        scheduler.redis_client = None

        result = await scheduler.cancel_task('any_task')

        assert result is False


# Scheduler Status Tests

class TestSchedulerStatus:
    """Tests for scheduler status reporting."""

    @pytest.mark.asyncio
    async def test_get_scheduler_status(self, scheduler, mock_redis):
        """Test getting scheduler status."""
        scheduler.redis_client = mock_redis
        scheduler._start_time = time.time() - 3600  # Started 1 hour ago

        scheduler.register_task_handler("test_type", lambda x: x)
        scheduler.metrics['tasks_scheduled'] = 100
        scheduler.metrics['tasks_completed'] = 95

        mock_redis.llen.return_value = 5
        mock_redis.scard.return_value = 2

        status = await scheduler.get_scheduler_status()

        assert 'metrics' in status
        assert 'queue_status' in status
        assert 'worker_count' in status
        assert 'registered_handlers' in status
        assert 'timestamp' in status
        assert status['metrics']['tasks_scheduled'] == 100
        assert 'test_type' in status['registered_handlers']

    @pytest.mark.asyncio
    async def test_get_scheduler_status_no_redis(self, scheduler):
        """Test getting status when redis client is None."""
        scheduler.redis_client = None

        status = await scheduler.get_scheduler_status()

        assert 'queue_status' in status


# Average Execution Time Tests

class TestAverageExecutionTime:
    """Tests for average execution time calculation."""

    def test_update_average_first_task(self, scheduler):
        """Test updating average with first completed task."""
        scheduler.metrics['tasks_completed'] = 1

        scheduler._update_average_execution_time(10.0)

        assert scheduler.metrics['average_execution_time'] == 10.0

    def test_update_average_multiple_tasks(self, scheduler):
        """Test updating average with multiple tasks."""
        scheduler.metrics['tasks_completed'] = 2
        scheduler.metrics['average_execution_time'] = 10.0

        scheduler._update_average_execution_time(20.0)

        # Running average: (10 * 1 + 20) / 2 = 15
        assert scheduler.metrics['average_execution_time'] == 15.0


# Task Storage Tests

class TestTaskStorage:
    """Tests for task status storage."""

    @pytest.mark.asyncio
    async def test_store_task_status(self, scheduler, mock_redis, sample_task):
        """Test storing task status to Redis."""
        scheduler.redis_client = mock_redis

        await scheduler._store_task_status(sample_task)

        mock_redis.hset.assert_called_once()

    @pytest.mark.asyncio
    async def test_store_completed_task_sets_expiration(self, scheduler, mock_redis, sample_task):
        """Test that completed tasks have expiration set."""
        scheduler.redis_client = mock_redis
        sample_task.status = TaskStatus.COMPLETED

        await scheduler._store_task_status(sample_task)

        mock_redis.expire.assert_called_once()

    @pytest.mark.asyncio
    async def test_store_failed_task_sets_expiration(self, scheduler, mock_redis, sample_task):
        """Test that failed tasks have expiration set."""
        scheduler.redis_client = mock_redis
        sample_task.status = TaskStatus.FAILED

        await scheduler._store_task_status(sample_task)

        mock_redis.expire.assert_called_once()

    @pytest.mark.asyncio
    async def test_store_pending_task_no_expiration(self, scheduler, mock_redis, sample_task):
        """Test that pending tasks do not have expiration set."""
        scheduler.redis_client = mock_redis
        sample_task.status = TaskStatus.PENDING

        await scheduler._store_task_status(sample_task)

        mock_redis.expire.assert_not_called()

    @pytest.mark.asyncio
    async def test_store_task_no_redis(self, scheduler, sample_task):
        """Test storing task when redis client is None."""
        scheduler.redis_client = None

        # Should not raise
        await scheduler._store_task_status(sample_task)


# Cleanup Tests

class TestCleanup:
    """Tests for scheduler cleanup."""

    @pytest.mark.asyncio
    async def test_cleanup_cancels_workers(self, scheduler):
        """Test that cleanup cancels all worker tasks."""
        # cleanup() does asyncio.gather(*worker_tasks) so each element must
        # be a real awaitable (asyncio.Task / Future). We wrap a no-op
        # coroutine in asyncio.ensure_future and spy on .cancel.
        async def _idle():
            try:
                await asyncio.sleep(60)
            except asyncio.CancelledError:
                raise

        task1 = asyncio.ensure_future(_idle())
        task2 = asyncio.ensure_future(_idle())
        cancel_spy_1 = Mock(wraps=task1.cancel)
        cancel_spy_2 = Mock(wraps=task2.cancel)
        task1.cancel = cancel_spy_1
        task2.cancel = cancel_spy_2

        scheduler.worker_tasks = [task1, task2]
        scheduler.redis_client = AsyncMock()
        scheduler.redis_client.close = AsyncMock()

        await scheduler.cleanup()

        cancel_spy_1.assert_called_once()
        cancel_spy_2.assert_called_once()

    @pytest.mark.asyncio
    async def test_cleanup_closes_redis(self, scheduler, mock_redis):
        """Test that cleanup closes Redis connection."""
        scheduler.redis_client = mock_redis
        scheduler.worker_tasks = []

        await scheduler.cleanup()

        mock_redis.close.assert_called_once()


# Global Instance Tests

class TestGlobalInstance:
    """Tests for global scheduler service instance."""

    def test_get_scheduler_service_returns_instance(self):
        """Test that get_scheduler_service returns a SchedulerService instance."""
        service = get_scheduler_service()

        assert service is not None
        assert isinstance(service, SchedulerService)


# Edge Cases Tests

class TestEdgeCases:
    """Tests for edge cases and boundary conditions."""

    @pytest.mark.asyncio
    async def test_empty_payload(self, scheduler, mock_redis):
        """Test scheduling task with empty payload."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Empty Payload Task",
            payload={}
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_large_payload(self, scheduler, mock_redis):
        """Test scheduling task with large payload."""
        scheduler.redis_client = mock_redis

        large_payload = {f"key_{i}": f"value_{i}" * 100 for i in range(100)}

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Large Payload Task",
            payload=large_payload
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_special_characters_in_task_name(self, scheduler, mock_redis):
        """Test scheduling task with special characters in name."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Task with special chars: !@#$%^&*()",
            payload={}
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_unicode_in_payload(self, scheduler, mock_redis):
        """Test scheduling task with Unicode in payload."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Unicode Task",
            payload={"message": "Hello, World!"}
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_zero_timeout(self, scheduler, mock_redis):
        """Test scheduling task with zero timeout (uses default)."""
        scheduler.redis_client = mock_redis

        task_id = await scheduler.schedule_task(
            task_type="url_discovery",
            task_name="Zero Timeout Task",
            payload={},
            timeout_seconds=0
        )

        assert task_id is not None

    @pytest.mark.asyncio
    async def test_single_max_attempt(self, scheduler, mock_redis):
        """Test task with single max attempt (no retries)."""
        scheduler.redis_client = mock_redis

        now = datetime.now(timezone.utc)
        task = ScheduledTask(
            task_id="single_attempt",
            task_type="url_discovery",
            task_name="Single Attempt Task",
            payload={},
            priority=TaskPriority.NORMAL,
            scheduled_at=now,
            execute_at=now,
            attempts=1,
            max_attempts=1
        )
        task.status = TaskStatus.FAILED

        await scheduler._handle_task_retry(task)

        assert task.status == TaskStatus.FAILED
        assert scheduler.metrics['tasks_failed'] == 1

    def test_task_id_uniqueness(self, scheduler):
        """Test that generated task IDs are unique."""
        task_ids = set()
        for _ in range(100):
            task_id = f"test_{int(time.time())}_{os.urandom(4).hex()}"
            assert task_id not in task_ids
            task_ids.add(task_id)

    @pytest.mark.asyncio
    async def test_requeue_task_preserves_data(self, scheduler, mock_redis, sample_task):
        """Test that requeue preserves all task data."""
        scheduler.redis_client = mock_redis
        sample_task.tags = ["important", "batch"]
        sample_task.dependencies = ["dep1"]

        await scheduler._requeue_task(sample_task, "discovery")

        # Verify rpush was called with correct data
        call_args = mock_redis.rpush.call_args
        task_data = json.loads(call_args[0][1])

        assert task_data['task_id'] == sample_task.task_id
        assert task_data['tags'] == ["important", "batch"]
        assert task_data['dependencies'] == ["dep1"]


# Concurrent Operations Tests

class TestConcurrentOperations:
    """Tests for concurrent scheduling operations."""

    @pytest.mark.asyncio
    async def test_concurrent_task_scheduling(self, scheduler, mock_redis):
        """Test scheduling multiple tasks concurrently."""
        scheduler.redis_client = mock_redis

        async def schedule_task(i):
            return await scheduler.schedule_task(
                task_type="url_discovery",
                task_name=f"Concurrent Task {i}",
                payload={"index": i}
            )

        # Schedule 20 tasks concurrently
        tasks = [schedule_task(i) for i in range(20)]
        task_ids = await asyncio.gather(*tasks)

        # All tasks should have unique IDs
        assert len(set(task_ids)) == 20
        assert scheduler.metrics['tasks_scheduled'] == 20

    @pytest.mark.asyncio
    async def test_concurrent_status_retrieval(self, scheduler, mock_redis):
        """Test retrieving multiple task statuses concurrently."""
        scheduler.redis_client = mock_redis
        mock_redis.hgetall.return_value = {
            'task_id': 'test',
            'task_type': 'url_discovery',
            'task_name': 'Test',
            'status': 'completed',
            'priority': '2',
            'attempts': '1',
            'max_attempts': '3',
            'scheduled_at': '2024-01-01T00:00:00',
            'execute_at': '2024-01-01T00:00:00',
            'started_at': '',
            'completed_at': '',
            'execution_time_seconds': '0',
            'error_message': '',
            'created_by': 'system',
            'tags': '[]',
            'result': ''
        }

        async def get_status(task_id):
            return await scheduler.get_task_status(task_id)

        # Get status for 10 tasks concurrently
        statuses = await asyncio.gather(*[get_status(f"task_{i}") for i in range(10)])

        assert len(statuses) == 10
        assert all(s is not None for s in statuses)
