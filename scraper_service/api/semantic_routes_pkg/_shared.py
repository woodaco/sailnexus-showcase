"""
Semantic Intelligence API Routes - Collaborative Filtering & Vector Embeddings

Provides API endpoints for collaborative filtering (CF matrix rebuild, sync,
interactions, rejections) and vector embedding operations (batch embed,
taste vectors, similarity search, reindex).

General semantic analysis routes (clustering, recommendations, market
intelligence, adaptive learning, search) live in semantic_api.py.
"""

from typing import Optional
from fastapi import APIRouter, HTTPException
import logging

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from constants.config_keys import ConfigKeys
from semantic.semantic_integration_service import SemanticIntegrationService, SemanticIntelligenceConfig

# Global semantic integration service instance
semantic_service: Optional[SemanticIntegrationService] = None

# Create router
router = APIRouter(prefix="/api/v1/semantic", tags=["Semantic Intelligence"])

# Pydantic models for request/response validation

# Dependency to get semantic service
async def get_semantic_service() -> SemanticIntegrationService:
    """Get the semantic integration service instance"""
    if semantic_service is None:
        raise HTTPException(status_code=503, detail="Semantic intelligence service not initialized")
    if not semantic_service.is_initialized:
        raise HTTPException(status_code=503, detail="Semantic intelligence service not ready")
    return semantic_service

# Initialize semantic service
async def initialize_semantic_service(
    aspnet_callback_url: str = "",  # NO DEFAULT - must come from database config
    aspnet_api_key: str = ""
):
    """Initialize the global semantic service"""
    import os
    from config import get_config

    global semantic_service

    # Get config from database if not explicitly provided
    if not aspnet_callback_url:
        _svc_cfg = get_config().service_urls
        aspnet_callback_url = _svc_cfg.backend_url  # NO FALLBACKS

    if not aspnet_api_key:
        aspnet_api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")

    config = SemanticIntelligenceConfig(
        aspnet_callback_url=aspnet_callback_url,
        aspnet_api_key=aspnet_api_key
    )

    semantic_service = SemanticIntegrationService(config)
    success = await semantic_service.initialize()

    if success:
        logger.info("Semantic intelligence service initialized successfully")
    else:
        logger.error("Failed to initialize semantic intelligence service")

    return success
