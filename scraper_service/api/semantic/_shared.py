"""Shared models, globals, and helpers for semantic API sub-routers.

Module-level globals (semantic_clustering_engine, semantic_coordinator,
market_intelligence_analyzer, learning_system, semantic_search_engine) and
the request/response Pydantic models live here so every sub-router shares
state and types with the orchestrator and any external importer.
"""
import asyncio
import math
import uuid
from typing import Dict, Any, List, Optional, Union
from decimal import Decimal

from pydantic import Field

from models import BaseScraperModel
from integrations._callback_proxy import LazyCallbackProxy
from utils.logging_setup import get_logger

# Import semantic components from centralized module
from semantic import (
    SEMANTIC_COMPONENTS_AVAILABLE,
    SemanticClusteringEngine,
    SemanticCoordinator,
    MarketIntelligenceAnalyzer,
    LearningSystem,
    SemanticSearchRecommendationEngine,
    LearningMode,
)

logger = get_logger(__name__)

def sanitize_for_json(obj: Any, default: Any = None) -> Any:
    """
    Recursively sanitize an object for JSON serialization.
    Replaces inf, -inf, and nan float values with the specified default.
    """
    if obj is None:
        return obj

    if isinstance(obj, float):
        if math.isnan(obj) or math.isinf(obj):
            return default
        return obj

    if isinstance(obj, Decimal):
        try:
            float_val = float(obj)
            if math.isnan(float_val) or math.isinf(float_val):
                return default
            return float_val
        except (ValueError, OverflowError):
            return default

    if isinstance(obj, dict):
        return {k: sanitize_for_json(v, default) for k, v in obj.items()}

    if isinstance(obj, (list, tuple)):
        return [sanitize_for_json(item, default) for item in obj]

    # Handle objects with __dict__ (like dataclasses or Pydantic models)
    if hasattr(obj, '__dict__') and not isinstance(obj, type):
        try:
            return sanitize_for_json(obj.__dict__, default)
        except (TypeError, ValueError, RecursionError) as e:
            logger.debug(f"Failed to sanitize object via __dict__: {e}")

    # Handle objects with model_dump (Pydantic v2)
    if hasattr(obj, 'model_dump'):
        try:
            return sanitize_for_json(obj.model_dump(), default)
        except (TypeError, ValueError, RecursionError) as e:
            logger.debug(f"Failed to sanitize object via model_dump: {e}")

    # Handle objects with dict() method (Pydantic v1)
    if hasattr(obj, 'dict') and callable(getattr(obj, 'dict')):
        try:
            return sanitize_for_json(obj.dict(), default)
        except (TypeError, ValueError, RecursionError) as e:
            logger.debug(f"Failed to sanitize object via dict(): {e}")

    return obj

_running_analyses: dict[str, asyncio.Task] = {}
_analysis_progress: dict[str, dict] = {}

# Global semantic components
semantic_clustering_engine = None
semantic_coordinator = None
market_intelligence_analyzer = None
learning_system = None
semantic_search_engine = None

# Defer component initialization until vector service is ready
def initialize_semantic_components():
    """
    Initialize semantic intelligence components with vector service.

    Components will work with or without Qdrant - VectorService has in-memory fallback.
    The semantic clustering engine uses sklearn (KMeans, DBSCAN) which doesn't need Qdrant.
    """
    global semantic_clustering_engine, semantic_coordinator
    global market_intelligence_analyzer, learning_system, semantic_search_engine

    try:
        if not SEMANTIC_COMPONENTS_AVAILABLE:
            logger.warning("Semantic intelligence components not available - imports failed")
            return False

        # Get the initialized global vector service (has in-memory fallback if Qdrant unavailable)
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()

        if vector_service is None:
            logger.warning("Vector service not available - semantic components will use limited functionality")
        # We can still initialize components - they'll handle None vector service gracefully

        # Initialize clustering engine (uses sklearn - works without Qdrant)
        semantic_clustering_engine = SemanticClusteringEngine(vector_service=vector_service)
        logger.info("Semantic clustering engine initialized (sklearn-based)")

        # Initialize coordinator
        semantic_coordinator = SemanticCoordinator(
            clustering_engine=semantic_clustering_engine,
            vector_service=vector_service
        )
        logger.info("Semantic coordinator initialized")

        # Initialize market intelligence analyzer
        market_intelligence_analyzer = MarketIntelligenceAnalyzer(
            vector_service=vector_service,
            clustering_engine=semantic_clustering_engine
        )
        logger.info("Market intelligence analyzer initialized")

        # Initialize learning system
        learning_system = LearningSystem(
            vector_service=vector_service,
            clustering_engine=semantic_clustering_engine,
            learning_mode=LearningMode.HYBRID
        )
        logger.info("Learning system initialized")

        # Initialize semantic search and recommendation engine
        semantic_search_engine = SemanticSearchRecommendationEngine(
            vector_service=vector_service,
            clustering_engine=semantic_clustering_engine,
            market_intelligence=market_intelligence_analyzer,
            learning_system=learning_system
        )
        logger.info("Semantic search & recommendation engine initialized")

        logger.info("All semantic components initialized successfully")
        return True

    except Exception as e:
        logger.error(f"Failed to initialize semantic components: {e}", exc_info=True)
        return False

# Components will be initialized on first use
_components_initialized = False

async def ensure_components_initialized():
    """Ensure semantic components are initialized before use"""
    global _components_initialized
    if not _components_initialized:
        success = initialize_semantic_components()
        _components_initialized = success
    return _components_initialized

def _is_valid_run_id(run_id) -> bool:
    """Check if run_id is publishable to backend callbacks.

    The backend treats RunId == 0 as a manual-trigger sentinel
    (/api/SemanticIntelligence/analyze-all-listings emits run_id=0). Callbacks
    for those must still be published so clustering output reaches the DB —
    the backend's ScraperCallbackManager.ProcessSemanticAnalysisAsync handles
    the detached case explicitly. Reject only None / unparseable values.
    """
    if run_id is None:
        return False
    try:
        # Accept any int (>= 0). 0 == manual trigger; positive == real run.
        int(run_id)
        return True
    except (ValueError, TypeError):
        # String-based run_ids (e.g. UUIDs) are valid
        return isinstance(run_id, str) and len(run_id) > 0

# Stream-based callback surface (resolved lazily against the
# process-global CallbackPublisher that lifespan startup wires up).
aspnet_client = LazyCallbackProxy()

# Request/Response Models

class SemanticClusteringRequest(BaseScraperModel):
    """Request for semantic content clustering"""
    run_id: Union[int, str]  # Match flexible run_id format
    scraper_id: int
    content_items: List[Dict[str, Any]]
    config: Optional[Dict[str, Any]] = Field(default_factory=dict)
    callback_url: Optional[str] = None

class MarketAnalysisRequest(BaseScraperModel):
    """Request for market intelligence analysis"""
    run_id: Union[int, str]  # Match flexible run_id format
    scraper_id: int
    market_data: List[Dict[str, Any]]
    analysis_scope: str = "comprehensive"
    target_segments: List[str] = Field(default_factory=list)
    callback_url: Optional[str] = None

class RecommendationRequest(BaseScraperModel):
    """Request for semantic recommendations"""
    run_id: Union[int, str]  # Match flexible run_id format
    scraper_id: int
    user_preferences: Dict[str, Any]
    recommendation_type: str = "personalized"
    context: str = "buyer"
    max_recommendations: int = 10
    callback_url: Optional[str] = None

class AdaptiveLearningRequest(BaseScraperModel):
    """Request for adaptive learning processing"""
    run_id: Union[int, str]  # Match flexible run_id format
    scraper_id: int
    session_data: Dict[str, Any]
    outcomes: Dict[str, Any] 
    performance_metrics: Dict[str, float]
    callback_url: Optional[str] = None

class SemanticDecisionRequest(BaseScraperModel):
    """Request for intelligent decision making"""
    run_id: Union[int, str]  # Match flexible run_id format
    scraper_id: int
    context: Dict[str, Any]
    decision_type: str
    callback_url: Optional[str] = None

class SemanticSearchRequest(BaseScraperModel):
    """Request for semantic search"""
    query_text: str
    search_mode: str = "hybrid"
    context: str = "buyer"
    max_results: int = 20
    min_similarity: float = 0.7
    filters: Dict[str, Any] = Field(default_factory=dict)
    preferences: Dict[str, Any] = Field(default_factory=dict)

class SemanticAnalysisResponse(BaseScraperModel):
    """Response for semantic analysis operations"""
    success: bool
    analysis_id: str
    message: str
    processing_time_ms: Optional[float] = None
    results_summary: Optional[Dict[str, Any]] = None

# Helper Functions for Data Preparation

def prepare_boat_data_for_clustering(scraped_boats: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """Convert scraped boat data to content items for semantic clustering"""
    content_items = []
    
    for boat in scraped_boats:
        # Extract actual boat attributes
        content_item = {
            'id': boat.get('id', str(uuid.uuid4())),
            'title': boat.get('title', ''),
            'make': boat.get('make', ''),
            'model': boat.get('model', ''),
            'year': boat.get('year', 0),
            'price': boat.get('price', 0),
            'asking_price': boat.get('asking_price', boat.get('price', 0)),
            'location': boat.get('location', ''),
            'boat_type': boat.get('boat_type', boat.get('type', 'sailboat')),
            'length': boat.get('length', boat.get('length_overall', 0)),
            'loa': boat.get('length_overall', boat.get('length', 0)),
            'beam': boat.get('beam', 0),
            'draft': boat.get('draft', 0),
            'displacement': boat.get('displacement', 0),
            'engine_type': boat.get('engine_type', boat.get('engine', '')),
            'fuel_type': boat.get('fuel_type', ''),
            'hull_material': boat.get('hull_material', ''),
            'condition': boat.get('condition', ''),
            'description': boat.get('description', ''),
            'url': boat.get('url', boat.get('source_url', '')),
            'images': boat.get('images', []),
            'listing_date': boat.get('listing_date', ''),
            'seller_type': boat.get('seller_type', ''),
            'category': 'sailboat' if 'sail' in str(boat.get('boat_type', '')).lower() else 'powerboat',
            'raw_data': boat  # Keep original for reference
        }
        
        # Clean numeric values
        for field in ['year', 'price', 'asking_price', 'length', 'loa', 'beam', 'draft', 'displacement']:
            value = content_item.get(field)
            if value:
                try:
                    if isinstance(value, str):
                        # Remove currency symbols, commas
                        clean_val = ''.join(c for c in value if c.isdigit() or c == '.')
                        content_item[field] = float(clean_val) if clean_val else 0
                    else:
                        content_item[field] = float(value)
                except (ValueError, TypeError):
                    content_item[field] = 0
        
        # Only add if we have meaningful data
        if content_item['make'] or content_item['model'] or content_item['title']:
            content_items.append(content_item)
    
    return content_items

# Semantic Clustering Endpoints

class BoatClusteringRequest(BaseScraperModel):
    """Request for clustering actual boat listings"""
    scraped_boats: List[Dict[str, Any]]
    run_id: Union[int, str]
    scraper_id: int
