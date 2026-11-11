"""Trend analysis: moving averages, regression, seasonality, market forecasting.

Owns the ``TrendAnalysis`` dataclass and all trend/forecast computations
for the market intelligence subsystem.
"""

import logging
import statistics
from collections import Counter, defaultdict
from dataclasses import dataclass
from datetime import datetime, timedelta, timezone
from typing import Any, Dict, List, Optional

import numpy as np

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..market_intelligence_analyzer import (
    MarketSegment,
    TrendDirection,
)


@dataclass
class TrendAnalysis:
    """Market trend analysis"""
    segment: MarketSegment
    trend_direction: TrendDirection
    price_change_percent: float
    volume_change_percent: float
    velocity_change_percent: float  # Speed of sales
    seasonal_factor: float
    confidence_score: float
    contributing_factors: List[str]
    forecast_next_30_days: Dict[str, float]




class TrendAnalysisMixin:
    """Mixin providing methods that own this domain. See module docstring."""

    async def generate_market_forecast(
        self,
        market_category: Optional[str] = None,
        forecast_days: int = 30
    ) -> Dict[str, Any]:
        """
        Generate market price forecast using time-series linear regression.

        Collects historical price data for each segment (or a specific category),
        fits a linear trend via numpy, and projects forward by forecast_days.
        Returns per-segment forecasts with confidence intervals and monthly projections.
        """
        try:
            logger.info(f"Generating market forecast: category={market_category}, days={forecast_days}")

            # Determine which segments to forecast
            if market_category:
                target_segments = [
                    seg for seg in MarketSegment
                    if seg.value == market_category or market_category.lower() in seg.value.lower()
                ]
                if not target_segments:
                    target_segments = list(MarketSegment)
            else:
                target_segments = list(MarketSegment)

            forecasts = []
            current_month = datetime.now().month

            for segment in target_segments:
                segment_items = self.market_data.get(segment, [])
                if not segment_items:
                    continue

                prices = [self._extract_price(item) for item in segment_items if self._extract_price(item)]
                if len(prices) < 2:
                    continue

                prices_array = np.array(prices, dtype=np.float64)
                x = np.arange(len(prices_array), dtype=np.float64)

                # Linear regression: y = slope * x + intercept
                coeffs = np.polyfit(x, prices_array, 1)
                slope = float(coeffs[0])
                intercept = float(coeffs[1])

                current_avg = float(np.mean(prices_array))
                price_std = float(np.std(prices_array)) if len(prices_array) > 1 else 0.0

                # Price volatility as coefficient of variation
                volatility = price_std / current_avg if current_avg > 0 else 0.0

                # Project forward: forecast point is at x = len(prices) + fraction
                forecast_steps = max(1, forecast_days // 7)  # weekly steps
                forecast_points = []
                for step in range(1, forecast_steps + 1):
                    future_x = len(prices_array) + step
                    projected_price = slope * future_x + intercept

                    # Apply seasonal adjustment
                    forecast_month = (current_month + (step * 7) // 30) % 12 or 12
                    seasonal = self.seasonal_factors.get(forecast_month, 1.0)
                    current_seasonal = self.seasonal_factors.get(current_month, 1.0)
                    seasonal_ratio = seasonal / current_seasonal if current_seasonal > 0 else 1.0
                    projected_price *= seasonal_ratio

                    # Confidence decreases with distance and increases with data volume
                    base_confidence = min(0.9, len(prices_array) / 50 + 0.3)
                    step_decay = 1.0 - (step / (forecast_steps + 1)) * 0.3
                    confidence = max(0.1, base_confidence * step_decay)

                    # Confidence bands widen with forecast distance
                    margin = price_std * (1.0 + step * 0.15) if price_std > 0 else projected_price * 0.1

                    forecast_date = datetime.now(timezone.utc) + timedelta(days=step * 7)
                    forecast_points.append({
                        'date': forecast_date.isoformat(),
                        'forecast_price': round(max(0, projected_price), 2),
                        'lower_bound': round(max(0, projected_price - margin), 2),
                        'upper_bound': round(projected_price + margin, 2),
                        'confidence': round(confidence, 3)
                    })

                # Determine trend direction from slope relative to mean
                if len(prices_array) > 0 and current_avg > 0:
                    relative_slope = (slope * len(prices_array)) / current_avg
                    if relative_slope > 0.20:
                        trend_direction = 'strong_up'
                    elif relative_slope > 0.05:
                        trend_direction = 'moderate_up'
                    elif relative_slope < -0.20:
                        trend_direction = 'strong_down'
                    elif relative_slope < -0.05:
                        trend_direction = 'moderate_down'
                    else:
                        trend_direction = 'stable'
                else:
                    trend_direction = 'stable'

                # Overall forecast confidence
                overall_confidence = min(0.9, len(prices_array) / 100 + 0.2)

                # Expected change over forecast period
                end_price = forecast_points[-1]['forecast_price'] if forecast_points else current_avg
                expected_change = end_price - current_avg
                expected_change_pct = (expected_change / current_avg * 100) if current_avg > 0 else 0.0

                # Monthly projections (group forecast points by month)
                monthly_projections = {}
                for fp in forecast_points:
                    fp_date = datetime.fromisoformat(fp['date'])
                    month_key = fp_date.strftime('%Y-%m')
                    if month_key not in monthly_projections:
                        monthly_projections[month_key] = []
                    monthly_projections[month_key].append(fp['forecast_price'])

                monthly_avg = {
                    month: round(sum(prices_list) / len(prices_list), 2)
                    for month, prices_list in monthly_projections.items()
                }

                segment_forecast = {
                    'forecast_id': f"forecast_{segment.value}_{datetime.now(timezone.utc).strftime('%Y%m%d%H%M%S')}",
                    'market_category': segment.value,
                    'forecast_type': 'linear_regression',
                    'time_horizon': f"{forecast_days}_days",
                    'forecast_date': datetime.now(timezone.utc).isoformat(),
                    'valid_from': datetime.now(timezone.utc).isoformat(),
                    'valid_to': (datetime.now(timezone.utc) + timedelta(days=forecast_days)).isoformat(),
                    'confidence_level': round(overall_confidence, 3),
                    'price_forecast': {
                        'current_average_price': round(current_avg, 2),
                        'forecast_average_price': round(end_price, 2),
                        'expected_change': round(expected_change, 2),
                        'expected_change_percentage': round(expected_change_pct, 2),
                        'price_volatility': round(volatility, 4),
                        'forecast_points': forecast_points
                    },
                    'demand_forecast': {
                        'current_demand_level': len(segment_items),
                        'forecast_demand_level': int(len(segment_items) * self.seasonal_factors.get(
                            (current_month % 12) + 1, 1.0)),
                        'demand_change_percentage': round(
                            (self.seasonal_factors.get((current_month % 12) + 1, 1.0) - 1.0) * 100, 2),
                        'demand_trend': trend_direction,
                        'demand_drivers': self._identify_demand_drivers(segment, segment_items)
                    },
                    'supply_forecast': {
                        'current_supply_level': len(segment_items),
                        'forecast_supply_level': len(segment_items),
                        'supply_change_percentage': 0.0,
                        'supply_trend': 'stable',
                        'supply_constraints': self._identify_supply_constraints(segment, segment_items)
                    },
                    'trend_forecasts': [{
                        'trend_type': 'price',
                        'trend_name': f"{segment.value} price trend",
                        'forecast_direction': trend_direction,
                        'trend_strength': round(abs(expected_change_pct) / 100, 3),
                        'probability': round(overall_confidence, 3),
                        'impact': 'high' if abs(expected_change_pct) > 10 else 'medium' if abs(expected_change_pct) > 5 else 'low'
                    }],
                    'risk_factors': self._identify_forecast_risks(segment, volatility, trend_direction),
                    'economic_indicators': [],
                    'monthly_projections': monthly_avg,
                    'regression_stats': {
                        'slope': round(slope, 4),
                        'intercept': round(intercept, 2),
                        'data_points': len(prices_array),
                        'r_squared': round(float(self._calculate_r_squared(x, prices_array, slope, intercept)), 4)
                    }
                }
                forecasts.append(segment_forecast)

            self.intelligence_metrics['trend_analyses_performed'] += 1

            return {
                'success': True,
                'data': forecasts,
                'summary': {
                    'segments_forecasted': len(forecasts),
                    'forecast_days': forecast_days,
                    'market_category': market_category or 'all',
                    'generated_at': datetime.now(timezone.utc).isoformat()
                }
            }

        except Exception as e:
            logger.error(f"Market forecast generation failed: {e}", exc_info=True)
            return {
                'success': False,
                'error': str(e),
                'data': []
            }


    def _calculate_r_squared(self, x: np.ndarray, y: np.ndarray, slope: float, intercept: float) -> float:
        """Calculate R-squared for linear regression fit"""
        y_pred = slope * x + intercept
        ss_res = np.sum((y - y_pred) ** 2)
        ss_tot = np.sum((y - np.mean(y)) ** 2)
        if ss_tot == 0:
            return 1.0
        return max(0.0, 1.0 - ss_res / ss_tot)


    def _identify_demand_drivers(self, segment: MarketSegment, data: List[Dict[str, Any]]) -> List[str]:
        """Identify key demand drivers for a market segment"""
        drivers = []
        current_month = datetime.now().month
        seasonal = self.seasonal_factors.get(current_month, 1.0)
        if seasonal > 1.1:
            drivers.append("Peak seasonal demand period")
        elif seasonal < 0.9:
            drivers.append("Low seasonal demand period")

        if len(data) > 50:
            drivers.append("High inventory availability driving buyer interest")
        elif len(data) < 10:
            drivers.append("Limited inventory creating scarcity premium")

        segment_labels = {
            MarketSegment.BUDGET: "Entry-level buyer demand",
            MarketSegment.MID_RANGE: "Core recreational market demand",
            MarketSegment.LUXURY: "High-net-worth buyer interest",
            MarketSegment.SUPER_LUXURY: "Ultra-luxury collector demand",
            MarketSegment.VINTAGE: "Classic boat collector interest",
            MarketSegment.COMMERCIAL: "Commercial fleet acquisition demand",
        }
        if segment in segment_labels:
            drivers.append(segment_labels[segment])
        return drivers


    def _identify_supply_constraints(self, segment: MarketSegment, data: List[Dict[str, Any]]) -> List[str]:
        """Identify supply constraints for a market segment"""
        constraints = []
        if len(data) < 10:
            constraints.append("Low inventory levels")
        makes = Counter(item.get('make', '') for item in data if item.get('make'))
        if len(makes) < 3:
            constraints.append("Limited manufacturer diversity")
        return constraints


    def _identify_forecast_risks(self, segment: MarketSegment, volatility: float, trend: str) -> List[Dict[str, Any]]:
        """Identify risk factors for a forecast"""
        risks = []
        if volatility > 0.3:
            risks.append({
                'risk_type': 'market',
                'risk_name': 'High price volatility',
                'description': f'Price volatility of {volatility:.1%} indicates unpredictable market conditions',
                'probability': round(min(0.8, volatility), 2),
                'impact': 'high',
                'mitigation': 'Monitor market closely and set price alerts'
            })
        if trend in ('strong_down', 'moderate_down'):
            risks.append({
                'risk_type': 'trend',
                'risk_name': 'Declining price trend',
                'description': 'Prices are trending downward which may accelerate',
                'probability': 0.6,
                'impact': 'medium',
                'mitigation': 'Consider timing purchases during dips and waiting on sales'
            })
        current_month = datetime.now().month
        if current_month in (11, 12, 1, 2):
            risks.append({
                'risk_type': 'seasonal',
                'risk_name': 'Off-season market slowdown',
                'description': 'Winter months typically see reduced market activity',
                'probability': 0.7,
                'impact': 'medium',
                'mitigation': 'Expect longer listing times and negotiate accordingly'
            })
        return risks


    async def identify_market_trends(
        self, 
        historical_days: int = 90,
        forecast_days: int = 30
    ) -> Dict[str, Any]:
        """
        Identify and analyze current market trends with forecasting.
        """
        try:
            logger.info(f"Analyzing market trends for {historical_days} days history")
            
            # Get historical data
            historical_data = await self._get_historical_data(historical_days)
            
            # Analyze trends by segment
            segment_trends = {}
            for segment in MarketSegment:
                segment_data = [item for item in historical_data 
                              if self._classify_market_segment(item) == segment]
                
                if segment_data:
                    trend_analysis = await self._analyze_segment_trends(
                        segment, segment_data, forecast_days
                    )
                    segment_trends[segment.value] = trend_analysis
            
            # Identify emerging trends
            emerging_trends = await self._identify_emerging_trends(historical_data)
            
            # Analyze seasonal patterns
            seasonal_analysis = await self._analyze_seasonal_patterns(historical_data)
            
            # Generate market outlook
            market_outlook = await self._generate_market_outlook(
                segment_trends, emerging_trends, seasonal_analysis, forecast_days
            )
            
            return {
                'trend_analysis_overview': {
                    'historical_period_days': historical_days,
                    'forecast_period_days': forecast_days,
                    'data_points_analyzed': len(historical_data),
                    'segments_analyzed': len(segment_trends),
                    'analysis_date': datetime.now(timezone.utc).isoformat()
                },
                'segment_trends': segment_trends,
                'emerging_trends': emerging_trends,
                'seasonal_patterns': seasonal_analysis,
                'market_outlook': market_outlook,
                'trend_summary': await self._generate_trend_summary(segment_trends),
                'investment_implications': await self._analyze_trend_investment_implications(segment_trends)
            }
            
        except Exception as e:
            logger.error(f"Market trend analysis failed: {e}")
            return {'error': str(e)}
    

    async def _get_historical_data(self, days: int) -> List[Dict]:
        """Get historical market data by aggregating all segment data"""
        import itertools
        return list(itertools.chain.from_iterable(self.market_data.values()))


    async def _analyze_segment_trends(self, segment, data: List, forecast_days: int) -> Dict[str, Any]:
        """Analyze trends for a market segment"""
        try:
            segment_name = segment.value if hasattr(segment, 'value') else str(segment)

            prices = [self._extract_price(item) for item in data if self._extract_price(item)]

            if not prices:
                return {
                    'segment': segment_name,
                    'trend_direction': 'stable',
                    'avg_price': 0,
                    'median_price': 0,
                    'volatility': 0,
                    'data_points': 0,
                    'forecast': {}
                }

            mean_price = statistics.mean(prices)
            median_price = statistics.median(prices)
            std_dev = statistics.stdev(prices) if len(prices) > 1 else 0

            # Determine trend direction
            if mean_price > median_price * 1.1:
                trend_direction = 'rising'
            elif mean_price < median_price * 0.9:
                trend_direction = 'declining'
            else:
                trend_direction = 'stable'

            # Volatility as coefficient of variation
            volatility = (std_dev / mean_price) if mean_price > 0 else 0

            # Basic forecast: project current trend over forecast_days
            # Use seasonal factor for the projected period
            current_month = datetime.now().month
            forecast_month = (current_month + (forecast_days // 30)) % 12 or 12
            forecast_seasonal = self.seasonal_factors.get(forecast_month, 1.0)
            current_seasonal = self.seasonal_factors.get(current_month, 1.0)
            seasonal_adjustment = forecast_seasonal / current_seasonal if current_seasonal > 0 else 1.0

            if trend_direction == 'rising':
                trend_multiplier = 1.05
            elif trend_direction == 'declining':
                trend_multiplier = 0.95
            else:
                trend_multiplier = 1.0

            forecast_price = mean_price * trend_multiplier * seasonal_adjustment

            forecast = {
                'forecast_period_days': forecast_days,
                'projected_avg_price': round(forecast_price, 2),
                'trend_multiplier': round(trend_multiplier, 4),
                'seasonal_adjustment': round(seasonal_adjustment, 4),
                'projected_direction': trend_direction
            }

            return {
                'segment': segment_name,
                'trend_direction': trend_direction,
                'avg_price': round(mean_price, 2),
                'median_price': round(median_price, 2),
                'volatility': round(volatility, 4),
                'data_points': len(prices),
                'std_dev': round(std_dev, 2),
                'forecast': forecast
            }

        except Exception as e:
            logger.error(f"Error analyzing segment trends: {e}")
            return {
                'segment': segment.value if hasattr(segment, 'value') else str(segment),
                'trend_direction': 'stable',
                'avg_price': 0,
                'median_price': 0,
                'volatility': 0,
                'data_points': len(data),
                'forecast': {}
            }


    async def _identify_emerging_trends(self, historical_data: List) -> List[Dict]:
        """Identify emerging market trends"""
        try:
            if not historical_data:
                return []

            now = datetime.now(timezone.utc)
            cutoff = now - timedelta(days=30)

            recent_makes = Counter()
            older_makes = Counter()

            for item in historical_data:
                make = item.get('make', '').strip()
                if not make:
                    continue

                listed_date = item.get('listed_date')
                is_recent = False

                if listed_date:
                    try:
                        if isinstance(listed_date, str):
                            listed = datetime.fromisoformat(listed_date.replace('Z', '+00:00'))
                            listed = listed.replace(tzinfo=None)
                        else:
                            listed = listed_date
                        is_recent = listed >= cutoff
                    except Exception:
                        is_recent = False

                if is_recent:
                    recent_makes[make] += 1
                else:
                    older_makes[make] += 1

            if not recent_makes:
                return []

            # Find makes with higher representation in recent data
            all_makes = set(recent_makes.keys()) | set(older_makes.keys())
            total_recent = sum(recent_makes.values())
            total_older = sum(older_makes.values()) or 1  # avoid division by zero

            emerging = []
            for make in all_makes:
                recent_count = recent_makes.get(make, 0)
                historical_count = older_makes.get(make, 0)

                # Calculate representation rates
                recent_rate = recent_count / total_recent if total_recent > 0 else 0
                historical_rate = historical_count / total_older if total_older > 0 else 0

                # Growth rate as change in representation
                if historical_rate > 0:
                    growth_rate = ((recent_rate - historical_rate) / historical_rate) * 100
                elif recent_count > 0:
                    growth_rate = 100.0  # New entrant
                else:
                    growth_rate = 0.0

                if growth_rate > 10:  # Only include makes with meaningful growth
                    emerging.append({
                        'make': make,
                        'recent_count': recent_count,
                        'historical_count': historical_count,
                        'growth_rate': round(growth_rate, 2)
                    })

            # Sort by growth rate descending
            emerging.sort(key=lambda x: x['growth_rate'], reverse=True)
            return emerging

        except Exception as e:
            logger.error(f"Error identifying emerging trends: {e}")
            return []


    async def _analyze_seasonal_patterns(self, historical_data: List) -> Dict[str, Any]:
        """Analyze seasonal patterns in market data"""
        try:
            if not historical_data:
                return {
                    'patterns_detected': False,
                    'monthly_distribution': {},
                    'peak_months': [],
                    'low_months': [],
                    'seasonal_factors': self.seasonal_factors
                }

            monthly_counts = defaultdict(int)

            for item in historical_data:
                listed_date = item.get('listed_date')
                if not listed_date:
                    continue
                try:
                    if isinstance(listed_date, str):
                        listed = datetime.fromisoformat(listed_date.replace('Z', '+00:00'))
                    else:
                        listed = listed_date
                    monthly_counts[listed.month] += 1
                except Exception:
                    continue

            if not monthly_counts:
                return {
                    'patterns_detected': False,
                    'monthly_distribution': {},
                    'peak_months': [],
                    'low_months': [],
                    'seasonal_factors': self.seasonal_factors
                }

            # Monthly distribution
            monthly_distribution = {month: monthly_counts.get(month, 0) for month in range(1, 13)}
            counts = list(monthly_distribution.values())
            mean_count = statistics.mean(counts) if counts else 0
            std_count = statistics.stdev(counts) if len(counts) > 1 else 0

            # Coefficient of variation
            cv = (std_count / mean_count) if mean_count > 0 else 0
            patterns_detected = cv > 0.3

            # Identify peak and low months
            if mean_count > 0:
                peak_months = [m for m in range(1, 13) if monthly_distribution[m] > mean_count * 1.2]
                low_months = [m for m in range(1, 13) if monthly_distribution[m] < mean_count * 0.8]
            else:
                peak_months = []
                low_months = []

            # Compute observed seasonal factors from data
            observed_factors = {}
            for month in range(1, 13):
                if mean_count > 0 and monthly_distribution[month] > 0:
                    observed_factors[month] = round(monthly_distribution[month] / mean_count, 2)
                else:
                    observed_factors[month] = self.seasonal_factors.get(month, 1.0)

            return {
                'patterns_detected': patterns_detected,
                'monthly_distribution': monthly_distribution,
                'peak_months': sorted(peak_months),
                'low_months': sorted(low_months),
                'seasonal_factors': observed_factors,
                'coefficient_of_variation': round(cv, 3),
                'mean_monthly_listings': round(mean_count, 1)
            }

        except Exception as e:
            logger.error(f"Error analyzing seasonal patterns: {e}")
            return {
                'patterns_detected': False,
                'monthly_distribution': {},
                'peak_months': [],
                'low_months': [],
                'seasonal_factors': self.seasonal_factors
            }


    async def _generate_market_outlook(self, segment_trends: Dict, emerging: List, seasonal: Dict, days: int) -> Dict:
        """Generate market outlook"""
        try:
            rising_count = 0
            declining_count = 0
            stable_count = 0
            total_data_points = 0

            for seg_name, trend_data in segment_trends.items():
                if not isinstance(trend_data, dict):
                    continue
                direction = trend_data.get('trend_direction', 'stable')
                data_points = trend_data.get('data_points', 0)
                total_data_points += data_points

                if direction == 'rising':
                    rising_count += 1
                elif direction == 'declining':
                    declining_count += 1
                else:
                    stable_count += 1

            # Factor in seasonal data
            seasonal_favorable = False
            if isinstance(seasonal, dict):
                current_month = datetime.now().month
                seasonal_factors = seasonal.get('seasonal_factors', self.seasonal_factors)
                current_factor = seasonal_factors.get(current_month, 1.0)
                seasonal_favorable = current_factor >= 1.0

            # Determine outlook
            if rising_count > declining_count and seasonal_favorable:
                outlook = 'bullish'
            elif declining_count > rising_count and not seasonal_favorable:
                outlook = 'bearish'
            else:
                outlook = 'neutral'

            # Confidence based on total data points
            confidence = min(0.9, total_data_points / 200) if total_data_points > 0 else 0.2

            # Key factors driving the outlook
            key_factors = []
            if rising_count > 0:
                key_factors.append(f"{rising_count} segment{'s' if rising_count > 1 else ''} showing rising prices")
            if declining_count > 0:
                key_factors.append(f"{declining_count} segment{'s' if declining_count > 1 else ''} showing declining prices")
            if stable_count > 0:
                key_factors.append(f"{stable_count} segment{'s' if stable_count > 1 else ''} stable")
            if seasonal_favorable:
                key_factors.append("Seasonal conditions are favorable")
            else:
                key_factors.append("Seasonal conditions are unfavorable")
            if emerging:
                key_factors.append(f"{len(emerging)} emerging trend{'s' if len(emerging) > 1 else ''} detected")

            return {
                'outlook': outlook,
                'confidence': round(confidence, 2),
                'forecast_period_days': days,
                'key_factors': key_factors,
                'segment_trend_summary': {
                    'rising': rising_count,
                    'declining': declining_count,
                    'stable': stable_count
                }
            }

        except Exception as e:
            logger.error(f"Error generating market outlook: {e}")
            return {
                'outlook': 'neutral',
                'confidence': 0.2,
                'forecast_period_days': days,
                'key_factors': ['Error during outlook generation']
            }


    async def _generate_trend_summary(self, segment_trends: Dict) -> str:
        """Generate trend summary"""
        return f"Analyzed trends across {len(segment_trends)} segments"


    async def _analyze_trend_investment_implications(self, segment_trends: Dict) -> Dict[str, Any]:
        """Analyze investment implications of trends"""
        try:
            if not segment_trends:
                return {
                    'overall_recommendation': 'hold',
                    'segment_recommendations': {}
                }

            segment_recommendations = {}
            recommendation_counts = Counter()

            for seg_name, trend_data in segment_trends.items():
                if not isinstance(trend_data, dict):
                    continue

                direction = trend_data.get('trend_direction', 'stable')

                if direction == 'rising':
                    recommendation = 'buy'
                elif direction == 'declining':
                    recommendation = 'sell'
                else:
                    recommendation = 'hold'

                segment_recommendations[seg_name] = {
                    'recommendation': recommendation,
                    'trend_direction': direction,
                    'avg_price': trend_data.get('avg_price', 0),
                    'volatility': trend_data.get('volatility', 0)
                }
                recommendation_counts[recommendation] += 1

            # Overall recommendation from majority
            if recommendation_counts:
                overall_recommendation = recommendation_counts.most_common(1)[0][0]
            else:
                overall_recommendation = 'hold'

            return {
                'overall_recommendation': overall_recommendation,
                'segment_recommendations': segment_recommendations,
                'recommendation_summary': dict(recommendation_counts)
            }

        except Exception as e:
            logger.error(f"Error analyzing trend investment implications: {e}")
            return {
                'overall_recommendation': 'hold',
                'segment_recommendations': {}
            }


    async def _generate_market_forecast(self, segmented_data: Dict) -> Dict[str, Any]:
        """Generate market forecast"""
        try:
            current_month = datetime.now().month
            seasonal_factor = self.seasonal_factors.get(current_month, 1.0)

            predictions = {}
            total_data_points = 0
            rising_count = 0
            declining_count = 0

            for segment, data in segmented_data.items():
                if not data:
                    continue

                prices = [self._extract_price(item) for item in data if self._extract_price(item)]
                if not prices:
                    continue

                total_data_points += len(prices)
                mean_price = statistics.mean(prices)
                median_price = statistics.median(prices)

                if mean_price > median_price * 1.1:
                    trend = 'rising'
                    rising_count += 1
                elif mean_price < median_price * 0.9:
                    trend = 'declining'
                    declining_count += 1
                else:
                    trend = 'stable'

                segment_key = segment.value if hasattr(segment, 'value') else str(segment)
                predictions[segment_key] = {
                    'current_avg_price': round(mean_price, 2),
                    'current_median_price': round(median_price, 2),
                    'trend': trend,
                    'projected_avg_price': round(mean_price * seasonal_factor, 2),
                    'data_points': len(prices)
                }

            # Determine overall outlook
            if rising_count > declining_count and seasonal_factor >= 1.0:
                outlook = 'bullish'
            elif declining_count > rising_count and seasonal_factor < 1.0:
                outlook = 'bearish'
            else:
                outlook = 'neutral'

            # Confidence based on data volume
            confidence = min(0.9, total_data_points / 200) if total_data_points > 0 else 0.1

            return {
                'forecast_period_days': 30,
                'outlook': outlook,
                'predictions': predictions,
                'confidence': round(confidence, 2),
                'seasonal_factor': seasonal_factor,
                'total_data_points': total_data_points
            }

        except Exception as e:
            logger.error(f"Error generating market forecast: {e}")
            return {
                'forecast_period_days': 30,
                'outlook': 'neutral',
                'predictions': {},
                'confidence': 0.1,
                'seasonal_factor': 1.0
            }


