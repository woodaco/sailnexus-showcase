"""
Real Performance Monitoring Service

 monitoring service with real metrics collection, error tracking,
and performance analysis using Redis for data storage and aggregation.
"""

import asyncio
import json
import sys
import time
import psutil
import redis.exceptions as redis_exc
from datetime import datetime, timedelta, timezone
from typing import Dict, List, Optional, Any
from collections import defaultdict, deque

import structlog

logger = structlog.get_logger(__name__)
from config import config
from config import health_status

# Dataclass models live in ``monitoring_models.py``. Re-export so existing
# ``from services.monitoring_service import SystemMetrics`` imports keep working.
from services.monitoring_models import (
    ApplicationMetrics,
    ErrorEntry,
    SystemMetrics,
)


class MonitoringService:
    """Real performance monitoring service with Redis backend"""

    def __init__(self):
        self.redis_client = None
        self.metrics_buffer = deque(maxlen=1000)
        self.error_buffer = deque(maxlen=500)
        self.performance_counters = defaultdict(int)
        self.response_times = deque(maxlen=1000)
        self.start_time = time.time()

        # Monitoring configuration - config-driven with sensible defaults
        self.alert_thresholds = {
            'cpu_percent': config.get_float('ALERT_CPU_PERCENT', 85.0) if hasattr(config, 'get_float') else 85.0,
            'memory_percent': config.get_float('ALERT_MEMORY_PERCENT', 90.0) if hasattr(config, 'get_float') else 90.0,
            'disk_usage_percent': config.get_float('ALERT_DISK_PERCENT', 90.0) if hasattr(config, 'get_float') else 90.0,
            'error_rate_per_minute': config.get_int('ALERT_ERROR_RATE_PER_MINUTE', 10) if hasattr(config, 'get_int') else 10,
            'response_time_ms': config.get_int('ALERT_RESPONSE_TIME_MS', 5000) if hasattr(config, 'get_int') else 5000,
        }
        self.metrics_retention_days = config.get_int('METRICS_RETENTION_DAYS', 7) if hasattr(config, 'get_int') else 7
        self.error_retention_days = config.get_int('ERROR_RETENTION_DAYS', 30) if hasattr(config, 'get_int') else 30

        # Performance tracking with lock to prevent race conditions
        self._request_stats_lock = asyncio.Lock()
        self.request_stats = {
            'total_requests': 0,
            'total_response_time': 0.0,
            'last_reset': time.time()
        }

        # Component health tracking
        self.component_health = {}

        # Background task reference for cleanup
        self._metrics_collection_task: Optional[asyncio.Task] = None
        self._shutdown_event = asyncio.Event()
        
    async def initialize(self) -> bool:
        """Initialize monitoring service with Redis backend"""
        try:
            import redis.asyncio as redis

            self.redis_client = redis.from_url(
                config.get('REDIS_URL'),
                decode_responses=True
            )

            # Test Redis connection
            await self.redis_client.ping()

            # Initialize Redis keys for monitoring
            await self.redis_client.delete('monitoring:system_metrics')
            await self.redis_client.delete('monitoring:app_metrics')
            await self.redis_client.delete('monitoring:errors')

            # Set up metrics collection schedule and store task reference for cleanup
            self._metrics_collection_task = asyncio.create_task(self._metrics_collection_loop())

            logger.info("✅ Monitoring service initialized with Redis backend")
            return True

        except (redis_exc.RedisError, ImportError, OSError) as e:
            logger.error(f"Failed to initialize monitoring service: {e}")
            return False
    
    async def _metrics_collection_loop(self):
        """Background task for collecting system metrics.
        Exits cleanly when _shutdown_event is set or when the task is cancelled.
        """
        while not self._shutdown_event.is_set():
            try:
                system_metrics = await self._collect_system_metrics()
                await self._store_system_metrics(system_metrics)

                app_metrics = await self._collect_application_metrics()
                await self._store_application_metrics(app_metrics)

                await self._check_alert_conditions(system_metrics, app_metrics)

                await self._cleanup_old_metrics()

                try:
                    from config.service_timeouts import get_service_timeouts

                    await asyncio.wait_for(
                        self._shutdown_event.wait(),
                        timeout=get_service_timeouts().background_short_wait_seconds,
                    )
                    break
                except asyncio.TimeoutError:
                    pass

            except asyncio.CancelledError:
                break
            except Exception as e:  # noqa: BLE001 — background loop must never die
                logger.exception(f"Metrics collection error: {e}")
                try:
                    from config.service_timeouts import get_service_timeouts

                    await asyncio.wait_for(
                        self._shutdown_event.wait(),
                        timeout=get_service_timeouts().background_long_wait_seconds,
                    )
                    break
                except asyncio.TimeoutError:
                    pass
    
    async def _collect_system_metrics(self) -> SystemMetrics:
        """Collect real system performance metrics"""
        try:
            # CPU metrics
            cpu_percent = psutil.cpu_percent(interval=1)
            
            # Memory metrics
            memory = psutil.virtual_memory()
            memory_used_mb = memory.used / (1024 * 1024)
            memory_available_mb = memory.available / (1024 * 1024)
            
            # Disk metrics
            disk_path = 'C:\\' if sys.platform == 'win32' else '/'
            disk = psutil.disk_usage(disk_path)
            disk_usage_percent = (disk.used / disk.total) * 100
            disk_free_gb = disk.free / (1024 * 1024 * 1024)
            
            # Network metrics
            network = psutil.net_io_counters()
            
            # Load average
            try:
                load_avg = list(psutil.getloadavg())
            except AttributeError:
                # Windows doesn't have load average
                load_avg = [0.0, 0.0, 0.0]
            
            # Network connections
            try:
                active_connections = len(psutil.net_connections())
            except (psutil.AccessDenied, AttributeError):
                active_connections = 0
            
            # System uptime
            boot_time = psutil.boot_time()
            uptime_seconds = time.time() - boot_time
            
            return SystemMetrics(
                timestamp=datetime.now(timezone.utc),
                cpu_percent=cpu_percent,
                memory_percent=memory.percent,
                memory_used_mb=memory_used_mb,
                memory_available_mb=memory_available_mb,
                disk_usage_percent=disk_usage_percent,
                disk_free_gb=disk_free_gb,
                network_bytes_sent=network.bytes_sent,
                network_bytes_recv=network.bytes_recv,
                load_average=load_avg,
                active_connections=active_connections,
                uptime_seconds=uptime_seconds
            )

        except (psutil.Error, OSError, AttributeError) as e:
            logger.error(f"Failed to collect system metrics: {e}")
            # Return minimal metrics on error
            return SystemMetrics(
                timestamp=datetime.now(timezone.utc),
                cpu_percent=0.0,
                memory_percent=0.0,
                memory_used_mb=0.0,
                memory_available_mb=0.0,
                disk_usage_percent=0.0,
                disk_free_gb=0.0,
                network_bytes_sent=0,
                network_bytes_recv=0,
                load_average=[0.0, 0.0, 0.0],
                active_connections=0,
                uptime_seconds=0.0
            )
    
    async def _collect_application_metrics(self) -> ApplicationMetrics:
        """Collect application-specific metrics"""
        try:
            current_time = time.time()
            time_window = current_time - self.request_stats['last_reset']
            
            # Calculate requests per second
            requests_per_second = 0.0
            if time_window > 0:
                requests_per_second = self.request_stats['total_requests'] / time_window
            
            # Calculate average response time
            avg_response_time = 0.0
            if self.request_stats['total_requests'] > 0:
                avg_response_time = self.request_stats['total_response_time'] / self.request_stats['total_requests']
            
            # Cache hit rate (get from Redis if available)
            cache_hit_rate = await self._get_cache_hit_rate()
            
            # Database connections (simplified)
            database_connections = 1  # At least the Redis connection
            
            # Queue depth (from Redis)
            queue_depth = await self._get_queue_depth()
            
            # Error counts
            error_count = await self._get_error_count('ERROR')
            warning_count = await self._get_error_count('WARNING')
            
            # Active sessions (simplified)
            active_sessions = len(self.component_health)
            
            return ApplicationMetrics(
                timestamp=datetime.now(timezone.utc),
                requests_processed=self.request_stats['total_requests'],
                requests_per_second=requests_per_second,
                average_response_time_ms=avg_response_time * 1000,
                active_sessions=active_sessions,
                cache_hit_rate=cache_hit_rate,
                database_connections=database_connections,
                queue_depth=queue_depth,
                error_count=error_count,
                warning_count=warning_count
            )

        except (KeyError, ValueError, TypeError, ArithmeticError) as e:
            logger.error(f"Failed to collect application metrics: {e}")
            return ApplicationMetrics(
                timestamp=datetime.now(timezone.utc),
                requests_processed=0,
                requests_per_second=0.0,
                average_response_time_ms=0.0,
                active_sessions=0,
                cache_hit_rate=0.0,
                database_connections=0,
                queue_depth=0,
                error_count=0,
                warning_count=0
            )
    
    async def _store_system_metrics(self, metrics: SystemMetrics):
        """Store system metrics in Redis"""
        try:
            if not self.redis_client:
                return
            
            metrics_data = {
                'timestamp': metrics.timestamp.isoformat(),
                'cpu_percent': metrics.cpu_percent,
                'memory_percent': metrics.memory_percent,
                'memory_used_mb': metrics.memory_used_mb,
                'memory_available_mb': metrics.memory_available_mb,
                'disk_usage_percent': metrics.disk_usage_percent,
                'disk_free_gb': metrics.disk_free_gb,
                'network_bytes_sent': metrics.network_bytes_sent,
                'network_bytes_recv': metrics.network_bytes_recv,
                'load_average': json.dumps(metrics.load_average),
                'active_connections': metrics.active_connections,
                'uptime_seconds': metrics.uptime_seconds
            }
            
            # Store with timestamp-based key
            key = f"monitoring:system_metrics:{int(metrics.timestamp.timestamp())}"
            await self.redis_client.hset(key, mapping=metrics_data)
            
            # Set expiration
            await self.redis_client.expire(key, self.metrics_retention_days * 86400)
            
            # Update latest metrics
            await self.redis_client.hset('monitoring:latest_system_metrics', mapping=metrics_data)

        except (redis_exc.RedisError, TypeError, ValueError) as e:
            logger.error(f"Failed to store system metrics: {e}")
    
    async def _store_application_metrics(self, metrics: ApplicationMetrics):
        """Store application metrics in Redis"""
        try:
            if not self.redis_client:
                return
            
            metrics_data = {
                'timestamp': metrics.timestamp.isoformat(),
                'requests_processed': metrics.requests_processed,
                'requests_per_second': metrics.requests_per_second,
                'average_response_time_ms': metrics.average_response_time_ms,
                'active_sessions': metrics.active_sessions,
                'cache_hit_rate': metrics.cache_hit_rate,
                'database_connections': metrics.database_connections,
                'queue_depth': metrics.queue_depth,
                'error_count': metrics.error_count,
                'warning_count': metrics.warning_count
            }
            
            # Store with timestamp-based key
            key = f"monitoring:app_metrics:{int(metrics.timestamp.timestamp())}"
            await self.redis_client.hset(key, mapping=metrics_data)
            
            # Set expiration
            await self.redis_client.expire(key, self.metrics_retention_days * 86400)
            
            # Update latest metrics
            await self.redis_client.hset('monitoring:latest_app_metrics', mapping=metrics_data)

        except (redis_exc.RedisError, TypeError, ValueError) as e:
            logger.error(f"Failed to store application metrics: {e}")
    
    async def record_request(self, response_time: float, success: bool = True):
        """Record request statistics with proper locking to prevent race conditions"""
        try:
            async with self._request_stats_lock:
                current_time = time.time()

                # Reset stats every hour (check before incrementing to avoid data loss)
                if current_time - self.request_stats['last_reset'] > 3600:
                    self.request_stats['total_requests'] = 0
                    self.request_stats['total_response_time'] = 0.0
                    self.request_stats['last_reset'] = current_time

                self.request_stats['total_requests'] += 1
                self.request_stats['total_response_time'] += response_time

            # response_times is a deque which is thread-safe for append
            self.response_times.append(response_time)

            if not success:
                await self.record_error('REQUEST_ERROR', 'Request failed', 'api')

        except (redis_exc.RedisError, KeyError, ValueError) as e:
            logger.error(f"Failed to record request: {e}")
    
    async def record_error(self, error_type: str, message: str, component: str, 
                          severity: str = 'ERROR', context: Dict[str, Any] = None):
        """Record error occurrence"""
        try:
            error_entry = ErrorEntry(
                timestamp=datetime.now(timezone.utc),
                error_type=error_type,
                message=message,
                component=component,
                stack_trace=None,
                context=context or {},
                severity=severity
            )
            
            # Store in Redis
            if self.redis_client:
                error_data = {
                    'timestamp': error_entry.timestamp.isoformat(),
                    'error_type': error_entry.error_type,
                    'message': error_entry.message,
                    'component': error_entry.component,
                    'severity': error_entry.severity,
                    'context': json.dumps(error_entry.context)
                }
                
                key = f"monitoring:error:{int(error_entry.timestamp.timestamp())}:{error_type}"
                await self.redis_client.hset(key, mapping=error_data)
                await self.redis_client.expire(key, self.error_retention_days * 86400)
                
                # Update error counters
                counter_key = f"monitoring:error_count:{severity}:{datetime.now(timezone.utc).strftime('%Y-%m-%d-%H')}"
                await self.redis_client.incr(counter_key)
                await self.redis_client.expire(counter_key, 86400 * 2)  # 2 days
            
            self.error_buffer.append(error_entry)

        except (redis_exc.RedisError, TypeError, ValueError) as e:
            logger.error(f"Failed to record error: {e}")
    
    async def get_performance_metrics(self, time_window_hours: int = 1) -> Dict[str, Any]:
        """Get performance metrics for specified time window"""
        try:
            if not self.redis_client:
                return {}
            
            # Get latest metrics
            latest_system = await self.redis_client.hgetall('monitoring:latest_system_metrics')
            latest_app = await self.redis_client.hgetall('monitoring:latest_app_metrics')
            
            # Get historical data
            end_time = datetime.now(timezone.utc)
            start_time = end_time - timedelta(hours=time_window_hours)
            
            historical_data = await self._get_historical_metrics(start_time, end_time)
            
            return {
                'current_system_metrics': latest_system,
                'current_application_metrics': latest_app,
                'historical_data': historical_data,
                'time_window_hours': time_window_hours,
                'uptime_seconds': time.time() - self.start_time,
                'collection_time': datetime.now(timezone.utc).isoformat()
            }

        except (redis_exc.RedisError, KeyError, ValueError) as e:
            logger.error(f"Failed to get performance metrics: {e}")
            return {}
    
    async def get_error_statistics(self, time_window_seconds: int = 3600) -> Dict[str, Any]:
        """Get error statistics for specified time window"""
        try:
            if not self.redis_client:
                return {
                    'time_window_seconds': time_window_seconds,
                    'total_errors': 0,
                    'errors_by_type': {},
                    'recent_errors': []
                }
            
            end_time = datetime.now(timezone.utc)
            start_time = end_time - timedelta(seconds=time_window_seconds)
            
            # Get error counts by hour
            error_counts = defaultdict(int)
            errors_by_type = defaultdict(int)
            recent_errors = []
            
            # Scan for error keys in time window
            start_ts = int(start_time.timestamp())
            end_ts = int(end_time.timestamp())
            
            pattern = 'monitoring:error:*'
            async for key in self.redis_client.scan_iter(match=pattern):
                try:
                    # Extract timestamp from key
                    key_parts = key.split(':')
                    if len(key_parts) >= 3:
                        error_ts = int(key_parts[2])
                        if start_ts <= error_ts <= end_ts:
                            error_data = await self.redis_client.hgetall(key)
                            if error_data:
                                error_type = error_data.get('error_type', 'unknown')
                                errors_by_type[error_type] += 1
                                error_counts['total'] += 1
                                
                                # Add to recent errors (limit to 50)
                                if len(recent_errors) < 50:
                                    recent_errors.append({
                                        'timestamp': error_data.get('timestamp'),
                                        'type': error_type,
                                        'message': error_data.get('message', ''),
                                        'component': error_data.get('component', ''),
                                        'severity': error_data.get('severity', 'ERROR')
                                    })
                except (ValueError, IndexError):
                    continue
            
            # Sort recent errors by timestamp (newest first)
            recent_errors.sort(key=lambda x: x.get('timestamp') or '', reverse=True)
            
            return {
                'time_window_seconds': time_window_seconds,
                'total_errors': error_counts['total'],
                'errors_by_type': dict(errors_by_type),
                'recent_errors': recent_errors[:20]  # Return top 20
            }

        except (redis_exc.RedisError, KeyError, ValueError) as e:
            logger.error(f"Failed to get error statistics: {e}")
            return {
                'time_window_seconds': time_window_seconds,
                'total_errors': 0,
                'errors_by_type': {},
                'recent_errors': []
            }
    
    async def _get_historical_metrics(self, start_time: datetime, end_time: datetime) -> List[Dict[str, Any]]:
        """Get historical metrics from Redis"""
        try:
            if not self.redis_client:
                return []
            
            start_ts = int(start_time.timestamp())
            end_ts = int(end_time.timestamp())
            
            historical_data = []
            
            # Get system metrics
            pattern = 'monitoring:system_metrics:*'
            async for key in self.redis_client.scan_iter(match=pattern):
                try:
                    key_parts = key.split(':')
                    if len(key_parts) >= 3:
                        ts = int(key_parts[2])
                        if start_ts <= ts <= end_ts:
                            metrics = await self.redis_client.hgetall(key)
                            if metrics:
                                historical_data.append({
                                    'timestamp': metrics.get('timestamp'),
                                    'type': 'system',
                                    'data': metrics
                                })
                except (ValueError, IndexError):
                    continue
            
            # Sort by timestamp
            historical_data.sort(key=lambda x: x.get('timestamp') or '')

            return historical_data

        except (redis_exc.RedisError, KeyError, ValueError) as e:
            logger.error(f"Failed to get historical metrics: {e}")
            return []
    
    async def _get_cache_hit_rate(self) -> float:
        """Get cache hit rate from Redis cache stats"""
        try:
            if not self.redis_client:
                return 0.0
            
            # Get cache statistics from Redis INFO command
            info = await self.redis_client.info('stats')
            
            # Calculate hit rate from keyspace hits and misses
            hits = int(info.get('keyspace_hits', 0))
            misses = int(info.get('keyspace_misses', 0))
            
            total_ops = hits + misses
            if total_ops > 0:
                return hits / total_ops
            
            return 0.0
        except (redis_exc.RedisError, KeyError, ValueError, ZeroDivisionError) as e:
            logger.debug(f"Could not get cache hit rate: {e}")
            return 0.0
    
    async def _get_queue_depth(self) -> int:
        """Get current queue depth from Redis"""
        try:
            if not self.redis_client:
                return 0
            
            # Count items in various queues
            queue_keys = [
                'queue:discovery_tasks',
                'queue:extraction_tasks', 
                'queue:optimization_tasks',
                'queue:analysis_tasks'
            ]
            
            total_depth = 0
            for queue_key in queue_keys:
                depth = await self.redis_client.llen(queue_key)
                total_depth += depth
            
            return total_depth

        except redis_exc.RedisError as e:
            logger.debug(f"Failed to get queue depth: {e}")
            return 0
    
    async def _get_error_count(self, severity: str) -> int:
        """Get error count for specific severity level"""
        try:
            if not self.redis_client:
                return 0
            
            current_hour = datetime.now(timezone.utc).strftime('%Y-%m-%d-%H')
            counter_key = f"monitoring:error_count:{severity}:{current_hour}"
            count = await self.redis_client.get(counter_key)
            
            return int(count) if count else 0

        except (redis_exc.RedisError, ValueError, TypeError) as e:
            logger.debug(f"Failed to get error count for severity {severity}: {e}")
            return 0
    
    async def _check_alert_conditions(self, system_metrics: SystemMetrics, app_metrics: ApplicationMetrics):
        """Check for alert conditions and log warnings"""
        try:
            alerts = []
            
            # System alerts
            if system_metrics.cpu_percent > self.alert_thresholds['cpu_percent']:
                alerts.append(f"High CPU usage: {system_metrics.cpu_percent:.1f}%")
            
            if system_metrics.memory_percent > self.alert_thresholds['memory_percent']:
                alerts.append(f"High memory usage: {system_metrics.memory_percent:.1f}%")
            
            if system_metrics.disk_usage_percent > self.alert_thresholds['disk_usage_percent']:
                alerts.append(f"High disk usage: {system_metrics.disk_usage_percent:.1f}%")
            
            # Application alerts
            if app_metrics.average_response_time_ms > self.alert_thresholds['response_time_ms']:
                alerts.append(f"High response time: {app_metrics.average_response_time_ms:.1f}ms")
            
            if app_metrics.error_count > self.alert_thresholds['error_rate_per_minute']:
                alerts.append(f"High error rate: {app_metrics.error_count} errors")
            
            # Log alerts
            for alert in alerts:
                await self.record_error('PERFORMANCE_ALERT', alert, 'monitoring', 'WARNING')
                logger.warning(f"🚨 Performance Alert: {alert}")

        except (KeyError, AttributeError, redis_exc.RedisError) as e:
            logger.error(f"Failed to check alert conditions: {e}")
    
    async def _cleanup_old_metrics(self):
        """Clean up old metrics beyond retention period"""
        try:
            if not self.redis_client:
                return
            
            cutoff_time = datetime.now(timezone.utc) - timedelta(days=self.metrics_retention_days)
            cutoff_ts = int(cutoff_time.timestamp())
            
            # Clean up old system metrics
            pattern = 'monitoring:system_metrics:*'
            async for key in self.redis_client.scan_iter(match=pattern):
                try:
                    key_parts = key.split(':')
                    if len(key_parts) >= 3:
                        ts = int(key_parts[2])
                        if ts < cutoff_ts:
                            await self.redis_client.delete(key)
                except (ValueError, IndexError):
                    continue
            
            # Clean up old app metrics
            pattern = 'monitoring:app_metrics:*'
            async for key in self.redis_client.scan_iter(match=pattern):
                try:
                    key_parts = key.split(':')
                    if len(key_parts) >= 3:
                        ts = int(key_parts[2])
                        if ts < cutoff_ts:
                            await self.redis_client.delete(key)
                except (ValueError, IndexError):
                    continue

        except redis_exc.RedisError as e:
            logger.error(f"Failed to cleanup old metrics: {e}")
    
    async def get_component_health(self) -> Dict[str, Dict[str, Any]]:
        """Get health status of all components"""
        try:
            component_health = {}

            # Check Redis health
            redis_healthy = False
            try:
                if self.redis_client:
                    await self.redis_client.ping()
                    redis_healthy = True
            except redis_exc.RedisError as e:
                logger.debug(f"Redis health check failed: {e}")

            component_health['redis'] = {
                'status': health_status.Healthy if redis_healthy else health_status.Unhealthy,
                'last_check': datetime.now(timezone.utc).isoformat()
            }

            # Check vector service health
            try:
                from services.vector_service import get_vector_service
                vector_service = get_vector_service()
                vector_health = await vector_service.health_check()
                component_health['vector_service'] = vector_health
            except (ImportError, AttributeError, ConnectionError, OSError) as e:
                logger.debug(f"Vector service health check failed: {e}")
                component_health['vector_service'] = {'status': health_status.Unhealthy}

            # Add more component health checks here

            return component_health

        except (AttributeError, KeyError) as e:
            logger.error(f"Failed to get component health: {e}")
            return {}
    
    async def shutdown(self):
        """Signal the metrics collection loop to stop gracefully."""
        self._shutdown_event.set()
        if self._metrics_collection_task is not None:
            self._metrics_collection_task.cancel()
            try:
                await self._metrics_collection_task
            except asyncio.CancelledError:
                pass
            self._metrics_collection_task = None

    async def cleanup(self):
        """Cleanup monitoring service"""
        try:
            await self.shutdown()

            if self.redis_client:
                await self.redis_client.close()

            logger.info("Monitoring service cleaned up")

        except (redis_exc.RedisError, OSError, asyncio.CancelledError) as e:
            logger.error(f"Monitoring service cleanup error: {e}")


# Global monitoring service instance
monitoring_service = MonitoringService()


def get_monitoring_service() -> MonitoringService:
    """Get the global monitoring service instance"""
    return monitoring_service


async def initialize_monitoring_service() -> bool:
    """Initialize the monitoring service at startup"""
    return await monitoring_service.initialize()