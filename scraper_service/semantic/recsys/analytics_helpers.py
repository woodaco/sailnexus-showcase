"""Search analytics, insights and market-summary helpers mixin

Auto-extracted from semantic_search_recommendation_engine.py during the
P5 large-file split. Behavior is unchanged; this module exists so the
SemanticSearchRecommendationEngine class can be assembled from focused
mixins instead of one 2.9k-line file.
"""

from __future__ import annotations

import logging
from collections import Counter
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional, Tuple, TYPE_CHECKING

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
    SearchContext,
)


class AnalyticsMixin:
    """Search insights, market summary, investment scoring, and analytics tracking."""


    async def _generate_search_insights(
        self,
        search_results: List[SearchResult],
        query: SearchQuery
    ) -> Dict[str, Any]:
        """Generate insights about the search results"""
        try:
            if not search_results:
                return {
                    'message': 'No results found',
                    'suggestions': ['Try broader search terms', 'Check spelling', 'Adjust filters']
                }
            
            insights = {
                'result_summary': {
                    'total_results': len(search_results),
                    'avg_relevance': sum(r.relevance_score for r in search_results) / len(search_results),
                    'price_range': await self._calculate_price_range(search_results)
                },
                'search_quality': await self._assess_search_quality(search_results, query),
                'market_insights': await self._generate_market_insights(search_results),
                'recommendations': await self._generate_search_recommendations(search_results, query)
            }
            
            return insights
            
        except Exception as e:
            logger.error(f"Failed to generate search insights: {e}")
            return {'error': str(e)}



    async def _generate_search_suggestions(
        self,
        query: SearchQuery,
        search_results: List[SearchResult]
    ) -> List[str]:
        """Generate search suggestions based on query and results"""
        try:
            suggestions = []
            
            # Suggest related terms
            if len(search_results) < 5:
                suggestions.extend([
                    f"Try '{query.query_text} similar boats'",
                    f"Search for '{query.query_text} alternatives'",
                    f"Look for '{query.query_text} in different price range'"
                ])
            
            # Suggest refinements based on results
            if search_results:
                common_types = await self._extract_common_boat_types(search_results)
                suggestions.extend([f"Refine to {boat_type}" for boat_type in common_types[:3]])
            
            return suggestions[:5]  # Limit to 5 suggestions
            
        except Exception as e:
            logger.error(f"Failed to generate search suggestions: {e}")
            return []



    async def _generate_market_summary(
        self,
        search_results: List[SearchResult]
    ) -> Dict[str, Any]:
        """Generate market summary from search results"""
        try:
            if not search_results:
                return {}
                
            prices = [self._extract_price_from_result(result) for result in search_results]
            prices = [p for p in prices if p is not None]
            
            summary = {
                'price_statistics': {
                    'min': min(prices) if prices else 0,
                    'max': max(prices) if prices else 0,
                    'average': sum(prices) / len(prices) if prices else 0,
                    'median': sorted(prices)[len(prices)//2] if prices else 0
                },
                'geographic_distribution': await self._analyze_geographic_distribution(search_results),
                'condition_breakdown': await self._analyze_condition_breakdown(search_results),
                'market_activity': await self._assess_market_activity(search_results)
            }
            
            return summary
            
        except Exception as e:
            logger.error(f"Failed to generate market summary: {e}")
            return {}



    async def _generate_related_searches(
        self,
        query: SearchQuery
    ) -> List[str]:
        """Generate related search queries"""
        try:
            related_searches = []
            
            # Add semantic variations
            base_terms = query.query_text.split()
            for term in base_terms:
                related_searches.extend([
                    f"{term} boats for sale",
                    f"best {term} under budget",
                    f"{term} market trends"
                ])
            
            # Add context-specific searches
            if query.context == SearchContext.BUYER:
                related_searches.extend([
                    f"financing options {query.query_text}",
                    f"inspection checklist {query.query_text}"
                ])
            elif query.context == SearchContext.INVESTOR:
                related_searches.extend([
                    f"investment potential {query.query_text}",
                    f"market analysis {query.query_text}"
                ])
            
            return list(set(related_searches))[:8]  # Remove duplicates and limit
            
        except Exception as e:
            logger.error(f"Failed to generate related searches: {e}")
            return []



    async def _update_search_analytics(
        self,
        query: SearchQuery,
        response: Dict[str, Any],
        processing_time: float
    ):
        """Update search analytics metrics"""
        try:
            self.search_analytics['total_searches'] += 1
            
            if response.get('total_results', 0) > 0:
                self.search_analytics['successful_searches'] += 1
            
            # Update average response time
            current_avg = self.search_analytics['avg_response_time_ms']
            total_searches = self.search_analytics['total_searches']
            self.search_analytics['avg_response_time_ms'] = (
                (current_avg * (total_searches - 1)) + processing_time
            ) / total_searches
            
            # Track popular search terms
            self.search_analytics['popular_search_terms'][query.query_text] += 1
            
            # Update success rate
            self.search_analytics['search_success_rate'] = (
                self.search_analytics['successful_searches'] / 
                max(1, self.search_analytics['total_searches'])
            )
            
        except Exception as e:
            logger.error(f"Failed to update search analytics: {e}")
    
    # Additional helper methods for complete implementation
    

    
    # Additional helper methods for complete implementation
    
    async def _get_market_analysis_for_item(self, boat_data: Dict[str, Any]) -> Dict[str, Any]:
        """Get market analysis for a specific boat item"""
        try:
            # Price analysis
            price = boat_data.get('price', 0)
            market_analysis = {
                'price_position': 'unknown',
                'market_value': price,
                'price_trend': 'stable',
                'demand_level': 'medium'
            }
            
            if self.market_intelligence:
                # Get detailed market analysis from market intelligence service
                detailed_analysis = await self.market_intelligence.analyze_single_item(boat_data)
                market_analysis.update(detailed_analysis)
            
            return market_analysis
        except Exception as e:
            logger.error(f"Failed to get market analysis: {e}")
            return {}
    

    
    async def _calculate_investment_score(self, boat_data: Dict[str, Any]) -> float:
        """Calculate investment score for a boat"""
        try:
            score_components = []

            # Age factor (0-1 scale)
            year = boat_data.get('year', 2000)
            current_year = datetime.now(timezone.utc).year
            age = current_year - year
            age_score = max(0.0, min(1.0, 1.0 - (age / 50.0)))  # Normalized by 50 years
            score_components.append(age_score * 0.25)

            # Condition factor (0-1 scale)
            condition = boat_data.get('condition', 'unknown').lower()
            condition_score = 0.5
            if 'excellent' in condition or 'new' in condition:
                condition_score = 1.0
            elif 'good' in condition or 'very good' in condition:
                condition_score = 0.8
            elif 'fair' in condition:
                condition_score = 0.6
            elif 'poor' in condition or 'project' in condition:
                condition_score = 0.2
            score_components.append(condition_score * 0.30)

            # Brand reputation factor (0-1 scale)
            make = boat_data.get('make', '').lower()
            premium_brands = ['beneteau', 'jeanneau', 'catalina', 'hunter', 'pearson', 'hallberg-rassy']
            brand_score = 0.8 if make in premium_brands else 0.6
            score_components.append(brand_score * 0.15)

            # Price to market value ratio (0-1 scale)
            price = boat_data.get('price', 0)
            market_analysis = boat_data.get('market_analysis', {})
            market_value = market_analysis.get('market_value', price)
            if market_value > 0 and price > 0:
                price_ratio = price / market_value
                # Lower price relative to market value = better investment
                price_score = max(0.0, min(1.0, 2.0 - price_ratio))  # Inverted ratio
                score_components.append(price_score * 0.20)
            else:
                score_components.append(0.5 * 0.20)

            # Equipment and features value (0-1 scale)
            features = boat_data.get('features', [])
            if isinstance(features, list):
                valuable_features = ['gps', 'autopilot', 'radar', 'solar', 'wind generator', 'liferaft']
                feature_count = sum(1 for f in features if any(vf in str(f).lower() for vf in valuable_features))
                feature_score = min(1.0, feature_count / 5.0)  # Normalized by 5 features
            else:
                feature_score = 0.5
            score_components.append(feature_score * 0.10)

            # Overall investment score
            final_score = sum(score_components)

            return max(0.0, min(1.0, final_score))
        except Exception as e:
            logger.error(f"Failed to calculate investment score: {e}")
            # Fallback to basic calculation
            year = boat_data.get('year', 2000)
            age = datetime.now(timezone.utc).year - year
            return max(0.0, min(1.0, 1.0 - (age / 50.0)))
    

    
    async def _assess_investment_risk(self, boat_data: Dict[str, Any]) -> Dict[str, Any]:
        """Assess investment risk for a boat"""
        try:
            risk_assessment = {
                'overall_risk': 'medium',
                'market_risk': 'medium',
                'liquidity_risk': 'medium',
                'condition_risk': 'medium',
                'factors': []
            }
            
            # Age risk
            year = boat_data.get('year', 2000)
            if year < 1990:
                risk_assessment['factors'].append('High age increases maintenance risk')
                risk_assessment['overall_risk'] = 'high'
            
            # Price risk
            price = boat_data.get('price', 0)
            if price > 500000:
                risk_assessment['factors'].append('High value increases market volatility')
                risk_assessment['market_risk'] = 'high'
            
            return risk_assessment
        except Exception as e:
            logger.error(f"Failed to assess investment risk: {e}")
            return {'overall_risk': 'unknown'}
    

    
    async def _calculate_price_range(self, search_results: List[SearchResult]) -> Dict[str, float]:
        """Calculate price range from search results"""
        try:
            prices = [self._extract_price_from_result(result) for result in search_results]
            prices = [p for p in prices if p is not None]
            
            if not prices:
                return {'min': 0, 'max': 0, 'average': 0}
            
            return {
                'min': min(prices),
                'max': max(prices),
                'average': sum(prices) / len(prices)
            }
        except Exception as e:
            logger.error(f"Failed to calculate price range: {e}")
            return {'min': 0, 'max': 0, 'average': 0}
    

    
    def _extract_price_from_result(self, result: SearchResult) -> Optional[float]:
        """Extract price from search result"""
        try:
            price = result.boat_data.get('price')
            if price is None:
                price = result.boat_data.get('asking_price')
            
            if isinstance(price, str):
                # Clean price string
                clean_price = ''.join(c for c in price if c.isdigit() or c == '.')
                return float(clean_price) if clean_price else None
            
            return float(price) if price else None
        except (ValueError, TypeError):
            return None
    

    
    async def _assess_search_quality(self, search_results: List[SearchResult], query: SearchQuery) -> Dict[str, Any]:
        """Assess the quality of search results"""
        try:
            if not search_results:
                return {'quality': 'poor', 'score': 0.0}
            
            # Calculate average relevance
            avg_relevance = sum(r.relevance_score for r in search_results) / len(search_results)
            
            # Assess diversity
            types = set(r.boat_data.get('boat_type', 'unknown') for r in search_results)
            diversity_score = min(1.0, len(types) / 5.0)  # Max diversity at 5 different types
            
            # Overall quality score
            quality_score = (avg_relevance * 0.7) + (diversity_score * 0.3)
            
            quality_grade = 'excellent' if quality_score > 0.8 else \
                           'good' if quality_score > 0.6 else \
                           'fair' if quality_score > 0.4 else 'poor'
            
            return {
                'quality': quality_grade,
                'score': quality_score,
                'avg_relevance': avg_relevance,
                'diversity_score': diversity_score,
                'result_count': len(search_results)
            }
        except Exception as e:
            logger.error(f"Failed to assess search quality: {e}")
            return {'quality': 'unknown', 'score': 0.0}
    

    
    async def _generate_market_insights(self, search_results: List[SearchResult]) -> Dict[str, Any]:
        """Generate market insights from search results"""
        try:
            insights = {}
            
            if not search_results:
                return insights
            
            # Price insights
            prices = [self._extract_price_from_result(r) for r in search_results]
            prices = [p for p in prices if p is not None]
            
            if prices:
                insights['price_insights'] = {
                    'average_price': sum(prices) / len(prices),
                    'price_spread': max(prices) - min(prices),
                    'affordable_options': len([p for p in prices if p < 100000]),
                    'luxury_options': len([p for p in prices if p > 500000])
                }
            
            # Type distribution
            types = [r.boat_data.get('boat_type', 'unknown') for r in search_results]
            type_counts = Counter(types)
            insights['type_distribution'] = dict(type_counts.most_common(5))
            
            return insights
        except Exception as e:
            logger.error(f"Failed to generate market insights: {e}")
            return {}
    

    
    async def _generate_search_recommendations(
        self, 
        search_results: List[SearchResult], 
        query: SearchQuery
    ) -> List[str]:
        """Generate search recommendations based on results"""
        try:
            recommendations = []
            
            if not search_results:
                recommendations.extend([
                    "Try broader search terms",
                    "Check spelling and filters",
                    "Consider expanding your search criteria"
                ])
            elif len(search_results) < 5:
                recommendations.extend([
                    "Consider widening your price range",
                    "Try searching in nearby locations",
                    "Look at similar boat types"
                ])
            else:
                recommendations.extend([
                    "Results look good - consider setting up price alerts",
                    "Save your search for future updates",
                    "Compare similar boats for best value"
                ])
            
            return recommendations
        except Exception as e:
            logger.error(f"Failed to generate search recommendations: {e}")
            return []
    

    
    async def _extract_common_boat_types(self, search_results: List[SearchResult]) -> List[str]:
        """Extract common boat types from search results"""
        try:
            types = [r.boat_data.get('boat_type', '') for r in search_results]
            type_counts = Counter(types)
            return [t for t, count in type_counts.most_common(3) if t]
        except Exception as e:
            logger.error(f"Failed to extract common boat types: {e}")
            return []
    

    
    async def _analyze_geographic_distribution(self, search_results: List[SearchResult]) -> Dict[str, Any]:
        """Analyze geographic distribution of search results"""
        try:
            locations = [r.boat_data.get('location', 'unknown') for r in search_results]
            location_counts = Counter(locations)
            
            return {
                'top_locations': dict(location_counts.most_common(5)),
                'geographic_spread': len(set(locations)),
                'total_locations': len(locations)
            }
        except Exception as e:
            logger.error(f"Failed to analyze geographic distribution: {e}")
            return {}
    

    
    async def _analyze_condition_breakdown(self, search_results: List[SearchResult]) -> Dict[str, Any]:
        """Analyze condition breakdown of search results"""
        try:
            conditions = [r.boat_data.get('condition', 'unknown') for r in search_results]
            condition_counts = Counter(conditions)
            
            return {
                'condition_distribution': dict(condition_counts),
                'excellent_count': condition_counts.get('excellent', 0),
                'good_count': condition_counts.get('good', 0),
                'fair_count': condition_counts.get('fair', 0)
            }
        except Exception as e:
            logger.error(f"Failed to analyze condition breakdown: {e}")
            return {}
    

    
    async def _assess_market_activity(self, search_results: List[SearchResult]) -> Dict[str, Any]:
        """Assess market activity from search results"""
        try:
            return {
                'total_listings': len(search_results),
                'activity_level': 'high' if len(search_results) > 50 else 'medium' if len(search_results) > 20 else 'low',
                'market_health': 'good' if len(search_results) > 10 else 'limited'
            }
        except Exception as e:
            logger.error(f"Failed to assess market activity: {e}")
            return {}
    
    # Hybrid search helper methods



    # Market search helper methods (used when market_intelligence is available)

    async def _extract_market_criteria(self, query: SearchQuery) -> Dict[str, Any]:
        """Extract market criteria from a search query for market-based search"""
        criteria = {
            'query_text': query.query_text,
            'context': query.context.value,
        }

        # Extract price-related criteria from filters
        if query.filters.get('min_price'):
            criteria['min_price'] = query.filters['min_price']
        if query.filters.get('max_price'):
            criteria['max_price'] = query.filters['max_price']
        if query.filters.get('boat_type'):
            criteria['boat_type'] = query.filters['boat_type']
        if query.filters.get('location'):
            criteria['location'] = query.filters['location']

        # Add context-specific criteria
        if query.context == SearchContext.INVESTOR:
            criteria['focus'] = 'investment_value'
        elif query.context == SearchContext.BUYER:
            criteria['focus'] = 'purchase_value'
        elif query.context == SearchContext.DEALER:
            criteria['focus'] = 'resale_value'

        return criteria



    async def _get_market_data_for_search(
        self,
        market_criteria: Dict[str, Any]
    ) -> List[Dict[str, Any]]:
        """Get market data for search based on extracted criteria"""
        try:
            if not self.market_intelligence:
                return []

            # Use market intelligence to get relevant market data
            market_data = await self.market_intelligence.get_market_overview()
            items = market_data.get('listings', market_data.get('items', []))

            # Filter by criteria
            filtered_items = []
            for item in items:
                if market_criteria.get('min_price') and item.get('price', 0) < market_criteria['min_price']:
                    continue
                if market_criteria.get('max_price') and item.get('price', 0) > market_criteria['max_price']:
                    continue
                if market_criteria.get('boat_type') and item.get('boat_type', '').lower() != market_criteria['boat_type'].lower():
                    continue
                filtered_items.append(item)

            return filtered_items

        except Exception as e:
            logger.error(f"Failed to get market data for search: {e}")
            return []



    async def _score_items_by_market_relevance(
        self,
        market_data: List[Dict[str, Any]],
        query: SearchQuery,
        market_criteria: Dict[str, Any]
    ) -> List[Tuple[Dict[str, Any], float]]:
        """Score items by market relevance based on query and criteria"""
        scored_items = []

        for item in market_data:
            score = 0.5  # Base score

            # Price positioning score
            market_analysis = item.get('market_analysis', {})
            price_position = market_analysis.get('price_position', 'unknown')
            if price_position == 'below_market':
                score += 0.2
            elif price_position == 'at_market':
                score += 0.1

            # Trend score
            trend = market_analysis.get('trend', 'stable')
            if trend in ('strong_up', 'moderate_up'):
                if query.context == SearchContext.INVESTOR:
                    score += 0.15
            elif trend in ('moderate_down', 'strong_down'):
                if query.context == SearchContext.BUYER:
                    score += 0.15  # Good buying opportunity

            # Demand level
            demand = market_analysis.get('demand_level', 'medium')
            if demand == 'high':
                score += 0.1

            scored_items.append((item, min(1.0, score)))

        # Sort by score descending
        scored_items.sort(key=lambda x: x[1], reverse=True)
        return scored_items



    def _generate_market_reasons(
        self,
        item: Dict[str, Any],
        market_criteria: Dict[str, Any]
    ) -> List[str]:
        """Generate market-based reasons for why an item was recommended"""
        reasons = []

        market_analysis = item.get('market_analysis', {})
        price_position = market_analysis.get('price_position', 'unknown')

        if price_position == 'below_market':
            reasons.append("Priced below market average")
        elif price_position == 'at_market':
            reasons.append("Priced at market average")

        demand = market_analysis.get('demand_level', '')
        if demand == 'high':
            reasons.append("High demand in this segment")

        trend = market_analysis.get('trend', '')
        if trend in ('strong_up', 'moderate_up'):
            reasons.append("Market trend is upward")
        elif trend in ('moderate_down', 'strong_down'):
            reasons.append("Market trend is downward - potential buying opportunity")

        if not reasons:
            reasons.append("Matches market criteria")

        return reasons

    # Additional recommendation helper methods

