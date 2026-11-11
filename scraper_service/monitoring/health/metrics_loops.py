"""System-metrics collection, alerting, baseline, and background loops."""

import asyncio
import json
import sys
import time
from datetime import datetime, timedelta, timezone
from typing import Any, Dict, List

import psutil

import structlog

logger = structlog.get_logger(__name__)
class MetricsLoopsMixin:
    async def _collect_system_metrics(self):
        """Collect system metrics"""
        # Local import to avoid circular import (orchestrator defines SystemMetrics)
        from monitoring.health_monitor import SystemMetrics

        try:
            # CPU metrics
            cpu_percent = psutil.cpu_percent(interval=1)

            # Memory metrics
            memory = psutil.virtual_memory()
            swap = psutil.swap_memory()

            # Disk metrics
            disk_path = 'C:\\' if sys.platform == 'win32' else '/'
            disk = psutil.disk_usage(disk_path)

            # Network metrics
            network = psutil.net_io_counters()

            # Load average (Unix-like systems)
            try:
                load_avg = list(psutil.getloadavg())
            except AttributeError:
                # Windows doesn't have load average
                load_avg = [0.0, 0.0, 0.0]

            # Network connections
            try:
                connections = psutil.net_connections()
                active_connections = len([c for c in connections if c.status_code == 'ESTABLISHED'])
            except (psutil.AccessDenied, AttributeError):
                active_connections = 0

            # Open files
            try:
                open_files = len(psutil.Process().open_files())
            except (psutil.AccessDenied, AttributeError):
                open_files = 0

            # System uptime
            boot_time = psutil.boot_time()
            uptime_seconds = time.time() - boot_time

            return SystemMetrics(
                timestamp=datetime.now(timezone.utc),
                cpu_percent=cpu_percent,
                memory_percent=memory.percent,
                memory_used_gb=memory.used / (1024**3),
                memory_available_gb=memory.available / (1024**3),
                disk_usage_percent=(disk.used / disk.total) * 100,
                disk_free_gb=disk.free / (1024**3),
                load_average=load_avg,
                network_bytes_sent=network.bytes_sent,
                network_bytes_recv=network.bytes_recv,
                active_connections=active_connections,
                uptime_seconds=uptime_seconds,
                swap_percent=swap.percent,
                open_files=open_files
            )

        except Exception as e:
            logger.error(f"Failed to collect system metrics: {e}")
            return SystemMetrics(
                timestamp=datetime.now(timezone.utc),
                cpu_percent=0.0,
                memory_percent=0.0,
                memory_used_gb=0.0,
                memory_available_gb=0.0,
                disk_usage_percent=0.0,
                disk_free_gb=0.0,
                load_average=[0.0, 0.0, 0.0],
                network_bytes_sent=0,
                network_bytes_recv=0,
                active_connections=0,
                uptime_seconds=0.0
            )

    async def _establish_baseline(self):
        """Establish performance baseline by collecting initial metrics"""
        try:
            logger.info("Establishing performance baseline...")

            # Collect metrics over a short period (reduced to prevent container restart)
            metrics_samples = []
            for _ in range(3):  # 3 samples over 6 seconds (reduced from 10 samples over 5 minutes)
                metrics = await self._collect_system_metrics()
                metrics_samples.append(metrics)
                await asyncio.sleep(2)  # 2 seconds between samples (reduced from 30 seconds)

            if metrics_samples:
                # Calculate baseline averages
                cpu_avg = sum(m.cpu_percent for m in metrics_samples) / len(metrics_samples)
                memory_avg = sum(m.memory_percent for m in metrics_samples) / len(metrics_samples)

                # Set baseline with some buffer
                self.baseline.cpu_baseline = min(cpu_avg + 10, 50.0)  # Add 10% buffer, cap at 50%
                self.baseline.memory_baseline = min(memory_avg + 15, 70.0)  # Add 15% buffer, cap at 70%
                self.baseline.established = True
                self.baseline.last_updated = datetime.now(timezone.utc)

                logger.info(f"✅ Performance baseline established - CPU: {self.baseline.cpu_baseline:.1f}%, Memory: {self.baseline.memory_baseline:.1f}%")

        except Exception as e:
            logger.error(f"Failed to establish baseline: {e}")
            # Use default values
            self.baseline.established = False

    async def _generate_alert(self, level: str, message: str, component: str):
        """Generate and store an alert"""
        alert = {
            'timestamp': datetime.now(timezone.utc).isoformat(),
            'level': level,
            'message': message,
            'component': component
        }

        self.alerts.append(alert)

        # Log the alert
        if level == 'ERROR':
            logger.error(f"🚨 ALERT: {message}")
        elif level == 'WARNING':
            logger.warning(f"⚠️  ALERT: {message}")
        else:
            logger.info(f"ℹ️  ALERT: {message}")

        # Store in Redis if available
        if self.redis_client:
            try:
                alert_key = f"health:alert:{int(time.time())}"
                await self.redis_client.hset(alert_key, mapping=alert)
                await self.redis_client.expire(alert_key, 86400 * 7)  # Keep for 7 days
            except Exception as e:
                logger.error(f"Failed to store alert in Redis: {e}")

    async def _store_health_report(self, health_report: Dict[str, Any]):
        """Store health report in Redis"""
        try:
            if not self.redis_client:
                return

            # Store latest health report
            await self.redis_client.hset('health:latest', mapping={
                'report': json.dumps(health_report),
                'timestamp': datetime.now(timezone.utc).isoformat()
            })

            # Store historical health reports (keep for 24 hours)
            historical_key = f"health:history:{int(time.time())}"
            await self.redis_client.hset(historical_key, mapping={
                'report': json.dumps(health_report)
            })
            await self.redis_client.expire(historical_key, 86400)  # 24 hours

        except Exception as e:
            logger.error(f"Failed to store health report: {e}")

    async def _monitoring_loop(self):
        """Main monitoring loop"""
        logger.info("🔄 Starting health monitoring loop")

        while True:
            try:
                # Perform basic health checks
                await self._perform_basic_health_checks()

                # Collect system metrics
                metrics = await self._collect_system_metrics()
                self.metrics_history.append(metrics)

                # Check for alerts
                await self._check_performance_alerts(metrics)

                # Store metrics in Redis
                if self.redis_client:
                    await self._store_metrics(metrics)

                await asyncio.sleep(self.check_interval)

            except Exception as e:
                logger.error(f"Monitoring loop error: {e}")
                await asyncio.sleep(60)  # Wait longer on error

    async def _deep_check_loop(self):
        """Deep health check loop"""
        logger.info("🔍 Starting deep health check loop")

        while True:
            try:
                await asyncio.sleep(self.deep_check_interval)
                await self._perform_deep_health_checks()

            except Exception as e:
                logger.error(f"Deep check loop error: {e}")
                await asyncio.sleep(300)  # Wait 5 minutes on error

    async def _cleanup_loop(self):
        """Cleanup old data loop"""
        logger.info("🧹 Starting cleanup loop")

        while True:
            try:
                await asyncio.sleep(3600)  # Run every hour
                await self._cleanup_old_data()

            except Exception as e:
                logger.error(f"Cleanup loop error: {e}")
                await asyncio.sleep(3600)

    async def _check_performance_alerts(self, metrics):
        """Check for performance-related alerts"""
        try:
            # CPU alert
            if metrics.cpu_percent > self.alert_thresholds['cpu_percent']:
                await self._generate_alert(
                    level='WARNING',
                    message=f"High CPU usage: {metrics.cpu_percent:.1f}%",
                    component='system'
                )

            # Memory alert
            if metrics.memory_percent > self.alert_thresholds['memory_percent']:
                await self._generate_alert(
                    level='WARNING',
                    message=f"High memory usage: {metrics.memory_percent:.1f}%",
                    component='system'
                )

            # Disk alert
            if metrics.disk_usage_percent > self.alert_thresholds['disk_usage_percent']:
                await self._generate_alert(
                    level='WARNING',
                    message=f"High disk usage: {metrics.disk_usage_percent:.1f}%",
                    component='system'
                )

            # Check against baseline if established
            if self.baseline.established:
                if metrics.cpu_percent > self.baseline.cpu_baseline + 30:  # 30% above baseline
                    await self._generate_alert(
                        level='WARNING',
                        message=f"CPU usage significantly above baseline: {metrics.cpu_percent:.1f}% (baseline: {self.baseline.cpu_baseline:.1f}%)",
                        component='system'
                    )

                if metrics.memory_percent > self.baseline.memory_baseline + 20:  # 20% above baseline
                    await self._generate_alert(
                        level='WARNING',
                        message=f"Memory usage significantly above baseline: {metrics.memory_percent:.1f}% (baseline: {self.baseline.memory_baseline:.1f}%)",
                        component='system'
                    )

        except Exception as e:
            logger.error(f"Failed to check performance alerts: {e}")

    async def _store_metrics(self, metrics):
        """Store metrics in Redis"""
        try:
            if not self.redis_client:
                return

            metrics_data = {
                'timestamp': metrics.timestamp.isoformat(),
                'cpu_percent': metrics.cpu_percent,
                'memory_percent': metrics.memory_percent,
                'memory_used_gb': metrics.memory_used_gb,
                'disk_usage_percent': metrics.disk_usage_percent,
                'disk_free_gb': metrics.disk_free_gb,
                'load_average': json.dumps(metrics.load_average),
                'active_connections': metrics.active_connections,
                'uptime_seconds': metrics.uptime_seconds,
                'swap_percent': metrics.swap_percent
            }

            # Store with timestamp key
            metrics_key = f"health:metrics:{int(metrics.timestamp.timestamp())}"
            await self.redis_client.hset(metrics_key, mapping=metrics_data)
            await self.redis_client.expire(metrics_key, self.metrics_retention_hours * 3600)

            # Update latest metrics
            await self.redis_client.hset('health:latest_metrics', mapping=metrics_data)

        except Exception as e:
            logger.error(f"Failed to store metrics: {e}")

    async def _cleanup_old_data(self):
        """Clean up old monitoring data"""
        try:
            if not self.redis_client:
                return

            cutoff_time = datetime.now(timezone.utc) - timedelta(hours=self.metrics_retention_hours)
            cutoff_timestamp = int(cutoff_time.timestamp())

            # Clean up old metrics
            pattern = 'health:metrics:*'
            async for key in self.redis_client.scan_iter(match=pattern):
                try:
                    key_parts = key.split(':')
                    if len(key_parts) >= 3:
                        timestamp = int(key_parts[2])
                        if timestamp < cutoff_timestamp:
                            await self.redis_client.delete(key)
                except (ValueError, IndexError):
                    continue

            # Clean up old alerts (keep for 7 days)
            alert_cutoff = datetime.now(timezone.utc) - timedelta(days=7)
            alert_cutoff_timestamp = int(alert_cutoff.timestamp())

            pattern = 'health:alert:*'
            async for key in self.redis_client.scan_iter(match=pattern):
                try:
                    key_parts = key.split(':')
                    if len(key_parts) >= 3:
                        timestamp = int(key_parts[2])
                        if timestamp < alert_cutoff_timestamp:
                            await self.redis_client.delete(key)
                except (ValueError, IndexError):
                    continue

            logger.debug("✅ Cleanup completed")

        except Exception as e:
            logger.error(f"Failed to cleanup old data: {e}")

    async def get_performance_metrics(self, hours: int = 24) -> Dict[str, Any]:
        """Get performance metrics for the specified time period"""
        try:
            if not self.redis_client:
                return {'error': 'Redis not available'}

            end_time = datetime.now(timezone.utc)
            start_time = end_time - timedelta(hours=hours)
            start_timestamp = int(start_time.timestamp())
            end_timestamp = int(end_time.timestamp())

            metrics_data = []

            # Get historical metrics from Redis
            pattern = 'health:metrics:*'
            async for key in self.redis_client.scan_iter(match=pattern):
                try:
                    key_parts = key.split(':')
                    if len(key_parts) >= 3:
                        timestamp = int(key_parts[2])
                        if start_timestamp <= timestamp <= end_timestamp:
                            metrics = await self.redis_client.hgetall(key)
                            if metrics:
                                metrics_data.append(metrics)
                except (ValueError, IndexError):
                    continue

            # Sort by timestamp
            metrics_data.sort(key=lambda x: x.get('timestamp', ''))

            # Get latest metrics
            latest_metrics = await self.redis_client.hgetall('health:latest_metrics')

            return {
                'time_period_hours': hours,
                'metrics_count': len(metrics_data),
                'historical_metrics': metrics_data,
                'latest_metrics': latest_metrics,
                'baseline': {
                    'established': self.baseline.established,
                    'cpu_baseline': self.baseline.cpu_baseline,
                    'memory_baseline': self.baseline.memory_baseline,
                    'last_updated': self.baseline.last_updated.isoformat() if self.baseline.last_updated else None
                }
            }

        except Exception as e:
            logger.error(f"Failed to get performance metrics: {e}")
            return {'error': str(e)}

    async def get_alerts(self, hours: int = 24) -> List[Dict[str, Any]]:
        """Get alerts for the specified time period"""
        try:
            alerts = []

            # Get from Redis if available
            if self.redis_client:
                end_time = datetime.now(timezone.utc)
                start_time = end_time - timedelta(hours=hours)
                start_timestamp = int(start_time.timestamp())

                pattern = 'health:alert:*'
                async for key in self.redis_client.scan_iter(match=pattern):
                    try:
                        key_parts = key.split(':')
                        if len(key_parts) >= 3:
                            timestamp = int(key_parts[2])
                            if timestamp >= start_timestamp:
                                alert_data = await self.redis_client.hgetall(key)
                                if alert_data:
                                    alerts.append(alert_data)
                    except (ValueError, IndexError):
                        continue

            # Add recent alerts from memory
            current_time = datetime.now(timezone.utc)
            for alert in self.alerts:
                alert_time = datetime.fromisoformat(alert['timestamp'])
                if current_time - alert_time <= timedelta(hours=hours):
                    alerts.append(alert)

            # Remove duplicates and sort by timestamp
            unique_alerts = {alert['timestamp']: alert for alert in alerts}
            sorted_alerts = sorted(unique_alerts.values(), key=lambda x: x['timestamp'], reverse=True)

            return sorted_alerts

        except Exception as e:
            logger.error(f"Failed to get alerts: {e}")
            return []
