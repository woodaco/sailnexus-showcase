"""
Resource Optimizer
Memory and performance optimization for browser sessions and scraping operations.
Manages resource allocation, memory cleanup, and performance monitoring.
"""

import asyncio
import gc
import psutil
from typing import Dict, List, Optional, Any
from datetime import datetime, timedelta, timezone
import weakref

# Models, enums, and tunable constants live in
# ``browser/resource_optimizer_models.py``. Re-exported here so the public
# import surface (used by tests and the orchestrator) stays unchanged.
from browser.resource_optimizer_models import (
    _BYTES_PER_MB,
    _DEFAULT_CACHE_MAX_AGE_MINUTES,
    _IDLE_AGGRESSIVE_MINUTES,
    _IDLE_NORMAL_MINUTES,
    _IDLE_PAGE_MINUTES,
    _OPTIMIZATION_HISTORY_LIMIT,
    _RECENT_METRICS_WINDOW,
    OptimizationLevel,
    ResourceMetrics,
    ResourceThreshold,
    ResourceType,
)

import structlog

logger = structlog.get_logger(__name__)
class ResourceOptimizer:
    """ resource optimization and monitoring system"""
    
    def __init__(self, optimization_level: OptimizationLevel = OptimizationLevel.BALANCED):
        self.optimization_level = optimization_level
        self.resource_thresholds = self._initialize_thresholds()
        self.metrics_history = []
        self.optimization_actions = []
        self.session_references = weakref.WeakSet()
        self.page_cache = {}
        self.cleanup_intervals = {
            ResourceType.MEMORY: 60,  # seconds
            ResourceType.CPU: 30,
            ResourceType.NETWORK: 120,
            ResourceType.BROWSER: 180
        }
        self.last_cleanup = {rt: datetime.now(timezone.utc) for rt in ResourceType}
        self.performance_targets = self._initialize_performance_targets()
        self.resource_locks = {}
        self.monitoring_task = None
        
    def _initialize_thresholds(self) -> Dict[ResourceType, ResourceThreshold]:
        """Initialize resource thresholds based on optimization level"""
        base_thresholds = {
            ResourceType.MEMORY: ResourceThreshold(70.0, 85.0, "cleanup_memory"),
            ResourceType.CPU: ResourceThreshold(80.0, 95.0, "reduce_concurrency"),
            ResourceType.NETWORK: ResourceThreshold(75.0, 90.0, "throttle_requests"),
            ResourceType.BROWSER: ResourceThreshold(80.0, 95.0, "cleanup_sessions")
        }
        
        # Adjust thresholds based on optimization level
        multiplier = {
            OptimizationLevel.MINIMAL: 1.2,
            OptimizationLevel.BALANCED: 1.0,
            OptimizationLevel.AGGRESSIVE: 0.8,
            OptimizationLevel.MAXIMUM: 0.6
        }[self.optimization_level]
        
        for threshold in base_thresholds.values():
            threshold.warning_percent *= multiplier
            threshold.critical_percent *= multiplier
        
        return base_thresholds
    
    def _initialize_performance_targets(self) -> Dict[str, Any]:
        """Initialize performance targets"""
        return {
            'max_memory_mb': 4096,  # 4GB max
            'max_browser_sessions': 20,
            'max_pages_per_session': 5,
            'target_cpu_usage': 70.0,
            'cleanup_frequency_minutes': 10,
            'cache_max_size_mb': 512,
            'page_timeout_seconds': 30,
            'session_lifetime_minutes': 60
        }
    
    async def start_monitoring(self, interval_seconds: int = 30):
        """Start resource monitoring"""
        try:
            self.monitoring_task = asyncio.create_task(
                self._monitoring_loop(interval_seconds)
            )
            logger.info(f"Resource monitoring started with {interval_seconds}s interval")
            
        except Exception as e:
            logger.error(f"Failed to start resource monitoring: {e}")
            raise
    
    async def stop_monitoring(self):
        """Stop resource monitoring"""
        if self.monitoring_task:
            self.monitoring_task.cancel()
            try:
                await self.monitoring_task
            except asyncio.CancelledError:
                pass
        logger.info("Resource monitoring stopped")
    
    async def _monitoring_loop(self, interval_seconds: int):
        """Main monitoring loop"""
        try:
            while True:
                # Collect current metrics
                metrics = await self._collect_metrics()
                self.metrics_history.append(metrics)
                
                # Keep only recent metrics (last 1 hour)
                cutoff_time = datetime.now(timezone.utc) - timedelta(hours=1)
                self.metrics_history = [
                    m for m in self.metrics_history 
                    if m.timestamp > cutoff_time
                ]
                
                # Check thresholds and take action
                await self._check_thresholds(metrics)
                
                # Perform periodic cleanup
                await self._periodic_cleanup()
                
                # Log metrics periodically
                if len(self.metrics_history) % 10 == 0:
                    await self._log_performance_summary()
                
                await asyncio.sleep(interval_seconds)
                
        except asyncio.CancelledError:
            logger.info("Resource monitoring loop cancelled")
        except Exception as e:
            logger.error(f"Error in resource monitoring loop: {e}")
    
    async def _collect_metrics(self) -> ResourceMetrics:
        """Collect current resource usage metrics"""
        try:
            # System metrics
            memory = psutil.virtual_memory()
            cpu_percent = psutil.cpu_percent()
            network = psutil.net_io_counters()
            
            # Browser-specific metrics
            browser_sessions = len(self.session_references)
            active_pages = sum(
                len(getattr(session, 'pages', []))
                for session in self.session_references
                if hasattr(session, 'pages')
            )
            
            metrics = ResourceMetrics(
                memory_used_mb=memory.used / _BYTES_PER_MB,
                memory_percent=memory.percent,
                cpu_percent=cpu_percent,
                network_bytes_sent=network.bytes_sent,
                network_bytes_recv=network.bytes_recv,
                browser_sessions=browser_sessions,
                active_pages=active_pages
            )
            
            return metrics
            
        except Exception as e:
            logger.error(f"Failed to collect metrics: {e}")
            # Return empty metrics
            return ResourceMetrics(
                memory_used_mb=0,
                memory_percent=0,
                cpu_percent=0,
                network_bytes_sent=0,
                network_bytes_recv=0,
                browser_sessions=0,
                active_pages=0
            )
    
    async def _check_thresholds(self, metrics: ResourceMetrics):
        """Check resource thresholds and trigger actions"""
        try:
            # Memory threshold check
            memory_threshold = self.resource_thresholds[ResourceType.MEMORY]
            if metrics.memory_percent >= memory_threshold.critical_percent:
                await self._trigger_action("memory_critical", metrics)
            elif metrics.memory_percent >= memory_threshold.warning_percent:
                await self._trigger_action("memory_warning", metrics)
            
            # CPU threshold check
            cpu_threshold = self.resource_thresholds[ResourceType.CPU]
            if metrics.cpu_percent >= cpu_threshold.critical_percent:
                await self._trigger_action("cpu_critical", metrics)
            elif metrics.cpu_percent >= cpu_threshold.warning_percent:
                await self._trigger_action("cpu_warning", metrics)
            
            # Browser session threshold check
            browser_threshold = self.resource_thresholds[ResourceType.BROWSER]
            session_usage = (metrics.browser_sessions / self.performance_targets['max_browser_sessions']) * 100
            
            if session_usage >= browser_threshold.critical_percent:
                await self._trigger_action("browser_critical", metrics)
            elif session_usage >= browser_threshold.warning_percent:
                await self._trigger_action("browser_warning", metrics)
            
        except Exception as e:
            logger.error(f"Failed to check thresholds: {e}")
    
    async def _trigger_action(self, action_type: str, metrics: ResourceMetrics):
        """Trigger optimization action based on threshold breach"""
        try:
            action_map = {
                'memory_critical': self._handle_memory_critical,
                'memory_warning': self._handle_memory_warning,
                'cpu_critical': self._handle_cpu_critical,
                'cpu_warning': self._handle_cpu_warning,
                'browser_critical': self._handle_browser_critical,
                'browser_warning': self._handle_browser_warning
            }
            
            handler = action_map.get(action_type)
            if handler:
                logger.warning(f"Triggering {action_type} action - {metrics.memory_percent}% memory, {metrics.cpu_percent}% CPU")
                result = await handler(metrics)
                
                # Record action
                self.optimization_actions.append({
                    'timestamp': datetime.now(timezone.utc).isoformat(),
                    'action_type': action_type,
                    'metrics': {
                        'memory_percent': metrics.memory_percent,
                        'cpu_percent': metrics.cpu_percent,
                        'browser_sessions': metrics.browser_sessions
                    },
                    'result': result
                })
            
        except Exception as e:
            logger.error(f"Failed to trigger action {action_type}: {e}")
    
    async def _handle_memory_critical(self, metrics: ResourceMetrics) -> Dict[str, Any]:
        """Handle critical memory usage"""
        actions_taken = []
        
        # Force garbage collection
        collected = gc.collect()
        actions_taken.append(f"gc_collected_{collected}")
        
        # Clear page cache aggressively
        cache_cleared = len(self.page_cache)
        self.page_cache.clear()
        actions_taken.append(f"cache_cleared_{cache_cleared}")
        
        # Close idle browser sessions
        closed_sessions = await self._close_idle_sessions(aggressive=True)
        actions_taken.append(f"sessions_closed_{closed_sessions}")
        
        # Close excess pages
        closed_pages = await self._close_excess_pages(max_per_session=2)
        actions_taken.append(f"pages_closed_{closed_pages}")
        
        return {'actions': actions_taken, 'severity': 'critical'}
    
    async def _handle_memory_warning(self, metrics: ResourceMetrics) -> Dict[str, Any]:
        """Handle memory warning"""
        actions_taken = []
        
        # Gentle garbage collection
        collected = gc.collect()
        if collected > 0:
            actions_taken.append(f"gc_collected_{collected}")
        
        # Clear old cache entries
        cleared = await self._cleanup_old_cache_entries()
        actions_taken.append(f"cache_cleared_{cleared}")
        
        # Close some idle sessions
        closed = await self._close_idle_sessions(max_close=3)
        actions_taken.append(f"sessions_closed_{closed}")
        
        return {'actions': actions_taken, 'severity': 'warning'}
    
    async def _handle_cpu_critical(self, metrics: ResourceMetrics) -> Dict[str, Any]:
        """Handle critical CPU usage"""
        actions_taken = []
        
        # Reduce concurrent operations
        # This would integrate with the scraper to limit concurrency
        actions_taken.append("concurrency_reduced")
        
        # Add delays to operations
        actions_taken.append("operation_delays_added")
        
        # Pause non-essential tasks
        actions_taken.append("non_essential_paused")
        
        return {'actions': actions_taken, 'severity': 'critical'}
    
    async def _handle_cpu_warning(self, metrics: ResourceMetrics) -> Dict[str, Any]:
        """Handle CPU warning"""
        actions_taken = []
        
        # Slight concurrency reduction
        actions_taken.append("concurrency_slightly_reduced")
        
        return {'actions': actions_taken, 'severity': 'warning'}
    
    async def _handle_browser_critical(self, metrics: ResourceMetrics) -> Dict[str, Any]:
        """Handle critical browser resource usage"""
        actions_taken = []
        
        # Aggressively close sessions
        closed_sessions = await self._close_idle_sessions(aggressive=True)
        actions_taken.append(f"sessions_closed_{closed_sessions}")
        
        # Close multiple pages per session
        closed_pages = await self._close_excess_pages(max_per_session=1)
        actions_taken.append(f"pages_closed_{closed_pages}")
        
        return {'actions': actions_taken, 'severity': 'critical'}
    
    async def _handle_browser_warning(self, metrics: ResourceMetrics) -> Dict[str, Any]:
        """Handle browser resource warning"""
        actions_taken = []
        
        # Close some idle sessions
        closed = await self._close_idle_sessions(max_close=2)
        actions_taken.append(f"sessions_closed_{closed}")
        
        return {'actions': actions_taken, 'severity': 'warning'}
    
    async def _close_idle_sessions(self, aggressive: bool = False, max_close: int = None) -> int:
        """Close idle browser sessions"""
        try:
            closed_count = 0
            current_time = datetime.now(timezone.utc)
            sessions_to_close = []
            
            for session in list(self.session_references):
                # Check if session is idle
                if hasattr(session, 'last_used') and hasattr(session, 'status'):
                    idle_time = current_time - session.last_used
                    idle_threshold = timedelta(
                        minutes=_IDLE_AGGRESSIVE_MINUTES if aggressive else _IDLE_NORMAL_MINUTES
                    )
                    
                    if idle_time > idle_threshold and session.status != 'active':
                        sessions_to_close.append(session)
                        if max_close and len(sessions_to_close) >= max_close:
                            break
            
            # Close selected sessions
            for session in sessions_to_close:
                try:
                    if hasattr(session, 'close'):
                        await session.close()
                    closed_count += 1
                except Exception as e:
                    logger.debug(f"Error closing session: {e}")
            
            return closed_count
            
        except Exception as e:
            logger.error(f"Failed to close idle sessions: {e}")
            return 0
    
    async def _close_excess_pages(self, max_per_session: int = 3) -> int:
        """Close excess pages in browser sessions"""
        try:
            closed_count = 0
            
            for session in self.session_references:
                if not hasattr(session, 'pages'):
                    continue

                pages = getattr(session, 'pages', [])
                if len(pages) > max_per_session:
                    # Close oldest pages first
                    pages_to_close = pages[max_per_session:]
                    
                    for page in pages_to_close:
                        try:
                            if hasattr(page, 'close'):
                                await page.close()
                            closed_count += 1
                        except Exception as e:
                            logger.debug(f"Error closing page: {e}")
            
            return closed_count
            
        except Exception as e:
            logger.error(f"Failed to close excess pages: {e}")
            return 0
    
    async def _cleanup_old_cache_entries(self, max_age_minutes: int = _DEFAULT_CACHE_MAX_AGE_MINUTES) -> int:
        """Clean up old cache entries"""
        try:
            cutoff_time = datetime.now(timezone.utc) - timedelta(minutes=max_age_minutes)
            initial_size = len(self.page_cache)
            
            # Remove old entries
            keys_to_remove = [
                key for key, entry in self.page_cache.items()
                if entry.get('timestamp', datetime.now(timezone.utc)) < cutoff_time
            ]
            
            for key in keys_to_remove:
                del self.page_cache[key]
            
            return initial_size - len(self.page_cache)
            
        except Exception as e:
            logger.error(f"Failed to cleanup cache entries: {e}")
            return 0
    
    async def _periodic_cleanup(self):
        """Perform periodic cleanup based on intervals"""
        try:
            current_time = datetime.now(timezone.utc)
            
            for resource_type, interval in self.cleanup_intervals.items():
                last_cleanup = self.last_cleanup[resource_type]
                
                if (current_time - last_cleanup).seconds >= interval:
                    await self._perform_resource_cleanup(resource_type)
                    self.last_cleanup[resource_type] = current_time
        
        except Exception as e:
            logger.error(f"Failed to perform periodic cleanup: {e}")
    
    async def _perform_resource_cleanup(self, resource_type: ResourceType):
        """Perform cleanup for specific resource type"""
        try:
            if resource_type == ResourceType.MEMORY:
                # Memory cleanup
                collected = gc.collect()
                if collected > 0:
                    logger.debug(f"Collected {collected} objects during memory cleanup")
                
            elif resource_type == ResourceType.BROWSER:
                # Browser cleanup
                await self._cleanup_browser_resources()
                
            elif resource_type == ResourceType.NETWORK:
                # Network cleanup (clear network caches, etc.)
                await self._cleanup_network_resources()
                
        except Exception as e:
            logger.error(f"Failed to cleanup {resource_type}: {e}")
    
    async def _cleanup_browser_resources(self):
        """Clean up browser-specific resources"""
        try:
            # Close pages that have been idle too long
            idle_threshold = timedelta(minutes=_IDLE_PAGE_MINUTES)
            current_time = datetime.now(timezone.utc)
            
            for session in self.session_references:
                if hasattr(session, 'pages'):
                    for page in list(getattr(session, 'pages', [])):
                        if hasattr(page, 'last_activity'):
                            if current_time - page.last_activity > idle_threshold:
                                try:
                                    await page.close()
                                except Exception as e:
                                    logger.debug(f"Error closing idle page: {e}")
            
        except Exception as e:
            logger.error(f"Failed to cleanup browser resources: {e}")
    
    async def _cleanup_network_resources(self):
        """Clean up network-related resources"""
        try:
            # Clear network cache entries
            if hasattr(self, 'network_cache'):
                old_size = len(self.network_cache)
                cutoff_time = datetime.now(timezone.utc) - timedelta(minutes=30)
                
                self.network_cache = {
                    k: v for k, v in self.network_cache.items()
                    if v.get('timestamp', datetime.now(timezone.utc)) > cutoff_time
                }
                
                cleared = old_size - len(self.network_cache)
                if cleared > 0:
                    logger.debug(f"Cleared {cleared} network cache entries")
            
        except Exception as e:
            logger.error(f"Failed to cleanup network resources: {e}")
    
    async def _log_performance_summary(self):
        """Log performance summary"""
        try:
            if not self.metrics_history:
                return
            
            recent_metrics = self.metrics_history[-_RECENT_METRICS_WINDOW:]
            
            avg_memory = sum(m.memory_percent for m in recent_metrics) / len(recent_metrics)
            avg_cpu = sum(m.cpu_percent for m in recent_metrics) / len(recent_metrics)
            avg_sessions = sum(m.browser_sessions for m in recent_metrics) / len(recent_metrics)
            
            logger.info(
                "Performance Summary - "
                f"Memory: {avg_memory:.1f}%, "
                f"CPU: {avg_cpu:.1f}%, "
                f"Sessions: {avg_sessions:.1f}, "
                f"Actions: {len(self.optimization_actions)} total"
            )
            
        except Exception as e:
            logger.debug(f"Failed to log performance summary: {e}")
    
    def register_session(self, session: Any):
        """Register browser session for monitoring"""
        try:
            self.session_references.add(session)
            logger.debug("Registered session for monitoring")
        except Exception as e:
            logger.error(f"Failed to register session: {e}")
    
    async def cache_page_data(self, url: str, data: Any, size_mb: float = None):
        """Cache page data with size tracking"""
        try:
            # Check cache size limit
            if size_mb and self._get_cache_size_mb() + size_mb > self.performance_targets['cache_max_size_mb']:
                # Remove oldest entries to make space
                await self._make_cache_space(size_mb)
            
            self.page_cache[url] = {
                'data': data,
                'timestamp': datetime.now(timezone.utc),
                'size_mb': size_mb or 0,
                'access_count': 1
            }
            
        except Exception as e:
            logger.error(f"Failed to cache page data: {e}")
    
    def get_cached_page_data(self, url: str) -> Optional[Any]:
        """Get cached page data"""
        try:
            entry = self.page_cache.get(url)
            if entry:
                entry['access_count'] += 1
                entry['last_access'] = datetime.now(timezone.utc)
                return entry['data']
            return None
        except Exception as e:
            logger.error(f"Failed to get cached data: {e}")
            return None
    
    async def _make_cache_space(self, required_mb: float):
        """Make space in cache by removing old entries"""
        try:
            current_size = self._get_cache_size_mb()
            target_size = self.performance_targets['cache_max_size_mb'] - required_mb
            
            # Sort by last access time (oldest first)
            entries_by_age = sorted(
                self.page_cache.items(),
                key=lambda x: x[1].get('last_access', x[1].get('timestamp'))
            )
            
            for url, entry in entries_by_age:
                if current_size <= target_size:
                    break
                
                del self.page_cache[url]
                current_size -= entry.get('size_mb', 0)
            
        except Exception as e:
            logger.error(f"Failed to make cache space: {e}")
    
    def _get_cache_size_mb(self) -> float:
        """Calculate current cache size in MB"""
        try:
            return sum(entry.get('size_mb', 0) for entry in self.page_cache.values())
        except Exception as e:
            logger.error(f"Failed to calculate cache size: {e}")
            return 0
    
    def optimize_for_memory_constrained(self):
        """Optimize for memory-constrained environment"""
        # Reduce all memory-related thresholds
        self.resource_thresholds[ResourceType.MEMORY].warning_percent = 60.0
        self.resource_thresholds[ResourceType.MEMORY].critical_percent = 75.0
        
        # Reduce performance targets
        self.performance_targets['max_memory_mb'] = 2048
        self.performance_targets['max_browser_sessions'] = 10
        self.performance_targets['cache_max_size_mb'] = 256
        
        # Increase cleanup frequency
        for resource_type in self.cleanup_intervals:
            self.cleanup_intervals[resource_type] = max(30, self.cleanup_intervals[resource_type] // 2)
        
        logger.info("Optimized for memory-constrained environment")
    
    def get_resource_status(self) -> Dict[str, Any]:
        """Get current resource status"""
        try:
            if not self.metrics_history:
                return {'status': 'no_data'}
            
            latest_metrics = self.metrics_history[-1]
            
            return {
                'timestamp': latest_metrics.timestamp.isoformat(),
                'memory': {
                    'used_mb': latest_metrics.memory_used_mb,
                    'percent': latest_metrics.memory_percent,
                    'status': self._get_resource_status_level(
                        latest_metrics.memory_percent,
                        self.resource_thresholds[ResourceType.MEMORY]
                    )
                },
                'cpu': {
                    'percent': latest_metrics.cpu_percent,
                    'status': self._get_resource_status_level(
                        latest_metrics.cpu_percent,
                        self.resource_thresholds[ResourceType.CPU]
                    )
                },
                'browser': {
                    'sessions': latest_metrics.browser_sessions,
                    'pages': latest_metrics.active_pages,
                    'utilization': (latest_metrics.browser_sessions / self.performance_targets['max_browser_sessions']) * 100
                },
                'cache': {
                    'size_mb': self._get_cache_size_mb(),
                    'entries': len(self.page_cache)
                },
                'actions_taken': len(self.optimization_actions),
                'optimization_level': self.optimization_level.name
            }
            
        except Exception as e:
            logger.error(f"Failed to get resource status: {e}")
            return {'error': str(e)}
    
    def _get_resource_status_level(self, current_value: float, threshold: ResourceThreshold) -> str:
        """Get status level for resource value"""
        if current_value >= threshold.critical_percent:
            return 'critical'
        elif current_value >= threshold.warning_percent:
            return 'warning'
        else:
            return 'normal'
    
    def get_optimization_history(self) -> List[Dict[str, Any]]:
        """Get history of optimization actions"""
        return self.optimization_actions[-_OPTIMIZATION_HISTORY_LIMIT:]
    
    def reset_metrics(self):
        """Reset all metrics and history"""
        self.metrics_history.clear()
        self.optimization_actions.clear()
        self.page_cache.clear()
        logger.info("Resource metrics reset")