"""
Vision-based image analysis endpoints using local LLM vision models.
Analyzes boat listing images for quality, classification, and auto-ordering.
"""
import asyncio
import logging
from typing import Dict, Any, List, Optional
from datetime import datetime, timezone

from fastapi import APIRouter
from pydantic import BaseModel, Field

from config import get_config, config  # re-exported for tests that patch ``api.vision_endpoints.get_config`` / ``config`` # noqa: F401
from integrations.load_balancer import get_load_balancer, OperationType
from api.api_utils import _is_initialization_complete
from transport.transport_lifecycle import get_active_router  # re-exported for tests # noqa: F401

# VisionClient + singleton accessors live in api/vision_client.py. Re-export
# the names below so callers using ``from api.vision_endpoints import
# get_vision_client`` (and the test suite which patches
# ``api.vision_endpoints.get_config``) keep working unchanged.
from api.vision_client import (
    VisionClient,
    get_vision_client,
    reset_vision_client,
    set_vision_request_logger,
)

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/vision", tags=["Vision"])


# Request/Response models
class ImageAnalysisRequest(BaseModel):
    """Request for single image analysis"""
    image_url: str = Field(..., min_length=1, max_length=2048, description="URL of the image to analyze")
    content_hash: Optional[str] = Field(None, min_length=1, max_length=128, description="Content hash if image is stored locally")
    listing_id: Optional[int] = Field(None, ge=1, description="Associated listing ID")


class BatchImageAnalysisRequest(BaseModel):
    """Request for batch image analysis"""
    listing_id: int = Field(ge=1)
    images: List[Dict[str, Any]] = Field(..., max_length=100, description="List of images with url and optional content_hash (cap 100)")


class ImageAnalysisResult(BaseModel):
    """Result of image analysis"""
    image_type: str = Field(..., description="Classification: Exterior, Interior, Cockpit, Cabin, Galley, Head, Engine, Sails, Details")
    quality_score: int = Field(..., ge=0, le=100, description="Image quality score 0-100")
    description: str = Field(..., description="AI-generated description for alt text")
    is_primary_candidate: bool = Field(..., description="Whether this should be the primary/hero image")
    suggested_order: int = Field(..., description="Suggested display order based on type priority")
    confidence: float = Field(..., ge=0, le=1, description="Confidence in the classification")
    focal_point_x: float = Field(default=0.5, ge=0, le=1, description="Horizontal focal point (0=left, 1=right)")
    focal_point_y: float = Field(default=0.5, ge=0, le=1, description="Vertical focal point (0=top, 1=bottom)")
    analysis_details: Dict[str, Any] = Field(default_factory=dict, description="Additional analysis details")


class ImageAnalysisResponse(BaseModel):
    """Response for single image analysis"""
    success: bool
    result: Optional[ImageAnalysisResult] = None
    error: Optional[str] = None
    processing_time_ms: int = 0


class BatchAnalysisResponse(BaseModel):
    """Response for batch image analysis"""
    success: bool
    listing_id: int
    total_images: int
    analyzed_count: int
    failed_count: int
    results: List[Dict[str, Any]]
    suggested_primary_index: Optional[int] = None
    processing_time_ms: int = 0
    error: Optional[str] = None


# Image type priority for auto-ordering (lower = higher priority)
IMAGE_TYPE_PRIORITY = {
    "Exterior": 1,
    "Cockpit": 2,
    "Salon": 3,
    "Cabin": 4,
    "Galley": 5,
    "Head": 6,
    "Engine": 7,
    "Sails": 8,
    "Details": 9,
    "Unknown": 10
}


@router.get("/health")
async def vision_health():
    """
    Check vision service health.

    CONSISTENT PATTERN: Always returns HTTP 200. Use 'ready' field for initialization state.
    Full path: /api/v1/vision/health
    """
    from fastapi import status
    from fastapi.responses import JSONResponse
    from datetime import datetime

    # Check initialization state - but always return 200
    # Use module-level wrapper function for testability
    if not _is_initialization_complete():
        return JSONResponse(
            content={
                "status": "VISION_HEALTH_OK",  # UNIQUE: vision_endpoints.py vision_health
                "ready": False,
                "vision_model_available": False,
                "message": "VISION_HEALTH: Service is still initializing",
                "timestamp": datetime.now(timezone.utc).isoformat()
            },
            status_code=status.HTTP_200_OK
        )

    client = get_vision_client()
    is_healthy = await client.health_check()

    return JSONResponse(
        content={
            "status": "ok",
            "ready": True,
            "vision_model_available": is_healthy,
            "model": client.model,
            "router": "LlmRouter (per-worker dispatch)",
            "timestamp": datetime.now(timezone.utc).isoformat()
        },
        status_code=status.HTTP_200_OK
    )


@router.post("/analyze-image", response_model=ImageAnalysisResponse)
async def analyze_image(request: ImageAnalysisRequest):
    """
    Analyze a single boat listing image.

    Returns classification, quality score, and AI-generated description.
    """
    start_time = datetime.now(timezone.utc)
    client = get_vision_client()

    try:
        # Download image
        image_data = await client.download_image(request.image_url)
        if not image_data:
            return ImageAnalysisResponse(
                success=False,
                error=f"Failed to download image from {request.image_url}",
                processing_time_ms=int((datetime.now(timezone.utc) - start_time).total_seconds() * 1000)
            )

        # Analyze image
        result = await client.analyze_image(image_data, request.image_url)

        processing_time = int((datetime.now(timezone.utc) - start_time).total_seconds() * 1000)

        if not result.get("success"):
            return ImageAnalysisResponse(
                success=False,
                error=result.get("error", "Analysis failed"),
                processing_time_ms=processing_time
            )

        analysis = result.get("analysis", {})
        image_type = analysis.get("image_type", "Unknown")
        focal_point = analysis.get("focal_point", {})

        return ImageAnalysisResponse(
            success=True,
            result=ImageAnalysisResult(
                image_type=image_type,
                quality_score=analysis.get("quality_score", 50),
                description=analysis.get("description", "Boat listing image"),
                is_primary_candidate=analysis.get("is_primary_candidate", False),
                suggested_order=IMAGE_TYPE_PRIORITY.get(image_type, 10),
                confidence=analysis.get("confidence", 0.5),
                focal_point_x=focal_point.get("x", 0.5),
                focal_point_y=focal_point.get("y", 0.5),
                analysis_details=analysis.get("details", {})
            ),
            processing_time_ms=processing_time
        )

    except Exception as e:
        logger.error(f"Image analysis endpoint error: {e}")
        return ImageAnalysisResponse(
            success=False,
            error=str(e),
            processing_time_ms=int((datetime.now(timezone.utc) - start_time).total_seconds() * 1000)
        )


@router.post("/analyze-listing-images", response_model=BatchAnalysisResponse)
async def analyze_listing_images(request: BatchImageAnalysisRequest):
    """
    Analyze all images for a boat listing.

    Returns analysis for each image with suggested ordering and primary image selection.
    """
    start_time = datetime.now(timezone.utc)
    client = get_vision_client()

    # Use load balancer for vision analysis operations
    lb = get_load_balancer()

    async def analyze_single(idx: int, image: Dict[str, Any]):
        """Analyze a single image and return the result dict."""
        # Acquire load balancer slot for vision analysis
        slot = await lb.acquire(
            op_type=OperationType.IMAGE_VISION,
            priority=5,
            estimated_duration_ms=10000,
            timeout=120.0  # 2 minutes - vision analysis can take time
        )
        if slot is None:
            return {
                "index": idx,
                "success": False,
                "error": "Load balancer timeout - vision analysis at capacity"
            }

        async with slot:
            image_url = image.get("url", "")
            if not image_url:
                return {
                    "index": idx,
                    "success": False,
                    "error": "No URL provided"
                }

            try:
                image_data = await client.download_image(image_url)
                if not image_data:
                    return {
                        "index": idx,
                        "url": image_url,
                        "success": False,
                        "error": "Download failed"
                    }

                result = await client.analyze_image(image_data, image_url)

                if result.get("success"):
                    analysis = result.get("analysis", {})
                    image_type = analysis.get("image_type", "Unknown")
                    quality_score = analysis.get("quality_score", 50)
                    is_primary = analysis.get("is_primary_candidate", False)
                    focal_point = analysis.get("focal_point", {})

                    return {
                        "index": idx,
                        "url": image_url,
                        "content_hash": image.get("content_hash"),
                        "success": True,
                        "image_type": image_type,
                        "quality_score": quality_score,
                        "description": analysis.get("description", ""),
                        "is_primary_candidate": is_primary,
                        "suggested_order": IMAGE_TYPE_PRIORITY.get(image_type, 10),
                        "confidence": analysis.get("confidence", 0.5),
                        "focal_point_x": focal_point.get("x", 0.5),
                        "focal_point_y": focal_point.get("y", 0.5),
                        "details": analysis.get("details", {})
                    }
                else:
                    return {
                        "index": idx,
                        "url": image_url,
                        "success": False,
                        "error": result.get("error", "Analysis failed")
                    }

            except Exception as e:
                logger.error(f"Analysis error for image {idx}: {e}")
                return {
                    "index": idx,
                    "url": image_url,
                    "success": False,
                    "error": str(e)
                }

    # Run all analyses concurrently
    tasks = [analyze_single(i, img) for i, img in enumerate(request.images)]
    results = await asyncio.gather(*tasks)

    # Compute totals AFTER asyncio.gather completes (no race conditions)
    analyzed_count = 0
    failed_count = 0
    best_primary_score = -1
    best_primary_index = None

    for r in results:
        if r.get("success"):
            analyzed_count += 1
            # Track best primary candidate
            if r.get("is_primary_candidate") and r.get("quality_score", 0) > best_primary_score:
                best_primary_score = r.get("quality_score", 0)
                best_primary_index = r.get("index")
        else:
            failed_count += 1

    # Sort results by suggested order for successful analyses
    results = sorted(results, key=lambda r: (
        0 if r.get("success") else 1,  # Successful first
        r.get("suggested_order", 10),   # Then by type priority
        -r.get("quality_score", 0)      # Then by quality (higher first)
    ))

    processing_time = int((datetime.now(timezone.utc) - start_time).total_seconds() * 1000)

    return BatchAnalysisResponse(
        success=analyzed_count > 0,
        listing_id=request.listing_id,
        total_images=len(request.images),
        analyzed_count=analyzed_count,
        failed_count=failed_count,
        results=results,
        suggested_primary_index=best_primary_index,
        processing_time_ms=processing_time
    )


@router.get("/models")
async def list_vision_models():
    """List available vision-capable models via the router.

    Aggregates loaded models across every vision-capable worker the
    router knows about, replacing the pre-refactor direct probe to a
    single ``client.base_url``.
    """
    client = get_vision_client()
    try:
        active_router = get_active_router()
        if active_router is None:
            return {"success": False, "error": "router not initialized"}

        snapshot = active_router.snapshot()
        configured_model = (client.model or "").lower().strip()
        configured_base = configured_model.split(":")[0]

        vision_models: List[Dict[str, Any]] = []
        for worker in snapshot.get("workers", []):
            if "VISION" not in (worker.get("capabilities") or []):
                continue
            worker_name = worker.get("name") or f"server-{worker.get('server_id')}"
            # Router snapshot doesn't carry loaded-model names today; we
            # advertise each vision-capable worker and let the admin pick
            # via per-server probing. Extension point: plumb Ollama's
            # /api/tags through the worker into the snapshot.
            vision_models.append({
                "server": worker_name,
                "server_url": worker.get("url"),
                "circuit_state": worker.get("circuit_state"),
            })

        return {
            "success": True,
            "models": vision_models,
            "current_model": client.model,
            "configured_base": configured_base,
        }
    except Exception as e:
        logger.error("Failed to list vision models via router: %s", e)
        return {"success": False, "error": str(e)}


__all__ = [
    "router",
    "VisionClient",
    "get_vision_client",
    "reset_vision_client",
    "set_vision_request_logger",
    "ImageAnalysisRequest",
    "BatchImageAnalysisRequest",
    "ImageAnalysisResult",
    "ImageAnalysisResponse",
    "BatchAnalysisResponse",
    "IMAGE_TYPE_PRIORITY",
]
