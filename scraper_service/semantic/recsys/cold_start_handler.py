"""Recommendation generators (content/collab/market/hybrid) mixin

Auto-extracted from semantic_search_recommendation_engine.py during the
P5 large-file split. Behavior is unchanged; this module exists so the
SemanticSearchRecommendationEngine class can be assembled from focused
mixins instead of one 2.9k-line file.
"""

from __future__ import annotations

import logging
import statistics
from typing import Any, Dict, List, Optional, TYPE_CHECKING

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
    SearchMode,
    RecommendationType,
)


class ColdStartMixin:
    """Cold-start and recommendation-model implementations plus confidence/explanation."""

    
    # Recommendation model implementations
    
    async def _content_based_recommendations(
        self, 
        request: RecommendationRequest
    ) -> List[SearchResult]:
        """Generate content-based recommendations using similarity"""
        try:
            recommendations = []
            
            # If reference boats provided, find similar boats
            if request.reference_boats:
                for ref_boat in request.reference_boats:
                    # Generate embedding for reference boat
                    ref_text = self._create_boat_text_representation(ref_boat)
                    ref_embedding = await self.vector_service._get_embedding(ref_text)
                    
                    if ref_embedding and self.vector_service.qdrant_client is not None:
                        # Search for similar boats using query_points (qdrant-client 1.7+ API)
                        similar_response = await self.vector_service.qdrant_client.query_points(
                            collection_name=self.vector_service.collections['sailboat_listings'],
                            query=ref_embedding,
                            limit=request.max_recommendations,
                            score_threshold=0.7,
                            with_payload=True
                        )
                        similar_results = similar_response.points if hasattr(similar_response, 'points') else similar_response

                        # Convert to recommendations
                        for result in similar_results:
                            rec = SearchResult(
                                item_id=str(result.id),
                                boat_data=result.payload.get('listing_data', {}),
                                similarity_score=result.score,
                                relevance_score=result.score,
                                market_analysis={},
                                recommendation_reasons=[
                                    f"Similar to your reference boat ({result.score:.3f} similarity)"
                                ]
                            )
                            recommendations.append(rec)
            
            # If no reference boats, use preferences
            else:
                preference_query = self._create_preference_query(request.user_preferences)
                query = SearchQuery(
                    query_text=preference_query,
                    search_mode=SearchMode.SEMANTIC,
                    context=request.context,
                    max_results=request.max_recommendations
                )
                
                semantic_results = await self._semantic_search(query)
                recommendations.extend(semantic_results)
            
            return recommendations[:request.max_recommendations]
            
        except Exception as e:
            logger.error(f"Content-based recommendations failed: {e}")
            return []
    

    
    async def _collaborative_recommendations(
        self,
        request: RecommendationRequest
    ) -> List[SearchResult]:
        """
        Generate collaborative filtering recommendations using user-user and item-item similarity.

        Uses the CollaborativeFilteringEngine to find:
        1. Users with similar interaction patterns and recommend boats they liked
        2. Boats similar to ones the user has interacted with based on co-interaction patterns
        """
        try:
            if not self.collaborative_filtering_engine:
                logger.debug("Collaborative filtering engine not available, falling back to content-based")
                return await self._content_based_recommendations(request)

            recommendations = []
            user_id = request.user_preferences.get('user_id')

            # Get user-based recommendations if we have a user ID
            user_based_recs = []
            if user_id:
                user_based_recs = await self.collaborative_filtering_engine.get_user_based_recommendations(
                    user_id=str(user_id),
                    n_recommendations=request.max_recommendations * 2
                )
                logger.debug(f"Got {len(user_based_recs)} user-based collaborative recommendations")

            # Get item-based recommendations from reference boats
            item_based_recs = []
            if request.reference_boats:
                liked_boat_ids = [
                    boat.get('id') or boat.get('boat_id')
                    for boat in request.reference_boats
                    if boat.get('id') or boat.get('boat_id')
                ]
                if liked_boat_ids:
                    item_based_recs = await self.collaborative_filtering_engine.get_item_based_recommendations(
                        liked_boat_ids=liked_boat_ids,
                        n_recommendations=request.max_recommendations * 2
                    )
                    logger.debug(f"Got {len(item_based_recs)} item-based collaborative recommendations")

            # Combine and convert to SearchResults
            seen_boat_ids = set()

            # Process user-based recommendations (higher priority)
            for cf_rec in user_based_recs:
                if cf_rec.boat_id in seen_boat_ids:
                    continue
                seen_boat_ids.add(cf_rec.boat_id)

                search_result = await self._convert_cf_recommendation_to_search_result(
                    cf_rec,
                    request,
                    source_weight=0.6  # User-based gets slightly higher weight
                )
                if search_result:
                    recommendations.append(search_result)

            # Process item-based recommendations
            for cf_rec in item_based_recs:
                if cf_rec.boat_id in seen_boat_ids:
                    continue
                seen_boat_ids.add(cf_rec.boat_id)

                search_result = await self._convert_cf_recommendation_to_search_result(
                    cf_rec,
                    request,
                    source_weight=0.4
                )
                if search_result:
                    recommendations.append(search_result)

            # Sort by relevance score
            recommendations.sort(key=lambda x: x.relevance_score, reverse=True)

            # If we don't have enough recommendations, fall back to content-based
            if len(recommendations) < request.max_recommendations // 2:
                logger.debug("Insufficient collaborative recommendations, supplementing with content-based")
                content_recs = await self._content_based_recommendations(request)
                for rec in content_recs:
                    if rec.item_id not in seen_boat_ids:
                        recommendations.append(rec)
                        seen_boat_ids.add(rec.item_id)

            return recommendations[:request.max_recommendations]

        except Exception as e:
            logger.error(f"Collaborative recommendations failed: {e}", exc_info=True)
            # Fall back to content-based recommendations
            return await self._content_based_recommendations(request)



    async def _convert_cf_recommendation_to_search_result(
        self,
        cf_rec: CollaborativeRecommendation,
        request: RecommendationRequest,
        source_weight: float = 0.5
    ) -> Optional[SearchResult]:
        """Convert a CollaborativeRecommendation to a SearchResult"""
        try:
            # Try to get boat data from vector service via point retrieval
            boat_data = None
            if self.vector_service and hasattr(self.vector_service, 'qdrant_client'):
                try:
                    retrieve_response = await self.vector_service.qdrant_client.retrieve(
                        collection_name=self.vector_service.collections['sailboat_listings'],
                        ids=[cf_rec.boat_id],
                        with_payload=True
                    )
                    if retrieve_response:
                        boat_data = retrieve_response[0].payload.get('listing_data', {})
                except Exception as e:
                    logger.debug("Failed to fetch boat data from vector service for CF recommendation: %s", e)

            if not boat_data:
                # Create minimal boat data structure
                boat_data = {'id': cf_rec.boat_id}

            # Calculate combined relevance score
            relevance_score = (cf_rec.predicted_score * source_weight +
                             cf_rec.confidence * (1 - source_weight))

            # Build recommendation reasons
            reasons = []
            if cf_rec.source == 'user_based' and cf_rec.contributing_users > 0:
                reasons.append(f"Recommended by {cf_rec.contributing_users} similar users")
            elif cf_rec.source == 'item_based' and cf_rec.contributing_items > 0:
                reasons.append(f"Similar to {cf_rec.contributing_items} boats you liked")
            elif cf_rec.source == 'hybrid':
                reasons.append("Based on user preferences and similar boat patterns")

            return SearchResult(
                item_id=str(cf_rec.boat_id),
                boat_data=boat_data,
                similarity_score=cf_rec.predicted_score,
                relevance_score=relevance_score,
                recommendation_reasons=reasons,
                market_analysis={},
                investment_score=None
            )

        except Exception as e:
            logger.error(f"Failed to convert CF recommendation: {e}")
            return None
    

    
    async def _market_based_recommendations(
        self, 
        request: RecommendationRequest
    ) -> List[SearchResult]:
        """Generate market-intelligence-based recommendations"""
        try:
            if not self.market_intelligence:
                return []
            
            recommendations = []
            
            # Get market opportunities
            if request.recommendation_type == RecommendationType.MARKET_OPPORTUNITIES:
                # Analyze market for undervalued opportunities
                market_opportunities = await self._find_market_opportunities(request)
                recommendations.extend(market_opportunities)
            
            # Get investment advice
            elif request.recommendation_type == RecommendationType.INVESTMENT_ADVICE:
                investment_recommendations = await self._generate_investment_recommendations(request)
                recommendations.extend(investment_recommendations)
            
            # General market-based recommendations
            else:
                market_recs = await self._generate_general_market_recommendations(request)
                recommendations.extend(market_recs)
            
            return recommendations[:request.max_recommendations]
            
        except Exception as e:
            logger.error(f"Market-based recommendations failed: {e}")
            return []
    

    
    async def _hybrid_recommendations(
        self, 
        request: RecommendationRequest
    ) -> List[SearchResult]:
        """Generate hybrid recommendations combining multiple approaches"""
        try:
            all_recommendations = []
            
            # Get content-based recommendations
            content_recs = await self._content_based_recommendations(request)
            all_recommendations.extend(content_recs)
            
            # Get market-based recommendations
            market_recs = await self._market_based_recommendations(request)
            all_recommendations.extend(market_recs)
            
            # Deduplicate and score
            unique_recommendations = await self._deduplicate_recommendations(all_recommendations)
            
            # Calculate hybrid scores
            for rec in unique_recommendations:
                rec.relevance_score = await self._calculate_hybrid_recommendation_score(
                    rec, request
                )
            
            # Sort by hybrid score
            unique_recommendations.sort(key=lambda x: x.relevance_score, reverse=True)
            
            return unique_recommendations[:request.max_recommendations]
            
        except Exception as e:
            logger.error(f"Hybrid recommendations failed: {e}")
            return []
    
    # Utility and helper methods



    async def _calculate_hybrid_recommendation_score(
        self,
        result: SearchResult,
        request: RecommendationRequest
    ) -> float:
        """Calculate hybrid recommendation score combining content-based and collaborative signals"""
        content_weight = 0.6
        cf_weight = 0.4

        # similarity_score represents content-based signal, relevance_score represents CF signal
        hybrid_score = (result.similarity_score * content_weight) + (result.relevance_score * cf_weight)

        # Apply budget preference boost if applicable
        if request.budget_range:
            price = result.boat_data.get('price', 0)
            if price and request.budget_range[0] <= price <= request.budget_range[1]:
                hybrid_score *= 1.1  # 10% boost for budget match

        return max(0.0, min(1.0, hybrid_score))

    # Market-based recommendation helper methods



    # Market-based recommendation helper methods

    async def _find_market_opportunities(
        self,
        request: RecommendationRequest
    ) -> List[SearchResult]:
        """Find underpriced/undervalued boats as market opportunities using vector search"""
        try:
            if not self.vector_service:
                return []

            # Build a query for undervalued boats in the user's preferred segment
            query_text = "undervalued sailboat good condition low price"
            if request.user_preferences.get('boat_type'):
                query_text = f"undervalued {request.user_preferences['boat_type']} good condition"

            query_embedding = await self.vector_service._get_embedding(query_text)
            if not query_embedding:
                return []
            if self.vector_service.qdrant_client is None:
                return []  # memory-fallback mode: degrade to no results

            search_response = await self.vector_service.qdrant_client.query_points(
                collection_name=self.vector_service.collections['sailboat_listings'],
                query=query_embedding,
                limit=request.max_recommendations * 2,
                score_threshold=0.5,
                with_payload=True
            )
            search_results = search_response.points if hasattr(search_response, 'points') else search_response

            results = []
            for point in search_results:
                boat_data = point.payload.get('listing_data', {})

                # Filter by budget if provided
                price = boat_data.get('price', 0)
                if request.budget_range and price:
                    if price < request.budget_range[0] or price > request.budget_range[1]:
                        continue

                results.append(SearchResult(
                    item_id=str(point.id),
                    boat_data=boat_data,
                    similarity_score=point.score,
                    relevance_score=point.score,
                    market_analysis={'opportunity_type': 'potential_undervalued'},
                    recommendation_reasons=["Potential market opportunity based on listing characteristics"]
                ))

            return results[:request.max_recommendations]

        except Exception as e:
            logger.error(f"Failed to find market opportunities: {e}")
            return []



    async def _generate_investment_recommendations(
        self,
        request: RecommendationRequest
    ) -> List[SearchResult]:
        """Generate recommendations for boats with good investment scores"""
        try:
            if not self.vector_service:
                return []

            # Search for well-maintained boats from reputable brands (good investment candidates)
            query_text = "well maintained sailboat excellent condition reputable brand"
            if request.user_preferences.get('boat_type'):
                query_text = f"well maintained {request.user_preferences['boat_type']} excellent condition"

            query_embedding = await self.vector_service._get_embedding(query_text)
            if not query_embedding:
                return []
            if self.vector_service.qdrant_client is None:
                return []  # memory-fallback mode: degrade to no results

            search_response = await self.vector_service.qdrant_client.query_points(
                collection_name=self.vector_service.collections['sailboat_listings'],
                query=query_embedding,
                limit=request.max_recommendations * 3,
                score_threshold=0.5,
                with_payload=True
            )
            search_results = search_response.points if hasattr(search_response, 'points') else search_response

            # Score each result for investment potential
            scored_results = []
            for point in search_results:
                boat_data = point.payload.get('listing_data', {})
                investment_score = await self._calculate_investment_score(boat_data)

                # Filter by budget if provided
                price = boat_data.get('price', 0)
                if request.budget_range and price:
                    if price < request.budget_range[0] or price > request.budget_range[1]:
                        continue

                scored_results.append(SearchResult(
                    item_id=str(point.id),
                    boat_data=boat_data,
                    similarity_score=point.score,
                    relevance_score=investment_score,
                    market_analysis={'investment_potential': investment_score},
                    recommendation_reasons=[
                        f"Investment score: {investment_score:.2f}",
                        "Good investment candidate based on condition, brand, and value analysis"
                    ],
                    investment_score=investment_score
                ))

            # Sort by investment score
            scored_results.sort(key=lambda x: x.investment_score or 0, reverse=True)
            return scored_results[:request.max_recommendations]

        except Exception as e:
            logger.error(f"Failed to generate investment recommendations: {e}")
            return []



    async def _generate_general_market_recommendations(
        self,
        request: RecommendationRequest
    ) -> List[SearchResult]:
        """Generate general market-based recommendations for popular/trending boats"""
        try:
            if not self.vector_service:
                return []

            # Build a query from user preferences for popular boats
            query_parts = ["popular sailboat"]
            if request.user_preferences.get('boat_type'):
                query_parts.append(request.user_preferences['boat_type'])
            if request.user_preferences.get('brand_preference'):
                query_parts.append(request.user_preferences['brand_preference'])
            query_text = " ".join(query_parts)

            query_embedding = await self.vector_service._get_embedding(query_text)
            if not query_embedding:
                return []
            if self.vector_service.qdrant_client is None:
                return []  # memory-fallback mode: degrade to no results

            search_response = await self.vector_service.qdrant_client.query_points(
                collection_name=self.vector_service.collections['sailboat_listings'],
                query=query_embedding,
                limit=request.max_recommendations * 2,
                score_threshold=0.5,
                with_payload=True
            )
            search_results = search_response.points if hasattr(search_response, 'points') else search_response

            results = []
            for point in search_results:
                boat_data = point.payload.get('listing_data', {})

                # Filter by budget if provided
                price = boat_data.get('price', 0)
                if request.budget_range and price:
                    if price < request.budget_range[0] or price > request.budget_range[1]:
                        continue

                results.append(SearchResult(
                    item_id=str(point.id),
                    boat_data=boat_data,
                    similarity_score=point.score,
                    relevance_score=point.score,
                    market_analysis={},
                    recommendation_reasons=["Recommended based on market popularity and your preferences"]
                ))

            return results[:request.max_recommendations]

        except Exception as e:
            logger.error(f"Failed to generate general market recommendations: {e}")
            return []

    # Market search helper methods (used when market_intelligence is available)



    # Additional recommendation helper methods

    async def _apply_market_intelligence_to_recommendations(
        self, 
        recommendations: List[SearchResult], 
        request: RecommendationRequest
    ) -> List[SearchResult]:
        """Apply market intelligence to enhance recommendations"""
        try:
            if not self.market_intelligence:
                return recommendations
            
            enhanced_recommendations = []
            for rec in recommendations:
                # Add market intelligence insights
                market_insights = await self._get_market_analysis_for_item(rec.boat_data)
                rec.market_analysis.update(market_insights)
                enhanced_recommendations.append(rec)
            
            return enhanced_recommendations
        except Exception as e:
            logger.error(f"Failed to apply market intelligence to recommendations: {e}")
            return recommendations
    

    
    async def _calculate_recommendation_confidence(
        self,
        recommendations: List[SearchResult],
        request: RecommendationRequest
    ) -> float:
        """Calculate confidence score for recommendations"""
        try:
            if not recommendations:
                return 0.0

            confidence_factors = []

            # 1. Average relevance score (weight: 0.40)
            avg_relevance = sum(r.relevance_score for r in recommendations) / len(recommendations)
            confidence_factors.append(avg_relevance * 0.40)

            # 2. Recommendation count factor (weight: 0.20)
            count_ratio = len(recommendations) / max(1, request.max_recommendations)
            count_score = min(1.0, count_ratio)  # Full confidence if we have enough recommendations
            confidence_factors.append(count_score * 0.20)

            # 3. Recommendation consistency (weight: 0.20)
            # Check variance in relevance scores - lower variance = higher confidence
            if len(recommendations) > 1:
                relevance_scores = [r.relevance_score for r in recommendations]
                variance = statistics.variance(relevance_scores) if len(relevance_scores) > 1 else 0
                consistency_score = max(0.0, 1.0 - variance)  # Lower variance = higher consistency
            else:
                consistency_score = 0.5
            confidence_factors.append(consistency_score * 0.20)

            # 4. Market analysis availability (weight: 0.10)
            market_analysis_count = sum(1 for r in recommendations if r.market_analysis)
            market_coverage = market_analysis_count / len(recommendations)
            confidence_factors.append(market_coverage * 0.10)

            # 5. Personalization factor match (weight: 0.10)
            if request.user_preferences:
                # Check if recommendations match key preferences
                preference_matches = 0
                for rec in recommendations:
                    if request.budget_range:
                        price = rec.boat_data.get('price', 0)
                        if request.budget_range[0] <= price <= request.budget_range[1]:
                            preference_matches += 1
                personalization_score = preference_matches / len(recommendations)
            else:
                personalization_score = 0.5  # Neutral if no preferences
            confidence_factors.append(personalization_score * 0.10)

            # Calculate final confidence
            final_confidence = sum(confidence_factors)

            return max(0.0, min(1.0, final_confidence))
        except Exception as e:
            logger.error(f"Failed to calculate recommendation confidence: {e}")
            # Fallback: use average relevance
            if recommendations:
                return sum(r.relevance_score for r in recommendations) / len(recommendations)
            return 0.0
    

    
    async def _generate_recommendation_explanation(
        self, 
        recommendations: List[SearchResult], 
        request: RecommendationRequest
    ) -> str:
        """Generate explanation for recommendations"""
        try:
            if not recommendations:
                return "No suitable recommendations found based on your criteria."
            
            explanations = []
            
            # Explain recommendation type
            if request.recommendation_type == RecommendationType.SIMILAR_BOATS:
                explanations.append("Found boats similar to your preferences")
            elif request.recommendation_type == RecommendationType.MARKET_OPPORTUNITIES:
                explanations.append("Identified potential market opportunities")
            elif request.recommendation_type == RecommendationType.PERSONALIZED:
                explanations.append("Personalized recommendations based on your profile")
            
            # Explain criteria
            if request.budget_range:
                explanations.append(f"Within budget range ${request.budget_range[0]:,.0f} - ${request.budget_range[1]:,.0f}")
            
            if request.location_preference:
                explanations.append(f"Located in {request.location_preference}")
            
            return ". ".join(explanations) + "."
        except Exception as e:
            logger.error(f"Failed to generate recommendation explanation: {e}")
            return "Recommendations generated based on available criteria."
    

    
    async def _get_recommendation_market_context(
        self, 
        recommendations: List[SearchResult], 
        request: RecommendationRequest
    ) -> Dict[str, Any]:
        """Get market context for recommendations"""
        try:
            if not recommendations:
                return {}
            
            prices = [self._extract_price_from_result(r) for r in recommendations]
            prices = [p for p in prices if p is not None]
            
            market_context = {
                'price_range': {
                    'min': min(prices) if prices else 0,
                    'max': max(prices) if prices else 0,
                    'average': sum(prices) / len(prices) if prices else 0
                },
                'recommendation_count': len(recommendations),
                'market_segment': self._determine_market_segment(prices)
            }
            
            return market_context
        except Exception as e:
            logger.error(f"Failed to get recommendation market context: {e}")
            return {}
    

    
    def _determine_market_segment(self, prices: List[float]) -> str:
        """Determine market segment based on prices"""
        if not prices:
            return 'unknown'
        
        avg_price = sum(prices) / len(prices)
        
        if avg_price < 50000:
            return 'budget'
        elif avg_price < 200000:
            return 'mid_market'
        elif avg_price < 500000:
            return 'premium'
        else:
            return 'luxury'
    

    
    async def _generate_related_recommendation_searches(self, request: RecommendationRequest) -> List[str]:
        """Generate related searches for recommendations"""
        try:
            related_searches = []
            
            # Add searches based on recommendation type
            if request.recommendation_type == RecommendationType.SIMILAR_BOATS:
                related_searches.extend([
                    "Compare similar boat models",
                    "Find boat alternatives",
                    "Similar boats in different price ranges"
                ])
            elif request.recommendation_type == RecommendationType.MARKET_OPPORTUNITIES:
                related_searches.extend([
                    "Undervalued boat listings",
                    "Best boat investment opportunities",
                    "Market trends analysis"
                ])
            
            return related_searches[:5]
        except Exception as e:
            logger.error(f"Failed to generate related recommendation searches: {e}")
            return []
    
