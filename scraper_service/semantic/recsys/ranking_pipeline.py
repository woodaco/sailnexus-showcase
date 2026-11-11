"""Ranking & search-strategy pipeline mixin

Auto-extracted from semantic_search_recommendation_engine.py during the
P5 large-file split. Behavior is unchanged; this module exists so the
SemanticSearchRecommendationEngine class can be assembled from focused
mixins instead of one 2.9k-line file.
"""

from __future__ import annotations

import hashlib
import json
import logging
from typing import Any, Dict, List, TYPE_CHECKING

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

# Runtime import (NOT TYPE_CHECKING): these types are used as values in the
# method bodies below, not just in annotations. They live in search_types to
# break the engine↔mixin import cycle.
from .search_types import (
    SearchQuery,
    SearchResult,
    RecommendationRequest,
    SearchContext,
    RecommendationType,
)


class RankingPipelineMixin:
    """Search strategy execution, result combination, ranking, and cache-key generation."""

    
    # Search strategy implementations
    
    async def _semantic_search(self, query: SearchQuery) -> List[SearchResult]:
        """Perform pure semantic vector search"""
        try:
            if not self.vector_service:
                return []

            # Generate query embedding
            query_embedding = await self.vector_service._get_embedding(query.query_text)
            if not query_embedding:
                return []

            # Build Qdrant filter from query.filters so the vector search respects
            # structured constraints (price, year, length, makes, states, condition, etc.)
            qdrant_filter = self._build_qdrant_filter_from_query(query.filters or {})

            # In memory-fallback mode ``qdrant_client`` is None; the previous
            # code crashed with ``'NoneType' has no attribute 'query_points'``
            # whenever Qdrant was unreachable. Guard explicitly so semantic
            # search degrades to "no results" instead of 500.
            if self.vector_service.qdrant_client is None:
                logger.debug(
                    "Semantic search skipped: qdrant_client is None "
                    "(vector service in %s mode)",
                    getattr(self.vector_service, "_mode", "unknown"),
                )
                return []

            # Search sailboat listings collection using query_points (qdrant-client 1.7+ API)
            search_response = await self.vector_service.qdrant_client.query_points(
                collection_name=self.vector_service.collections['sailboat_listings'],
                query=query_embedding,
                query_filter=qdrant_filter,
                limit=query.max_results * 2,  # Get more for filtering
                score_threshold=query.min_similarity,
                with_payload=True
            )
            search_results = search_response.points if hasattr(search_response, 'points') else search_response

            # Convert to SearchResult objects
            results = []
            for result in search_results:
                payload = result.payload or {}
                # The canonical boat_data is either the nested listing_data dict (legacy shape)
                # or the flattened top-level payload (new shape written by .NET). Merge both so
                # downstream code that reads boat_data still finds what it expects.
                legacy = payload.get('listing_data') or {}
                boat_data = {**legacy, **{k: v for k, v in payload.items() if k != 'listing_data'}}

                # Ensure listing_id is present on boat_data (pulled from payload top-level)
                if 'listing_id' not in boat_data and payload.get('listing_id') is not None:
                    boat_data['listing_id'] = payload.get('listing_id')
                # Preserve the Qdrant point id (useful when it IS the listing_id)
                boat_data.setdefault('point_id', result.id)

                search_result = SearchResult(
                    item_id=str(result.id),
                    boat_data=boat_data,
                    similarity_score=result.score,
                    relevance_score=result.score,  # For semantic search, similarity = relevance
                    market_analysis={},
                    recommendation_reasons=[f"Semantic similarity: {result.score:.3f}"]
                )
                results.append(search_result)

            return results

        except Exception as e:
            logger.error(f"Semantic search failed: {e}")
            return []



    def _build_qdrant_filter_from_query(self, filters: Dict[str, Any]):
        """Translate .NET-style filter dict into a Qdrant Filter object.

        Accepts keys: min_price, max_price, min_year, max_year, min_length, max_length,
        makes (list), boat_types (list), states (list), condition (str).
        Returns None if no filters apply so Qdrant scans the full collection."""
        if not filters:
            return None
        try:
            from qdrant_client.models import Filter, FieldCondition, MatchValue, MatchAny, Range
        except ImportError:
            return None

        must = []

        # Numeric range filters
        price_range = {}
        if filters.get('min_price') is not None:
            price_range['gte'] = float(filters['min_price'])
        if filters.get('max_price') is not None:
            price_range['lte'] = float(filters['max_price'])
        if price_range:
            must.append(FieldCondition(key='price', range=Range(**price_range)))

        year_range = {}
        if filters.get('min_year') is not None:
            year_range['gte'] = float(filters['min_year'])
        if filters.get('max_year') is not None:
            year_range['lte'] = float(filters['max_year'])
        if year_range:
            must.append(FieldCondition(key='year', range=Range(**year_range)))

        length_range = {}
        if filters.get('min_length') is not None:
            length_range['gte'] = float(filters['min_length'])
        if filters.get('max_length') is not None:
            length_range['lte'] = float(filters['max_length'])
        if length_range:
            must.append(FieldCondition(key='length_overall', range=Range(**length_range)))

        # Multi-value list filters (OR within a field, AND across fields)
        makes = filters.get('makes')
        if makes:
            must.append(FieldCondition(key='make', match=MatchAny(any=[str(m) for m in makes])))

        boat_types = filters.get('boat_types')
        if boat_types:
            must.append(FieldCondition(key='boat_type', match=MatchAny(any=[str(b) for b in boat_types])))

        states = filters.get('states')
        if states:
            must.append(FieldCondition(key='state', match=MatchAny(any=[str(s) for s in states])))

        # Single-value string filter
        condition_value = filters.get('condition')
        if condition_value:
            must.append(FieldCondition(key='condition', match=MatchValue(value=str(condition_value))))

        if not must:
            return None
        return Filter(must=must)

    @staticmethod

    def _flatten_result_for_api(search_result: 'SearchResult') -> Dict[str, Any]:
        """Convert a SearchResult dataclass to the flat shape the .NET SemanticRecommendationClient
        expects (snake_case): boat_id, similarity_score, title, price, make, model, year, location, image_url.

        Also preserves additional diagnostic fields (relevance_score, recommendation_reasons)."""
        boat_data = search_result.boat_data or {}

        # Resolve the canonical boat_id. Prefer explicit listing_id in the payload.
        boat_id = boat_data.get('listing_id')
        if boat_id is None:
            boat_id = boat_data.get('id')
        if boat_id is None:
            # point_id is populated from Qdrant point.id — when store_listing_embedding used
            # listing_id as the point_id this gives us the right answer.
            point_id = boat_data.get('point_id')
            if isinstance(point_id, int):
                boat_id = point_id
        try:
            boat_id = int(boat_id) if boat_id is not None else 0
        except (TypeError, ValueError):
            boat_id = 0

        price = boat_data.get('price') or 0
        try:
            price = float(price)
        except (TypeError, ValueError):
            price = 0.0

        year = boat_data.get('year') or 0
        try:
            year = int(year)
        except (TypeError, ValueError):
            year = 0

        # Location preference: flat 'location' field, else compose from city/state.
        location = boat_data.get('location') or ''
        if not location:
            parts = [p for p in [boat_data.get('city'), boat_data.get('state')] if p]
            location = ', '.join(parts) if parts else ''

        return {
            'boat_id': boat_id,
            'similarity_score': float(search_result.similarity_score or 0),
            'relevance_score': float(search_result.relevance_score or 0),
            'title': boat_data.get('title', '') or '',
            'price': price,
            'make': boat_data.get('make', '') or '',
            'model': boat_data.get('model', '') or '',
            'year': year,
            'location': location,
            'image_url': boat_data.get('image_url') or boat_data.get('main_image_url') or '',
            'recommendation_reasons': list(search_result.recommendation_reasons or [])
        }
    

    
    async def _market_search(self, query: SearchQuery) -> List[SearchResult]:
        """Perform market-intelligence-based search"""
        try:
            if not self.market_intelligence:
                return await self._semantic_search(query)  # Fallback
            
            # Extract market criteria from query
            market_criteria = await self._extract_market_criteria(query)
            
            # Get market data
            market_data = await self._get_market_data_for_search(market_criteria)
            
            # Score items by market relevance
            market_scored_items = await self._score_items_by_market_relevance(
                market_data, query, market_criteria
            )
            
            # Convert to SearchResult objects
            results = []
            for item, market_score in market_scored_items:
                search_result = SearchResult(
                    item_id=item.get('id', 'unknown'),
                    boat_data=item,
                    similarity_score=0.0,  # No semantic similarity in pure market search
                    relevance_score=market_score,
                    market_analysis=item.get('market_analysis', {}),
                    recommendation_reasons=self._generate_market_reasons(item, market_criteria)
                )
                results.append(search_result)
            
            return results
            
        except Exception as e:
            logger.error(f"Market search failed: {e}")
            return []
    

    
    async def _hybrid_search(self, query: SearchQuery) -> List[SearchResult]:
        """Perform hybrid semantic + market search"""
        try:
            # Get semantic results
            semantic_results = await self._semantic_search(query)
            
            # Get market results 
            market_results = await self._market_search(query)
            
            # Combine and deduplicate results
            combined_results = await self._combine_search_results(
                semantic_results, market_results
            )
            
            # Calculate hybrid relevance scores
            for result in combined_results:
                result.relevance_score = await self._calculate_hybrid_relevance(
                    result, query
                )
            
            return combined_results
            
        except Exception as e:
            logger.error(f"Hybrid search failed: {e}")
            return []
    

    
    async def _recommendation_search(self, query: SearchQuery) -> List[SearchResult]:
        """Perform recommendation-focused search"""
        try:
            # Convert query to recommendation request
            recommendation_request = RecommendationRequest(
                user_preferences=query.preferences,
                recommendation_type=RecommendationType.PERSONALIZED,
                context=query.context,
                max_recommendations=query.max_results
            )
            
            # Get recommendations
            recommendations = await self.get_recommendations(recommendation_request)
            
            # Convert to search results
            search_results = []
            for rec in recommendations.recommendations:
                search_results.append(rec)
            
            return search_results
            
        except Exception as e:
            logger.error(f"Recommendation search failed: {e}")
            return []
    
    # Recommendation model implementations
    

    
    # Utility and helper methods

    async def _deduplicate_recommendations(self, recommendations: List[SearchResult]) -> List[SearchResult]:
        """Deduplicate recommendations keeping highest relevance score per listing"""
        seen: Dict[str, SearchResult] = {}
        for rec in recommendations:
            key = rec.item_id
            if key not in seen or rec.relevance_score > seen[key].relevance_score:
                seen[key] = rec
        return list(seen.values())



    def _create_boat_text_representation(self, boat_data: Dict[str, Any]) -> str:
        """Create text representation of boat for embeddings"""
        text_parts = []
        
        # Core information
        for field in ['make', 'model', 'year', 'boat_type', 'condition']:
            value = boat_data.get(field)
            if value:
                text_parts.append(f"{field}: {value}")
        
        # Specifications
        for field in ['length', 'beam', 'draft', 'displacement']:
            value = boat_data.get(field)
            if value:
                text_parts.append(f"{field}: {value}")
        
        # Features and description
        if boat_data.get('features'):
            features = boat_data['features']
            if isinstance(features, list):
                text_parts.append(f"features: {' '.join(features)}")
            else:
                text_parts.append(f"features: {features}")
        
        if boat_data.get('description'):
            text_parts.append(f"description: {boat_data['description'][:200]}")
        
        return " | ".join(text_parts)
    

    
    def _create_preference_query(self, preferences: Dict[str, Any]) -> str:
        """Create search query from user preferences"""
        query_parts = []
        
        # Boat type and size preferences
        if preferences.get('boat_type'):
            query_parts.append(preferences['boat_type'])
        
        if preferences.get('size_preference'):
            query_parts.append(f"{preferences['size_preference']} foot")
        
        # Brand preferences
        if preferences.get('brand_preference'):
            query_parts.append(preferences['brand_preference'])
        
        # Feature preferences
        if preferences.get('feature_preferences'):
            features = preferences['feature_preferences']
            if isinstance(features, list):
                query_parts.extend(features)
            else:
                query_parts.append(str(features))
        
        # Condition preference
        if preferences.get('condition_preference'):
            query_parts.append(preferences['condition_preference'])
        
        return " ".join(query_parts) if query_parts else "sailboat"
    

    
    def _generate_search_cache_key(self, query: SearchQuery) -> str:
        """Generate cache key for search query"""
        key_data = {
            'query': query.query_text,
            'mode': query.search_mode.value,
            'context': query.context.value,
            'filters': query.filters,
            'preferences': query.preferences,
            'max_results': query.max_results,
            'min_similarity': query.min_similarity
        }
        
        key_string = json.dumps(key_data, sort_keys=True)
        return hashlib.md5(key_string.encode()).hexdigest()[:16]
    

    
    def _generate_recommendation_cache_key(self, request: RecommendationRequest) -> str:
        """Generate cache key for recommendation request"""
        key_data = {
            'preferences': request.user_preferences,
            'type': request.recommendation_type.value,
            'context': request.context.value,
            'budget': request.budget_range,
            'location': request.location_preference,
            'max_recs': request.max_recommendations
        }
        
        key_string = json.dumps(key_data, sort_keys=True)
        return hashlib.md5(key_string.encode()).hexdigest()[:16]
    

    
    async def _enhance_results_with_market_intelligence(
        self, 
        search_results: List[SearchResult], 
        query: SearchQuery
    ) -> List[SearchResult]:
        """Enhance search results with market intelligence data"""
        try:
            if not self.market_intelligence:
                return search_results
                
            enhanced_results = []
            for result in search_results:
                # Add market analysis to each result
                market_analysis = await self._get_market_analysis_for_item(result.boat_data)
                result.market_analysis = market_analysis
                
                # Add investment scoring if requested
                if query.context == SearchContext.INVESTOR:
                    result.investment_score = await self._calculate_investment_score(result.boat_data)
                    result.risk_assessment = await self._assess_investment_risk(result.boat_data)
                
                enhanced_results.append(result)
                
            return enhanced_results
            
        except Exception as e:
            logger.error(f"Failed to enhance results with market intelligence: {e}")
            return search_results



    async def _rank_search_results(
        self,
        search_results: List[SearchResult],
        query: SearchQuery
    ) -> List[SearchResult]:
        """Rank search results by relevance and quality"""
        try:
            # Sort by relevance score descending
            ranked_results = sorted(search_results, key=lambda x: x.relevance_score, reverse=True)
            
            # Apply diversity filtering to avoid too many similar results
            if len(ranked_results) > 10:
                diverse_results = await self._apply_diversity_filtering(ranked_results)
                return diverse_results
            
            return ranked_results
            
        except Exception as e:
            logger.error(f"Failed to rank search results: {e}")
            return search_results


    
    async def _apply_diversity_filtering(self, results: List[SearchResult]) -> List[SearchResult]:
        """Apply diversity filtering to avoid too many similar results"""
        try:
            diverse_results = []

            for result in results:
                boat_type = result.boat_data.get('boat_type', 'unknown')
                make = result.boat_data.get('make', 'unknown')
                
                # Limit similar types and makes
                type_count = sum(1 for r in diverse_results if r.boat_data.get('boat_type') == boat_type)
                make_count = sum(1 for r in diverse_results if r.boat_data.get('make') == make)
                
                if type_count < 3 and make_count < 2:  # Limits for diversity
                    diverse_results.append(result)
                elif len(diverse_results) < 5:  # Always include top 5
                    diverse_results.append(result)
            
            return diverse_results
        except Exception as e:
            logger.error(f"Failed to apply diversity filtering: {e}")
            return results
    

    
    # Hybrid search helper methods

    async def _combine_search_results(
        self,
        semantic_results: List[SearchResult],
        market_results: List[SearchResult]
    ) -> List[SearchResult]:
        """Combine and deduplicate two lists of SearchResult, keeping the higher similarity_score per item_id"""
        combined: Dict[str, SearchResult] = {}

        for result in semantic_results:
            key = result.item_id
            if key not in combined or result.similarity_score > combined[key].similarity_score:
                combined[key] = result

        for result in market_results:
            key = result.item_id
            if key not in combined or result.similarity_score > combined[key].similarity_score:
                combined[key] = result

        return list(combined.values())



    async def _calculate_hybrid_relevance(
        self,
        result: SearchResult,
        query: SearchQuery
    ) -> float:
        """Calculate hybrid relevance as a weighted average of similarity_score and relevance_score"""
        semantic_weight = 0.6
        market_weight = 0.4
        return (result.similarity_score * semantic_weight) + (result.relevance_score * market_weight)

