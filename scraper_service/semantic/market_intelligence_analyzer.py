"""
Market Intelligence Analyzer

Advanced market intelligence system that analyzes sailboat market data to provide
 business insights, pricing intelligence, market trends, competitive analysis,
and investment opportunities. Uses semantic clustering and vector analysis to understand
market dynamics and predict trends.

This analyzer transforms raw sailboat data into actionable business intelligence.
"""

import time
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional, Tuple
from dataclasses import dataclass
from enum import Enum
from collections import defaultdict, Counter
import statistics
import logging

from utils.data_utils import extract_numeric_from_dict

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from config import health_status


class MarketSegment(Enum):
    BUDGET = "budget"                    # Under $50K
    MID_RANGE = "mid_range"             # $50K - $200K  
    LUXURY = "luxury"                   # $200K - $500K
    SUPER_LUXURY = "super_luxury"       # $500K+
    COMMERCIAL = "commercial"           # Commercial vessels
    VINTAGE = "vintage"                 # Classic/vintage boats


class TrendDirection(Enum):
    STRONG_UP = "strong_up"         # >20% increase
    MODERATE_UP = "moderate_up"     # 5-20% increase
    STABLE = "stable"               # -5% to +5%
    MODERATE_DOWN = "moderate_down" # -20% to -5%
    STRONG_DOWN = "strong_down"     # <-20% decrease


class InvestmentRating(Enum):
    BUY = "buy"                     # Strong buy signal
    HOLD = "hold"                   # Hold current position
    SELL = "sell"                   # Sell recommendation
    WATCH = "watch"                 # Monitor closely
    AVOID = "avoid"                 # Avoid investment


@dataclass
class MarketMetrics:
    """Core market metrics"""
    segment: MarketSegment
    avg_price: float
    median_price: float
    price_range: Tuple[float, float]
    inventory_count: int
    days_on_market_avg: float
    price_per_foot_avg: float
    geographic_distribution: Dict[str, int]
    condition_distribution: Dict[str, int]
    age_distribution: Dict[str, int]



# Re-export composed dataclasses so existing imports keep working.
from .market import (  # noqa: F401
    TrendAnalysis,
    TrendAnalysisMixin,
    CompetitiveAnalysis,
    CompetitiveAnalysisMixin,
    InvestmentOpportunity,
    InvestmentOpportunityMixin,
)


class MarketIntelligenceAnalyzer(
    TrendAnalysisMixin,
    CompetitiveAnalysisMixin,
    InvestmentOpportunityMixin,
):
    """
    Advanced market intelligence analyzer for sailboat market data.
    Provides business insights and investment analysis.

    Composed of three focused mixins for trend, competitive, and investment
    domains. Methods on the mixins operate on shared instance state set up in
    ``__init__`` (market_data, historical_metrics, price_history, etc.).
    """

    def __init__(self, vector_service=None, clustering_engine=None, aspnet_client=None):
        self.vector_service = vector_service
        self.clustering_engine = clustering_engine
        self.aspnet_client = aspnet_client
        
        # Market data storage
        self.market_data = defaultdict(list)
        self.historical_metrics = defaultdict(list)
        self.price_history = defaultdict(list)
        self.market_segments = {}
        
        # Analysis cache
        self.analysis_cache = {}
        self.trend_cache = {}
        
        # Intelligence metrics
        self.intelligence_metrics = {
            'total_analyses': 0,
            'successful_predictions': 0,
            'failed_predictions': 0,
            'avg_prediction_accuracy': 0.0,
            'market_segments_tracked': 0,
            'opportunities_identified': 0,
            'trend_analyses_performed': 0,
            'competitive_analyses': 0
        }
        
        # Market configuration
        self.segment_thresholds = {
            MarketSegment.BUDGET: (0, 50000),
            MarketSegment.MID_RANGE: (50000, 200000),
            MarketSegment.LUXURY: (200000, 500000),
            MarketSegment.SUPER_LUXURY: (500000, float('inf')),
        }
        
        # Geographic regions for analysis
        self.regions = {
            'northeast': ['ny', 'ct', 'ri', 'ma', 'nh', 'vt', 'me'],
            'southeast': ['fl', 'ga', 'sc', 'nc', 'va', 'md', 'de'],
            'gulf_coast': ['tx', 'la', 'ms', 'al'],
            'west_coast': ['ca', 'or', 'wa'],
            'great_lakes': ['mi', 'oh', 'il', 'wi', 'mn', 'in'],
            'international': ['canada', 'bahamas', 'caribbean']
        }
        
        # Seasonal factors (by month)
        self.seasonal_factors = {
            1: 0.7, 2: 0.8, 3: 1.0, 4: 1.2, 5: 1.3, 6: 1.4,
            7: 1.5, 8: 1.4, 9: 1.2, 10: 1.0, 11: 0.8, 12: 0.7
        }
    

    async def initialize(self) -> bool:
        """Initialize the market intelligence analyzer"""
        try:
            logger.info("Initializing Market Intelligence Analyzer")
            
            # Load historical market data
            await self._load_historical_data()
            
            # Initialize market segments
            await self._initialize_market_segments()
            
            # Build baseline market metrics
            await self._build_baseline_metrics()
            
            logger.info("Market Intelligence Analyzer initialized successfully")
            return True

        except Exception as e:
            logger.error(f"Failed to initialize market intelligence analyzer: {e}")
            return False


    async def _load_historical_data(self) -> None:
        """Load historical market data from ASP.NET backend"""
        logger.info("Loading historical market data")
        try:
            if self.aspnet_client is None:
                # Try to get the global aspnet client
                try:
                    from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
                    self.aspnet_client = get_aspnet_client()
                except Exception:
                    logger.info("ASP.NET client not available, starting with empty historical data")
                    return

            response = await self.aspnet_client._make_request("GET", "/api/boats/market-data")
            if response.status_code == 200:
                from utils.safe_json import safe_parse_response
                result = safe_parse_response(response, context="market_data")
                if result is None:
                    logger.debug("Market data endpoint returned empty/malformed body — starting with empty history")
                    return
                data_items = []
                if isinstance(result, dict):
                    data_items = result.get("data", result.get("items", []))
                elif isinstance(result, list):
                    data_items = result

                loaded_count = 0
                for item in data_items:
                    segment = self._classify_market_segment(item)
                    if segment not in self.market_data or not isinstance(self.market_data[segment], list):
                        self.market_data[segment] = []
                    self.market_data[segment].append(item)

                    # Track price history for trend analysis
                    price = self._extract_price(item)
                    if price and price > 0:
                        self.price_history[segment].append({
                            'avg_price': price,
                            'timestamp': item.get('listed_date', datetime.now(timezone.utc).isoformat()),
                            'item_id': item.get('id', '')
                        })
                    loaded_count += 1

                logger.info(f"Loaded {loaded_count} historical market data items across {len(self.market_data)} segments")
            else:
                logger.warning(f"Market data endpoint returned status {response.status_code}")
        except ConnectionError:
            logger.warning("ASP.NET backend unavailable for historical data loading, starting with empty data")
        except Exception as e:
            logger.warning(f"Could not load historical data: {e}")


    async def _initialize_market_segments(self) -> None:
        """Initialize market segment tracking structures"""
        logger.info("Initializing market segments")
        for segment in MarketSegment:
            self.market_segments[segment] = {
                'listings': [],
                'metrics': None,
                'last_updated': None
            }
        self.intelligence_metrics['market_segments_tracked'] = len(self.market_segments)


    async def _build_baseline_metrics(self) -> None:
        """Establish baseline market metrics from current data"""
        logger.info("Building baseline market metrics")
    # Baseline metrics will be computed from first analysis batch
    # Initialize with empty state - metrics populated during analyze_market


    async def analyze_market(
        self,
        market_data: List[Dict[str, Any]],
        analysis_scope: str = "full"
    ) -> Dict[str, Any]:
        """
        Perform market analysis on sailboat data.
        Returns detailed market intelligence across all segments.
        """
        start_time = time.time()
        
        try:
            logger.info(f"Starting comprehensive market analysis of {len(market_data)} items")
            
            # Segment the market data
            segmented_data = await self._segment_market_data(market_data)

            # Store segmented data for use by predict_boat_price, _get_historical_data, etc.
            for segment, data in segmented_data.items():
                if data:
                    self.market_data[segment] = data

            # Analyze each segment
            segment_analyses = {}
            for segment, data in segmented_data.items():
                if data:  # Only analyze segments with data
                    segment_analyses[segment.value] = await self._analyze_market_segment(
                        segment, data, analysis_scope
                    )
            
            # Perform cross-segment analysis
            cross_segment_analysis = await self._analyze_cross_segment_dynamics(segmented_data)
            
            # Identify market opportunities
            opportunities = await self._identify_investment_opportunities(segmented_data)
            
            # Generate market forecast
            market_forecast = await self._generate_market_forecast(segmented_data)
            
            # Assess competitive landscape
            competitive_analysis = await self._analyze_competitive_landscape(segmented_data)
            
            # Calculate market health score
            market_health = await self._calculate_market_health(segmented_data)
            
            processing_time = (time.time() - start_time) * 1000
            
            comprehensive_analysis = {
                'analysis_overview': {
                    'total_listings_analyzed': len(market_data),
                    'segments_analyzed': len(segment_analyses),
                    'opportunities_found': len(opportunities),
                    'analysis_scope': analysis_scope,
                    'processing_time_ms': processing_time,
                    'generated_at': datetime.now(timezone.utc).isoformat()
                },
                'market_segments': segment_analyses,
                'cross_segment_analysis': cross_segment_analysis,
                'investment_opportunities': opportunities,
                'market_forecast': market_forecast,
                'competitive_landscape': competitive_analysis,
                'market_health_score': market_health,
                'executive_summary': await self._generate_executive_summary(
                    segment_analyses, opportunities, market_forecast
                ),
                'actionable_insights': await self._generate_actionable_insights(
                    segment_analyses, opportunities
                )
            }
            
            # Update intelligence metrics
            await self._update_intelligence_metrics(comprehensive_analysis)
            
            # Cache analysis for future reference
            cache_key = f"comprehensive_{len(market_data)}_{analysis_scope}"
            self.analysis_cache[cache_key] = comprehensive_analysis
            
            logger.info(f"Market analysis complete in {processing_time:.1f}ms")
            
            return comprehensive_analysis
            
        except Exception as e:
            logger.error(f"Comprehensive market analysis failed: {e}")
            return {
                'error': str(e),
                'analysis_overview': {
                    'failed_analysis': True,
                    'error_timestamp': datetime.now(timezone.utc).isoformat()
                }
            }
    

    async def analyze_single_item(
        self,
        boat_data: Dict[str, Any],
        comparable_count: int = 10,
    ) -> Dict[str, Any]:
        """Per-item market summary used by the recommendation pipeline.

        Returns a flat dict with the four canonical keys
        (`price_position`, `market_value`, `price_trend`, `demand_level`)
        plus optional diagnostics. Composes
        :meth:`analyze_pricing_intelligence` (per-item pricing) and
        :meth:`identify_market_trends` (segment-level trend/demand) so
        callers in `semantic_search_recommendation_engine` get a single
        consolidated view of one listing's market position.
        """
        price = self._extract_price(boat_data) or 0.0
        result: Dict[str, Any] = {
            'price_position': 'unknown',
            'market_value': price,
            'price_trend': 'stable',
            'demand_level': 'medium',
        }

        try:
            pricing = await self.analyze_pricing_intelligence(
                boat_data, comparable_count=comparable_count
            )
        except Exception as e:
            logger.warning(f"analyze_single_item: pricing leg failed: {e}")
            pricing = {}

        comparable_analysis = pricing.get('comparable_analysis') or {}
        avg_price = comparable_analysis.get('average_price')
        if isinstance(avg_price, (int, float)) and avg_price > 0:
            result['market_value'] = float(avg_price)
            if price > 0:
                ratio = price / avg_price
                if ratio < 0.9:
                    result['price_position'] = 'below_market'
                elif ratio > 1.1:
                    result['price_position'] = 'above_market'
                else:
                    result['price_position'] = 'at_market'

        recommendation = pricing.get('price_recommendation') or {}
        if isinstance(recommendation, dict) and recommendation.get('confidence') is not None:
            result['pricing_confidence'] = recommendation.get('confidence')

        try:
            segment = self._classify_market_segment(boat_data)
            trends = await self.identify_market_trends(
                historical_days=90, forecast_days=30
            )
        except Exception as e:
            logger.warning(f"analyze_single_item: trend leg failed: {e}")
            trends = {}
            segment = None

        segment_trends = (trends or {}).get('segment_trends') or {}
        seg_key = segment.value if segment is not None else None
        seg_trend = segment_trends.get(seg_key) if seg_key else None
        if isinstance(seg_trend, dict):
            direction = (seg_trend.get('trend_direction')
                         or seg_trend.get('direction')
                         or 'stable')
            result['price_trend'] = str(direction).lower()
            demand = (seg_trend.get('demand_level')
                      or seg_trend.get('demand')
                      or 'medium')
            result['demand_level'] = str(demand).lower()

        result['segment'] = seg_key
        result['generated_at'] = datetime.now(timezone.utc).isoformat()
        return result


    async def _segment_market_data(self, market_data: List[Dict[str, Any]]) -> Dict[MarketSegment, List[Dict[str, Any]]]:
        """Segment market data by price ranges and characteristics"""
        segmented_data = {segment: [] for segment in MarketSegment}
        
        for item in market_data:
            segment = self._classify_market_segment(item)
            segmented_data[segment].append(item)
        
        return segmented_data
    

    def _classify_market_segment(self, item: Dict[str, Any]) -> MarketSegment:
        """Classify a boat listing into market segment"""
        price = self._extract_price(item)
        year = extract_numeric_from_dict(item, ['year', 'model_year'])
        boat_type = item.get('boat_type', '').lower()
        
        # Handle commercial vessels
        if 'commercial' in boat_type or 'charter' in boat_type:
            return MarketSegment.COMMERCIAL
        
        # Handle vintage boats (pre-1980)
        if year and year < 1980:
            return MarketSegment.VINTAGE
        
        # Classify by price
        if price:
            for segment, (min_price, max_price) in self.segment_thresholds.items():
                if min_price <= price < max_price:
                    return segment
        
        # Default to mid-range if price unavailable
        return MarketSegment.MID_RANGE
    

    async def _analyze_market_segment(
        self, 
        segment: MarketSegment, 
        data: List[Dict[str, Any]], 
        scope: str
    ) -> Dict[str, Any]:
        """Analyze a specific market segment comprehensively"""
        
        # Calculate basic metrics
        metrics = await self._calculate_segment_metrics(segment, data)
        
        # Analyze trends
        trend_analysis = await self._analyze_segment_trends(segment, data, 30)
        
        # Geographic analysis
        geographic_analysis = await self._analyze_geographic_distribution(data)
        
        # Quality and condition analysis
        condition_analysis = await self._analyze_condition_distribution(data)
        
        # Price efficiency analysis
        price_efficiency = await self._analyze_price_efficiency(data)
        
        # Inventory velocity analysis
        velocity_analysis = await self._analyze_inventory_velocity(data)
        
        analysis = {
            'segment_overview': {
                'segment': segment.value,
                'total_listings': len(data),
                'analysis_scope': scope,
                'data_quality_score': self._assess_data_quality(data)
            },
            'market_metrics': metrics,
            'trend_analysis': trend_analysis,
            'geographic_distribution': geographic_analysis,
            'condition_analysis': condition_analysis,
            'price_efficiency': price_efficiency,
            'inventory_velocity': velocity_analysis,
            'segment_health_score': await self._calculate_segment_health(
                metrics, trend_analysis, velocity_analysis
            )
        }
        
        # Add detailed analysis for full scope
        if scope == "full":
            analysis['detailed_analytics'] = {
                'price_distribution': await self._analyze_price_distribution(data),
                'feature_analysis': await self._analyze_feature_popularity(data),
                'brand_analysis': await self._analyze_brand_performance(data),
                'size_analysis': await self._analyze_size_preferences(data)
            }
        
        return analysis
    

    async def _calculate_segment_metrics(self, segment: MarketSegment, data: List[Dict[str, Any]]) -> MarketMetrics:
        """Calculate metrics for a market segment"""
        
        prices = [self._extract_price(item) for item in data if self._extract_price(item)]
        lengths = [extract_numeric_from_dict(item, ['length', 'loa']) for item in data]
        lengths = [l for l in lengths if l]
        
        # Price metrics
        avg_price = statistics.mean(prices) if prices else 0
        median_price = statistics.median(prices) if prices else 0
        price_range = (min(prices), max(prices)) if prices else (0, 0)
        
        # Price per foot
        price_per_foot_values = []
        for item in data:
            price = self._extract_price(item)
            length = extract_numeric_from_dict(item, ['length', 'loa'])
            if price and length and length > 0:
                price_per_foot_values.append(price / length)
        
        price_per_foot_avg = statistics.mean(price_per_foot_values) if price_per_foot_values else 0
        
        # Geographic distribution
        geographic_dist = defaultdict(int)
        for item in data:
            region = self._classify_geographic_region(item.get('location', ''))
            geographic_dist[region] += 1
        
        # Condition distribution
        condition_dist = defaultdict(int)
        for item in data:
            condition = item.get('condition', 'unknown').lower()
            condition_dist[condition] += 1
        
        # Age distribution (by decade)
        age_dist = defaultdict(int)
        current_year = datetime.now().year
        for item in data:
            year = extract_numeric_from_dict(item, ['year', 'model_year'])
            if year:
                decade = (current_year - year) // 10 * 10
                age_dist[f"{decade}s"] += 1
        
        return MarketMetrics(
            segment=segment,
            avg_price=avg_price,
            median_price=median_price,
            price_range=price_range,
            inventory_count=len(data),
            days_on_market_avg=self._calculate_days_on_market(data),
            price_per_foot_avg=price_per_foot_avg,
            geographic_distribution=dict(geographic_dist),
            condition_distribution=dict(condition_dist),
            age_distribution=dict(age_dist)
        )
    

    def _extract_price(self, item: Dict[str, Any]) -> Optional[float]:
        """Extract price from item data"""
        return extract_numeric_from_dict(item, ['price', 'asking_price', 'list_price', 'value'])
    

    def _classify_geographic_region(self, location: str) -> str:
        """Classify location into geographic region"""
        if not location:
            return 'unknown'
        
        location_lower = location.lower()
        
        for region, states in self.regions.items():
            if any(state in location_lower for state in states):
                return region
        
        return 'other'
    

    def _calculate_days_on_market(self, data: List[Dict[str, Any]]) -> float:
        """Calculate average days on market"""
        days_values = []
        
        for item in data:
            listed_date = item.get('listed_date')
            if listed_date:
                try:
                    if isinstance(listed_date, str):
                        listed = datetime.fromisoformat(listed_date.replace('Z', '+00:00'))
                    else:
                        listed = listed_date
                    # Treat naive datetimes as UTC so subtraction never mixes tz-aware/naive.
                    if listed.tzinfo is None:
                        listed = listed.replace(tzinfo=timezone.utc)

                    days_on_market = (datetime.now(timezone.utc) - listed).days
                    if days_on_market >= 0:
                        days_values.append(days_on_market)
                except Exception:
                    continue
        
        return statistics.mean(days_values) if days_values else 0
    

    def _assess_data_quality(self, data: List[Dict[str, Any]]) -> float:
        """Assess data quality score for the dataset"""
        if not data:
            return 0.0
        
        required_fields = ['price', 'year', 'make', 'model', 'location']
        optional_fields = ['condition', 'length', 'description', 'features']
        
        quality_scores = []
        
        for item in data:
            score = 0.0
            
            # Required fields (60% of score)
            for field in required_fields:
                if field in item and item[field]:
                    score += 0.12  # 60% / 5 fields
            
            # Optional fields (40% of score)
            for field in optional_fields:
                if field in item and item[field]:
                    score += 0.10  # 40% / 4 fields
            
            quality_scores.append(min(score, 1.0))
        
        return statistics.mean(quality_scores)
    
    # Price Prediction and Forecasting Methods
    

    async def get_market_intelligence_summary(self) -> Dict[str, Any]:
        """Get market intelligence summary"""
        return {
            'analyzer_status': {
                'initialized': hasattr(self, 'market_segments'),
                'segments_tracked': len(self.market_segments),
                'analysis_cache_size': len(self.analysis_cache),
                'historical_data_points': sum(len(data) for data in self.historical_metrics.values())
            },
            'intelligence_metrics': self.intelligence_metrics,
            'market_segments_configured': {
                segment.value: threshold for segment, threshold in self.segment_thresholds.items()
            },
            'geographic_regions': list(self.regions.keys()),
            'seasonal_factors_configured': len(self.seasonal_factors) > 0,
            'last_analysis_timestamp': max(
                [datetime.fromisoformat(analysis.get('analysis_overview', {}).get('generated_at', '2000-01-01'))
                 for analysis in self.analysis_cache.values()],
                default=datetime(2000, 1, 1)
            ).isoformat() if self.analysis_cache else None
        }


    async def get_system_status(self) -> Dict[str, Any]:
        """Get the system status for the market intelligence analyzer - called by system-status API endpoint"""
        try:
            summary = await self.get_market_intelligence_summary()
            return {
                'status': health_status.Healthy,
                'engine_type': 'MarketIntelligenceAnalyzer',
                'summary': summary,
                'capabilities': {
                    'vector_service_connected': self.vector_service is not None,
                    'clustering_engine_connected': self.clustering_engine is not None,
                    'market_segments_available': len(self.market_segments) > 0,
                    'historical_data_available': any(len(data) > 0 for data in self.historical_metrics.values()),
                    'analysis_scopes': ['comprehensive', 'basic', 'quick'],
                    'supported_regions': list(self.regions.keys())
                },
                'timestamp': datetime.now(timezone.utc).isoformat()
            }
        except Exception as e:
            logger.error(f"Failed to get market intelligence system status: {e}")
            return {
                'status': 'error',
                'error': str(e),
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

    # Helper methods for market analysis


    async def _analyze_cross_segment_dynamics(self, segmented_data: Dict) -> Dict[str, Any]:
        """Analyze dynamics across market segments using actual segment data"""
        try:
            segment_stats = {}
            for segment, data in segmented_data.items():
                if not data:
                    continue
                segment_name = segment.value if hasattr(segment, 'value') else str(segment)
                prices = [self._extract_price(item) for item in data if self._extract_price(item)]
                if prices:
                    segment_stats[segment_name] = {
                        'count': len(data),
                        'avg_price': statistics.mean(prices),
                        'median_price': statistics.median(prices),
                        'min_price': min(prices),
                        'max_price': max(prices),
                        'price_std': statistics.stdev(prices) if len(prices) > 1 else 0
                    }

            # Analyze segment interactions: price overlap between segments
            segment_interactions = {}
            segment_names = list(segment_stats.keys())
            for i, seg_a in enumerate(segment_names):
                for seg_b in segment_names[i + 1:]:
                    stats_a = segment_stats[seg_a]
                    stats_b = segment_stats[seg_b]
                    # Check for price range overlap
                    overlap = max(0, min(stats_a['max_price'], stats_b['max_price']) - max(stats_a['min_price'], stats_b['min_price']))
                    range_a = stats_a['max_price'] - stats_a['min_price']
                    range_b = stats_b['max_price'] - stats_b['min_price']
                    total_range = max(range_a, 1) + max(range_b, 1)
                    overlap_ratio = (overlap * 2) / total_range if total_range > 0 else 0

                    segment_interactions[f"{seg_a}_vs_{seg_b}"] = {
                        'price_overlap_ratio': round(overlap_ratio, 3),
                        'avg_price_ratio': round(stats_a['avg_price'] / max(stats_b['avg_price'], 1), 3),
                        'size_ratio': round(stats_a['count'] / max(stats_b['count'], 1), 3)
                    }

            # Identify cross-segment trends
            cross_segment_trends = []
            if len(segment_stats) >= 2:
                total_listings = sum(s['count'] for s in segment_stats.values())
                for seg_name, stats in segment_stats.items():
                    market_share = stats['count'] / max(total_listings, 1)
                    if market_share > 0.4:
                        cross_segment_trends.append({
                            'trend': f"{seg_name} dominates the market",
                            'market_share': round(market_share, 3),
                            'significance': 'high'
                        })
                    elif market_share < 0.05:
                        cross_segment_trends.append({
                            'trend': f"{seg_name} has minimal representation",
                            'market_share': round(market_share, 3),
                            'significance': 'low'
                        })

            return {
                'segment_interactions': segment_interactions,
                'cross_segment_trends': cross_segment_trends,
                'migration_patterns': {},  # Requires historical data to track segment movement over time
                'segment_statistics': segment_stats,
                'total_segments_analyzed': len(segment_stats)
            }
        except Exception as e:
            logger.error(f"Error analyzing cross-segment dynamics: {e}")
            return {
                'segment_interactions': {},
                'cross_segment_trends': [],
                'migration_patterns': {},
                'error': str(e)
            }


    async def _calculate_market_health(self, segmented_data: Dict) -> Dict[str, Any]:
        """Calculate overall market health score"""
        try:
            all_items = []
            for data in segmented_data.values():
                all_items.extend(data)

            if not all_items:
                return {
                    'health_score': 0.0,
                    'health_indicators': {},
                    'health_status': 'poor'
                }

            # Sub-score 1: Inventory count (more = healthier, normalize via count/100, capped at 1)
            inventory_count = len(all_items)
            inventory_score = min(1.0, inventory_count / 100)

            # Sub-score 2: Price stability (1 - normalized std dev)
            prices = [self._extract_price(item) for item in all_items if self._extract_price(item)]
            if len(prices) > 1:
                price_mean = statistics.mean(prices)
                price_std = statistics.stdev(prices)
                normalized_std = (price_std / price_mean) if price_mean > 0 else 1.0
                price_stability_score = max(0.0, 1.0 - normalized_std)
            elif len(prices) == 1:
                price_stability_score = 0.5
            else:
                price_stability_score = 0.0

            # Sub-score 3: Segment diversity (active segments / total segments)
            total_segments = len(MarketSegment)
            active_segments = sum(1 for data in segmented_data.values() if len(data) > 0)
            diversity_score = active_segments / total_segments if total_segments > 0 else 0.0

            # Sub-score 4: Data freshness (check listed_date recency)
            now = datetime.now(timezone.utc)
            freshness_values = []
            for item in all_items:
                listed_date = item.get('listed_date')
                if listed_date:
                    try:
                        if isinstance(listed_date, str):
                            listed = datetime.fromisoformat(listed_date.replace('Z', '+00:00'))
                            listed = listed.replace(tzinfo=None)
                        else:
                            listed = listed_date
                        days_old = (now - listed).days
                        # Fresh (<7 days) = 1.0, older linearly decreasing, >90 days = 0
                        freshness = max(0.0, 1.0 - (days_old / 90))
                        freshness_values.append(freshness)
                    except Exception:
                        continue

            freshness_score = statistics.mean(freshness_values) if freshness_values else 0.3

            # Composite score: average of four sub-scores
            health_score = (inventory_score + price_stability_score + diversity_score + freshness_score) / 4
            health_score = round(health_score, 3)

            # Map to status
            if health_score > 0.8:
                health_status = 'excellent'
            elif health_score > 0.6:
                health_status = 'healthy'
            elif health_score > 0.4:
                health_status = 'fair'
            else:
                health_status = 'poor'

            return {
                'health_score': health_score,
                'health_indicators': {
                    'inventory_score': round(inventory_score, 3),
                    'price_stability_score': round(price_stability_score, 3),
                    'diversity_score': round(diversity_score, 3),
                    'freshness_score': round(freshness_score, 3),
                    'inventory_count': inventory_count,
                    'active_segments': active_segments,
                    'total_segments': total_segments
                },
                'health_status': health_status
            }

        except Exception as e:
            logger.error(f"Error calculating market health: {e}")
            return {
                'health_score': 0.0,
                'health_indicators': {},
                'health_status': 'error'
            }


    async def _generate_executive_summary(self, segment_analyses: Dict, opportunities: List, forecast: Dict) -> str:
        """Generate executive summary of market analysis"""
        try:
            num_segments = len(segment_analyses)
            num_opportunities = len(opportunities)
            outlook = forecast.get('outlook', 'neutral') if isinstance(forecast, dict) else 'neutral'

            # Find dominant segment by listing count
            dominant_segment = None
            max_listings = 0
            for seg_name, seg_data in segment_analyses.items():
                if isinstance(seg_data, dict):
                    overview = seg_data.get('segment_overview', {})
                    listings = overview.get('total_listings', 0)
                    if listings > max_listings:
                        max_listings = listings
                        dominant_segment = seg_name

            parts = [
                f"Comprehensive market analysis covered {num_segments} segment{'s' if num_segments != 1 else ''}"
                f" and identified {num_opportunities} investment opportunit{'ies' if num_opportunities != 1 else 'y'}."
            ]

            direction_map = {
                'bullish': 'upward',
                'bearish': 'downward',
                'neutral': 'stable'
            }
            direction = direction_map.get(outlook, 'stable')
            parts.append(f"The overall market direction is {direction} with a {outlook} outlook.")

            if dominant_segment:
                parts.append(
                    f"The {dominant_segment} segment leads with {max_listings} active listing{'s' if max_listings != 1 else ''}."
                )

            return ' '.join(parts)

        except Exception as e:
            logger.error(f"Error generating executive summary: {e}")
            return f"Market analysis completed with {len(segment_analyses)} segments analyzed."


    async def _generate_actionable_insights(self, segment_analyses: Dict, opportunities: List) -> List[str]:
        """Generate actionable insights from analysis"""
        try:
            insights = []

            if not segment_analyses:
                return ["Insufficient data to generate actionable insights. Continue monitoring market trends."]

            # Insight 1: Segment with most inventory
            max_inventory_segment = None
            max_inventory_count = 0
            for seg_name, seg_data in segment_analyses.items():
                if isinstance(seg_data, dict):
                    count = seg_data.get('segment_overview', {}).get('total_listings', 0)
                    if count > max_inventory_count:
                        max_inventory_count = count
                        max_inventory_segment = seg_name
            if max_inventory_segment:
                insights.append(
                    f"The {max_inventory_segment} segment has the most inventory with {max_inventory_count} listings, "
                    f"offering the widest selection for buyers."
                )

            # Insight 2: Segment with highest average price
            max_avg_segment = None
            max_avg_price = 0
            for seg_name, seg_data in segment_analyses.items():
                if isinstance(seg_data, dict):
                    metrics = seg_data.get('market_metrics')
                    if metrics:
                        avg_price = metrics.avg_price if hasattr(metrics, 'avg_price') else 0
                        if avg_price > max_avg_price:
                            max_avg_price = avg_price
                            max_avg_segment = seg_name
            if max_avg_segment and max_avg_price > 0:
                insights.append(
                    f"The {max_avg_segment} segment commands the highest average price at ${max_avg_price:,.0f}."
                )

            # Insight 3: Underpriced opportunities
            if opportunities:
                insights.append(
                    f"There are {len(opportunities)} boats priced significantly below market value, "
                    f"representing potential investment opportunities."
                )
            else:
                insights.append(
                    "No significantly underpriced boats were detected; the market is efficiently priced."
                )

            # Insight 4: Dominant makes
            make_counter = Counter()
            for seg_name, seg_data in segment_analyses.items():
                if isinstance(seg_data, dict):
                    brand_data = seg_data.get('detailed_analytics', {}).get('brand_analysis', {})
                    if brand_data:
                        for make, count_val in brand_data.items():
                            if isinstance(count_val, (int, float)):
                                make_counter[make] += count_val
            if make_counter:
                top_makes = make_counter.most_common(3)
                makes_str = ', '.join(m[0] for m in top_makes)
                insights.append(f"The most represented makes are {makes_str}, dominating the current listings.")

            # Insight 5: Seasonal timing
            current_month = datetime.now().month
            seasonal_factor = self.seasonal_factors.get(current_month, 1.0)
            if seasonal_factor >= 1.2:
                insights.append(
                    "Current seasonal conditions are highly favorable for selling, with demand above average."
                )
            elif seasonal_factor <= 0.8:
                insights.append(
                    "Current seasonal conditions favor buyers, as demand is below average. "
                    "Consider delaying sales if possible."
                )
            else:
                insights.append(
                    "Seasonal conditions are neutral, with neither strong buying nor selling pressure."
                )

            return insights if insights else ["Continue monitoring market trends."]

        except Exception as e:
            logger.error(f"Error generating actionable insights: {e}")
            return ["Continue monitoring market trends."]


    async def _update_intelligence_metrics(self, analysis: Dict) -> None:
        """Update intelligence metrics after analysis"""
        self.intelligence_metrics['total_analyses'] += 1


    async def _analyze_geographic_distribution(self, data: List) -> Dict[str, Any]:
        """Analyze geographic distribution"""
        distribution = defaultdict(int)
        for item in data:
            region = self._classify_geographic_region(item.get('location', ''))
            distribution[region] += 1
        return dict(distribution)


    async def _analyze_condition_distribution(self, data: List) -> Dict[str, Any]:
        """Analyze condition distribution"""
        distribution = defaultdict(int)
        for item in data:
            condition = item.get('condition', 'unknown')
            distribution[condition] += 1
        return dict(distribution)


    async def _analyze_price_efficiency(self, data: List) -> Dict[str, Any]:
        """Analyze price efficiency by comparing prices to expected value based on size/age"""
        prices = [self._extract_price(item) for item in data if self._extract_price(item)]
        if not prices or len(prices) < 2:
            return {'efficiency_score': None, 'outliers': [], 'data_available': False}

        mean_price = statistics.mean(prices)
        std_dev = statistics.stdev(prices) if len(prices) > 1 else 0

        # Identify outliers (prices more than 2 standard deviations from mean)
        outliers = []
        if std_dev > 0:
            for i, item in enumerate(data):
                price = self._extract_price(item)
                if price and abs(price - mean_price) > 2 * std_dev:
                    outliers.append({
                        'index': i,
                        'price': price,
                        'deviation': round((price - mean_price) / std_dev, 2)
                    })

        # Efficiency score: ratio of listings within 1 std dev (tighter clustering = more efficient)
        within_one_std = sum(1 for p in prices if abs(p - mean_price) <= std_dev)
        efficiency_score = round(within_one_std / len(prices), 2) if prices else None

        return {
            'efficiency_score': efficiency_score,
            'outliers': outliers,
            'mean_price': round(mean_price, 2),
            'std_dev': round(std_dev, 2),
            'data_available': True
        }


    async def _analyze_inventory_velocity(self, data: List) -> Dict[str, Any]:
        """Analyze inventory velocity based on listing dates"""
        days_on_market = []
        for item in data:
            listed_date = item.get('listed_date')
            if listed_date:
                try:
                    if isinstance(listed_date, str):
                        listed = datetime.fromisoformat(listed_date.replace('Z', '+00:00'))
                    else:
                        listed = listed_date
                    dom = (datetime.now(timezone.utc) - listed.replace(tzinfo=None)).days
                    if dom >= 0:
                        days_on_market.append(dom)
                except (ValueError, TypeError, AttributeError):
                    continue

        if not days_on_market:
            return {'avg_days_on_market': None, 'velocity_trend': 'insufficient_data', 'data_available': False}

        avg_dom = statistics.mean(days_on_market)

        # Determine velocity trend based on median vs recent listings
        median_dom = statistics.median(days_on_market)
        if len(days_on_market) >= 4:
            recent_half = sorted(days_on_market)[:len(days_on_market) // 2]
            recent_avg = statistics.mean(recent_half)
            if recent_avg < avg_dom * 0.8:
                velocity_trend = 'accelerating'
            elif recent_avg > avg_dom * 1.2:
                velocity_trend = 'decelerating'
            else:
                velocity_trend = 'stable'
        else:
            velocity_trend = 'stable'

        return {
            'avg_days_on_market': round(avg_dom, 1),
            'median_days_on_market': round(median_dom, 1),
            'velocity_trend': velocity_trend,
            'sample_size': len(days_on_market),
            'data_available': True
        }


    async def _calculate_segment_health(self, metrics, trends, velocity) -> float:
        """Calculate segment health score from metrics, trends, and velocity data"""
        score = 0.0
        factors = 0

        # Factor 1: Inventory count (more listings = healthier market)
        if hasattr(metrics, 'inventory_count') and metrics.inventory_count > 0:
            inv_score = min(1.0, metrics.inventory_count / 50.0)
            score += inv_score
            factors += 1

        # Factor 2: Price spread (tighter range relative to median = healthier)
        if hasattr(metrics, 'price_range') and hasattr(metrics, 'median_price') and metrics.median_price > 0:
            price_min, price_max = metrics.price_range
            spread = (price_max - price_min) / metrics.median_price if metrics.median_price > 0 else 0
            # Moderate spread (0.5-2.0) is healthy; extreme spread is unhealthy
            if 0.3 <= spread <= 3.0:
                score += 0.8
            elif spread < 0.3:
                score += 0.5  # Too tight - limited market
            else:
                score += 0.3  # Too wide - fragmented market
            factors += 1

        # Factor 3: Velocity/days on market
        if isinstance(velocity, dict) and velocity.get('data_available'):
            avg_dom = velocity.get('avg_days_on_market')
            if avg_dom is not None:
                # Lower days on market = healthier
                if avg_dom < 30:
                    score += 1.0
                elif avg_dom < 90:
                    score += 0.7
                elif avg_dom < 180:
                    score += 0.4
                else:
                    score += 0.2
                factors += 1

        if factors == 0:
            return 0.0

        return round(score / factors, 2)


    async def _analyze_price_distribution(self, data: List) -> Dict[str, Any]:
        """Analyze price distribution"""
        prices = [self._extract_price(item) for item in data if self._extract_price(item)]
        if not prices:
            return {'distribution': 'insufficient_data'}
        return {
            'min': min(prices),
            'max': max(prices),
            'mean': statistics.mean(prices),
            'median': statistics.median(prices),
            'std_dev': statistics.stdev(prices) if len(prices) > 1 else 0
        }


    async def _analyze_feature_popularity(self, data: List) -> Dict[str, int]:
        """Analyze feature popularity by counting occurrences across listings"""
        feature_counts: Dict[str, int] = defaultdict(int)
        for item in data:
            features = item.get('features', [])
            if isinstance(features, list):
                for feature in features:
                    if isinstance(feature, str) and feature.strip():
                        feature_counts[feature.strip().lower()] += 1
            elif isinstance(features, str) and features.strip():
                for feature in features.split(','):
                    if feature.strip():
                        feature_counts[feature.strip().lower()] += 1

        # Return sorted by count descending, limited to top 20
        sorted_features = dict(sorted(feature_counts.items(), key=lambda x: x[1], reverse=True)[:20])
        return sorted_features


    async def _analyze_brand_performance(self, data: List) -> Dict[str, Any]:
        """Analyze brand performance by aggregating metrics per make"""
        brand_data: Dict[str, list] = defaultdict(list)
        for item in data:
            make = item.get('make', '').strip()
            if not make:
                continue
            price = self._extract_price(item)
            if price:
                brand_data[make].append(price)

        if not brand_data:
            return {}

        result = {}
        for brand, prices in brand_data.items():
            result[brand] = {
                'listing_count': len(prices),
                'avg_price': round(statistics.mean(prices), 2),
                'price_range': [min(prices), max(prices)]
            }

        return result


    async def _analyze_size_preferences(self, data: List) -> Dict[str, Any]:
        """Analyze size preferences by grouping listings into length ranges"""
        size_buckets: Dict[str, int] = defaultdict(int)
        lengths = []
        for item in data:
            length = extract_numeric_from_dict(item, ['length', 'loa', 'length_overall'])
            if length and length > 0:
                lengths.append(length)
                if length < 20:
                    size_buckets['under_20ft'] += 1
                elif length < 30:
                    size_buckets['20_30ft'] += 1
                elif length < 40:
                    size_buckets['30_40ft'] += 1
                elif length < 50:
                    size_buckets['40_50ft'] += 1
                else:
                    size_buckets['50ft_plus'] += 1

        if not lengths:
            return {'distribution': {}, 'data_available': False}

        return {
            'distribution': dict(size_buckets),
            'avg_length': round(statistics.mean(lengths), 1),
            'median_length': round(statistics.median(lengths), 1),
            'data_available': True
        }


