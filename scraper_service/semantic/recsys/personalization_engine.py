"""Personalization, preference learning & feedback mixin

Auto-extracted from semantic_search_recommendation_engine.py during the
P5 large-file split. Behavior is unchanged; this module exists so the
SemanticSearchRecommendationEngine class can be assembled from focused
mixins instead of one 2.9k-line file.
"""

from __future__ import annotations

import logging
from collections import Counter
from datetime import datetime, timezone
from typing import Any, Dict, List, TYPE_CHECKING

from config import health_status

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

# Runtime import (NOT TYPE_CHECKING): these types are used as values in the
# method bodies below, not just in annotations. They live in search_types to
# break the engine↔mixin import cycle.
from .search_types import (
    SearchResult,
    RecommendationRequest,
    RecommendationResult,
    SearchContext,
)


class PersonalizationMixin:
    """User preference loading, personalization scoring, and feedback-driven learning."""

    
    # Missing method implementations
    
    async def _load_search_history(self):
        """Load user search history from .NET backend for analytics and recommendations"""
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
            from config import get_config
            from constants.config_keys import ConfigKeys
            import os

            config = get_config().service_urls
            api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")

            if not config.backend_url or not api_key:
                logger.debug("No backend URL or API key configured for search history loading")
                return

            client = get_aspnet_client()
            http_client = await client._get_client()
            response = await http_client.get(
                f"{config.backend_url}/api/recommendations/search-history",
                headers={"X-API-Key": api_key}
            )

            if response.status_code == 200:
                from utils.safe_json import safe_parse_response
                data = safe_parse_response(response, context="search_history")
                if data is None:
                    logger.debug("Search history endpoint returned empty/malformed body — skipping")
                    return
                history = data if isinstance(data, list) else data.get("data", [])
                # Populate search analytics from history
                for entry in history:
                    term = entry.get("queryText", entry.get("query_text", ""))
                    if term:
                        self.search_analytics['popular_search_terms'][term] += 1
                        self.search_analytics['total_searches'] += 1

                logger.info(f"Loaded {len(history)} search history entries")
            else:
                logger.debug(f"Backend returned status {response.status_code} for search history")

        except Exception as e:
            logger.debug(f"Could not load search history: {e}")



    async def _load_user_preferences(self):
        """Load user preferences from .NET backend for personalization"""
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
            from config import get_config
            from constants.config_keys import ConfigKeys
            import os

            config = get_config().service_urls
            api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")

            if not config.backend_url or not api_key:
                logger.debug("No backend URL or API key configured for user preferences loading")
                return

            client = get_aspnet_client()
            http_client = await client._get_client()
            response = await http_client.get(
                f"{config.backend_url}/api/recommendations/user-preferences",
                headers={"X-API-Key": api_key}
            )

            if response.status_code == 200:
                from utils.safe_json import safe_parse_response
                data = safe_parse_response(response, context="user_preferences")
                if data is None:
                    logger.debug("User preferences endpoint returned empty/malformed body — skipping")
                    return
                preferences = data if isinstance(data, dict) else data.get("data", {})
                # Populate user preferences cache
                for user_id, prefs in preferences.items():
                    if isinstance(prefs, dict):
                        self.user_preferences_cache[user_id] = prefs
                        # Build preference-based user profiles for recommendations
                        for factor in self.personalization_factors:
                            if factor in prefs:
                                if user_id not in self.preference_learning:
                                    self.preference_learning[user_id] = {}
                                self.preference_learning[user_id][factor] = prefs[factor]

                logger.info(f"Loaded preferences for {len(self.user_preferences_cache)} users")
            else:
                logger.debug(f"Backend returned status {response.status_code} for user preferences")

        except Exception as e:
            logger.debug(f"Could not load user preferences: {e}")



    async def _initialize_recommendation_models(self):
        """Initialize recommendation models with loaded data"""
        try:
            # Initialize content-based filtering with loaded preferences
            if self.user_preferences_cache:
                for user_id, prefs in self.user_preferences_cache.items():
                    # Build user interaction profiles from stored preferences
                    if prefs.get('liked_boats'):
                        for boat_data in prefs['liked_boats']:
                            if isinstance(boat_data, dict):
                                self.user_interactions[user_id].append({
                                    'type': 'preference_import',
                                    'boat_data': boat_data,
                                    'timestamp': datetime.now(timezone.utc).isoformat(),
                                    'score': 1.0
                                })

            # Initialize search pattern index from loaded history
            if self.search_analytics['total_searches'] > 0:
                # Pre-compute popular search term weights for hybrid recommendations
                total = self.search_analytics['total_searches']
                top_terms = self.search_analytics['popular_search_terms'].most_common(100)
                for term, count in top_terms:
                    self.search_patterns['global'][term] = count / total

            logger.info(
                f"Recommendation models initialized with "
                f"{len(self.user_preferences_cache)} user profiles and "
                f"{self.search_analytics['total_searches']} search history entries"
            )
        except Exception as e:
            logger.error(f"Failed to initialize recommendation models: {e}")
    

    
    async def _build_search_indexes(self):
        """Build search indexes for performance - currently a no-op until vector search is configured"""
        # Search indexes require a configured vector service (Qdrant).
        # Without it, searches fall back to in-memory filtering.
        if self.vector_service:
            logger.debug("Search indexes: vector service available, indexes managed by Qdrant")
        else:
            logger.debug("Search indexes: no vector service configured, using in-memory filtering")



    async def _load_market_trends(self):
        """Load market trends from market intelligence analyzer if available"""
        try:
            if self.market_intelligence:
                status = await self.market_intelligence.get_system_status()
                if status.get('status') == health_status.Healthy and status.get('capabilities', {}).get('historical_data_available', False):
                    logger.debug("Market trends available from market intelligence analyzer")
                else:
                    logger.debug("Market intelligence analyzer has no data yet - trends unavailable")
            else:
                logger.debug("No market intelligence analyzer configured - market trends unavailable")
        except Exception as e:
            logger.debug(f"Could not load market trends: {e}")
    


    async def _personalize_search_results(
        self,
        search_results: List[SearchResult],
        preferences: Dict[str, Any],
        context: SearchContext
    ) -> List[SearchResult]:
        """Personalize search results based on user preferences"""
        try:
            personalized_results = []
            
            for result in search_results:
                # Calculate personalization score
                personalization_score = await self._calculate_personalization_score(
                    result, preferences, context
                )
                
                # Adjust relevance based on personalization
                result.relevance_score = (result.relevance_score * 0.7) + (personalization_score * 0.3)
                
                # Add personalization reasons
                personalization_reasons = await self._generate_personalization_reasons(
                    result, preferences
                )
                result.recommendation_reasons.extend(personalization_reasons)
                
                personalized_results.append(result)
            
            return personalized_results
            
        except Exception as e:
            logger.error(f"Failed to personalize search results: {e}")
            return search_results


    
    async def _calculate_personalization_score(
        self,
        result: SearchResult,
        preferences: Dict[str, Any],
        context: SearchContext
    ) -> float:
        """Calculate personalization score for a search result"""
        try:
            score_components = []

            # Budget preference match (0-1 scale, weight: 0.30)
            budget_max = preferences.get('budget_max')
            budget_min = preferences.get('budget_min', 0)
            price = result.boat_data.get('price', 0)
            if budget_max and price > 0:
                if budget_min <= price <= budget_max:
                    budget_score = 1.0  # Perfect match
                elif price <= budget_max * 1.1:
                    budget_score = 0.8  # Slightly over
                elif price <= budget_max * 1.25:
                    budget_score = 0.5  # Moderately over
                elif price < budget_min:
                    budget_score = 0.7  # Under budget
                else:
                    budget_score = 0.2  # Too expensive
                score_components.append(('budget', budget_score, 0.30))

            # Boat type preference (0-1 scale, weight: 0.25)
            preferred_type = preferences.get('boat_type')
            boat_type = result.boat_data.get('boat_type', '')
            if preferred_type:
                if boat_type == preferred_type:
                    type_score = 1.0
                elif preferred_type.lower() in boat_type.lower() or boat_type.lower() in preferred_type.lower():
                    type_score = 0.7
                else:
                    type_score = 0.3
                score_components.append(('boat_type', type_score, 0.25))

            # Size preference (0-1 scale, weight: 0.20)
            preferred_size = preferences.get('size_preference')
            length = result.boat_data.get('length', 0)
            if preferred_size and length > 0:
                size_diff = abs(length - preferred_size)
                if size_diff <= 2:
                    size_score = 1.0
                elif size_diff <= 5:
                    size_score = 0.8
                elif size_diff <= 10:
                    size_score = 0.5
                else:
                    size_score = 0.3
                score_components.append(('size', size_score, 0.20))

            # Location preference (0-1 scale, weight: 0.15)
            preferred_location = preferences.get('location_preference')
            location = result.boat_data.get('location', '')
            if preferred_location and location:
                if preferred_location.lower() in location.lower():
                    location_score = 1.0
                else:
                    # Check if same state/region
                    location_parts = location.lower().split(',')
                    pref_parts = preferred_location.lower().split(',')
                    if any(part.strip() in location_parts for part in pref_parts):
                        location_score = 0.6
                    else:
                        location_score = 0.3
                score_components.append(('location', location_score, 0.15))

            # Condition preference (0-1 scale, weight: 0.10)
            preferred_condition = preferences.get('condition_preference')
            condition = result.boat_data.get('condition', '')
            if preferred_condition and condition:
                if preferred_condition.lower() in condition.lower():
                    condition_score = 1.0
                else:
                    condition_score = 0.5
                score_components.append(('condition', condition_score, 0.10))

            # Calculate weighted average
            if score_components:
                weighted_sum = sum(score * weight for _, score, weight in score_components)
                total_weight = sum(weight for _, _, weight in score_components)
                final_score = weighted_sum / total_weight if total_weight > 0 else 0.5
            else:
                # No preferences provided, use neutral score
                final_score = 0.5

            return max(0.0, min(1.0, final_score))
        except Exception as e:
            logger.error(f"Failed to calculate personalization score: {e}")
            # Fallback: simple budget check
            budget_max = preferences.get('budget_max')
            price = result.boat_data.get('price', 0)
            if budget_max and price > 0:
                return 1.0 if price <= budget_max else 0.3
            return 0.5
    

    
    async def _generate_personalization_reasons(
        self, 
        result: SearchResult, 
        preferences: Dict[str, Any]
    ) -> List[str]:
        """Generate reasons for personalization"""
        reasons = []
        
        try:
            # Budget match
            budget_max = preferences.get('budget_max')
            if budget_max:
                price = result.boat_data.get('price', 0)
                if price <= budget_max:
                    reasons.append("Within your budget")
            
            # Type match
            preferred_type = preferences.get('boat_type')
            if preferred_type and result.boat_data.get('boat_type') == preferred_type:
                reasons.append(f"Matches your preferred type: {preferred_type}")
            
            # Size match
            preferred_size = preferences.get('size_preference')
            if preferred_size:
                length = result.boat_data.get('length', 0)
                if abs(length - preferred_size) <= 5:
                    reasons.append("Close to your preferred size")
            
        except Exception as e:
            logger.error(f"Failed to generate personalization reasons: {e}")
        
        return reasons
    

    
    async def _identify_personalization_factors(
        self, 
        request: RecommendationRequest, 
        recommendations: List[SearchResult]
    ) -> List[str]:
        """Identify factors that influenced personalization"""
        factors = []
        
        try:
            if request.budget_range:
                factors.append("budget_preference")
            
            if request.location_preference:
                factors.append("location_preference")
            
            if request.user_preferences.get('boat_type'):
                factors.append("boat_type_preference")
            
            if request.user_preferences.get('size_preference'):
                factors.append("size_preference")
            
            return factors
        except Exception as e:
            logger.error(f"Failed to identify personalization factors: {e}")
            return []
    

    
    async def _learn_from_recommendation_generation(
        self, 
        request: RecommendationRequest, 
        result: RecommendationResult
    ):
        """Learn from recommendation generation for future improvements"""
        try:
            if self.learning_system:
                learning_data = {
                    'request': {
                        'type': request.recommendation_type.value,
                        'context': request.context.value,
                        'preferences': request.user_preferences
                    },
                    'result': {
                        'count': len(result.recommendations),
                        'confidence': result.confidence_score,
                        'success': len(result.recommendations) > 0
                    }
                }
                
                await self.learning_system.learn_from_recommendation_session(learning_data)
        except Exception as e:
            logger.error(f"Failed to learn from recommendation generation: {e}")
    

    
    async def _learn_from_user_interaction(self, user_id: str, interaction: Dict[str, Any]):
        """Learn from user interaction - EXTENDED for recommendation feedback"""
        try:
            interaction_type = interaction.get('type', '')

            # Handle recommendation-specific feedback (CRITICAL for adaptive learning)
            if interaction_type.startswith('recommendation_'):
                await self._process_recommendation_feedback(user_id, interaction)
                return

            # Handle feedback pattern analysis (system-generated)
            if interaction_type == 'feedback_pattern_analysis':
                await self._process_feedback_pattern_analysis(user_id, interaction)
                return

            # Update search patterns
            if interaction_type == 'search':
                search_data = interaction['data']
                self.search_patterns[user_id]['recent_searches'] = \
                    self.search_patterns[user_id].get('recent_searches', [])[-9:] + [search_data]

            # Update preference learning
            if interaction_type == 'boat_view':
                boat_data = interaction['data']
                self._update_preference_learning(user_id, boat_data)

        except Exception as e:
            logger.error(f"Failed to learn from user interaction: {e}")



    async def _process_recommendation_feedback(self, user_id: str, interaction: Dict[str, Any]):
        """
        Process recommendation-specific feedback for learning.
        This is CRITICAL for the adaptive learning feedback loop.

        Handles interaction types:
        - recommendation_click: User clicked on a recommendation
        - recommendation_like: User liked a recommendation
        - recommendation_view: User viewed a recommendation
        - recommendation_impression: Recommendation was shown
        - recommendation_positive_feedback: Explicit positive feedback
        - recommendation_negative_feedback: Explicit negative feedback
        - recommendation_neutral_feedback: Neutral feedback
        """
        try:
            interaction_type = interaction.get('type', '')
            data = interaction.get('data', {})

            logger.debug(f"Processing recommendation feedback for user {user_id}: {interaction_type}")

            # Extract feedback signals from interaction data
            user_feedback_score = data.get('user_feedback_score', 0)
            is_clicked = data.get('is_clicked', False)
            is_liked = data.get('is_liked', False)
            is_viewed = data.get('is_viewed', False)
            boat_listing_id = data.get('boat_listing_id')
            relevance_score = data.get('relevance_score', 0)
            ranking_position = data.get('ranking_position', 0)

            # Calculate composite feedback signal (-1 to 1 scale)
            feedback_signal = 0.0

            # Explicit feedback has highest weight
            if interaction_type == 'recommendation_positive_feedback':
                feedback_signal = 0.8
            elif interaction_type == 'recommendation_negative_feedback':
                feedback_signal = -0.8
            elif interaction_type == 'recommendation_neutral_feedback':
                feedback_signal = 0.0
            else:
                # Calculate from interaction data
                if user_feedback_score > 0:
                    feedback_signal += 0.4  # Positive explicit feedback
                elif user_feedback_score < 0:
                    feedback_signal -= 0.4  # Negative explicit feedback

                if is_clicked:
                    feedback_signal += 0.25  # Click indicates interest

                if is_liked:
                    feedback_signal += 0.25  # Like indicates strong interest

                if is_viewed and not is_clicked:
                    # Viewed but not clicked might indicate mild interest or good impression
                    feedback_signal += 0.05

            # Adjust based on ranking position (top positions not clicked = worse signal)
            if ranking_position > 0 and ranking_position <= 3 and not is_clicked:
                feedback_signal -= 0.1  # Top 3 not clicked suggests poor match

            # Store interaction in user interaction history
            if user_id not in self.user_interactions:
                self.user_interactions[user_id] = []

            self.user_interactions[user_id].append({
                'type': interaction_type,
                'boat_listing_id': boat_listing_id,
                'feedback_signal': feedback_signal,
                'is_clicked': is_clicked,
                'is_liked': is_liked,
                'relevance_score': relevance_score,
                'timestamp': interaction.get('timestamp', datetime.now(timezone.utc).isoformat())
            })

            # Trim interaction history to last 100 interactions per user
            self.user_interactions[user_id] = self.user_interactions[user_id][-100:]

            # Update user preferences based on feedback signal
            if boat_listing_id and feedback_signal != 0:
                await self._update_preference_from_feedback(user_id, boat_listing_id, feedback_signal, data)

            # Update recommendation analytics
            self._update_recommendation_analytics(interaction_type, feedback_signal)

            logger.debug(
                f"Recommendation feedback processed: user={user_id}, type={interaction_type}, "
                f"signal={feedback_signal:.2f}, boat={boat_listing_id}"
            )

        except Exception as e:
            logger.error(f"Failed to process recommendation feedback: {e}")



    async def _update_preference_from_feedback(
        self,
        user_id: str,
        boat_listing_id: int,
        feedback_signal: float,
        interaction_data: Dict[str, Any]
    ):
        """
        Update user preferences based on feedback signal from recommendation interaction.
        This enables the system to learn what the user likes/dislikes.
        """
        try:
            # Initialize user preferences if not exists
            if user_id not in self.user_preferences_cache:
                self.user_preferences_cache[user_id] = {
                    'preference_weights': {},
                    'liked_boat_ids': [],
                    'disliked_boat_ids': [],
                    'interaction_count': 0,
                    'positive_feedback_count': 0,
                    'negative_feedback_count': 0,
                    'last_updated': None
                }

            prefs = self.user_preferences_cache[user_id]
            prefs['interaction_count'] += 1
            prefs['last_updated'] = datetime.now(timezone.utc).isoformat()

            # Track liked/disliked boats
            if feedback_signal > 0.3:
                if boat_listing_id not in prefs['liked_boat_ids']:
                    prefs['liked_boat_ids'].append(boat_listing_id)
                    prefs['liked_boat_ids'] = prefs['liked_boat_ids'][-50:]  # Keep last 50
                prefs['positive_feedback_count'] += 1
            elif feedback_signal < -0.3:
                if boat_listing_id not in prefs['disliked_boat_ids']:
                    prefs['disliked_boat_ids'].append(boat_listing_id)
                    prefs['disliked_boat_ids'] = prefs['disliked_boat_ids'][-50:]  # Keep last 50
                prefs['negative_feedback_count'] += 1

            # Update preference weights based on boat attributes in interaction data
            # This helps the system learn which attributes the user prefers
            preference_attributes = [
                'boat_type', 'make', 'condition', 'price_range',
                'length_range', 'year_range', 'location'
            ]

            for attr in preference_attributes:
                attr_value = interaction_data.get(attr)
                if attr_value is not None:
                    weight_key = f"{attr}:{attr_value}"
                    current_weight = prefs['preference_weights'].get(weight_key, 0.0)
                    # Exponential moving average for learning rate
                    learning_rate = 0.1
                    new_weight = current_weight + learning_rate * feedback_signal
                    # Clamp to reasonable range
                    prefs['preference_weights'][weight_key] = max(-2.0, min(2.0, new_weight))

            logger.debug(
                f"Updated preferences for user {user_id}: "
                f"liked={len(prefs['liked_boat_ids'])}, "
                f"disliked={len(prefs['disliked_boat_ids'])}, "
                f"total_interactions={prefs['interaction_count']}"
            )

        except Exception as e:
            logger.error(f"Failed to update preferences from feedback: {e}")



    def _update_recommendation_analytics(self, interaction_type: str, feedback_signal: float):
        """Update recommendation analytics from feedback"""
        try:
            # Update click tracking
            if interaction_type == 'recommendation_click':
                self.search_analytics['recommendation_clicks'] += 1

            # Track feedback signals for computing success rate
            if not hasattr(self, '_recommendation_feedback_signals'):
                self._recommendation_feedback_signals = []

            self._recommendation_feedback_signals.append(feedback_signal)
            # Keep last 1000 signals
            self._recommendation_feedback_signals = self._recommendation_feedback_signals[-1000:]

            # Calculate recommendation success rate (positive signals / total)
            if self._recommendation_feedback_signals:
                positive_count = sum(1 for s in self._recommendation_feedback_signals if s > 0)
                self.search_analytics['recommendation_success_rate'] = (
                    positive_count / len(self._recommendation_feedback_signals)
                )

        except Exception as e:
            logger.error(f"Failed to update recommendation analytics: {e}")



    async def _process_feedback_pattern_analysis(self, user_id: str, interaction: Dict[str, Any]):
        """
        Process system-generated feedback pattern analysis.
        This is sent periodically by FeedbackLearningJob.AnalyzeFeedbackPatternsAsync.
        """
        try:
            data = interaction.get('data', {})

            recommendation_type = data.get('recommendation_type', '')
            click_rate = data.get('click_rate', 0)
            positive_rate = data.get('positive_rate', 0)
            avg_relevance = data.get('avg_relevance', 0)
            avg_effectiveness = data.get('avg_effectiveness', 0)

            logger.info(
                f"Received feedback pattern analysis for {recommendation_type}: "
                f"click_rate={click_rate:.1f}%, positive_rate={positive_rate:.1f}%, "
                f"avg_relevance={avg_relevance:.2f}, avg_effectiveness={avg_effectiveness:.2f}"
            )

            # Store pattern analysis for model tuning decisions
            if not hasattr(self, '_pattern_analysis_history'):
                self._pattern_analysis_history = []

            self._pattern_analysis_history.append({
                'recommendation_type': recommendation_type,
                'click_rate': click_rate,
                'positive_rate': positive_rate,
                'avg_relevance': avg_relevance,
                'avg_effectiveness': avg_effectiveness,
                'analysis_date': data.get('analysis_date', datetime.now(timezone.utc).isoformat())
            })

            # Keep last 100 pattern analyses
            self._pattern_analysis_history = self._pattern_analysis_history[-100:]

        except Exception as e:
            logger.error(f"Failed to process feedback pattern analysis: {e}")
    

    
    async def _update_user_preferences(self, user_id: str, interaction: Dict[str, Any]):
        """Update user preferences based on interaction"""
        try:
            if user_id not in self.user_preferences_cache:
                self.user_preferences_cache[user_id] = {}
            
            preferences = self.user_preferences_cache[user_id]
            
            # Learn from boat views
            if interaction['type'] == 'boat_view':
                boat_data = interaction['data']
                
                # Update boat type preference
                boat_type = boat_data.get('boat_type')
                if boat_type:
                    preferences['preferred_types'] = preferences.get('preferred_types', [])
                    if boat_type not in preferences['preferred_types']:
                        preferences['preferred_types'].append(boat_type)
                
                # Update price range preference
                price = boat_data.get('price')
                if price:
                    prices = preferences.get('viewed_prices', [])
                    prices.append(price)
                    preferences['viewed_prices'] = prices[-10:]  # Keep last 10
                    
                    # Calculate preferred price range
                    if len(prices) >= 3:
                        preferences['price_range_preference'] = {
                            'min': min(prices),
                            'max': max(prices),
                            'average': sum(prices) / len(prices)
                        }
        except Exception as e:
            logger.error(f"Failed to update user preferences: {e}")
    

    
    def _update_preference_learning(self, user_id: str, boat_data: Dict[str, Any]):
        """Update preference learning data"""
        try:
            if user_id not in self.preference_learning:
                self.preference_learning[user_id] = {
                    'boat_types': Counter(),
                    'price_ranges': [],
                    'makes': Counter(),
                    'features': Counter()
                }
            
            learning_data = self.preference_learning[user_id]
            
            # Track boat type preferences
            boat_type = boat_data.get('boat_type')
            if boat_type:
                learning_data['boat_types'][boat_type] += 1
            
            # Track make preferences
            make = boat_data.get('make')
            if make:
                learning_data['makes'][make] += 1
            
            # Track feature preferences
            features = boat_data.get('features', [])
            if isinstance(features, list):
                for feature in features:
                    learning_data['features'][feature] += 1
            
        except Exception as e:
            logger.error(f"Failed to update preference learning: {e}")
    
    # Generate API methods for external access
    
