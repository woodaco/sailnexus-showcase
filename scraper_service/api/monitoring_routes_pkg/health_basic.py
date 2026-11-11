"""Basic health + logs + detailed-health + external-services endpoints."""

from datetime import datetime, timezone
from typing import Optional

from fastapi import HTTPException, Query

from services.monitoring_service import get_monitoring_service
from monitoring import get_health_monitor
from config import health_status as hs
from api.api_utils import _is_initialization_complete

from ._shared import router, logger


@router.get("/health")
async def get_system_health(check_type: str = Query("basic", description="Health check type: basic, detailed, or deep")):
    """
    Get system health status.

    CONSISTENT PATTERN: Always returns HTTP 200. Use 'ready' field for initialization state.
    Full path: /api/v1/monitoring/health
    """
    from fastapi import status
    from fastapi.responses import JSONResponse

    # Check initialization state - but always return 200
    # Use module-level wrapper function for testability
    if not _is_initialization_complete():
        return JSONResponse(
            content={
                "success": True,
                "status": "MON_HEALTH_OK",  # UNIQUE: monitoring_routes.py get_system_health
                "ready": False,
                "message": "MON_HEALTH: Service is still initializing",
                "timestamp": datetime.now(timezone.utc).isoformat()
            },
            status_code=status.HTTP_200_OK
        )

    try:
        health_monitor = get_health_monitor()
        health_data = await health_monitor.get_health_status(check_type)

        return JSONResponse(
            content={
                "success": True,
                "status": "ok",
                "ready": True,
                "data": health_data,
                "timestamp": datetime.now(timezone.utc).isoformat()
            },
            status_code=status.HTTP_200_OK
        )
    except Exception as e:
        # Even on error, return 200 with error info - don't use 500
        return JSONResponse(
            content={
                "success": False,
                "status": "error",
                "ready": True,  # Service is initialized, just had an error
                "error": str(e),
                "timestamp": datetime.now(timezone.utc).isoformat()
            },
            status_code=status.HTTP_200_OK
        )


@router.get("/logs")
async def get_logs(
    level: str = Query(default="INFO"),
    limit: int = Query(default=100),
    offset: int = Query(default=0),
    component: Optional[str] = Query(default=None)
):
    """Get logs based on query parameters"""
    try:
        monitoring_service = get_monitoring_service()

        # Get recent errors as a proxy for logs
        if level.upper() in ['ERROR', 'WARNING']:
            error_stats = await monitoring_service.get_error_statistics(3600)  # Last hour
            logs = []

            for error in error_stats.get('recent_errors', []):
                if not component or error.get('component') == component:
                    if error.get('severity', 'ERROR').upper() == level.upper():
                        logs.append({
                            'timestamp': error.get('timestamp'),
                            'level': error.get('severity', 'ERROR'),
                            'component': error.get('component', 'unknown'),
                            'message': error.get('message', ''),
                            'type': error.get('type', 'unknown')
                        })

            # Apply pagination
            total_count = len(logs)
            paginated_logs = logs[offset:offset + limit]

            return {
                "success": True,
                "data": {
                    "logs": paginated_logs,
                    "total_count": total_count,
                    "level": level,
                    "limit": limit,
                    "offset": offset,
                    "component": component
                }
            }
        else:
            raise HTTPException(
                status_code=501,
                detail=f"Log retrieval for level '{level}' is not yet implemented. Only ERROR and WARNING levels are currently supported."
            )
    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get logs.")


@router.get("/health/detailed")
async def get_detailed_health():
    """Get detailed health status of all components including external services"""
    try:
        from config import config
        from utils.service_health import ServiceHealthChecker

        monitoring_service = get_monitoring_service()
        component_health = await monitoring_service.get_component_health()

        # Actually check external services instead of returning "unknown"
        detailed_components = {**component_health}

        checker = ServiceHealthChecker(timeout=5.0)

        try:
            # Check local LLM server
            llm_url = config.get('LLM_URL')
            if llm_url:
                llm_result = await checker.check_llm(llm_url)
                detailed_components["llm"] = {
                    "status": hs.Healthy if llm_result.status.name == "HEALTHY" else hs.Unhealthy,
                    "details": llm_result.message,
                    "response_time_ms": llm_result.response_time_ms
                }
            else:
                detailed_components["llm"] = {
                    "status": hs.Unknown,
                    "details": "LLM URL not configured"
                }

            # Check Qdrant
            qdrant_url = config.get('QDRANT_URL')
            if qdrant_url:
                qdrant_result = await checker.check_qdrant(qdrant_url)
                detailed_components["qdrant"] = {
                    "status": hs.Healthy if qdrant_result.status.name == "HEALTHY" else hs.Unhealthy,
                    "details": qdrant_result.message,
                    "response_time_ms": qdrant_result.response_time_ms
                }
            else:
                detailed_components["qdrant"] = {
                    "status": hs.Unknown,
                    "details": "Qdrant URL not configured"
                }

            # Check Redis
            redis_url = config.get('REDIS_URL')
            if redis_url:
                redis_result = await checker.check_redis(redis_url)
                detailed_components["redis"] = {
                    "status": hs.Healthy if redis_result.status.name == "HEALTHY" else hs.Unhealthy,
                    "details": redis_result.message,
                    "response_time_ms": redis_result.response_time_ms
                }
            else:
                detailed_components["redis"] = {
                    "status": hs.Unknown,
                    "details": "Redis URL not configured"
                }

            # Check FlareSolverr
            flaresolverr_url = config.get('FLARESOLVERR_URL')
            if flaresolverr_url:
                flaresolverr_result = await checker.check_flaresolverr(flaresolverr_url)
                detailed_components["flaresolverr"] = {
                    "status": hs.Healthy if flaresolverr_result.status.name == "HEALTHY" else hs.Unhealthy,
                    "details": flaresolverr_result.message,
                    "response_time_ms": flaresolverr_result.response_time_ms
                }
            else:
                detailed_components["flaresolverr"] = {
                    "status": hs.Unknown,
                    "details": "FlareSolverr URL not configured"
                }

            # Check crawl4ai (just import check since it's a local library)
            try:
                import crawl4ai
                detailed_components["crawl4ai"] = {
                    "status": hs.Healthy,
                    "details": "Crawl4AI library available"
                }
            except ImportError:
                detailed_components["crawl4ai"] = {
                    "status": hs.Unhealthy,
                    "details": "Crawl4AI library not installed"
                }

        finally:
            await checker.close()

        return {
            "success": True,
            "components": detailed_components,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get detailed health.")


@router.get("/health/external-services")
async def get_external_services_health():
    """
    Get real-time health status of all external services (LLM server, Qdrant, Redis, FlareSolverr).
    Performs actual HTTP/TCP checks to verify service availability.
    """
    from config import config
    from utils.service_health import ServiceHealthChecker

    checker = ServiceHealthChecker(timeout=5.0)
    services = {}

    try:
        # Check local LLM server
        llm_url = config.get('LLM_URL')
        if llm_url:
            result = await checker.check_llm(llm_url)
            services["llm"] = {
                "status": "healthy" if result.status.name == "HEALTHY" else "unhealthy",
                "url": llm_url,
                "message": result.message,
                "response_time_ms": round(result.response_time_ms, 2),
                "last_checked": datetime.now(timezone.utc).isoformat()
            }
        else:
            services["llm"] = {
                "status": "not_configured",
                "url": None,
                "message": "LLM_URL not configured"
            }

        # Check Qdrant
        qdrant_url = config.get('QDRANT_URL')
        if qdrant_url:
            result = await checker.check_qdrant(qdrant_url)
            services["qdrant"] = {
                "status": "healthy" if result.status.name == "HEALTHY" else "unhealthy",
                "url": qdrant_url,
                "message": result.message,
                "response_time_ms": round(result.response_time_ms, 2),
                "last_checked": datetime.now(timezone.utc).isoformat()
            }
        else:
            services["qdrant"] = {
                "status": "not_configured",
                "url": None,
                "message": "QDRANT_URL not configured"
            }

        # Check Redis
        redis_url = config.get('REDIS_URL')
        if redis_url:
            result = await checker.check_redis(redis_url)
            services["redis"] = {
                "status": "healthy" if result.status.name == "HEALTHY" else "unhealthy",
                "url": redis_url.split('@')[-1] if '@' in redis_url else redis_url,  # Hide password
                "message": result.message,
                "response_time_ms": round(result.response_time_ms, 2),
                "last_checked": datetime.now(timezone.utc).isoformat()
            }
        else:
            services["redis"] = {
                "status": "not_configured",
                "url": None,
                "message": "REDIS_URL not configured"
            }

        # Check FlareSolverr
        flaresolverr_url = config.get('FLARESOLVERR_URL')
        if flaresolverr_url:
            result = await checker.check_flaresolverr(flaresolverr_url)
            services["flaresolverr"] = {
                "status": "healthy" if result.status.name == "HEALTHY" else "unhealthy",
                "url": flaresolverr_url,
                "message": result.message,
                "response_time_ms": round(result.response_time_ms, 2),
                "last_checked": datetime.now(timezone.utc).isoformat()
            }
        else:
            services["flaresolverr"] = {
                "status": "not_configured",
                "url": None,
                "message": "FLARESOLVERR_URL not configured"
            }

        # Calculate summary
        healthy_count = sum(1 for s in services.values() if s.get("status") == "healthy")
        total_configured = sum(1 for s in services.values() if s.get("status") != "not_configured")

        return {
            "success": True,
            "data": {
                "services": services,
                "summary": {
                    "healthy": healthy_count,
                    "total_configured": total_configured,
                    "total_services": len(services),
                    "overall_status": hs.Healthy if healthy_count == total_configured and total_configured > 0 else (
                        hs.Degraded if healthy_count > 0 else hs.Unhealthy
                    )
                },
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        }

    except Exception as e:
        logger.error(f"Failed to check external services health: {e}")
        return {
            "success": False,
            "error": str(e),
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    finally:
        await checker.close()
