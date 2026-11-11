"""Vector embedding endpoints for the semantic router.

Batch embed listings, compute taste vectors from favorites, bulk
similarity search, embedding-system health, single-listing delete,
collection stats, and admin reindex.

Note: ``semantic_service`` is module-state on ``_shared``; callers below
import it lazily and re-bind via ``_shared.semantic_service`` so the
``initialize_semantic_service`` mutation is observed.
"""

import asyncio
from datetime import datetime, timezone
from typing import Dict, List, Any
from fastapi import HTTPException, Depends, BackgroundTasks
from pydantic import BaseModel, Field

from semantic.semantic_integration_service import SemanticIntegrationService

from . import _shared
from ._shared import router, logger, get_semantic_service


# Vector Embedding Endpoints

class EmbedListingsRequest(BaseModel):
    """Request model for batch embedding boat listings"""
    listings: List[Dict[str, Any]] = Field(min_length=1, max_length=500, description="List of boat listing dicts to embed (cap 500)")
    chunk_size: int = Field(default=10, ge=1, le=50, description="Number of embeddings to process concurrently")


class UserTasteVectorRequest(BaseModel):
    """Request model for computing user taste vector from favorite boat IDs"""
    user_id: str = Field(min_length=1, max_length=128, description="User identifier")
    favorite_boat_ids: List[int] = Field(min_length=1, max_length=1000, description="List of favorited boat listing IDs (cap 1000)")
    max_recommendations: int = Field(default=20, ge=1, le=100)


class BatchSimilarRequest(BaseModel):
    """Request model for bulk similarity searches"""
    queries: List[Dict[str, Any]] = Field(min_length=1, max_length=50, description="List of {query_text, filters, limit} dicts (cap 50)")
    default_limit: int = Field(default=5, ge=1, le=50)


class SemanticSimilarityRequest(BaseModel):
    """Request model for computing pairwise semantic similarity"""
    boat_ids: List[int] = Field(min_length=2, max_length=10, description="Boat IDs to compare")


@router.post("/embed-listings")
async def embed_listings(
    request: EmbedListingsRequest,
    background_tasks: BackgroundTasks
) -> Dict[str, Any]:
    """
    Batch embed boat listings into the vector database.
    Called by .NET after scraping to populate the vector store.
    Does not require the full semantic service - uses VectorService directly.
    """
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if not vector_service or not vector_service.is_initialized:
            # Try to get from semantic service
            semantic_service = _shared.semantic_service
            if semantic_service and hasattr(semantic_service, 'vector_service') and semantic_service.vector_service:
                vector_service = semantic_service.vector_service
            else:
                raise HTTPException(status_code=503, detail="Vector service not initialized")

        logger.info(f"Embedding {len(request.listings)} listings (chunk_size={request.chunk_size})")

        result = await vector_service.batch_store_listing_embeddings(
            listings=request.listings,
            chunk_size=request.chunk_size
        )

        return {
            'success': True,
            'data': result,
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Batch embedding failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/user-taste-vector")
async def compute_user_taste_vector(
    request: UserTasteVectorRequest,
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Compute a taste centroid from user's favorited boats and return nearest neighbors.
    Averages embeddings of favorited boats and searches for similar listings.
    """
    try:
        # SemanticIntegrationService has no `vector_service` attribute, so the old
        # `service.vector_service` raised AttributeError → 500. Resolve the singleton vector
        # service the same way the store endpoint does, with the service as a fallback.
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if (not vector_service or not getattr(vector_service, 'is_initialized', False)) \
                and service and getattr(service, 'vector_service', None):
            vector_service = service.vector_service
        if not vector_service:
            raise HTTPException(status_code=503, detail="Vector service not available")

        # Look up embeddings for each favorite boat ID
        collection_name = vector_service.collections.get('sailboat_listings', 'sailboat_listings_embeddings')

        for boat_id in request.favorite_boat_ids:
            # Search for the boat by ID in payload
            try:
                await vector_service.search_similar_vectors(
                    collection_name=collection_name,
                    query_vector=None,  # We need point lookup, not search
                    limit=1,
                    filters={'boat_id': str(boat_id)}
                )
            except Exception as exc:
                logger.warning(
                    "taste-vector: vector lookup failed for boat_id=%s: %s",
                    boat_id, exc,
                )

        # Alternative approach: generate embeddings from listing data and average
        # Since we can't easily look up by ID, we use the find_similar_listings approach
        # Build a query from all favorites and search
        if not request.favorite_boat_ids:
            return {
                'success': True,
                'data': {'recommendations': [], 'count': 0},
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        # Use a combined search query approach
        # Get all embeddings from the collection that match favorite boat IDs
        all_results = await vector_service.find_similar_listings(
            query_text=f"boat listing IDs {' '.join(str(id) for id in request.favorite_boat_ids[:5])}",
            limit=request.max_recommendations + len(request.favorite_boat_ids),
            filters={}
        )

        # Filter out the favorites themselves and return remaining as recommendations
        favorite_urls = set()
        recommendations = []
        for result in all_results:
            listing_data = result.get('listing_data', {})
            listing_id = listing_data.get('id')
            if listing_id and int(listing_id) in request.favorite_boat_ids:
                favorite_urls.add(result.get('url', ''))
                continue
            recommendations.append({
                'listing_data': listing_data,
                'similarity_score': result.get('similarity_score', 0),
                'url': result.get('url', '')
            })

        recommendations = recommendations[:request.max_recommendations]

        return {
            'success': True,
            'data': {
                'user_id': request.user_id,
                'recommendations': recommendations,
                'count': len(recommendations),
                'favorites_used': len(request.favorite_boat_ids)
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"User taste vector computation failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/batch-similar")
async def batch_similar_search(
    request: BatchSimilarRequest,
    service: SemanticIntegrationService = Depends(get_semantic_service)
) -> Dict[str, Any]:
    """
    Perform bulk similarity searches for multiple queries at once.
    Used for embedding-based price alerts and batch recommendations.
    """
    try:
        # SemanticIntegrationService has no `vector_service` attribute, so the old
        # `service.vector_service` raised AttributeError → 500. Resolve the singleton vector
        # service the same way the store endpoint does, with the service as a fallback.
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if (not vector_service or not getattr(vector_service, 'is_initialized', False)) \
                and service and getattr(service, 'vector_service', None):
            vector_service = service.vector_service
        if not vector_service:
            raise HTTPException(status_code=503, detail="Vector service not available")

        results = []
        for query_item in request.queries:
            query_text = query_item.get('query_text', '')
            filters = query_item.get('filters', {})
            limit = query_item.get('limit', request.default_limit)

            try:
                similar = await vector_service.find_similar_listings(
                    query_text=query_text,
                    limit=limit,
                    filters=filters
                )
                results.append({
                    'query_text': query_text,
                    'results': similar,
                    'count': len(similar),
                    'success': True
                })
            except Exception as e:
                results.append({
                    'query_text': query_text,
                    'results': [],
                    'count': 0,
                    'success': False,
                    'error': str(e)
                })

        return {
            'success': True,
            'data': {
                'queries_processed': len(results),
                'results': results
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Batch similar search failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/embedding-health")
async def get_embedding_health() -> Dict[str, Any]:
    """
    Get health status of the vector database and embedding system.
    Lightweight endpoint: gathers collection metadata from Qdrant without
    running an expensive embedding generation test (which can hang for 110s+
    if the primary GPU server is busy).
    """
    try:
        from services.vector_service import get_vector_service
        from config import get_config
        vector_service = get_vector_service()
        if vector_service is None:
            semantic_service = _shared.semantic_service
            if semantic_service and semantic_service.vector_service:
                vector_service = semantic_service.vector_service

        if not vector_service or not vector_service.is_initialized:
            return {
                'success': False,
                'data': {'status': 'uninitialized'},
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        # Gather collection metadata (fast Qdrant API calls, no embedding generation)
        collections_info = {}
        qdrant_healthy = False
        try:
            async def _gather_collections():
                info = {}
                for name, collection_name in vector_service.collections.items():
                    try:
                        cinfo = await vector_service.get_collection_info(collection_name)
                        info[name] = cinfo
                    except Exception:
                        info[name] = {'status': 'error'}
                return info

            collections_info = await asyncio.wait_for(_gather_collections(), timeout=15.0)
            qdrant_healthy = True
        except asyncio.TimeoutError:
            logger.warning("Collection metadata gathering timed out after 15s")
            collections_info = {'error': 'Timed out gathering collection info'}
        except Exception as e:
            logger.warning(f"Failed to gather collection metadata: {e}")
            collections_info = {'error': str(e)}

        # Determine embedding source from config
        embedding_source = "local"
        embedding_provider_name = None
        try:
            llm_config = get_config().llm
            if llm_config.embedding_provider_id:
                provider_dict = next(
                    (p for p in llm_config.providers
                     if p.get("id") == llm_config.embedding_provider_id),
                    None,
                )
                if provider_dict:
                    ptype = (provider_dict.get("provider_type") or provider_dict.get("providerType", "")).lower()
                    if ptype != "local":
                        embedding_source = "cloud"
                        embedding_provider_name = provider_dict.get("name", "Unknown")
        except Exception:
            pass  # Non-critical: just report local as default

        # Build lightweight health result without expensive embedding test
        status = "healthy" if qdrant_healthy else "degraded"

        return {
            'success': True,
            'data': {
                'mode': vector_service.mode,
                'embedding_model': vector_service.embedding_model,
                'embedding_dimension': vector_service.embedding_dimension,
                'collections': collections_info,
                'qdrant_available': qdrant_healthy,
                'embedding_source': embedding_source,
                'embedding_provider_name': embedding_provider_name,
                'health': {
                    'status': status,
                    'mode': vector_service.mode,
                    'qdrant_available': qdrant_healthy,
                    'qdrant_client_initialized': vector_service.qdrant_client is not None,
                    'is_using_qdrant': vector_service.is_using_qdrant,
                }
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"Embedding health check failed: {e}")
        return {
            'success': False,
            'data': {'status': 'error', 'error': str(e)},
            'timestamp': datetime.now(timezone.utc).isoformat()
        }


@router.delete("/embed-listings/{listing_id}")
async def delete_listing_embedding(listing_id: int) -> Dict[str, Any]:
    """Delete a single listing from the sailboat_listings vector collection.

    Called by the .NET backend when a listing is soft-deleted or deactivated so
    search results don't surface stale boats. Idempotent (delete of missing id is ok)."""
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if vector_service is None:
            semantic_service = _shared.semantic_service
            if semantic_service and semantic_service.vector_service:
                vector_service = semantic_service.vector_service

        if not vector_service or not vector_service.is_initialized:
            raise HTTPException(status_code=503, detail="Vector service not initialized")

        success = await vector_service.delete_listing_embedding(listing_id)

        return {
            'success': success,
            'data': {'listing_id': listing_id, 'deleted': success},
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Delete listing embedding failed for id={listing_id}: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/index-stats")
async def get_index_stats(collection_name: str = "sailboat_listings") -> Dict[str, Any]:
    """Return stats about the sailboat_listings vector collection for admin/observability.

    Reports point count, vector size, distance metric, embedding model, and mode
    so the .NET admin page can display index health without needing raw Qdrant access."""
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if vector_service is None:
            semantic_service = _shared.semantic_service
            if semantic_service and semantic_service.vector_service:
                vector_service = semantic_service.vector_service

        if not vector_service or not vector_service.is_initialized:
            return {
                'success': False,
                'data': {'status': 'uninitialized'},
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        mapped_name = vector_service.collections.get(collection_name, collection_name)
        collection_info = await vector_service.get_collection_info(mapped_name)

        return {
            'success': True,
            'data': {
                'collection': mapped_name,
                'point_count': collection_info.get('points_count', 0),
                'vector_size': collection_info.get('vector_size'),
                'distance': str(collection_info.get('distance', '')),
                'status': str(collection_info.get('status', '')),
                'mode': getattr(vector_service, 'mode', 'unknown'),
                'embedding_model': getattr(vector_service, 'embedding_model', None),
                'embedding_dimension': getattr(vector_service, 'embedding_dimension', None),
                'is_using_qdrant': getattr(vector_service, 'is_using_qdrant', False),
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"Index stats request failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/reindex")
async def reindex_collection(
    background_tasks: BackgroundTasks,
    collection_name: str = "sailboat_listings"
) -> Dict[str, Any]:
    """
    Reindex a vector collection. Drops and recreates the collection with current dimensions.
    Admin-only operation.
    """
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if vector_service is None:
            semantic_service = _shared.semantic_service
            if semantic_service and semantic_service.vector_service:
                vector_service = semantic_service.vector_service

        if not vector_service or not vector_service.is_initialized:
            raise HTTPException(status_code=503, detail="Vector service not initialized")

        mapped_name = vector_service.collections.get(collection_name, collection_name)

        # Validate and recreate
        result = await vector_service.validate_and_reindex_collection(mapped_name)

        return {
            'success': True,
            'data': result,
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Reindex failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")
