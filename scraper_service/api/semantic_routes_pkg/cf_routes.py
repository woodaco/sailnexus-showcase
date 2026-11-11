"""Collaborative-filtering endpoints for the semantic router.

These endpoints support the adaptive learning system by allowing manual
or scheduled CF matrix rebuilds, syncing interaction data from .NET,
and recording user interactions and rejections.
"""

from datetime import datetime, timezone
from typing import Dict, Any, Optional
from fastapi import HTTPException, Depends, BackgroundTasks
from pydantic import BaseModel, Field

from semantic.semantic_integration_service import SemanticIntegrationService

from ._shared import router, logger, get_semantic_service


# COLLABORATIVE FILTERING ENDPOINTS
# These endpoints support the adaptive learning system by allowing:
# - Manual or scheduled CF matrix rebuilds
# - Syncing interaction data from .NET database
# - Recording user interactions and rejections

class CFRebuildRequest(BaseModel):
    """Request model for CF matrix rebuild"""
    days_back: int = Field(default=7, ge=1, le=90, description="Days of history to include in rebuild")
    force_sync: bool = Field(default=True, description="Whether to sync from .NET before rebuild")


class CFInteractionRequest(BaseModel):
    """Request model for recording a CF interaction"""
    user_id: str = Field(min_length=1, max_length=128, description="User identifier (ASP.NET user ID)")
    boat_listing_id: int = Field(ge=1, description="Boat listing ID")
    interaction_type: str = Field(min_length=1, max_length=64, description="Type: click, like, view, dislike, negative_feedback, etc.")
    interaction_score: Optional[float] = Field(default=None, ge=-1.0, le=1.0, description="Explicit score (computed if not provided)")
    recommendation_item_id: Optional[int] = Field(default=None, ge=1, description="Related recommendation item ID")
    source: Optional[str] = Field(default=None, min_length=1, max_length=64, description="Source of interaction")


class CFRejectionRequest(BaseModel):
    """Request model for recording a user rejection"""
    user_id: str = Field(min_length=1, max_length=128, description="User identifier (ASP.NET user ID)")
    boat_listing_id: int = Field(ge=1, description="Boat listing ID")
    recommendation_item_id: Optional[int] = Field(default=None, ge=1, description="Related recommendation item ID")
    reason: Optional[str] = Field(default=None, max_length=2_000, description="Rejection reason")
    rejection_category: Optional[str] = Field(default=None, min_length=1, max_length=64, description="Category: price, condition, location, type, other")


@router.post("/collaborative-filtering/rebuild")
async def rebuild_cf_matrices(
    request: CFRebuildRequest,
    background_tasks: BackgroundTasks,
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Trigger a rebuild of the collaborative filtering matrices.

    This endpoint is called by the .NET Hangfire job after batch processing
    or can be triggered manually. It syncs interaction data from .NET and
    rebuilds the user-user and item-item similarity matrices.

    The actual rebuild runs in the background to avoid timeout.
    """
    try:
        logger.info(
            f"CF matrix rebuild requested: days_back={request.days_back}, "
            f"force_sync={request.force_sync}"
        )

        # Get the collaborative filtering engine
        cf_engine = None
        if service.search_recommendation_engine:
            cf_engine = service.search_recommendation_engine.collaborative_filtering_engine

        if not cf_engine:
            return {
                'success': False,
                'error': 'Collaborative filtering engine not available',
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        if cf_engine._is_rebuilding:
            return {
                'success': False,
                'error': 'A rebuild is already in progress',
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        async def do_rebuild():
            try:
                if request.force_sync:
                    sync_success = await cf_engine.sync_from_dotnet(days_back=request.days_back)
                    if not sync_success:
                        logger.warning("CF sync from .NET failed, proceeding with existing data")

                rebuild_success = await cf_engine.rebuild_matrices()
                if rebuild_success:
                    logger.info(
                        f"CF matrix rebuild completed successfully: "
                        f"{cf_engine.stats['total_users']} users, "
                        f"{cf_engine.stats['total_items']} items"
                    )
                else:
                    logger.warning(
                        "CF matrix rebuild did not succeed - "
                        "insufficient data or already rebuilding"
                    )
            except Exception as e:
                logger.error(f"CF matrix rebuild failed: {e}", exc_info=True)

        # Run rebuild in background
        background_tasks.add_task(do_rebuild)

        return {
            'success': True,
            'message': 'Collaborative filtering matrix rebuild started',
            'config': {
                'days_back': request.days_back,
                'force_sync': request.force_sync
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"CF rebuild request failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/collaborative-filtering/sync")
async def sync_cf_from_dotnet(
    days_back: int = 7,
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Sync collaborative filtering data from .NET database.

    Fetches recent interaction history from the .NET backend to populate
    the in-memory CF cache. Called on startup and periodically.
    """
    try:
        logger.info(f"CF sync from .NET requested: days_back={days_back}")

        cf_engine = None
        if service.search_recommendation_engine:
            cf_engine = service.search_recommendation_engine.collaborative_filtering_engine

        if not cf_engine:
            return {
                'success': False,
                'error': 'Collaborative filtering engine not available',
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        success = await cf_engine.sync_from_dotnet(days_back=days_back)

        return {
            'success': success,
            'message': 'CF sync completed' if success else 'CF sync failed',
            'stats': cf_engine.stats,
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"CF sync failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/collaborative-filtering/stats")
async def get_cf_stats(
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Get collaborative filtering engine statistics.

    Returns information about the current state of the CF engine including
    interaction counts, matrix dimensions, and sync status.
    """
    try:
        cf_engine = None
        if service.search_recommendation_engine:
            cf_engine = service.search_recommendation_engine.collaborative_filtering_engine

        if not cf_engine:
            return {
                'success': False,
                'error': 'Collaborative filtering engine not available',
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        stats = {
            **cf_engine.stats,
            'active_users': len(cf_engine.user_interactions),
            'users_with_rejections': len(cf_engine.user_rejected_boats),
            'matrix_available': cf_engine.user_item_matrix is not None,
            'user_similarity_model_available': cf_engine.user_similarity_model is not None,
            'item_similarity_model_available': cf_engine.item_similarity_model is not None,
        }

        if cf_engine.user_item_matrix is not None:
            stats['matrix_shape'] = list(cf_engine.user_item_matrix.shape)
            stats['matrix_nnz'] = int(cf_engine.user_item_matrix.nnz)

        return {
            'success': True,
            'data': stats,
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"CF stats request failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/collaborative-filtering/rebuild-status")
async def get_cf_rebuild_status(
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Get the current status of CF matrix rebuild.

    Returns rebuild timing, whether a rebuild is in progress,
    matrix size, and whether matrices are stale.
    """
    try:
        cf_engine = None
        if service.search_recommendation_engine:
            cf_engine = service.search_recommendation_engine.collaborative_filtering_engine

        if not cf_engine:
            return {
                'success': False,
                'error': 'Collaborative filtering engine not available',
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        last_rebuild = None
        if cf_engine._last_rebuild:
            last_rebuild = cf_engine._last_rebuild.isoformat()

        matrix_shape = None
        matrix_nnz = 0
        if cf_engine.user_item_matrix is not None:
            matrix_shape = list(cf_engine.user_item_matrix.shape)
            matrix_nnz = int(cf_engine.user_item_matrix.nnz)

        return {
            'success': True,
            'data': {
                'lastRebuild': last_rebuild,
                'isRebuilding': cf_engine._is_rebuilding,
                'matricesStale': cf_engine.matrices_are_stale(),
                'matrixSize': matrix_shape,
                'matrixNonZeroEntries': matrix_nnz,
                'totalUsers': cf_engine.stats.get('total_users', 0),
                'totalItems': cf_engine.stats.get('total_items', 0),
                'autoRebuildActive': (
                    cf_engine._rebuild_task is not None
                    and not cf_engine._rebuild_task.done()
                ),
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"CF rebuild status request failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/collaborative-filtering/interaction")
async def record_cf_interaction(
    request: CFInteractionRequest,
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Record a user interaction for collaborative filtering.

    This endpoint receives interaction data from the .NET backend and
    records it in the CF engine for future recommendations.
    """
    try:
        cf_engine = None
        if service.search_recommendation_engine:
            cf_engine = service.search_recommendation_engine.collaborative_filtering_engine

        if not cf_engine:
            return {
                'success': False,
                'error': 'Collaborative filtering engine not available',
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        # Record interaction (don't persist back to .NET since it came from there)
        await cf_engine.record_interaction(
            user_id=request.user_id,
            boat_id=request.boat_listing_id,
            interaction_type=request.interaction_type,
            interaction_score=request.interaction_score,
            recommendation_item_id=request.recommendation_item_id,
            source=request.source,
            persist_to_dotnet=False  # Data came from .NET, don't loop back
        )

        return {
            'success': True,
            'message': 'Interaction recorded',
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"CF interaction recording failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/collaborative-filtering/rejection")
async def record_cf_rejection(
    request: CFRejectionRequest,
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Record a user rejection for collaborative filtering.

    This endpoint receives rejection data and ensures the rejected boat
    is excluded from future recommendations for this user.
    """
    try:
        cf_engine = None
        if service.search_recommendation_engine:
            cf_engine = service.search_recommendation_engine.collaborative_filtering_engine

        if not cf_engine:
            return {
                'success': False,
                'error': 'Collaborative filtering engine not available',
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        # Record rejection
        await cf_engine.record_rejection(
            user_id=request.user_id,
            boat_id=request.boat_listing_id,
            recommendation_item_id=request.recommendation_item_id,
            reason=request.reason,
            rejection_category=request.rejection_category,
            persist_to_dotnet=False  # Data came from .NET, don't loop back
        )

        return {
            'success': True,
            'message': 'Rejection recorded',
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"CF rejection recording failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/collaborative-filtering/user/{user_id}/rejected")
async def get_user_rejected_boats(
    user_id: str,
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Get list of boats rejected by a user.

    Returns the boat IDs that the user has explicitly rejected,
    used to filter recommendations.
    """
    try:
        cf_engine = None
        if service.search_recommendation_engine:
            cf_engine = service.search_recommendation_engine.collaborative_filtering_engine

        if not cf_engine:
            return {
                'success': False,
                'error': 'Collaborative filtering engine not available',
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        rejected_ids = await cf_engine.get_user_rejected_boat_ids(user_id)

        return {
            'success': True,
            'data': {
                'user_id': user_id,
                'rejected_boat_ids': list(rejected_ids),
                'count': len(rejected_ids)
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"Get user rejections failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")
