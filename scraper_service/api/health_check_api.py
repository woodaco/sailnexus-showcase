"""
 health check API that works even when services are down
Provides degraded status rather than failing completely
"""

import logging
import os
import sys
import time
import threading
import types
from datetime import datetime, timezone
from typing import Dict, Any, Optional

from fastapi import APIRouter, status
from fastapi.responses import JSONResponse
from config import health_status

logger = logging.getLogger(__name__)

router = APIRouter()

# Track request statistics
_request_stats = {
    "total_requests": 0,
    "successful_requests": 0,
    "failed_requests": 0,
    "total_response_time_ms": 0,
    "start_time": time.time()
}
_stats_lock = threading.Lock()


def record_request(success: bool, response_time_ms: float) -> None:
    """Record request statistics for monitoring (thread-safe)"""
    with _stats_lock:
        _request_stats["total_requests"] += 1
        if success:
            _request_stats["successful_requests"] += 1
        else:
            _request_stats["failed_requests"] += 1
        _request_stats["total_response_time_ms"] += response_time_ms


def get_system_resources() -> Dict[str, Any]:
    """Get system resource utilization"""
    try:
        import psutil

        # Get CPU usage (non-blocking, use last sample)
        cpu_percent = psutil.cpu_percent(interval=None)
        if cpu_percent == 0:
            # First call returns 0, use a quick sample
            cpu_percent = psutil.cpu_percent(interval=0.1)

        # Get memory usage
        memory = psutil.virtual_memory()

        # Get disk usage
        disk_path = 'C:\\' if sys.platform == 'win32' else '/'
        disk = psutil.disk_usage(disk_path)

        # Get network connections
        try:
            network_connections = len(psutil.net_connections(kind='inet'))
        except (psutil.AccessDenied, PermissionError):
            network_connections = 0

        # Calculate uptime
        uptime_seconds = time.time() - _request_stats["start_time"]

        return {
            "cpu_percent": round(cpu_percent, 1),
            "memory_percent": round(memory.percent, 1),
            "disk_percent": round(disk.percent, 1),
            "network_connections": network_connections,
            "uptime_seconds": int(uptime_seconds)
        }
    except ImportError:
        # psutil not available, return estimates
        return {
            "cpu_percent": 0,
            "memory_percent": 0,
            "disk_percent": 0,
            "network_connections": 0,
            "uptime_seconds": int(time.time() - _request_stats["start_time"])
        }
    except Exception as e:
        return {
            "cpu_percent": 0,
            "memory_percent": 0,
            "disk_percent": 0,
            "network_connections": 0,
            "uptime_seconds": int(time.time() - _request_stats["start_time"]),
            "error": str(e)
        }


def get_performance_stats() -> Dict[str, Any]:
    """Get performance statistics"""
    total = _request_stats["total_requests"]
    successful = _request_stats["successful_requests"]
    failed = _request_stats["failed_requests"]
    total_time = _request_stats["total_response_time_ms"]

    uptime_seconds = time.time() - _request_stats["start_time"]
    requests_per_minute = (total / uptime_seconds * 60) if uptime_seconds > 0 else 0
    average_response_time = (total_time / total) if total > 0 else 0
    error_rate = (failed / total * 100) if total > 0 else 0

    return {
        "total_requests": total,
        "successful_requests": successful,
        "failed_requests": failed,
        "average_response_time": round(average_response_time, 2),
        "error_rate": round(error_rate, 2),
        "requests_per_minute": round(requests_per_minute, 2)
    }

def get_system_info() -> Dict[str, Any]:
    """Get basic system information that's always available"""
    try:
        return {
            "python_version": sys.version,
            "platform": sys.platform,
            "working_directory": os.getcwd(),
            "process_id": os.getpid(),
            "timestamp": datetime.now(timezone.utc).isoformat(),
        }
    except Exception as e:
        return {"error": f"Failed to get system info: {e}"}


def check_service_imports() -> Dict[str, bool]:
    """Check if service-specific modules can be imported"""
    service_modules = {
        "fastapi": False,
        "uvicorn": False,
        "crawl4ai": False,
        "requests": False,
        "dotenv": False,
    }
    
    for module_name in service_modules.keys():
        try:
            __import__(module_name)
            service_modules[module_name] = True
        except ImportError:
            pass
    
    return service_modules

def check_configuration() -> Dict[str, Any]:
    """Check configuration status"""
    config_status = {
        "config_available": False,
        "config_errors": [],
        "config_warnings": [],
        "minimal_mode": False,
        "environment": "unknown"
    }

    try:
        from config import config
        config_status["config_available"] = True

        # Test basic config access
        try:
            config_status["environment"] = config.get("ENVIRONMENT", "unknown")
        except Exception as e:
            config_status["config_errors"].append(f"Environment access failed: {e}")

        # Check if running in minimal mode or with fallback config
        try:
            if hasattr(config, 'is_minimal_mode'):
                config_status["minimal_mode"] = config.is_minimal_mode()
            if hasattr(config, 'is_using_fallback_config'):
                config_status["using_fallback_config"] = config.is_using_fallback_config()
        except Exception as e:
            config_status["config_warnings"].append(f"Minimal mode check failed: {e}")

        # Check for errors and warnings
        try:
            if hasattr(config, 'get_errors'):
                config_status["config_errors"].extend(config.get_errors())
            if hasattr(config, 'get_warnings'):
                config_status["config_warnings"].extend(config.get_warnings())
        except Exception as e:
            config_status["config_warnings"].append(f"Error/warning retrieval failed: {e}")

    except ImportError as e:
        config_status["config_errors"].append(f"Config import failed: {e}")
    except Exception as e:
        config_status["config_errors"].append(f"Config check failed: {e}")

    return config_status

def check_service_availability() -> Dict[str, Any]:
    """Check availability of external services"""
    service_status = {
        "services_checked": False,
        "available_services": {},
        "service_details": {},
        "check_error": None
    }
    
    try:
        from config import config
        
        # Try to get service status
        try:
            services = config.get_service_status()
            service_status["available_services"] = services
            service_status["services_checked"] = True
            
            # Try to get detailed service information
            if hasattr(config, 'service_availability') and hasattr(config.service_availability, 'get_service_details'):
                service_status["service_details"] = config.service_availability.get_service_details()
                
        except Exception as e:
            service_status["check_error"] = f"Service status check failed: {e}"
            # Provide default service list
            service_status["available_services"] = {
                "llm": False,
                "qdrant": False,
                "redis": False,
                "flaresolverr": False
            }
            
    except ImportError:
        service_status["check_error"] = "Config module not available"
        service_status["available_services"] = {}
    except Exception as e:
        service_status["check_error"] = f"Service availability check failed: {e}"
        service_status["available_services"] = {}
    
    return service_status

def calculate_overall_status(service_imports: Dict[str, bool],
                           config_status: Dict[str, Any], service_status: Dict[str, Any]) -> str:
    """Calculate overall service health status"""

    # Check critical requirements
    critical_services = ["fastapi", "uvicorn"]

    service_imports_ok = all(service_imports.get(module, False) for module in critical_services)
    config_ok = config_status.get("config_available", False) and len(config_status.get("config_errors", [])) == 0

    if not service_imports_ok:
        return health_status.Unhealthy  # Can't start web service
    elif not config_ok:
        return health_status.Degraded  # Can run in minimal mode
    elif config_status.get("minimal_mode", False) or config_status.get("using_fallback_config", False):
        return health_status.Degraded  # Running in minimal or fallback mode
    else:
        # Check external service availability
        available_services = service_status.get("available_services", {})
        any_external_available = any(available_services.values())

        if any_external_available:
            return health_status.Healthy  # At least some external services work
        else:
            return health_status.Degraded  # No external services, but core functionality works

def is_service_initialized() -> bool:
    """
    Check if the main service has completed initialization.

    When uvicorn runs 'main:app', it imports main.py as the 'main' module.
    Simple import from main works correctly.
    """
    try:
        import main
        return main.is_initialization_complete()
    except (ImportError, AttributeError):
        return False


@router.get("/health")
@router.get("/api/v1/health")
async def deep_health_check():
    """
    health check that provides detailed status information.

    IMPORTANT: Always returns HTTP 200 if FastAPI is running - this tells .NET the service
    is reachable. The "status" and "ready" fields indicate actual initialization state.
    This prevents the 503-based initialization gate that caused .NET to give up on the service
    during its 2-3 minute startup.
    """
    try:
        # Check initialization state - but DON'T return 503
        # Return 200 with status field indicating state
        initialization_complete = is_service_initialized()

        if not initialization_complete:
            return JSONResponse(
                content={
                    "status": "ok",
                    "overall_status": "initializing",
                    "ready": False,
                    "service": "Python Scraper Service",
                    "version": "2.0.0",
                    "timestamp": datetime.now(timezone.utc).isoformat(),
                    "message": "Service is still initializing",
                    "available_features": [],
                    "disabled_features": ["all - service starting up"]
                },
                status_code=status.HTTP_200_OK
            )

        # Collect all health information
        system_info = get_system_info()
        service_imports = check_service_imports()
        config_status = check_configuration()
        service_status = check_service_availability()

        # Calculate overall status
        overall_status = calculate_overall_status(service_imports, config_status, service_status)
        
        # Determine HTTP status code
        if overall_status == health_status.Unhealthy:
            http_status = status.HTTP_503_SERVICE_UNAVAILABLE
        else:
            http_status = status.HTTP_200_OK
        
        # Get system resources and performance stats
        system_resources = get_system_resources()
        performance_stats = get_performance_stats()

        # Build response with all the fields the frontend expects
        health_response = {
            "status": "ok" if overall_status in [health_status.Healthy, health_status.Degraded] else "error",
            "overall_status": overall_status,
            "ready": True,  # Explicit ready flag for .NET to check - initialization is complete
            "service": "Python Scraper Service",
            "version": "2.0.0",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "system_info": system_info,
            "system_resources": system_resources,
            "performance_stats": performance_stats,
            "diagnostics": {
                "service_imports": service_imports,
                "configuration": config_status,
                "external_services": service_status
            }
        }
        
        # Add status-specific information
        if overall_status == health_status.Healthy:
            health_response["message"] = "All systems operational"
            health_response["available_features"] = [
                "web_scraping", "content_extraction", "health_monitoring"
            ]
        elif overall_status == health_status.Degraded:
            health_response["message"] = "Service running with limited functionality"
            health_response["available_features"] = ["basic_health_check"]
            health_response["disabled_features"] = ["external_service_integration", "ai_features"]
        else:  # unhealthy
            health_response["message"] = "Service cannot start due to critical errors"
            health_response["available_features"] = []
            health_response["disabled_features"] = ["all"]
        
        # Add component status for compatibility with frontend expectations
        components = {
            "database": {
                "status": "managed_by_aspnet",
                "details": "Database is managed by ASP.NET backend",
                "response_time": 0
            },
            "crawl4ai": {
                "status": health_status.Healthy if service_imports.get("crawl4ai", False) else health_status.Unknown,
                "details": "Core scraping engine" + (" available" if service_imports.get("crawl4ai", False) else " not available"),
                "response_time": 0
            },
            "scrapers": {
                "status": health_status.Healthy if overall_status != health_status.Unhealthy else health_status.Unknown,
                "active_runs": 0,
                "details": "Scraping capability " + ("available" if overall_status != health_status.Unhealthy else "unavailable")
            },
            "api_server": {
                "status": health_status.Healthy,
                "requests_per_minute": performance_stats.get("requests_per_minute", 0),
                "average_response_time": performance_stats.get("average_response_time", 0),
                "details": "Python API server operational"
            }
        }
        
        # Add external service components
        external_services = service_status.get("available_services", {})
        for service_name, available in external_services.items():
            components[service_name] = {
                "status": health_status.Healthy if available else health_status.Unknown,
                "details": f"{service_name.title()} service " + ("available" if available else "not available")
            }

        # Vision subsystem status
        try:
            from api.vision_endpoints import get_vision_client
            vc = get_vision_client()
            components["vision"] = {
                "status": health_status.Healthy if vc is not None else health_status.Unknown,
                "details": "Vision analysis available" if vc is not None else "Vision not initialized"
            }
        except Exception:
            components["vision"] = {"status": health_status.Unknown, "details": "Vision service not available"}

        # Semantic intelligence status
        try:
            from main import get_component
            sem = get_component('semantic_intelligence')
            components["semantic"] = {
                "status": health_status.Healthy if sem is not None else health_status.Unknown,
                "details": "Semantic intelligence available" if sem is not None else "Semantic not initialized"
            }
        except Exception:
            components["semantic"] = {"status": health_status.Unknown, "details": "Semantic service not available"}

        health_response["components"] = components
        
        return JSONResponse(content=health_response, status_code=http_status)
        
    except Exception as e:
        # Absolute fallback for when even the health check fails
        error_response = {
            "status": "error",
            "overall_status": "critical",
            "service": "Python Scraper Service",
            "version": "2.0.0",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "message": f"Health check system failure: {e}",
            "error": str(e),
            "available_features": [],
            "disabled_features": ["all"]
        }
        
        return JSONResponse(content=error_response, status_code=status.HTTP_503_SERVICE_UNAVAILABLE)

@router.get("/health/basic")
async def basic_health_check():
    """
    Basic health check that responds if FastAPI is running.
    Always returns 200 - use the 'ready' field to check initialization state.
    """
    initialization_complete = is_service_initialized()

    return JSONResponse(
        content={
            "status": "ok",
            "ready": initialization_complete,
            "service": "Python Scraper Service",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "message": "HCA_BASIC: Service is responsive" if initialization_complete else "HCA_BASIC: Service is still initializing"
        },
        status_code=status.HTTP_200_OK  # Always 200 if FastAPI is running
    )

@router.get("/health/detailed")
async def detailed_health_check():
    """
    Detailed health check with diagnostic information
    """
    return await deep_health_check()

@router.get("/health/config")
async def config_health_check():
    """
    Configuration-specific health check
    """
    config_status = check_configuration()
    
    return {
        "status": "ok" if config_status["config_available"] and not config_status["config_errors"] else health_status.Degraded,
        "configuration": config_status,
        "timestamp": datetime.now(timezone.utc).isoformat()
    }

@router.get("/health/services")
async def services_health_check():
    """
    External services health check
    """
    service_status = check_service_availability()

    available_count = sum(1 for available in service_status.get("available_services", {}).values() if available)
    total_count = len(service_status.get("available_services", {}))

    return {
        "status": "ok",
        "services": service_status,
        "summary": {
            "available": available_count,
            "total": total_count,
            "percentage": (available_count / total_count * 100) if total_count > 0 else 0
        },
        "timestamp": datetime.now(timezone.utc).isoformat()
    }


def _get_main_module() -> Optional[types.ModuleType]:
    """Get the main module for shutdown status checks."""
    try:
        import main
        return main
    except ImportError:
        return None


@router.get("/health/resilience")
async def resilience_health_check():
    """
    Get resilience metrics including circuit breaker states, retry statistics, and shutdown status.
    Provides visibility into inter-service communication health.
    """
    try:
        # CRITICAL: Use helper to get the RUNNING main module instance
        main_module = _get_main_module()
        if main_module is None:
            raise ImportError("Could not import main module")

        get_shutdown_status = main_module.get_shutdown_status
        is_shutting_down = main_module.is_shutting_down

        resilience_status = {
            "shutdown": {
                "is_shutting_down": is_shutting_down(),
                "status": get_shutdown_status()
            },
            "services": {}
        }

        # Get vector service resilience metrics
        try:
            from services.vector_service import get_vector_service
            vector_service = get_vector_service()
            if hasattr(vector_service, 'get_resilience_metrics'):
                resilience_status["services"]["vector_service"] = vector_service.get_resilience_metrics()
        except Exception as e:
            resilience_status["services"]["vector_service"] = {"error": str(e)}

        # Get ASP.NET client resilience metrics
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client
            aspnet_client = get_aspnet_http_client()
            if hasattr(aspnet_client, 'get_metrics'):
                resilience_status["services"]["aspnet_client"] = aspnet_client.get_metrics()
            if hasattr(aspnet_client, 'circuit_breaker') and hasattr(aspnet_client.circuit_breaker, 'get_status'):
                resilience_status["services"]["aspnet_circuit_breaker"] = aspnet_client.circuit_breaker.get_status()
        except Exception as e:
            resilience_status["services"]["aspnet_client"] = {"error": str(e)}

        # Calculate overall resilience status
        circuit_breakers_open = False
        for service_name, metrics in resilience_status["services"].items():
            if isinstance(metrics, dict):
                cb_state = None
                if "circuit_breaker" in metrics and isinstance(metrics["circuit_breaker"], dict):
                    cb_state = metrics["circuit_breaker"].get("state")
                elif "state" in metrics:
                    cb_state = metrics.get("state")
                if cb_state == "open":
                    circuit_breakers_open = True

        if is_shutting_down():
            overall_status = "shutting_down"
        elif circuit_breakers_open:
            overall_status = health_status.Degraded
        else:
            overall_status = health_status.Healthy

        return {
            "status": overall_status,
            "resilience": resilience_status,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        return {
            "status": "error",
            "error": str(e),
            "timestamp": datetime.now(timezone.utc).isoformat()
        }