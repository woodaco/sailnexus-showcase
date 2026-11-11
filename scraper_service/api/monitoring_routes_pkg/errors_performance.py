"""Error / performance / metrics summary endpoints."""

from datetime import datetime, timezone
from fastapi import HTTPException, Query

from services.monitoring_service import get_monitoring_service
from config import health_status as hs

from ._shared import router, ErrorReport


@router.get("/errors")
async def get_error_statistics(time_window: int = Query(3600, description="Time window in seconds")):
    """Get error statistics for the specified time window"""
    try:
        monitoring_service = get_monitoring_service()
        error_stats = await monitoring_service.get_error_statistics(time_window)

        return {
            "success": True,
            "data": error_stats
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get error statistics.")

@router.get("/performance")
async def get_performance_metrics(time_window_hours: int = Query(1, description="Time window in hours")):
    """Get system performance metrics"""
    try:
        monitoring_service = get_monitoring_service()
        performance_metrics = await monitoring_service.get_performance_metrics(time_window_hours)

        return {
            "success": True,
            "data": performance_metrics
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get performance metrics.")

@router.post("/errors/report")
async def report_error(error_report: ErrorReport):
    """Report an error occurrence"""
    try:
        monitoring_service = get_monitoring_service()
        await monitoring_service.record_error(
            error_type=error_report.error_type,
            message=error_report.message,
            component=error_report.component,
            severity=error_report.severity,
            context=error_report.context
        )

        return {
            "success": True,
            "message": "Error reported successfully"
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to report error.")


@router.post("/request-metrics")
async def record_request_metrics(
    response_time_ms: float = Query(..., description="Response time in milliseconds"),
    success: bool = Query(True, description="Whether the request was successful")
):
    """Record request performance metrics"""
    try:
        monitoring_service = get_monitoring_service()
        await monitoring_service.record_request(response_time_ms / 1000.0, success)

        return {
            "success": True,
            "message": "Request metrics recorded"
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to record request metrics.")

@router.get("/metrics/summary")
async def get_metrics_summary():
    """Get a summary of key system metrics"""
    try:
        monitoring_service = get_monitoring_service()

        # Get performance metrics
        performance = await monitoring_service.get_performance_metrics(1)

        # Get error statistics
        errors = await monitoring_service.get_error_statistics(3600)

        # Get component health
        health = await monitoring_service.get_component_health()

        current_system = performance.get('current_system_metrics', {})
        current_app = performance.get('current_application_metrics', {})

        summary = {
            "system": {
                "cpu_percent": float(current_system.get('cpu_percent', 0)),
                "memory_percent": float(current_system.get('memory_percent', 0)),
                "disk_usage_percent": float(current_system.get('disk_usage_percent', 0)),
                "uptime_seconds": float(current_system.get('uptime_seconds', 0))
            },
            "application": {
                "requests_per_second": float(current_app.get('requests_per_second', 0)),
                "average_response_time_ms": float(current_app.get('average_response_time_ms', 0)),
                "error_count": int(current_app.get('error_count', 0)),
                "cache_hit_rate": float(current_app.get('cache_hit_rate', 0))
            },
            "errors": {
                "total_errors_last_hour": errors.get('total_errors', 0),
                "errors_by_type": errors.get('errors_by_type', {})
            },
            "health": {
                "overall_status": hs.Healthy if all(
                    status.get('status') == hs.Healthy
                    for status in health.values()
                ) else hs.Degraded,
                "components_healthy": len([s for s in health.values() if s.get('status') == hs.Healthy]),
                "total_components": len(health)
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }

        return {
            "success": True,
            "data": summary
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get metrics summary.")
