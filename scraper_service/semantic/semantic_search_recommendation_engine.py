"""
Semantic Search & Recommendation Engine

Advanced semantic search and recommendation system that provides intelligent
boat recommendations, market insights, and investment opportunities based on
vector similarity, market analysis, and learned user preferences.

This engine transforms raw sailboat data into personalized recommendations
and intelligent search capabilities using semantic understanding.
"""

import time
from datetime import datetime, timezone
from typing import Dict, List, Optional, Any, Tuple
from dataclasses import dataclass, field
from enum import Enum
from collections import defaultdict, Counter
import logging

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from .market_intelligence_analyzer import TrendDirection
from .collaborative_filtering_engine import CollaborativeFilteringEngine
from config import health_status
from .recsys import (
    AnalyticsMixin,
    ColdStartMixin,
    PersonalizationMixin,
    RankingPipelineMixin,
)


# Shared search / recommendation value types now live in recsys.search_types
# so the recsys mixins (imported above, before these definitions could run)
# can import them at RUNTIME without a circular import. Re-exported here so
# existing ``from .semantic_search_recommendation_engine import SearchQuery``
# call sites keep working unchanged.
from .recsys.search_types import (  # noqa: E402
    SearchMode,
    RecommendationType,
    SearchContext,
    SearchQuery,
    RecommendationRequest,
    SearchResult,
    RecommendationResult,
)


class SemanticSearchRecommendationEngine(
    RankingPipelineMixin,
    PersonalizationMixin,
    ColdStartMixin,
    AnalyticsMixin,
):
    """
    Advanced semantic search and recommendation engine for sailboat market data.
    Provides intelligent search, personalized recommendations, and market insights.
    """
    
    
    def __init__(
        self,
        vector_service=None,
        clustering_engine=None,
        market_intelligence=None,
        learning_system=None,
        collaborative_filtering_engine=None
    ):
        self.vector_service = vector_service
        self.clustering_engine = clustering_engine
        self.market_intelligence = market_intelligence
        self.learning_system = learning_system

        # Initialize collaborative filtering engine (create new if not provided)
        self.collaborative_filtering_engine = collaborative_filtering_engine or CollaborativeFilteringEngine(
            vector_service=vector_service
        )
        
        # Search and recommendation caches
        self.search_cache = {}
        self.recommendation_cache = {}
        self.user_preferences_cache = {}
        
        # Search analytics
        self.search_analytics = {
            'total_searches': 0,
            'successful_searches': 0,
            'avg_response_time_ms': 0.0,
            'popular_search_terms': Counter(),
            'search_success_rate': 0.0,
            'recommendation_clicks': 0,
            'recommendation_success_rate': 0.0
        }
        
        # Recommendation models
        self.recommendation_models = {
            'content_based': self._content_based_recommendations,
            'collaborative': self._collaborative_recommendations,
            'market_based': self._market_based_recommendations,
            'hybrid': self._hybrid_recommendations
        }
        
        # Search strategies
        self.search_strategies = {
            SearchMode.SEMANTIC: self._semantic_search,
            SearchMode.MARKET: self._market_search,
            SearchMode.HYBRID: self._hybrid_search,
            SearchMode.RECOMMENDATION: self._recommendation_search
        }
        
        # User behavior tracking
        self.user_interactions = defaultdict(list)
        self.search_patterns = defaultdict(dict)
        self.preference_learning = defaultdict(dict)
        
        # Market trend integration
        self.trend_weights = {
            TrendDirection.STRONG_UP: 1.3,
            TrendDirection.MODERATE_UP: 1.1,
            TrendDirection.STABLE: 1.0,
            TrendDirection.MODERATE_DOWN: 0.9,
            TrendDirection.STRONG_DOWN: 0.7
        }
        
        # Personalization factors
        self.personalization_factors = [
            'price_range', 'boat_type', 'size_preference', 'location',
            'condition_preference', 'brand_preference', 'feature_preferences',
            'investment_style', 'risk_tolerance'
        ]
    
    
    async def initialize(self) -> bool:
        """Initialize the semantic search and recommendation engine"""
        try:
            logger.info("Initializing Semantic Search & Recommendation Engine")
            
            # Load search history and user preferences
            await self._load_search_history()
            await self._load_user_preferences()
            
            # Initialize recommendation models
            await self._initialize_recommendation_models()

            # Initialize collaborative filtering engine
            if self.collaborative_filtering_engine:
                await self.collaborative_filtering_engine.initialize()
                logger.info("Collaborative filtering engine initialized")

            # Build search indexes
            await self._build_search_indexes()
            
            # Load market trends for recommendations
            await self._load_market_trends()
            
            logger.info("Semantic Search & Recommendation Engine initialized successfully")
            return True
            
        except Exception as e:
            logger.error(f"Failed to initialize search & recommendation engine: {e}")
            return False
    
    
    async def semantic_search(self, query: SearchQuery) -> Dict[str, Any]:
        """
        Perform advanced semantic search with market intelligence.
        Main search interface supporting multiple search modes.
        """
        start_time = time.time()
        
        try:
            logger.debug(f"Performing semantic search: '{query.query_text}' mode: {query.search_mode.value}")
            
            # Check cache first
            cache_key = self._generate_search_cache_key(query)
            if cache_key in self.search_cache:
                cached_result = self.search_cache[cache_key]
                cached_result['from_cache'] = True
                return cached_result
            
            # Get search strategy
            search_strategy = self.search_strategies.get(query.search_mode)
            if not search_strategy:
                raise ValueError(f"Unknown search mode: {query.search_mode}")
            
            # Execute search
            search_results = await search_strategy(query)
            
            # Enhance results with market intelligence
            if query.include_market_analysis:
                enhanced_results = await self._enhance_results_with_market_intelligence(
                    search_results, query
                )
            else:
                enhanced_results = search_results
            
            # Apply personalization if context available
            if query.preferences:
                personalized_results = await self._personalize_search_results(
                    enhanced_results, query.preferences, query.context
                )
            else:
                personalized_results = enhanced_results
            
            # Rank and filter results
            ranked_results = await self._rank_search_results(
                personalized_results, query
            )
            
            # Generate search insights
            search_insights = await self._generate_search_insights(
                ranked_results, query
            )
            
            # Prepare response
            processing_time = (time.time() - start_time) * 1000

            # Flatten results to the shape .NET SemanticRecommendationClient expects:
            # snake_case keys at the top level (boat_id, similarity_score, title, price,...)
            top_results = ranked_results[:query.max_results]
            flat_results = [self._flatten_result_for_api(r) for r in top_results]

            response = {
                'query': {
                    'text': query.query_text,
                    'mode': query.search_mode.value,
                    'context': query.context.value
                },
                'results': flat_results,
                'total_results': len(ranked_results),
                'search_insights': search_insights,
                'processing_time_ms': processing_time,
                'search_suggestions': await self._generate_search_suggestions(query, ranked_results),
                'market_summary': await self._generate_market_summary(ranked_results),
                'related_searches': await self._generate_related_searches(query),
                'from_cache': False
            }
            
            # Cache the response
            self.search_cache[cache_key] = response
            
            # Update analytics
            await self._update_search_analytics(query, response, processing_time)
            
            logger.info(f"Search complete: {len(ranked_results)} results in {processing_time:.1f}ms")
            
            return response
            
        except Exception as e:
            logger.error(f"Semantic search failed: {e}")
            return {
                'error': str(e),
                'query': {'text': query.query_text},
                'results': [],
                'total_results': 0
            }

    def _flatten_result_for_api(self, result: SearchResult) -> Dict[str, Any]:
        """Flatten a SearchResult to the wire item .NET PythonSearchResultItem
        deserializes: snake_case keys at the top level. The boat_data payload is
        written by .NET BoatIndexingService.BuildListingPayload (listing_id / id,
        title, price, make, model, year, location, image_url)."""
        boat = result.boat_data or {}

        def _as_int(value) -> int:
            try:
                return int(value)
            except (TypeError, ValueError):
                return 0

        def _as_float(value) -> float:
            try:
                return float(value)
            except (TypeError, ValueError):
                return 0.0

        return {
            'boat_id': _as_int(boat.get('listing_id') or boat.get('id')),
            'similarity_score': round(_as_float(result.similarity_score), 4),
            'relevance_score': round(_as_float(result.relevance_score), 4),
            'title': boat.get('title') or '',
            'price': _as_float(boat.get('price')),
            'make': boat.get('make') or '',
            'model': boat.get('model') or '',
            'year': _as_int(boat.get('year')),
            'location': boat.get('location') or '',
            'image_url': boat.get('image_url') or boat.get('main_image_url'),
            'recommendation_reasons': result.recommendation_reasons or [],
        }

    async def get_recommendations(
        self, 
        request: RecommendationRequest
    ) -> RecommendationResult:
        """
        Generate intelligent boat recommendations based on user preferences and context.
        """
        try:
            logger.debug(f"Generating {request.recommendation_type.value} recommendations")
            
            # Check cache
            cache_key = self._generate_recommendation_cache_key(request)
            if cache_key in self.recommendation_cache:
                return self.recommendation_cache[cache_key]
            
            # Get recommendation model
            model_func = self.recommendation_models.get('hybrid')  # Default to hybrid
            if request.recommendation_type == RecommendationType.SIMILAR_BOATS:
                model_func = self.recommendation_models.get('content_based')
            elif request.recommendation_type == RecommendationType.MARKET_OPPORTUNITIES:
                model_func = self.recommendation_models.get('market_based')
            elif request.recommendation_type == RecommendationType.PERSONALIZED:
                model_func = self.recommendation_models.get('hybrid')
            
            # Generate base recommendations
            recommendations = await model_func(request)
            
            # Apply market intelligence
            market_enhanced_recommendations = await self._apply_market_intelligence_to_recommendations(
                recommendations, request
            )
            
            # Calculate confidence score
            confidence_score = await self._calculate_recommendation_confidence(
                market_enhanced_recommendations, request
            )
            
            # Generate explanation
            explanation = await self._generate_recommendation_explanation(
                market_enhanced_recommendations, request
            )
            
            # Get market context
            market_context = await self._get_recommendation_market_context(
                market_enhanced_recommendations, request
            )
            
            # Identify personalization factors
            personalization_factors = await self._identify_personalization_factors(
                request, market_enhanced_recommendations
            )
            
            # Generate related searches
            related_searches = await self._generate_related_recommendation_searches(request)
            
            result = RecommendationResult(
                recommendations=market_enhanced_recommendations[:request.max_recommendations],
                recommendation_type=request.recommendation_type,
                confidence_score=confidence_score,
                market_context=market_context,
                personalization_factors=personalization_factors,
                explanation=explanation,
                related_searches=related_searches
            )
            
            # Cache the result
            self.recommendation_cache[cache_key] = result
            
            # Learn from recommendation generation
            if self.learning_system:
                await self._learn_from_recommendation_generation(request, result)
            
            logger.info(f"Generated {len(result.recommendations)} {request.recommendation_type.value} recommendations")
            
            return result
            
        except Exception as e:
            logger.error(f"Recommendation generation failed: {e}")
            return RecommendationResult(
                recommendations=[],
                recommendation_type=request.recommendation_type,
                confidence_score=0.0,
                market_context={'error': str(e)},
                personalization_factors=[],
                explanation="Recommendation generation failed due to system error."
            )
    
    
    async def track_user_interaction(
        self,
        user_id: str,
        interaction_type: str,
        interaction_data: Dict[str, Any]
    ) -> bool:
        """Track user interaction for learning and personalization"""
        try:
            interaction = {
                'type': interaction_type,
                'data': interaction_data,
                'timestamp': datetime.now(timezone.utc),
                'session_id': interaction_data.get('session_id')
            }
            
            self.user_interactions[user_id].append(interaction)
            
            # Learn from interaction
            await self._learn_from_user_interaction(user_id, interaction)
            
            # Update user preferences
            await self._update_user_preferences(user_id, interaction)
            
            return True
            
        except Exception as e:
            logger.error(f"Failed to track user interaction: {e}")
            return False
    
    # Search strategy implementations
    
    
    async def get_search_analytics(self) -> Dict[str, Any]:
        """Get search and recommendation analytics"""
        return {
            'search_analytics': self.search_analytics,
            'cache_statistics': {
                'search_cache_size': len(self.search_cache),
                'recommendation_cache_size': len(self.recommendation_cache),
                'user_preferences_cached': len(self.user_preferences_cache)
            },
            'user_interaction_stats': {
                'users_tracked': len(self.user_interactions),
                'total_interactions': sum(len(interactions) for interactions in self.user_interactions.values()),
                'avg_interactions_per_user': sum(len(interactions) for interactions in self.user_interactions.values()) / max(1, len(self.user_interactions))
            },
            'popular_searches': dict(self.search_analytics['popular_search_terms'].most_common(10)),
            'recommendation_performance': {
                model: getattr(self, f'{model}_performance', {})
                for model in self.recommendation_models.keys()
            }
        }
    
    
    async def clear_caches(self):
        """Clear all caches"""
        self.search_cache.clear()
        self.recommendation_cache.clear()
        logger.info("Search and recommendation caches cleared")
    
    # Missing method implementations
    
    
    # Generate API methods for external access
    
    async def generate_personalized_recommendations(
        self,
        user_preferences: Dict[str, Any],
        context: str = 'buyer',
        max_recommendations: int = 10
    ) -> Dict[str, Any]:
        """Public API method for generating personalized recommendations"""
        try:
            request = RecommendationRequest(
                user_preferences=user_preferences,
                recommendation_type=RecommendationType.PERSONALIZED,
                context=SearchContext(context),
                max_recommendations=max_recommendations
            )
            
            result = await self.get_recommendations(request)
            
            # Convert to API response format
            return {
                'success': True,
                'recommendations': [
                    {
                        'id': rec.item_id,
                        'boat_data': rec.boat_data,
                        'relevance_score': rec.relevance_score,
                        'reasons': rec.recommendation_reasons,
                        'market_analysis': rec.market_analysis
                    }
                    for rec in result.recommendations
                ],
                'total_recommendations': len(result.recommendations),
                'confidence_score': result.confidence_score,
                'explanation': result.explanation,
                'market_context': result.market_context
            }
        except Exception as e:
            logger.error(f"Failed to generate personalized recommendations: {e}")
            return {
                'success': False,
                'error': str(e),
                'recommendations': []
            }
    
    
    async def get_recommendation_system_status(self) -> Dict[str, Any]:
        """Get status and health information for the recommendation system"""
        try:
            return {
                'status': health_status.Healthy,
                'initialized': True,
                'analytics': await self.get_search_analytics(),
                'cache_status': {
                    'search_cache_size': len(self.search_cache),
                    'recommendation_cache_size': len(self.recommendation_cache),
                    'user_preferences_cached': len(self.user_preferences_cache)
                },
                'models_available': list(self.recommendation_models.keys()),
                'search_modes_available': [mode.value for mode in SearchMode]
            }
        except Exception as e:
            logger.error(f"Failed to get recommendation system status: {e}")
            return {
                'status': 'error',
                'error': str(e)
            }
