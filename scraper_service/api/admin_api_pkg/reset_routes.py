"""Admin reset / clear / status endpoints."""

from datetime import datetime, timezone
from fastapi import HTTPException

from ._shared import router, logger, ResetRequest, ResetResponse
from . import _helpers


@router.post("/reset", response_model=ResetResponse)
async def reset_all_data(request: ResetRequest = ResetRequest()):
    """
    Reset all scraper service data stores.

    This clears:
    - Qdrant vector collections (visited_urls, patterns, embeddings)
    - Redis cache and rate limiting data
    - In-memory caches and learned patterns

    Used when ASP.NET database is reset to ensure consistency.
    """
    details = {
        "qdrant_cleared": False,
        "redis_cleared": False,
        "patterns_cleared": False,
        "visited_urls_cleared": False,
        "collections_preserved": [],
        "errors": []
    }

    try:
        # Clear Qdrant collections
        if request.clear_qdrant:
            qdrant_result = await _helpers._clear_qdrant_collections(
                preserve=request.preserve_collections,
                clear_visited_urls=request.clear_visited_urls,
                clear_patterns=request.clear_patterns
            )
            details.update(qdrant_result)

        # Clear Redis
        if request.clear_redis:
            redis_result = await _helpers._clear_redis_cache()
            details["redis_cleared"] = redis_result["success"]
            if not redis_result["success"]:
                details["errors"].append(redis_result.get("error", "Redis clear failed"))

        # Clear in-memory caches
        memory_result = await _helpers._clear_memory_caches()
        details["memory_caches_cleared"] = memory_result["caches_cleared"]

        success = len(details["errors"]) == 0

        return ResetResponse(
            success=success,
            message="Reset completed successfully" if success else "Reset completed with errors",
            details=details,
            timestamp=datetime.now(timezone.utc)
        )

    except Exception as e:
        logger.error(f"Reset failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/clear-visited-urls")
async def clear_visited_urls():
    """Clear only the visited URLs collection (for re-scraping)"""
    try:
        result = await _helpers._clear_qdrant_collection("visited_urls")
        return {
            "success": result["success"],
            "message": "Visited URLs cleared" if result["success"] else result.get("error"),
            "points_deleted": result.get("points_deleted", 0)
        }
    except Exception as e:
        logger.error(f"Failed to clear visited URLs: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/clear-patterns")
async def clear_patterns():
    """Clear learned patterns (extraction patterns, URL patterns)"""
    try:
        results = {}
        for collection in ["url_patterns_embeddings", "extraction_patterns_embeddings"]:
            result = await _helpers._clear_qdrant_collection(collection)
            results[collection] = result

        success = all(r["success"] for r in results.values())
        return {
            "success": success,
            "message": "Patterns cleared" if success else "Some patterns failed to clear",
            "details": results
        }
    except Exception as e:
        logger.error(f"Failed to clear patterns: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/status")
async def get_admin_status():
    """Get current status of all data stores"""
    try:
        status = {
            "qdrant": await _helpers._get_qdrant_status(),
            "redis": await _helpers._get_redis_status(),
            "memory": await _helpers._get_memory_status(),
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
        return status
    except Exception as e:
        logger.error(f"Failed to get status: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")
