"""Vector store / search ops, routed via the resilient executor when Qdrant-backed."""

from typing import Dict, List, Any

import httpx

from utils.resilience import RequestContext

from ._common import PointStruct, Filter, FieldCondition, MatchValue, logger


class VectorOpsMixin:
    """Single-point upsert and similarity search."""

    # ── Vector store / search ───────────────────────────────────────────

    async def store_vector(self, collection_name: str, vector_id: str, vector: List[float], payload: Dict[str, Any]) -> bool:
        """Store a vector with payload in specified collection"""
        correlation_id = RequestContext.get_correlation_id()

        try:
            if self._mode == 'qdrant' and self.qdrant_client:
                # Use Qdrant with enhanced resilience
                point = PointStruct(
                    id=vector_id,
                    vector=vector,
                    payload=payload
                )

                async def _upsert():
                    await self.qdrant_client.upsert(
                        collection_name=collection_name,
                        points=[point]
                    )
                    return True

                # Execute with resilient executor (retry, circuit breaker, timeout)
                success = await self._qdrant_resilient_executor.execute(
                    _upsert,
                    fallback=lambda: False
                )

                if success:
                    logger.debug(f"[{correlation_id}] Stored vector {vector_id} in Qdrant collection {collection_name}")
                return success

            elif self._mode == 'memory' and self.memory_service:
                # Use in-memory service (local, no resilience needed)
                success = await self.memory_service.upsert_point(collection_name, vector_id, vector, payload)
                if success:
                    logger.debug(f"[{correlation_id}] Stored vector {vector_id} in memory collection {collection_name}")
                return success

            else:
                logger.warning(f"[{correlation_id}] Vector service not initialized - cannot store vector {vector_id}")
                return False

        except (ConnectionError, httpx.HTTPError, ValueError, KeyError) as e:
            logger.error(f"[{correlation_id}] Failed to store vector {vector_id} in {collection_name}: {e}")
            return False

    async def search_similar_vectors(self, collection_name: str, query_vector: List[float], limit: int = 10, score_threshold: float = 0.0, filters: Dict[str, Any] = None) -> List[Dict[str, Any]]:
        """Search for similar vectors in specified collection"""
        correlation_id = RequestContext.get_correlation_id()

        try:
            if self._mode == 'qdrant' and self.qdrant_client:
                # Use Qdrant with enhanced resilience
                # Build filters if provided
                qdrant_filter = None
                if filters:
                    conditions = []
                    for key, value in filters.items():
                        if isinstance(value, str):
                            conditions.append(FieldCondition(key=key, match=MatchValue(value=value)))
                        elif isinstance(value, dict) and 'gte' in value:
                            conditions.append(FieldCondition(key=key, range={'gte': value['gte']}))
                        elif isinstance(value, dict) and 'lte' in value:
                            conditions.append(FieldCondition(key=key, range={'lte': value['lte']}))

                    if conditions:
                        qdrant_filter = Filter(must=conditions)

                async def _search():
                    # Search similar vectors using query_points (qdrant-client 1.7+ API)
                    search_results = await self.qdrant_client.query_points(
                        collection_name=collection_name,
                        query=query_vector,
                        query_filter=qdrant_filter,
                        limit=limit,
                        score_threshold=score_threshold,
                        with_payload=True
                    )

                    # Format results - query_points returns QueryResponse with.points attribute
                    results = []
                    points = search_results.points if hasattr(search_results, 'points') else search_results
                    for point in points:
                        results.append({
                            'id': point.id,
                            'score': point.score,
                            'payload': point.payload
                        })
                    return results

                # Execute with resilient executor (retry, circuit breaker, timeout)
                results = await self._qdrant_resilient_executor.execute(
                    _search,
                    fallback=lambda: []
                )

                logger.debug(f"[{correlation_id}] Found {len(results)} similar vectors in Qdrant collection {collection_name}")
                return results

            elif self._mode == 'memory' and self.memory_service:
                # Use in-memory service (local, no resilience needed)
                results = await self.memory_service.search(
                    collection_name=collection_name,
                    query_vector=query_vector,
                    limit=limit,
                    score_threshold=score_threshold,
                    filters=filters
                )

                logger.debug(f"[{correlation_id}] Found {len(results)} similar vectors in memory collection {collection_name}")
                return results

            else:
                logger.warning(f"[{correlation_id}] Vector service not initialized - cannot search in {collection_name}")
                return []

        except (ConnectionError, httpx.HTTPError, ValueError, KeyError) as e:
            logger.error(f"[{correlation_id}] Failed to search vectors in {collection_name}: {e}")
            return []
