"""
Monitoring Module for Scraper Service

This module provides monitoring capabilities including:
- Health monitoring of all service dependencies
- Performance metrics collection and analysis
- Resource usage tracking with alerting
- Auto-recovery mechanisms for failed services
- Service dependency mapping and circuit breaker patterns

Key Components:
- HealthMonitor: Main health monitoring service
- SystemMetrics: System performance tracking
- ServiceHealth: Individual service health status
- PerformanceBaseline: Baseline performance tracking
"""

from .health_monitor import (
    HealthMonitor,
    ServiceType,
    ServiceHealth,
    SystemMetrics,
    PerformanceBaseline,
    health_monitor,
    get_health_monitor,
    initialize_health_monitor
)

__all__ = [
    'HealthMonitor',
    'ServiceType',
    'ServiceHealth',
    'SystemMetrics',
    'PerformanceBaseline',
    'health_monitor',
    'get_health_monitor',
    'initialize_health_monitor'
]