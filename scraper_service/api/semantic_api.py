"""Semantic API orchestrator.

This file used to be a 2255-line monolith. Split into:
    api/semantic/_shared.py             - shared globals, models, helpers
    api/semantic/clustering_api.py      - clustering endpoints
    api/semantic/market_api.py          - market intelligence + search + status
    api/semantic/recommendations_api.py - recommendations, learning, data ops
    api/semantic/analysis_lifecycle.py  - analysis_router (cancel/progress)

The public `router` and `analysis_router` keep their original import paths
and prefixes, so external code (main.py) needs no changes.
"""
from fastapi import APIRouter

# Re-export shared symbols for backward compat (main.py imports
# initialize_semantic_components from this module).
from .semantic._shared import (
    logger,
    sanitize_for_json,
    initialize_semantic_components,
    ensure_components_initialized,
    _is_valid_run_id,
    semantic_clustering_engine,
    semantic_coordinator,
    market_intelligence_analyzer,
    learning_system,
    semantic_search_engine,
    aspnet_client,
    SemanticClusteringRequest,
    MarketAnalysisRequest,
    RecommendationRequest,
    AdaptiveLearningRequest,
    SemanticDecisionRequest,
    SemanticSearchRequest,
    SemanticAnalysisResponse,
    BoatClusteringRequest,
    prepare_boat_data_for_clustering,
    SEMANTIC_COMPONENTS_AVAILABLE,
)
from .semantic.clustering_api import router as _clustering_router
from .semantic.cluster_admin_api import router as _cluster_admin_router
from .semantic.market_api import router as _market_router
from .semantic.recommendations_api import router as _recommendations_router
from .semantic.analysis_lifecycle import analysis_router as _analysis_router

router = APIRouter(prefix="/api/v1/semantic", tags=["semantic"])
router.include_router(_clustering_router)
router.include_router(_cluster_admin_router)
router.include_router(_market_router)
router.include_router(_recommendations_router)

analysis_router = APIRouter(prefix="/api/v1/analysis", tags=["analysis-lifecycle"])
analysis_router.include_router(_analysis_router)

__all__ = [
    "router",
    "analysis_router",
    "initialize_semantic_components",
    "ensure_components_initialized",
    "_is_valid_run_id",
    "logger",
    "sanitize_for_json",
    "semantic_clustering_engine",
    "semantic_coordinator",
    "market_intelligence_analyzer",
    "learning_system",
    "semantic_search_engine",
    "aspnet_client",
    "SemanticClusteringRequest",
    "MarketAnalysisRequest",
    "RecommendationRequest",
    "AdaptiveLearningRequest",
    "SemanticDecisionRequest",
    "SemanticSearchRequest",
    "SemanticAnalysisResponse",
    "BoatClusteringRequest",
    "prepare_boat_data_for_clustering",
    "SEMANTIC_COMPONENTS_AVAILABLE",
]
