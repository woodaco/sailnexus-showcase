"""URL-feedback / cache-invalidation endpoints."""

from fastapi import APIRouter, HTTPException

import structlog

logger = structlog.get_logger(__name__)
router = APIRouter()


@router.post("/url-feedback")
async def receive_url_feedback(request: dict):
    """
    Receive URL classification feedback from the .NET extraction review flow.

    Called when a human approves or rejects an extraction review, so the
    Python-side pattern cache invalidates stale entries and picks up the
    updated score/category on its next refresh cycle.

    The authoritative learning math (EMA, Wilson, promote, blacklist) runs
    on the .NET master. This endpoint only invalidates the local cache so
    the Python worker's next lookup for this template reflects the update
    without waiting for the full bulk-refresh TTL.
    """
    try:
        from services.url_pattern_service import get_url_pattern_service

        service = get_url_pattern_service()

        url = request.get("url", "")
        outcome = request.get("outcome", "")
        domain = request.get("domain", "")

        if url:
            service.invalidate_cache()
            logger.info(
                "URL pattern cache invalidated due to %s feedback on %s (%s)",
                outcome, url, domain,
            )

        return {
            "success": True,
            "url": url,
            "outcome": outcome,
        }
    except Exception as e:
        logger.error(f"Error processing URL feedback: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


# POST /invalidate-rules-cache/{domain} was removed in Round 2.
# Adaptive-learning rule cache invalidation now flows through the
# scraper:learning_rules Redis stream (consumed by
# streams/learning_rules_consumer.py → AdaptiveRulesCache.invalidate_rule).
# The legacy LearnedRulesService for the extraction-reviews schema retains
# its own invalidate_cache(domain) method for callers that still need it.
