"""Capture-retry queue + transport semaphore admin endpoints."""

from datetime import datetime, timezone
from typing import Dict, Any
from fastapi import HTTPException

from ._shared import router, logger


@router.get("/capture-retry-queue/status")
async def get_capture_retry_queue_status():
    """
    Get status of the capture retry queue.

    Returns queue size, metrics, and configuration for the capture retry service
    that handles failed extraction capture submissions.
    """
    try:
        from services.capture_retry_service import get_capture_retry_service
        retry_service = get_capture_retry_service()
        return retry_service.get_queue_status()
    except ImportError:
        return {
            "error": "Capture retry service not available",
            "queue_size": 0,
            "processor_running": False
        }
    except Exception as e:
        logger.error(f"Failed to get capture retry queue status: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/transport/reset-slot/{server_id}")
async def force_release_transport_slot(server_id: int) -> Dict[str, Any]:
    """Forcibly release every distributed-semaphore slot held on ``server_id``.

    Admin-only recovery path for the "stuck holder" case: a previous task
    acquired the slot, then hung (long-running HTTP call, task cancellation
    between acquire and finally, etc.). Normal TTL takes up to 1200s
    (20 min) to expire, during which time all LLM traffic on that server
    stalls. Operators can call this endpoint to unjam the server.
    """
    try:
        from transport.transport_lifecycle import get_active_router
        router_instance = get_active_router()
        if router_instance is None:
            return {
                "server_id": server_id,
                "released": 0,
                "message": "Transport router not initialized — nothing to release",
            }
        sem = getattr(router_instance, "_distributed_sem", None)
        if sem is None:
            return {
                "server_id": server_id,
                "released": 0,
                "message": "Distributed semaphore not configured (Redis unavailable?)",
            }
        released = await sem.force_release(server_id)
        return {
            "server_id": server_id,
            "released": released,
            "message": (
                f"Forcibly released {released} slot(s) on server_id={server_id}"
                if released
                else f"No held slots found for server_id={server_id}"
            ),
        }
    except Exception as exc:
        logger.error(f"Failed to force-release transport slot on server_id={server_id}: {exc}")
        raise HTTPException(status_code=500, detail=str(exc))


@router.post("/capture-retry-queue/purge/{run_id}")
async def purge_capture_retry_queue_for_run(run_id: int):
    """
    Purge all queued captures for a specific scraper run.

    Useful when a run is cancelled to avoid processing stale captures.

    Args:
    run_id: The scraper run ID to purge from the queue
    """
    try:
        from services.capture_retry_service import get_capture_retry_service
        retry_service = get_capture_retry_service()
        purged_count = await retry_service.purge_for_run(run_id)
        return {
            "success": True,
            "run_id": run_id,
            "purged_count": purged_count,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except ImportError:
        return {
            "success": False,
            "error": "Capture retry service not available",
            "run_id": run_id,
            "purged_count": 0
        }
    except Exception as e:
        logger.error(f"Failed to purge capture retry queue for run {run_id}: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")
