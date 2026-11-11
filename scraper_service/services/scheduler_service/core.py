"""
Redis-backed Task Scheduling Service

 task scheduling system for managing discovery jobs, analysis tasks,
and optimization operations with intelligent prioritization and retry logic.
"""

import asyncio
import json
import logging
import time
import uuid
from datetime import datetime, timedelta, timezone
from typing import Dict, List, Optional, Any, Callable

import redis.exceptions as redis_exc

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from config import config
from config.loader import ConfigNotLoadedError

from .models import ScheduledTask, TaskPriority, TaskQueue, TaskStatus


class SchedulerService:
    """Redis-backed task scheduling service"""

    def __init__(self):
        self.redis_client = None
        self.task_handlers: Dict[str, Callable] = {}
        self.queues: Dict[str, TaskQueue] = {}
        self.running_tasks: Dict[str, asyncio.Task] = {}
        self.worker_tasks: List[asyncio.Task] = []
        self._cleanup_task: Optional[asyncio.Task] = None  # Store cleanup task reference
        self._cancelled_tasks: set = set()  # In-memory cache for quick cancelled task lookup
        self.metrics = {
            'tasks_scheduled': 0,
            'tasks_completed': 0,
            'tasks_failed': 0,
            'tasks_retried': 0,
            'tasks_cancelled': 0,
            'average_execution_time': 0.0
        }

        # Scheduler configuration
        self.max_workers = 10
        self.polling_interval = 5  # seconds
        self.cleanup_interval = 3600  # 1 hour
        self.task_retention_days = 7

        # Default queues are constructed lazily in :meth:`initialize` after
        # ``ConfigLoader.startup_load`` has populated the bootstrap snapshot.
        # Constructing them here would read DB-derived timeouts before the
        # snapshot is available — the module-level singleton at the bottom
        # of this file runs at import time.

    def _initialize_default_queues(self):
        """Initialize default task queues with config-driven timeouts.

        Reads the per-queue task ceiling from
        :func:`config.service_timeouts.get_service_timeouts` so a single
        admin-controlled knob (``scraping_behavior.default_scrape_time_seconds``)
        scales every queue's task budget together.
        """
        from config.service_timeouts import get_service_timeouts

        sched = get_service_timeouts()
        self.queues = {
            'discovery': TaskQueue(
                name='discovery',
                max_concurrent_tasks=5,
                default_priority=TaskPriority.NORMAL,
                retry_delays=[120, 600, 1800],  # 2min, 10min, 30min
                task_timeout=sched.scheduler_discovery_seconds,
            ),
            'extraction': TaskQueue(
                name='extraction',
                max_concurrent_tasks=8,
                default_priority=TaskPriority.HIGH,
                retry_delays=[60, 300, 900],
                task_timeout=sched.scheduler_extraction_seconds,
            ),
            'analysis': TaskQueue(
                name='analysis',
                max_concurrent_tasks=4,
                default_priority=TaskPriority.NORMAL,
                retry_delays=[180, 900, 3600],  # 3min, 15min, 1hour
                task_timeout=sched.scheduler_analysis_seconds,
            ),
            'optimization': TaskQueue(
                name='optimization',
                max_concurrent_tasks=2,
                default_priority=TaskPriority.LOW,
                retry_delays=[300, 1800, 7200],  # 5min, 30min, 2hours
                task_timeout=sched.scheduler_optimization_seconds,
            ),
            'cleanup': TaskQueue(
                name='cleanup',
                max_concurrent_tasks=1,
                default_priority=TaskPriority.LOW,
                retry_delays=[900, 3600],  # 15min, 1hour
                task_timeout=sched.scheduler_cleanup_seconds,
            ),
        }

    async def initialize(self) -> bool:
        """Initialize scheduler service with Redis backend"""
        try:
            from config.redis_client import create_async_redis

            # Build default queues now that ``ConfigLoader.startup_load`` is
            # guaranteed to have run (initialize is invoked from the FastAPI
            # lifespan hook after the config snapshot is in place).
            if not self.queues:
                self._initialize_default_queues()

            # Resilient client: health-checks + retry_on_timeout so a transient
            # CPU/Redis stall self-heals instead of erroring every queue poll.
            # The 1s-capped BLPOP block stays well under the 15s socket_timeout.
            self.redis_client = create_async_redis(
                config.get('REDIS_URL'),
                decode_responses=True,
            )

            # Test Redis connection
            await self.redis_client.ping()

            # Initialize Redis keys for scheduling
            for queue_name in self.queues.keys():
                await self.redis_client.delete(f'scheduler:queue:{queue_name}')
                await self.redis_client.delete(f'scheduler:running:{queue_name}')

            # Load cancelled tasks from Redis into in-memory cache
            await self._load_cancelled_tasks_cache()

            # Start worker tasks
            await self._start_workers()

            # Start cleanup task (store reference for proper cancellation)
            self._cleanup_task = asyncio.create_task(self._cleanup_loop())

            logger.info("Scheduler service initialized with Redis backend")
            return True

        except (redis_exc.RedisError, ImportError, OSError) as e:
            logger.error(f"Failed to initialize scheduler service: {e}")
            return False

    async def _load_cancelled_tasks_cache(self):
        """Load cancelled tasks from Redis into in-memory cache"""
        try:
            if not self.redis_client:
                return

            # Load from the cancelled tasks set
            cancelled_task_ids = await self.redis_client.smembers('scheduler:cancelled_tasks')
            self._cancelled_tasks = set(cancelled_task_ids) if cancelled_task_ids else set()
            logger.info(f"Loaded {len(self._cancelled_tasks)} cancelled tasks into cache")

        except redis_exc.RedisError as e:
            logger.error(f"Error loading cancelled tasks cache: {e}")
            self._cancelled_tasks = set()

    async def _start_workers(self):
        """Start worker tasks for processing queues"""
        for queue_name, queue_config in self.queues.items():
            for worker_id in range(queue_config.max_concurrent_tasks):
                worker_task = asyncio.create_task(
                    self._worker_loop(queue_name, worker_id)
                )
                self.worker_tasks.append(worker_task)

        logger.info(f"Started {len(self.worker_tasks)} worker tasks across {len(self.queues)} queues")

    async def _worker_loop(self, queue_name: str, worker_id: int):
        """Worker loop for processing tasks from a specific queue"""
        worker_name = f"{queue_name}_worker_{worker_id}"

        while True:
            try:
                # Get next task from queue
                task = await self._get_next_task(queue_name)

                if task:
                    logger.debug(f"Worker {worker_name} processing task {task.task_id}")

                    # Execute the task
                    await self._execute_task(task)
                else:
                    # No tasks available, wait before checking again
                    await asyncio.sleep(self.polling_interval)

            except asyncio.CancelledError:
                logger.debug(f"Worker {worker_name} cancelled")
                raise
            except ConfigNotLoadedError:
                # Config snapshot not in place yet — the backend bootstrap was
                # briefly unreachable (cold start before the backend is ready,
                # or a transient blip during a reload). Back off quietly; the
                # loader's background retry refreshes the snapshot and the
                # worker resumes. Previously this fell through to the generic
                # handler below and logged a full traceback on every poll,
                # flooding the logs until config loaded.
                await asyncio.sleep(self.polling_interval)
            except Exception as e:  # noqa: BLE001 — worker loop must survive any task error
                logger.exception(f"Worker {worker_name} error: {e}")
                await asyncio.sleep(self.polling_interval)

    async def _get_next_task(self, queue_name: str) -> Optional[ScheduledTask]:
        """Get the next task from a specific queue"""
        try:
            if not self.redis_client:
                return None

            # Use Redis BLPOP for atomic task retrieval. The wait is bounded
            # so worker shutdown stays responsive — config-driven via the
            # ``redis_blpop_seconds`` accessor.
            from config.service_timeouts import get_service_timeouts

            queue_key = f'scheduler:queue:{queue_name}'
            result = await self.redis_client.blpop(
                [queue_key], timeout=get_service_timeouts().redis_blpop_seconds
            )

            if result:
                _, task_data = result
                task_dict = json.loads(task_data)
                task_id = task_dict['task_id']

                # Check if task is cancelled (quick in-memory check first)
                if task_id in self._cancelled_tasks:
                    logger.debug(f"Skipping cancelled task {task_id} (in-memory cache)")
                    return None

                # Also check Redis for cancelled status (in case of service restart)
                if await self._is_task_cancelled(task_id):
                    logger.debug(f"Skipping cancelled task {task_id} (Redis check)")
                    # Add to in-memory cache for future quick lookups
                    self._cancelled_tasks.add(task_id)
                    return None

                # Convert back to ScheduledTask object
                task = ScheduledTask(
                    task_id=task_id,
                    task_type=task_dict['task_type'],
                    task_name=task_dict['task_name'],
                    payload=task_dict['payload'],
                    priority=TaskPriority(task_dict['priority']),
                    scheduled_at=datetime.fromisoformat(task_dict['scheduled_at']),
                    execute_at=datetime.fromisoformat(task_dict['execute_at']),
                    status=TaskStatus(task_dict['status']),
                    attempts=task_dict.get('attempts', 0),
                    max_attempts=task_dict.get('max_attempts', 3),
                    timeout_seconds=task_dict.get('timeout_seconds', 300),
                    created_by=task_dict.get('created_by', 'system'),
                    tags=task_dict.get('tags', []),
                    dependencies=task_dict.get('dependencies', [])
                )

                # Check if task should be executed now
                if task.execute_at <= datetime.now(timezone.utc):
                    return task
                else:
                    # Task is scheduled for later, put it back
                    await self._requeue_task(task, queue_name)
                    return None

            return None

        except (redis_exc.RedisError, json.JSONDecodeError, KeyError, ValueError) as e:
            logger.error(f"Error getting next task from {queue_name}: {e}")
            return None

    async def _is_task_cancelled(self, task_id: str) -> bool:
        """Check if a task is cancelled in Redis"""
        try:
            if not self.redis_client:
                return False
            task_key = f'scheduler:task:{task_id}'
            status = await self.redis_client.hget(task_key, 'status')
            return status == TaskStatus.CANCELLED.value
        except redis_exc.RedisError as e:
            logger.error(f"Error checking cancelled status for task {task_id}: {e}")
            return False

    async def _execute_task(self, task: ScheduledTask):
        """Execute a scheduled task"""
        task.status = TaskStatus.RUNNING
        task.started_at = datetime.now(timezone.utc)
        task.attempts += 1

        # Store running task info
        await self._store_task_status(task)

        try:
            # Get task handler
            handler = self.task_handlers.get(task.task_type)
            if not handler:
                raise ValueError(f"No handler registered for task type: {task.task_type}")

            # Execute task with timeout
            execution_start = time.time()

            try:
                # Run the task handler
                result = await asyncio.wait_for(
                    handler(task.payload),
                    timeout=task.timeout_seconds
                )

                # Task completed successfully
                task.status = TaskStatus.COMPLETED
                task.result = result
                task.completed_at = datetime.now(timezone.utc)
                task.execution_time_seconds = time.time() - execution_start

                self.metrics['tasks_completed'] += 1
                self._update_average_execution_time(task.execution_time_seconds)

                logger.info(f"✅ Task {task.task_id} completed successfully in {task.execution_time_seconds:.2f}s")

            except asyncio.TimeoutError:
                # Task timed out
                task.status = TaskStatus.FAILED
                task.error_message = f"Task timed out after {task.timeout_seconds} seconds"
                task.completed_at = datetime.now(timezone.utc)

                logger.warning(f"⏰ Task {task.task_id} timed out")

                # Schedule retry if attempts remaining
                await self._handle_task_retry(task)

            except Exception as task_error:  # noqa: BLE001 — task handlers raise arbitrary types
                # Task failed with exception
                task.status = TaskStatus.FAILED
                task.error_message = str(task_error)
                task.completed_at = datetime.now(timezone.utc)

                logger.exception(f"❌ Task {task.task_id} failed: {task_error}")

                # Schedule retry if attempts remaining
                await self._handle_task_retry(task)

        except Exception as e:  # noqa: BLE001 — execution framework boundary
            # Critical error in task execution framework
            task.status = TaskStatus.FAILED
            task.error_message = f"Critical execution error: {str(e)}"
            task.completed_at = datetime.now(timezone.utc)

            logger.exception(f"💥 Critical error executing task {task.task_id}: {e}")

        finally:
            # Store final task status
            await self._store_task_status(task)

            # Remove from running tasks
            running_key = f'scheduler:running:{self._get_queue_for_task_type(task.task_type)}'
            await self.redis_client.srem(running_key, task.task_id)

    async def _handle_task_retry(self, task: ScheduledTask):
        """Handle task retry logic"""
        queue_name = self._get_queue_for_task_type(task.task_type)
        queue_config = self.queues.get(queue_name)

        if not queue_config:
            return

        if task.attempts < task.max_attempts:
            # Schedule retry
            retry_delay_index = min(task.attempts - 1, len(queue_config.retry_delays) - 1)
            retry_delay = queue_config.retry_delays[retry_delay_index]

            task.status = TaskStatus.RETRYING
            task.execute_at = datetime.now(timezone.utc) + timedelta(seconds=retry_delay)

            # Requeue for retry
            await self._requeue_task(task, queue_name)

            self.metrics['tasks_retried'] += 1
            logger.info(f"🔄 Task {task.task_id} scheduled for retry in {retry_delay}s (attempt {task.attempts}/{task.max_attempts})")

        else:
            # Max attempts reached, mark as permanently failed
            task.status = TaskStatus.FAILED
            self.metrics['tasks_failed'] += 1
            logger.error(f"💀 Task {task.task_id} permanently failed after {task.attempts} attempts")

    async def _requeue_task(self, task: ScheduledTask, queue_name: str):
        """Requeue a task for later execution"""
        try:
            task_data = {
                'task_id': task.task_id,
                'task_type': task.task_type,
                'task_name': task.task_name,
                'payload': task.payload,
                'priority': task.priority.value,
                'scheduled_at': task.scheduled_at.isoformat(),
                'execute_at': task.execute_at.isoformat(),
                'status': task.status.value,
                'attempts': task.attempts,
                'max_attempts': task.max_attempts,
                'timeout_seconds': task.timeout_seconds,
                'created_by': task.created_by,
                'tags': task.tags,
                'dependencies': task.dependencies
            }

            # Insert back into queue (at the end for FIFO)
            queue_key = f'scheduler:queue:{queue_name}'
            await self.redis_client.rpush(queue_key, json.dumps(task_data))

        except (redis_exc.RedisError, TypeError, ValueError) as e:
            logger.error(f"Error requeuing task {task.task_id}: {e}")

    async def _store_task_status(self, task: ScheduledTask):
        """Store task status and details in Redis"""
        try:
            if not self.redis_client:
                return

            task_key = f'scheduler:task:{task.task_id}'
            task_data = {
                'task_id': task.task_id,
                'task_type': task.task_type,
                'task_name': task.task_name,
                'status': task.status.value,
                'priority': task.priority.value,
                'attempts': task.attempts,
                'max_attempts': task.max_attempts,
                'scheduled_at': task.scheduled_at.isoformat(),
                'execute_at': task.execute_at.isoformat(),
                'started_at': task.started_at.isoformat() if task.started_at else '',
                'completed_at': task.completed_at.isoformat() if task.completed_at else '',
                'execution_time_seconds': task.execution_time_seconds or 0,
                'error_message': task.error_message or '',
                'created_by': task.created_by,
                'tags': json.dumps(task.tags),
                'result': json.dumps(task.result) if task.result else ''
            }

            await self.redis_client.hset(task_key, mapping=task_data)

            # Set expiration for completed/failed tasks
            if task.status in [TaskStatus.COMPLETED, TaskStatus.FAILED]:
                await self.redis_client.expire(task_key, self.task_retention_days * 86400)

        except (redis_exc.RedisError, TypeError, ValueError) as e:
            logger.error(f"Error storing task status for {task.task_id}: {e}")

    def _get_queue_for_task_type(self, task_type: str) -> str:
        """Get queue name for a specific task type"""
        # Map task types to queues
        type_to_queue = {
            'url_discovery': 'discovery',
            'content_extraction': 'extraction',
            'semantic_analysis': 'analysis',
            'vector_optimization': 'optimization',
            'data_cleanup': 'cleanup',
            'pattern_learning': 'analysis',
            'quality_prediction': 'analysis'
        }

        return type_to_queue.get(task_type, 'discovery')  # Default to discovery queue

    def _update_average_execution_time(self, execution_time: float):
        """Update average execution time metric"""
        current_avg = self.metrics['average_execution_time']
        completed_count = self.metrics['tasks_completed']

        if completed_count <= 1:
            self.metrics['average_execution_time'] = execution_time
        else:
            # Update running average
            self.metrics['average_execution_time'] = (
                (current_avg * (completed_count - 1) + execution_time) / completed_count
            )

    # Public API methods

    async def schedule_task(
        self,
        task_type: str,
        task_name: str,
        payload: Dict[str, Any],
        priority: TaskPriority = TaskPriority.NORMAL,
        execute_at: Optional[datetime] = None,
        max_attempts: int = 3,
        timeout_seconds: int = 300,
        tags: List[str] = None,
        dependencies: List[str] = None
    ) -> str:
        """Schedule a new task"""
        try:
            # Generate unique task ID
            task_id = f"{task_type}_{int(time.time())}_{uuid.uuid4().hex[:8]}"

            # Create task object
            task = ScheduledTask(
                task_id=task_id,
                task_type=task_type,
                task_name=task_name,
                payload=payload,
                priority=priority,
                scheduled_at=datetime.now(timezone.utc),
                execute_at=execute_at or datetime.now(timezone.utc),
                max_attempts=max_attempts,
                timeout_seconds=timeout_seconds,
                tags=tags or [],
                dependencies=dependencies or []
            )

            # Get appropriate queue
            queue_name = self._get_queue_for_task_type(task_type)

            # Add to queue
            await self._add_task_to_queue(task, queue_name)

            # Store task details
            await self._store_task_status(task)

            self.metrics['tasks_scheduled'] += 1

            logger.info(f"📋 Scheduled task {task_id} ({task_type}) in queue {queue_name}")
            return task_id

        except (redis_exc.RedisError, TypeError, ValueError) as e:
            logger.error(f"Error scheduling task: {e}")
            raise

    async def _add_task_to_queue(self, task: ScheduledTask, queue_name: str):
        """Add task to the appropriate queue with priority ordering"""
        try:
            task_data = {
                'task_id': task.task_id,
                'task_type': task.task_type,
                'task_name': task.task_name,
                'payload': task.payload,
                'priority': task.priority.value,
                'scheduled_at': task.scheduled_at.isoformat(),
                'execute_at': task.execute_at.isoformat(),
                'status': task.status.value,
                'attempts': task.attempts,
                'max_attempts': task.max_attempts,
                'timeout_seconds': task.timeout_seconds,
                'created_by': task.created_by,
                'tags': task.tags,
                'dependencies': task.dependencies
            }

            queue_key = f'scheduler:queue:{queue_name}'

            # For high priority tasks, add to front of queue
            if task.priority.value >= TaskPriority.HIGH.value:
                await self.redis_client.lpush(queue_key, json.dumps(task_data))
            else:
                await self.redis_client.rpush(queue_key, json.dumps(task_data))

        except (redis_exc.RedisError, TypeError, ValueError) as e:
            logger.error(f"Error adding task to queue {queue_name}: {e}")
            raise

    def register_task_handler(self, task_type: str, handler: Callable):
        """Register a handler function for a specific task type"""
        self.task_handlers[task_type] = handler
        logger.info(f"Registered handler for task type: {task_type}")

    async def get_task_status(self, task_id: str) -> Optional[Dict[str, Any]]:
        """Get the current status of a task"""
        try:
            if not self.redis_client:
                return None

            task_key = f'scheduler:task:{task_id}'
            task_data = await self.redis_client.hgetall(task_key)

            if task_data:
                return {
                    'task_id': task_data.get('task_id'),
                    'task_type': task_data.get('task_type'),
                    'task_name': task_data.get('task_name'),
                    'status': task_data.get('status'),
                    'priority': task_data.get('priority'),
                    'attempts': int(task_data.get('attempts', 0)),
                    'max_attempts': int(task_data.get('max_attempts', 3)),
                    'scheduled_at': task_data.get('scheduled_at'),
                    'execute_at': task_data.get('execute_at'),
                    'started_at': task_data.get('started_at'),
                    'completed_at': task_data.get('completed_at'),
                    'execution_time_seconds': float(task_data.get('execution_time_seconds', 0)),
                    'error_message': task_data.get('error_message'),
                    'created_by': task_data.get('created_by'),
                    'tags': json.loads(task_data.get('tags', '[]')),
                    'result': json.loads(task_data.get('result', '{}')) if task_data.get('result') else None
                }

            return None

        except (redis_exc.RedisError, json.JSONDecodeError, ValueError, TypeError) as e:
            logger.error(f"Error getting task status for {task_id}: {e}")
            return None

    async def get_scheduler_status(self) -> Dict[str, Any]:
        """Get scheduler status"""
        try:
            queue_status = {}

            for queue_name in self.queues.keys():
                queue_key = f'scheduler:queue:{queue_name}'
                running_key = f'scheduler:running:{queue_name}'

                pending_count = await self.redis_client.llen(queue_key) if self.redis_client else 0
                running_count = await self.redis_client.scard(running_key) if self.redis_client else 0

                queue_status[queue_name] = {
                    'pending_tasks': pending_count,
                    'running_tasks': running_count,
                    'max_concurrent': self.queues[queue_name].max_concurrent_tasks
                }

            return {
                'metrics': self.metrics,
                'queue_status': queue_status,
                'worker_count': len(self.worker_tasks),
                'registered_handlers': list(self.task_handlers.keys()),
                'uptime_seconds': time.time() - (hasattr(self, '_start_time') and self._start_time or time.time()),
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        except redis_exc.RedisError as e:
            logger.error(f"Error getting scheduler status: {e}")
            return {}

    async def cancel_task(self, task_id: str) -> bool:
        """Cancel a pending task"""
        try:
            if not self.redis_client:
                return False

            # Update task status to cancelled
            task_key = f'scheduler:task:{task_id}'
            await self.redis_client.hset(task_key, 'status', TaskStatus.CANCELLED.value)

            # Add to cancelled tasks set in Redis for persistence across restarts
            await self.redis_client.sadd('scheduler:cancelled_tasks', task_id)

            # Add to in-memory cache for quick lookup
            self._cancelled_tasks.add(task_id)

            # Remove from all queues by scanning and filtering
            removed_count = 0
            for queue_name in self.queues.keys():
                queue_key = f'scheduler:queue:{queue_name}'
                removed_count += await self._remove_task_from_queue(queue_key, task_id)

            self.metrics['tasks_cancelled'] += 1
            logger.info(f"Cancelled task {task_id} (removed from {removed_count} queue positions)")
            return True

        except redis_exc.RedisError as e:
            logger.error(f"Error cancelling task {task_id}: {e}")
            return False

    async def _remove_task_from_queue(self, queue_key: str, task_id: str) -> int:
        """Remove a specific task from a Redis list queue by task_id"""
        try:
            if not self.redis_client:
                return 0

            # Get all items in the queue
            queue_items = await self.redis_client.lrange(queue_key, 0, -1)
            removed_count = 0

            for item in queue_items:
                try:
                    task_data = json.loads(item)
                    if task_data.get('task_id') == task_id:
                        # Remove this specific item from the queue
                        # LREM removes count occurrences of value from the list
                        result = await self.redis_client.lrem(queue_key, 1, item)
                        removed_count += result
                except json.JSONDecodeError:
                    continue

            return removed_count

        except redis_exc.RedisError as e:
            logger.error(f"Error removing task {task_id} from queue {queue_key}: {e}")
            return 0

    async def _cleanup_loop(self):
        """Background cleanup of old tasks and metrics"""
        while True:
            try:
                await asyncio.sleep(self.cleanup_interval)

                if not self.redis_client:
                    continue

                # Clean up old completed tasks
                cutoff_time = datetime.now(timezone.utc) - timedelta(days=self.task_retention_days)
                deleted_task_ids = []

                # Scan for old task keys
                pattern = 'scheduler:task:*'
                async for key in self.redis_client.scan_iter(match=pattern):
                    try:
                        # Check task completion time
                        completed_at = await self.redis_client.hget(key, 'completed_at')
                        if completed_at:
                            completed_time = datetime.fromisoformat(completed_at)
                            if completed_time < cutoff_time:
                                # Extract task_id from key (format: scheduler:task:{task_id})
                                task_id = key.split(':')[-1]
                                deleted_task_ids.append(task_id)
                                await self.redis_client.delete(key)
                    except (redis_exc.RedisError, ValueError, TypeError):
                        continue

                # Clean up cancelled tasks that have been deleted
                if deleted_task_ids:
                    # Remove from Redis cancelled set
                    await self.redis_client.srem('scheduler:cancelled_tasks', *deleted_task_ids)
                    # Remove from in-memory cache
                    self._cancelled_tasks -= set(deleted_task_ids)
                    logger.debug(f"Cleaned up {len(deleted_task_ids)} old cancelled task references")

                logger.debug("Completed scheduler cleanup cycle")

            except asyncio.CancelledError:
                logger.debug("Cleanup loop cancelled")
                break
            except Exception as e:  # noqa: BLE001 — background loop must never die
                logger.exception(f"Scheduler cleanup error: {e}")

    async def cleanup(self):
        """Cleanup scheduler service"""
        try:
            # Cancel the cleanup loop task
            if self._cleanup_task and not self._cleanup_task.done():
                self._cleanup_task.cancel()
                try:
                    await self._cleanup_task
                except asyncio.CancelledError:
                    pass

            # Cancel all worker tasks
            for worker_task in self.worker_tasks:
                worker_task.cancel()

            # Wait for workers to stop
            if self.worker_tasks:
                await asyncio.gather(*self.worker_tasks, return_exceptions=True)

            # Clear in-memory cancelled tasks cache
            self._cancelled_tasks.clear()

            # Close Redis connection
            if self.redis_client:
                await self.redis_client.close()

            logger.info("Scheduler service cleaned up")

        except (redis_exc.RedisError, asyncio.CancelledError, OSError) as e:
            logger.error(f"Scheduler service cleanup error: {e}")


# Global scheduler service instance
scheduler_service = SchedulerService()


def get_scheduler_service() -> SchedulerService:
    """Get the global scheduler service instance"""
    return scheduler_service


async def initialize_scheduler_service() -> bool:
    """Initialize the scheduler service at startup"""
    success = await scheduler_service.initialize()
    if success:
        scheduler_service._start_time = time.time()
    return success
