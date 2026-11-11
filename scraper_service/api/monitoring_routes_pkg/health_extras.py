"""Extended health-monitor endpoints (performance / alerts / recovery /
services / system-resources / dependencies / baseline / summary)."""

from datetime import datetime, timedelta, timezone
from fastapi import HTTPException, Query

from monitoring import get_health_monitor
from config import health_status as hs

from ._shared import router


# New health monitoring endpoints

@router.get("/health/performance")
async def get_health_performance_metrics(hours: int = Query(24, description="Time window in hours")):
    """Get performance metrics from health monitor"""
    try:
        health_monitor = get_health_monitor()
        performance_data = await health_monitor.get_performance_metrics(hours)

        return {
            "success": True,
            "data": performance_data
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get health performance metrics.")

@router.get("/health/alerts")
async def get_health_alerts(hours: int = Query(24, description="Time window in hours")):
    """Get alerts from health monitor"""
    try:
        health_monitor = get_health_monitor()
        alerts = await health_monitor.get_alerts(hours)

        return {
            "success": True,
            "data": {
                "alerts": alerts,
                "count": len(alerts),
                "time_window_hours": hours
            }
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get health alerts.")

@router.post("/health/recovery/{service_name}")
async def force_service_recovery(service_name: str):
    """Force recovery attempt for a specific service"""
    try:
        health_monitor = get_health_monitor()
        recovery_result = await health_monitor.force_service_recovery(service_name)

        if recovery_result.get('success'):
            return {
                "success": True,
                "data": recovery_result
            }
        else:
            return {
                "success": False,
                "error": recovery_result.get('error', 'Recovery failed'),
                "data": recovery_result
            }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to force service recovery.")

@router.get("/health/services")
async def get_service_health_status():
    """Get detailed health status of all monitored services"""
    try:
        health_monitor = get_health_monitor()
        health_data = await health_monitor.get_health_status("detailed")

        # Extract just the services information
        services_data = health_data.get('services', {})

        return {
            "success": True,
            "data": {
                "services": services_data,
                "total_services": len(services_data),
                "healthy_count": len([s for s in services_data.values() if s.get('status') == hs.Healthy]),
                "unhealthy_count": len([s for s in services_data.values() if s.get('status') == hs.Unhealthy]),
                "degraded_count": len([s for s in services_data.values() if s.get('status') == hs.Degraded]),
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get service health status.")

@router.get("/health/system-resources")
async def get_system_resources():
    """Get current system resource usage"""
    try:
        health_monitor = get_health_monitor()
        health_data = await health_monitor.get_health_status("basic")

        system_metrics = health_data.get('system_metrics', {})

        return {
            "success": True,
            "data": {
                "system_metrics": system_metrics,
                "timestamp": datetime.now(timezone.utc).isoformat(),
                "baseline": health_data.get('performance_baseline', {})
            }
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get system resources.")

@router.get("/health/dependencies")
async def get_service_dependencies():
    """Get status of all service dependencies"""
    try:
        health_monitor = get_health_monitor()
        health_data = await health_monitor.get_health_status("deep")

        services = health_data.get('services', {})

        # Categorize services by type
        dependencies = {
            "databases": {},
            "caches": {},
            "apis": {},
            "external_services": {}
        }

        for service_name, service_info in services.items():
            if service_name == 'redis':
                dependencies["caches"][service_name] = service_info
            elif service_name == 'qdrant':
                dependencies["databases"][service_name] = service_info
            elif service_name in ['aspnet']:
                dependencies["apis"][service_name] = service_info
            else:
                dependencies["external_services"][service_name] = service_info

        return {
            "success": True,
            "data": {
                "dependencies": dependencies,
                "overall_status": health_data.get('overall_status', hs.Unknown),
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get service dependencies.")

@router.get("/health/baseline")
async def get_performance_baseline():
    """Get current performance baseline information"""
    try:
        health_monitor = get_health_monitor()
        health_data = await health_monitor.get_health_status("basic")

        baseline = health_data.get('performance_baseline', {})
        system_metrics = health_data.get('system_metrics', {})

        # Calculate deviation from baseline if established
        deviation = {}
        if baseline.get('established'):
            if 'cpu_percent' in system_metrics and baseline.get('cpu_baseline'):
                deviation['cpu_deviation'] = system_metrics['cpu_percent'] - baseline['cpu_baseline']

            if 'memory_percent' in system_metrics and baseline.get('memory_baseline'):
                deviation['memory_deviation'] = system_metrics['memory_percent'] - baseline['memory_baseline']

        return {
            "success": True,
            "data": {
                "baseline": baseline,
                "current_metrics": system_metrics,
                "deviation": deviation,
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get performance baseline.")

@router.get("/health/summary")
async def get_health_summary():
    """Get a health summary"""
    try:
        health_monitor = get_health_monitor()
        health_data = await health_monitor.get_health_status("detailed")

        # Calculate summary statistics
        services = health_data.get('services', {})
        system_metrics = health_data.get('system_metrics', {})
        alerts = health_data.get('alerts', [])

        # Service health summary
        service_summary = {
            'total': len(services),
            'healthy': len([s for s in services.values() if s.get('status') == hs.Healthy]),
            'degraded': len([s for s in services.values() if s.get('status') == hs.Degraded]),
            'unhealthy': len([s for s in services.values() if s.get('status') == hs.Unhealthy]),
            'unknown': len([s for s in services.values() if s.get('status') == hs.Unknown])
        }

        # Recent alerts summary
        recent_alerts = [a for a in alerts if datetime.fromisoformat(a['timestamp']) > datetime.now(timezone.utc) - timedelta(hours=1)]
        alert_summary = {
            'total_last_hour': len(recent_alerts),
            'errors': len([a for a in recent_alerts if a.get('level') == 'ERROR']),
            'warnings': len([a for a in recent_alerts if a.get('level') == 'WARNING'])
        }

        # System health summary
        system_summary = {
            'cpu_status': hs.Healthy if system_metrics.get('cpu_percent', 0) < 80 else hs.Warning,
            'memory_status': hs.Healthy if system_metrics.get('memory_percent', 0) < 85 else hs.Warning,
            'disk_status': hs.Healthy if system_metrics.get('disk_usage_percent', 0) < 90 else hs.Warning,
            'uptime_hours': round(system_metrics.get('uptime_seconds', 0) / 3600, 1)
        }

        return {
            "success": True,
            "data": {
                "overall_status": health_data.get('overall_status', hs.Unknown),
                "service_summary": service_summary,
                "system_summary": system_summary,
                "alert_summary": alert_summary,
                "system_metrics": system_metrics,
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get health summary.")
