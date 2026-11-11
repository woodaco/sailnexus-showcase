"""Investment opportunity: rating, scoring, price prediction, opportunity ID.

Owns the ``InvestmentOpportunity`` dataclass and investment/pricing logic.
"""

import logging
import time
import statistics
from dataclasses import dataclass
from datetime import datetime, timezone
from typing import Any, Dict, List

from utils.data_utils import extract_numeric_from_dict

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..market_intelligence_analyzer import (
    MarketSegment,
    InvestmentRating,
)


@dataclass
class InvestmentOpportunity:
    """Investment opportunity identification"""
    boat_id: str
    opportunity_type: str
    investment_rating: InvestmentRating
    potential_return_percent: float
    risk_factors: List[str]
    market_timing: str
    comparable_sales: List[Dict[str, Any]]
    recommendation_strength: float
    investment_horizon_days: int



class InvestmentOpportunityMixin:
    """Mixin providing methods that own this domain. See module docstring."""

    async def _identify_investment_opportunities(self, segmented_data: Dict) -> List[Dict[str, Any]]:
        """Identify investment opportunities across segments"""
        try:
            opportunities = []

            for segment, data in segmented_data.items():
                if not data:
                    continue

                prices = [self._extract_price(item) for item in data if self._extract_price(item)]
                if not prices:
                    continue

                median_price = statistics.median(prices)
                threshold = median_price * 0.8  # 20% below median

                for item in data:
                    price = self._extract_price(item)
                    if price is None or price <= 0:
                        continue

                    condition = item.get('condition', '').strip()
                    if price < threshold and condition in ('Good', 'Excellent'):
                        potential_savings = median_price - price
                        potential_return_pct = (potential_savings / price) * 100 if price > 0 else 0

                        opportunities.append({
                            'boat_id': item.get('id', 'unknown'),
                            'segment': segment.value if hasattr(segment, 'value') else str(segment),
                            'current_price': price,
                            'estimated_value': median_price,
                            'potential_savings': potential_savings,
                            'potential_return_pct': round(potential_return_pct, 2)
                        })

            # Sort by potential return descending
            opportunities.sort(key=lambda x: x['potential_return_pct'], reverse=True)

            self.intelligence_metrics['opportunities_identified'] = len(opportunities)
            return opportunities

        except Exception as e:
            logger.error(f"Error identifying investment opportunities: {e}")
            return []


    async def predict_boat_price(
        self,
        boat_data: Dict[str, Any],
        prediction_type: str = "market_value"
    ) -> Dict[str, Any]:
        """
        Predict boat price using multiple algorithms and market intelligence.
 
        Args:
        boat_data: Boat characteristics for prediction
        prediction_type: 'market_value', 'quick_sale', 'optimal_price'
        """
        try:
            start_time = time.time()
            
            # Extract boat characteristics
            make = boat_data.get('make', '').strip()
            model = boat_data.get('model', '').strip()
            year = boat_data.get('year', 0)
            length = float(boat_data.get('length', 0)) if boat_data.get('length') else 0
            condition = boat_data.get('condition', 'unknown').lower()
            location = boat_data.get('location', '').strip()
            
            if not all([make, model, year, length]):
                return {
                    'success': False,
                    'error': 'Insufficient boat data for prediction',
                    'required_fields': ['make', 'model', 'year', 'length']
                }
            
            # Get market segment
            segment = self._classify_market_segment_by_characteristics(boat_data)
            
            # Run multiple prediction algorithms
            predictions = {}
            
            # 1. Comparable Sales Analysis
            comparable_prediction = await self._predict_by_comparables(boat_data, segment)
            predictions['comparable_sales'] = comparable_prediction
            
            # 2. Market Trend Analysis
            trend_prediction = await self._predict_by_market_trends(boat_data, segment)
            predictions['market_trends'] = trend_prediction
            
            # 3. Depreciation Model
            depreciation_prediction = await self._predict_by_depreciation(boat_data, segment)
            predictions['depreciation_model'] = depreciation_prediction
            
            # 4. Semantic Similarity Prediction
            if self.vector_service:
                similarity_prediction = await self._predict_by_semantic_similarity(boat_data)
                predictions['semantic_similarity'] = similarity_prediction
            
            # 5. Regional Market Adjustment
            regional_prediction = await self._adjust_for_regional_market(boat_data, predictions)
            predictions['regional_adjusted'] = regional_prediction
            
            # Combine predictions using weighted ensemble
            final_prediction = self._combine_price_predictions(predictions, prediction_type)
            
            # Calculate confidence intervals
            confidence_intervals = self._calculate_price_confidence_intervals(predictions, final_prediction)
            
            # Generate market insights
            market_insights = await self._generate_price_insights(boat_data, predictions, final_prediction)
            
            processing_time = (time.time() - start_time) * 1000
            
            result = {
                'success': True,
                'prediction_type': prediction_type,
                'boat_characteristics': {
                    'make': make,
                    'model': model,
                    'year': year,
                    'length': length,
                    'condition': condition,
                    'location': location,
                    'market_segment': segment.value if segment else 'unknown'
                },
                'predicted_price': final_prediction['price'],
                'confidence_score': final_prediction['confidence'],
                'price_range': {
                    'low': confidence_intervals['low'],
                    'high': confidence_intervals['high'],
                    'confidence_level': confidence_intervals['confidence_level']
                },
                'algorithm_predictions': {
                    k: v['price'] for k, v in predictions.items() if v.get('success')
                },
                'market_insights': market_insights,
                'prediction_factors': final_prediction['factors'],
                'processing_time_ms': processing_time,
                'generated_at': datetime.now(timezone.utc).isoformat()
            }
            
            # Cache the prediction
            self._cache_price_prediction(boat_data, result)
            
            # Update metrics
            self.intelligence_metrics['total_analyses'] += 1
            
            logger.info(f"Price prediction completed: ${final_prediction['price']:,.0f} ({processing_time:.1f}ms)")
            
            return result
            
        except Exception as e:
            logger.error(f"Price prediction failed: {e}")
            return {
                'success': False,
                'error': str(e),
                'boat_data': boat_data
            }
    

    async def _predict_by_comparables(
        self,
        boat_data: Dict[str, Any],
        segment: MarketSegment
    ) -> Dict[str, Any]:
        """Predict price based on comparable sales"""
        try:
            make = boat_data.get('make', '').lower()
            model = boat_data.get('model', '').lower()
            year = boat_data.get('year', 0)
            length = float(boat_data.get('length', 0))
            
            # Find comparable boats
            comparables = []
            segment_data = self.market_data.get(segment, [])
            
            for boat in segment_data:
                try:
                    boat_make = boat.get('make', '').lower()
                    boat_model = boat.get('model', '').lower()
                    boat_year = boat.get('year', 0)
                    boat_length = float(boat.get('length', 0)) if boat.get('length') else 0
                    boat_price = float(boat.get('price', 0)) if boat.get('price') else 0
                    
                    if not all([boat_make, boat_model, boat_year, boat_length, boat_price]):
                        continue
                    
                    # Calculate similarity score
                    similarity_score = 0.0
                    
                    # Make/Model match (40% weight)
                    if boat_make == make and boat_model == model:
                        similarity_score += 0.4
                    elif boat_make == make:
                        similarity_score += 0.2
                    
                    # Year similarity (25% weight)
                    year_diff = abs(boat_year - year)
                    if year_diff <= 2:
                        similarity_score += 0.25
                    elif year_diff <= 5:
                        similarity_score += 0.15
                    elif year_diff <= 10:
                        similarity_score += 0.05
                    
                    # Length similarity (25% weight)
                    length_diff_percent = abs(boat_length - length) / length if length > 0 else 1
                    if length_diff_percent <= 0.05:  # Within 5%
                        similarity_score += 0.25
                    elif length_diff_percent <= 0.10:  # Within 10%
                        similarity_score += 0.15
                    elif length_diff_percent <= 0.20:  # Within 20%
                        similarity_score += 0.10
                    
                    # Condition similarity (10% weight)
                    boat_condition = boat.get('condition', 'unknown').lower()
                    target_condition = boat_data.get('condition', 'unknown').lower()
                    if boat_condition == target_condition:
                        similarity_score += 0.10
                    
                    # Only include boats with decent similarity
                    if similarity_score >= 0.3:
                        comparables.append({
                            'boat': boat,
                            'price': boat_price,
                            'similarity_score': similarity_score,
                            'price_per_foot': boat_price / boat_length if boat_length > 0 else 0
                        })
                
                except Exception:
                    continue
            
            if not comparables:
                return {
                    'success': False,
                    'error': 'No comparable boats found',
                    'method': 'comparable_sales'
                }
            
            # Sort by similarity and take top matches
            comparables.sort(key=lambda x: x['similarity_score'], reverse=True)
            top_comparables = comparables[:10]  # Use top 10 matches
            
            # Calculate weighted average price
            total_weight = sum(comp['similarity_score'] for comp in top_comparables)
            weighted_price = sum(
                comp['price'] * comp['similarity_score'] for comp in top_comparables
            ) / total_weight
            
            # Calculate confidence based on number and quality of comparables
            confidence = min(0.9, len(top_comparables) / 10 * 0.7 + 
                           (total_weight / len(top_comparables)) * 0.3)
            
            return {
                'success': True,
                'method': 'comparable_sales',
                'price': weighted_price,
                'confidence': confidence,
                'comparables_count': len(top_comparables),
                'avg_similarity': total_weight / len(top_comparables),
                'price_range': {
                    'min': min(comp['price'] for comp in top_comparables),
                    'max': max(comp['price'] for comp in top_comparables)
                }
            }
            
        except Exception as e:
            return {
                'success': False,
                'error': str(e),
                'method': 'comparable_sales'
            }
    

    async def _predict_by_market_trends(
        self,
        boat_data: Dict[str, Any],
        segment: MarketSegment
    ) -> Dict[str, Any]:
        """Predict price based on market trends"""
        try:
            year = boat_data.get('year', 0)
            current_year = datetime.now().year
            
            # Get historical price data for the segment
            if segment not in self.price_history or not self.price_history[segment]:
                return {
                    'success': False,
                    'error': 'Insufficient historical data',
                    'method': 'market_trends'
                }
            
            # Calculate trend factors
            price_history = self.price_history[segment]
            
            # Get base price from recent data
            recent_prices = [p['avg_price'] for p in price_history[-6:]]  # Last 6 periods
            base_price = statistics.mean(recent_prices) if recent_prices else 0
            
            if base_price <= 0:
                return {
                    'success': False,
                    'error': 'Invalid base price from trends',
                    'method': 'market_trends'
                }
            
            # Apply age depreciation
            age = current_year - year
            depreciation_factor = self._calculate_age_depreciation(age, segment)
            
            # Apply market trend adjustment
            if len(price_history) >= 2:
                trend_factor = price_history[-1]['avg_price'] / price_history[-2]['avg_price']
                trend_factor = max(0.7, min(1.3, trend_factor))  # Cap extreme trends
            else:
                trend_factor = 1.0
            
            # Apply seasonal adjustment
            seasonal_factor = self._get_seasonal_adjustment(segment)
            
            predicted_price = base_price * depreciation_factor * trend_factor * seasonal_factor
            
            # Confidence based on data quality and recency
            confidence = min(0.85, len(price_history) / 12 * 0.5 + 0.35)
            
            return {
                'success': True,
                'method': 'market_trends',
                'price': predicted_price,
                'confidence': confidence,
                'factors': {
                    'base_price': base_price,
                    'depreciation_factor': depreciation_factor,
                    'trend_factor': trend_factor,
                    'seasonal_factor': seasonal_factor,
                    'age_years': age
                },
                'data_points': len(price_history)
            }
            
        except Exception as e:
            return {
                'success': False,
                'error': str(e),
                'method': 'market_trends'
            }
    

    async def _predict_by_depreciation(
        self,
        boat_data: Dict[str, Any],
        segment: MarketSegment
    ) -> Dict[str, Any]:
        """Predict price using depreciation models"""
        try:
            year = boat_data.get('year', 0)
            make = boat_data.get('make', '').lower()
            current_year = datetime.now().year
            age = current_year - year
            
            if age < 0:
                age = 0  # Future boats treated as new
            
            # Get typical new boat price for this segment/make
            base_price = self._estimate_new_boat_price(boat_data, segment)
            
            if base_price <= 0:
                return {
                    'success': False,
                    'error': 'Could not estimate base price',
                    'method': 'depreciation_model'
                }
            
            # Apply depreciation curve based on segment and make
            depreciation_rate = self._get_depreciation_rate(segment, make)
            condition_factor = self._get_condition_factor(boat_data.get('condition', 'unknown'))
            
            # Calculate depreciated value
            if age <= 1:
                # New boats
                depreciation_factor = 1.0 - (depreciation_rate * 0.2)  # Initial depreciation
            else:
                # Used boats - exponential depreciation
                depreciation_factor = (1 - depreciation_rate) ** age
            
            # Apply condition adjustment
            predicted_price = base_price * depreciation_factor * condition_factor
            
            # Confidence decreases with age and uncertainty
            confidence = max(0.4, 0.9 - (age * 0.02))
            
            return {
                'success': True,
                'method': 'depreciation_model',
                'price': predicted_price,
                'confidence': confidence,
                'factors': {
                    'estimated_new_price': base_price,
                    'age_years': age,
                    'depreciation_rate': depreciation_rate,
                    'depreciation_factor': depreciation_factor,
                    'condition_factor': condition_factor
                }
            }
            
        except Exception as e:
            return {
                'success': False,
                'error': str(e),
                'method': 'depreciation_model'
            }
    

    async def _predict_by_semantic_similarity(self, boat_data: Dict[str, Any]) -> Dict[str, Any]:
        """Predict price using semantic similarity analysis"""
        try:
            if not self.vector_service:
                return {
                    'success': False,
                    'error': 'Vector service not available',
                    'method': 'semantic_similarity'
                }
            
            # Create text representation of the boat
            boat_text = self._create_boat_text_representation(boat_data)
            
            # Get embedding for the boat
            embedding = await self.vector_service.get_embedding(boat_text)
            if not embedding:
                return {
                    'success': False,
                    'error': 'Could not generate embedding',
                    'method': 'semantic_similarity'
                }
            
            # Search for similar boats in vector database
            similar_boats = await self.vector_service.search_similar_vectors(
                collection_name='sailboat_listings',
                query_vector=embedding,
                limit=20,
                threshold=0.7
            )
            
            if not similar_boats:
                return {
                    'success': False,
                    'error': 'No similar boats found',
                    'method': 'semantic_similarity'
                }
            
            # Extract prices and calculate weighted average
            valid_prices = []
            for similar_boat in similar_boats:
                try:
                    metadata = similar_boat.get('metadata', {})
                    price = float(metadata.get('price', 0))
                    similarity_score = similar_boat.get('score', 0)
                    
                    if price > 0 and similarity_score > 0.7:
                        valid_prices.append({
                            'price': price,
                            'similarity': similarity_score
                        })
                except Exception:
                    continue
            
            if not valid_prices:
                return {
                    'success': False,
                    'error': 'No valid price data from similar boats',
                    'method': 'semantic_similarity'
                }
            
            # Calculate weighted average price
            total_weight = sum(item['similarity'] for item in valid_prices)
            weighted_price = sum(
                item['price'] * item['similarity'] for item in valid_prices
            ) / total_weight
            
            # Confidence based on number of similar boats and average similarity
            avg_similarity = total_weight / len(valid_prices)
            confidence = min(0.85, len(valid_prices) / 20 * 0.6 + avg_similarity * 0.4)
            
            return {
                'success': True,
                'method': 'semantic_similarity',
                'price': weighted_price,
                'confidence': confidence,
                'similar_boats_count': len(valid_prices),
                'avg_similarity_score': avg_similarity,
                'price_range': {
                    'min': min(item['price'] for item in valid_prices),
                    'max': max(item['price'] for item in valid_prices)
                }
            }
            
        except Exception as e:
            return {
                'success': False,
                'error': str(e),
                'method': 'semantic_similarity'
            }
    

    def _combine_price_predictions(
        self,
        predictions: Dict[str, Dict[str, Any]],
        prediction_type: str
    ) -> Dict[str, Any]:
        """Combine multiple price predictions using weighted ensemble"""
        try:
            # Define weights for different prediction methods
            method_weights = {
                'comparable_sales': 0.35,
                'market_trends': 0.25,
                'depreciation_model': 0.20,
                'semantic_similarity': 0.15,
                'regional_adjusted': 0.05
            }
            
            # Adjust weights based on prediction type
            if prediction_type == "quick_sale":
                method_weights['market_trends'] += 0.1
                method_weights['comparable_sales'] -= 0.05
                method_weights['depreciation_model'] -= 0.05
            elif prediction_type == "optimal_price":
                method_weights['comparable_sales'] += 0.1
                method_weights['semantic_similarity'] += 0.05
                method_weights['market_trends'] -= 0.1
                method_weights['depreciation_model'] -= 0.05
            
            # Calculate weighted prediction
            valid_predictions = {
                method: pred for method, pred in predictions.items() 
                if pred.get('success') and pred.get('price', 0) > 0
            }
            
            if not valid_predictions:
                return {
                    'price': 0,
                    'confidence': 0,
                    'factors': ['No valid predictions available'],
                    'methods_used': []
                }
            
            # Calculate weighted average
            total_weight = 0
            weighted_sum = 0
            confidence_sum = 0
            
            for method, prediction in valid_predictions.items():
                weight = method_weights.get(method, 0.1)
                confidence = prediction.get('confidence', 0.5)
                
                # Adjust weight by confidence
                adjusted_weight = weight * confidence
                
                weighted_sum += prediction['price'] * adjusted_weight
                total_weight += adjusted_weight
                confidence_sum += confidence * weight
            
            if total_weight == 0:
                return {
                    'price': 0,
                    'confidence': 0,
                    'factors': ['No weighted predictions available'],
                    'methods_used': []
                }
            
            final_price = weighted_sum / total_weight
            final_confidence = confidence_sum / sum(method_weights[m] for m in valid_predictions.keys())
            
            # Apply prediction type adjustments
            if prediction_type == "quick_sale":
                final_price *= 0.85  # 15% discount for quick sale
            elif prediction_type == "optimal_price":
                final_price *= 1.05  # 5% premium for optimal listing
            
            return {
                'price': final_price,
                'confidence': min(0.95, final_confidence),
                'factors': [
                    f"Combined {len(valid_predictions)} prediction methods",
                    "Weighted by confidence scores",
                    f"Adjusted for {prediction_type} scenario"
                ],
                'methods_used': list(valid_predictions.keys()),
                'method_weights': {
                    method: method_weights.get(method, 0.1) 
                    for method in valid_predictions.keys()
                }
            }
            
        except Exception as e:
            logger.error(f"Error combining predictions: {e}")
            return {
                'price': 0,
                'confidence': 0,
                'factors': [f'Combination error: {str(e)}'],
                'methods_used': []
            }
    

    async def _find_comparable_boats(self, boat_specs: Dict, count: int) -> List[Dict]:
        """Find comparable boats for pricing analysis"""
        try:
            target_make = boat_specs.get('make', '').strip().lower()
            target_length = extract_numeric_from_dict(boat_specs, ['length', 'loa'])
            target_year = extract_numeric_from_dict(boat_specs, ['year', 'model_year'])

            if not target_make:
                return []

            scored_boats = []

            # Search ALL segments
            for segment, data in self.market_data.items():
                for boat in data:
                    boat_make = boat.get('make', '').strip().lower()
                    boat_length = extract_numeric_from_dict(boat, ['length', 'loa'])
                    boat_year = extract_numeric_from_dict(boat, ['year', 'model_year'])
                    boat_price = self._extract_price(boat)

                    if not boat_price or boat_price <= 0:
                        continue

                    score = 0.0

                    # Make match: exact = 0.4
                    if boat_make == target_make:
                        score += 0.4
                    else:
                        continue  # Require make match as minimum filter

                    # Length proximity: within 5 feet = full 0.3, scales linearly
                    if target_length and boat_length:
                        length_diff = abs(boat_length - target_length)
                        if length_diff <= 5:
                            score += 0.3 * (1 - length_diff / 5)
                    elif not target_length and not boat_length:
                        score += 0.15  # Both unknown, partial credit

                    # Year proximity: within 5 years = full 0.3, scales linearly
                    if target_year and boat_year:
                        year_diff = abs(boat_year - target_year)
                        if year_diff <= 5:
                            score += 0.3 * (1 - year_diff / 5)
                    elif not target_year and not boat_year:
                        score += 0.15  # Both unknown, partial credit

                    if score > 0.4:  # At least make match + some other criteria
                        result = dict(boat)
                        result['similarity_score'] = round(score, 4)
                        scored_boats.append(result)

            # Sort by similarity score descending, return top `count`
            scored_boats.sort(key=lambda x: x['similarity_score'], reverse=True)
            return scored_boats[:count]

        except Exception as e:
            logger.error(f"Error finding comparable boats: {e}")
            return []


    async def _analyze_pricing_patterns(self, comparables: List, boat_specs: Dict) -> Dict[str, Any]:
        """Analyze pricing patterns from comparables"""
        try:
            prices = [self._extract_price(c) for c in comparables if self._extract_price(c)]

            if not prices:
                return {
                    'price_range': (0, 0),
                    'average_price': 0,
                    'median_price': 0,
                    'price_per_foot': 0,
                    'factors': [],
                    'std_dev': 0,
                    'percentile_position': 50
                }

            avg_price = statistics.mean(prices)
            median_price = statistics.median(prices)
            std_dev = statistics.stdev(prices) if len(prices) > 1 else 0
            price_range = (min(prices), max(prices))

            # Calculate price per foot from comparables that have length data
            ppf_values = []
            for c in comparables:
                c_price = self._extract_price(c)
                c_length = extract_numeric_from_dict(c, ['length', 'loa'])
                if c_price and c_length and c_length > 0:
                    ppf_values.append(c_price / c_length)
            price_per_foot = statistics.mean(ppf_values) if ppf_values else 0

            # Identify pricing factors
            factors = []

            # Age factor
            target_year = extract_numeric_from_dict(boat_specs, ['year', 'model_year'])
            current_year = datetime.now().year
            if target_year:
                age = current_year - target_year
                if age <= 5:
                    factors.append('Recent model year positively affects price')
                elif age >= 20:
                    factors.append('Older model year may decrease market value')
                else:
                    factors.append('Model year has moderate impact on pricing')

            # Condition factor
            condition = boat_specs.get('condition', '').strip()
            if condition:
                if condition.lower() in ('excellent', 'very good'):
                    factors.append(f'{condition} condition supports premium pricing')
                elif condition.lower() in ('fair', 'poor'):
                    factors.append(f'{condition} condition reduces market value')
                else:
                    factors.append('Condition is average for the market')

            # Location factor
            location = boat_specs.get('location', '')
            if location:
                region = self._classify_geographic_region(location)
                if region in ('northeast', 'west_coast'):
                    factors.append('Premium geographic region may increase value')
                elif region == 'gulf_coast':
                    factors.append('Gulf Coast location may slightly reduce value')
                else:
                    factors.append('Location has neutral impact on pricing')

            # Percentile position of target boat's estimated price in comparable range
            target_price = self._extract_price(boat_specs)
            if target_price and len(prices) > 0:
                below_count = sum(1 for p in prices if p <= target_price)
                percentile_position = round((below_count / len(prices)) * 100, 1)
            else:
                # Use median as estimate if no target price
                percentile_position = 50.0

            return {
                'price_range': price_range,
                'average_price': round(avg_price, 2),
                'median_price': round(median_price, 2),
                'price_per_foot': round(price_per_foot, 2),
                'std_dev': round(std_dev, 2),
                'factors': factors,
                'percentile_position': percentile_position,
                'comparable_count': len(prices)
            }

        except Exception as e:
            logger.error(f"Error analyzing pricing patterns: {e}")
            return {
                'price_range': (0, 0),
                'average_price': 0,
                'median_price': 0,
                'price_per_foot': 0,
                'factors': [],
                'std_dev': 0,
                'percentile_position': 50
            }


    async def _generate_price_recommendation(self, pricing_analysis: Dict, boat_specs: Dict, comparables: List) -> Dict:
        """Generate price recommendation"""
        try:
            base_price = pricing_analysis.get('average_price', 0)
            if base_price <= 0:
                return {
                    'recommended_price': 0,
                    'price_range': (0, 0),
                    'confidence': 0.0,
                    'rationale': 'Insufficient comparable data to generate recommendation.'
                }

            # Apply condition adjustment
            condition = boat_specs.get('condition', 'unknown').lower()
            condition_factor = self._get_condition_factor(condition)

            # Apply seasonal timing factor
            current_month = datetime.now().month
            seasonal_factor = self.seasonal_factors.get(current_month, 1.0)

            adjusted_price = base_price * condition_factor * seasonal_factor

            # Calculate recommended range (+/- 10%)
            price_low = round(adjusted_price * 0.90, 2)
            price_high = round(adjusted_price * 1.10, 2)
            recommended_price = round(adjusted_price, 2)

            # Confidence based on comparable count
            comparable_count = len(comparables)
            if comparable_count >= 10:
                confidence = 0.85
            elif comparable_count >= 5:
                confidence = 0.70
            elif comparable_count >= 3:
                confidence = 0.55
            else:
                confidence = 0.35

            # Build rationale
            rationale_parts = [
                f"Based on {comparable_count} comparable boat{'s' if comparable_count != 1 else ''}"
                f" with an average market price of ${base_price:,.0f}."
            ]
            if condition_factor != 1.0:
                direction = "premium" if condition_factor > 1.0 else "discount"
                pct = abs(condition_factor - 1.0) * 100
                rationale_parts.append(
                    f"A {pct:.0f}% {direction} was applied for '{condition}' condition."
                )
            if seasonal_factor != 1.0:
                direction = "increase" if seasonal_factor > 1.0 else "decrease"
                pct = abs(seasonal_factor - 1.0) * 100
                rationale_parts.append(
                    f"Seasonal adjustment of {pct:.0f}% {direction} applied for current market timing."
                )

            return {
                'recommended_price': recommended_price,
                'price_range': (price_low, price_high),
                'confidence': confidence,
                'rationale': ' '.join(rationale_parts),
                'adjustments': {
                    'base_price': round(base_price, 2),
                    'condition_factor': condition_factor,
                    'seasonal_factor': seasonal_factor
                }
            }

        except Exception as e:
            logger.error(f"Error generating price recommendation: {e}")
            return {
                'recommended_price': pricing_analysis.get('average_price', 0),
                'price_range': pricing_analysis.get('price_range', (0, 0)),
                'confidence': 0.1,
                'rationale': 'Error during price recommendation generation.'
            }


    async def _assess_market_timing(self, boat_specs: Dict) -> Dict[str, Any]:
        """Assess market timing for pricing"""
        month = datetime.now().month
        seasonal_factor = self.seasonal_factors.get(month, 1.0)
        return {
            'seasonal_factor': seasonal_factor,
            'timing_recommendation': 'favorable' if seasonal_factor > 1.0 else 'neutral',
            'best_months': [5, 6, 7, 8]
        }


    async def _calculate_pricing_confidence(self, pricing_analysis: Dict, comparables: List, timing: Dict) -> float:
        """Calculate confidence in pricing analysis"""
        base_confidence = 0.5
        if len(comparables) >= 5:
            base_confidence += 0.2
        if len(comparables) >= 10:
            base_confidence += 0.1
        return min(base_confidence, 0.95)


    async def analyze_pricing_intelligence(
        self,
        boat_specs: Dict[str, Any],
        comparable_count: int = 10
    ) -> Dict[str, Any]:
        """
        Analyze pricing intelligence for a specific boat configuration.
        Provides market-based pricing recommendations.
        """
        try:
            logger.debug(f"Analyzing pricing intelligence for boat: {boat_specs}")
            
            # Find comparable boats using semantic similarity
            comparables = await self._find_comparable_boats(boat_specs, comparable_count)
            
            if not comparables:
                return {
                    'pricing_analysis': 'insufficient_data',
                    'recommendation': 'manual_appraisal_needed',
                    'confidence': 0.1
                }
            
            # Analyze pricing patterns
            pricing_analysis = await self._analyze_pricing_patterns(comparables, boat_specs)
            
            # Generate price recommendation
            price_recommendation = await self._generate_price_recommendation(
                pricing_analysis, boat_specs, comparables
            )
            
            # Assess market timing
            timing_analysis = await self._assess_market_timing(boat_specs)
            
            # Calculate pricing confidence
            confidence_score = await self._calculate_pricing_confidence(
                pricing_analysis, comparables, timing_analysis
            )
            
            return {
                'target_boat': boat_specs,
                'comparable_analysis': {
                    'comparables_found': len(comparables),
                    'price_range': pricing_analysis['price_range'],
                    'average_price': pricing_analysis['average_price'],
                    'median_price': pricing_analysis['median_price'],
                    'price_per_foot': pricing_analysis['price_per_foot']
                },
                'price_recommendation': price_recommendation,
                'market_timing': timing_analysis,
                'confidence_score': confidence_score,
                'pricing_factors': pricing_analysis['factors'],
                'comparable_boats': comparables[:5],  # Top 5 for reference
                'generated_at': datetime.now(timezone.utc).isoformat()
            }
            
        except Exception as e:
            logger.error(f"Pricing intelligence analysis failed: {e}")
            return {
                'error': str(e),
                'pricing_analysis': 'failed',
                'confidence': 0.0
            }
    

    async def _adjust_for_regional_market(self, boat_data: Dict, predictions: Dict) -> Dict[str, Any]:
        """Adjust predictions for regional market"""
        region = self._classify_geographic_region(boat_data.get('location', ''))
        regional_factor = 1.0
        if region in ['northeast', 'west_coast']:
            regional_factor = 1.1
        elif region in ['gulf_coast']:
            regional_factor = 0.95

        base_price = sum(p.get('price', 0) for p in predictions.values() if p.get('success')) / max(1, len(predictions))
        return {
            'success': True,
            'method': 'regional_adjusted',
            'price': base_price * regional_factor,
            'confidence': 0.7,
            'regional_factor': regional_factor,
            'region': region
        }


    def _calculate_price_confidence_intervals(self, predictions: Dict, final_prediction: Dict) -> Dict[str, Any]:
        """Calculate confidence intervals for price prediction"""
        price = final_prediction.get('price', 0)
        confidence = final_prediction.get('confidence', 0.5)
        margin = price * (1 - confidence) * 0.3
        return {
            'low': price - margin,
            'high': price + margin,
            'confidence_level': confidence
        }


    async def _generate_price_insights(self, boat_data: Dict, predictions: Dict, final: Dict) -> List[str]:
        """Generate insights about price prediction"""
        insights = []
        methods_used = final.get('methods_used', [])
        if methods_used:
            insights.append(f"Price estimated using {len(methods_used)} prediction methods")
        return insights


    def _cache_price_prediction(self, boat_data: Dict, result: Dict) -> None:
        """Cache price prediction for future reference"""
        cache_key = f"{boat_data.get('make', '')}_{boat_data.get('model', '')}_{boat_data.get('year', '')}"
        self.analysis_cache[cache_key] = {
            'result': result,
            'cached_at': datetime.now(timezone.utc).isoformat()
        }


    def _calculate_age_depreciation(self, age: int, segment) -> float:
        """Calculate depreciation factor based on age"""
        if age <= 0:
            return 1.0
        # Standard boat depreciation curve
        base_rate = 0.08  # 8% per year base
        return max(0.2, (1 - base_rate) ** age)


    def _get_seasonal_adjustment(self, segment) -> float:
        """Get seasonal adjustment factor"""
        month = datetime.now().month
        return self.seasonal_factors.get(month, 1.0)


    def _estimate_new_boat_price(self, boat_data: Dict, segment) -> float:
        """Estimate new boat price for depreciation calculations"""
        length = float(boat_data.get('length', 35))
        # Rough estimate based on segment and length
        price_per_foot = {
            MarketSegment.BUDGET: 1500,
            MarketSegment.MID_RANGE: 4000,
            MarketSegment.LUXURY: 10000,
            MarketSegment.SUPER_LUXURY: 25000,
        }.get(segment, 4000)
        return length * price_per_foot


    def _get_depreciation_rate(self, segment, make: str) -> float:
        """Get depreciation rate for segment and make"""
        base_rates = {
            MarketSegment.BUDGET: 0.10,
            MarketSegment.MID_RANGE: 0.08,
            MarketSegment.LUXURY: 0.06,
            MarketSegment.SUPER_LUXURY: 0.04,
        }
        return base_rates.get(segment, 0.08)


    def _get_condition_factor(self, condition: str) -> float:
        """Get condition adjustment factor"""
        condition_factors = {
            'excellent': 1.15,
            'very good': 1.05,
            'good': 1.0,
            'fair': 0.85,
            'poor': 0.65,
            'unknown': 0.95
        }
        return condition_factors.get(condition.lower(), 0.95)


    def _create_boat_text_representation(self, boat_data: Dict) -> str:
        """Create text representation of boat for semantic analysis"""
        parts = []
        if boat_data.get('make'):
            parts.append(boat_data['make'])
        if boat_data.get('model'):
            parts.append(boat_data['model'])
        if boat_data.get('year'):
            parts.append(str(boat_data['year']))
        if boat_data.get('length'):
            parts.append(f"{boat_data['length']} feet")
        if boat_data.get('condition'):
            parts.append(boat_data['condition'])
        return ' '.join(parts)

    def _classify_market_segment_by_characteristics(self, boat_data: Dict):
        """Classify market segment by boat characteristics"""
        return self._classify_market_segment(boat_data)


