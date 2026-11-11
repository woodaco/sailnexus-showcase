"""Competitive analysis: competitor benchmarking, market leaders, gaps, threats.

Owns the ``CompetitiveAnalysis`` dataclass and competitive landscape logic.
"""

import logging
import statistics
from collections import Counter, defaultdict
from dataclasses import dataclass
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional

from utils.data_utils import extract_numeric_from_dict

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..market_intelligence_analyzer import MarketSegment


@dataclass
class CompetitiveAnalysis:
    """Competitive market analysis"""
    segment: MarketSegment
    market_leaders: List[Dict[str, Any]]
    pricing_strategies: Dict[str, Any]
    competitive_advantages: List[str]
    market_gaps: List[Dict[str, Any]]
    threat_assessment: Dict[str, float]
    opportunity_score: float




class CompetitiveAnalysisMixin:
    """Mixin providing methods that own this domain. See module docstring."""

    async def generate_competitive_analysis(
        self,
        competitor_ids: Optional[List[str]] = None
    ) -> Dict[str, Any]:
        """
        Analyze competitive landscape across boat listings.

        Groups listings by make/model, calculates market share per manufacturer,
        identifies pricing strategies (above/below median), detects market gaps
        (segments with low inventory), and returns competitive rankings and opportunities.
        """
        try:
            logger.info(f"Generating competitive analysis: competitor_ids={competitor_ids}")

            # Aggregate all market data
            all_items = []
            for segment_items in self.market_data.values():
                all_items.extend(segment_items)

            if not all_items:
                return {
                    'success': True,
                    'data': {
                        'analysis_id': f"comp_{datetime.now(timezone.utc).strftime('%Y%m%d%H%M%S')}",
                        'analysis_date': datetime.now(timezone.utc).isoformat(),
                        'market_category': 'all',
                        'analysis_scope': 'comprehensive',
                        'overall_competitive_score': 0.0,
                        'market_position': 'insufficient_data',
                        'competitors': [],
                        'market_share': {
                            'total_market_size': 0,
                            'competitor_shares': {},
                            'market_leader': '',
                            'market_concentration': 0.0,
                            'emerging_players': []
                        },
                        'competitive_position': {
                            'core_strengths': [],
                            'key_weaknesses': [],
                            'competitive_advantages': [],
                            'vulnerability_areas': [],
                            'overall_position_score': 0.0
                        },
                        'strategic_recommendations': [],
                        'threats': [],
                        'opportunities': []
                    }
                }

            # Group by make (manufacturer)
            make_data = defaultdict(list)
            for item in all_items:
                make = (item.get('make') or '').strip()
                if make:
                    make_data[make].append(item)

            # Filter by competitor_ids if provided
            if competitor_ids:
                competitor_ids_lower = [cid.lower() for cid in competitor_ids]
                filtered_makes = {
                    make: items for make, items in make_data.items()
                    if make.lower() in competitor_ids_lower
                }
                if filtered_makes:
                    make_data = filtered_makes

            total_listings = sum(len(items) for items in make_data.values())

            # Calculate market shares and build competitor analyses
            competitors = []
            competitor_shares = {}
            all_prices = [self._extract_price(item) for item in all_items if self._extract_price(item)]
            overall_median_price = statistics.median(all_prices) if all_prices else 0

            for make, items in sorted(make_data.items(), key=lambda x: len(x[1]), reverse=True):
                listing_count = len(items)
                market_share = listing_count / total_listings if total_listings > 0 else 0
                competitor_shares[make] = round(market_share * 100, 2)

                prices = [self._extract_price(item) for item in items if self._extract_price(item)]
                avg_price = statistics.mean(prices) if prices else 0

                # Determine pricing strategy
                if overall_median_price > 0:
                    price_ratio = avg_price / overall_median_price
                    if price_ratio > 1.15:
                        pricing_strategy = 'premium'
                    elif price_ratio < 0.85:
                        pricing_strategy = 'value'
                    else:
                        pricing_strategy = 'competitive'
                else:
                    pricing_strategy = 'unknown'

                # Calculate days on market
                dom = self._calculate_days_on_market(items)

                # Identify strengths and weaknesses
                strengths = []
                weaknesses = []
                if market_share > 0.15:
                    strengths.append("Strong market presence")
                if dom < 30:
                    strengths.append("Fast inventory turnover")
                elif dom > 90:
                    weaknesses.append("Slow inventory turnover")
                if pricing_strategy == 'premium':
                    strengths.append("Premium pricing power")
                elif pricing_strategy == 'value':
                    strengths.append("Value positioning attracts budget buyers")
                if listing_count < 5:
                    weaknesses.append("Limited inventory")
                if len(prices) > 1:
                    cv = statistics.stdev(prices) / avg_price if avg_price > 0 else 0
                    if cv < 0.3:
                        strengths.append("Consistent pricing strategy")
                    elif cv > 0.6:
                        weaknesses.append("Inconsistent pricing")

                # Price competitiveness score (0-1)
                price_competitiveness = max(0, min(1.0, 1.0 - abs(price_ratio - 1.0))) if overall_median_price > 0 else 0.5

                # Competitive strength score
                competitive_strength = round(
                    market_share * 0.3 +
                    price_competitiveness * 0.3 +
                    min(1.0, listing_count / 50) * 0.2 +
                    (1.0 - min(1.0, dom / 180)) * 0.2,
                    3
                )

                competitor = {
                    'competitor_id': make.lower().replace(' ', '_'),
                    'competitor_name': make,
                    'market_share': round(market_share * 100, 2),
                    'competitive_strength': round(competitive_strength * 100, 2),
                    'competitive_position': 'leader' if market_share > 0.15 else 'challenger' if market_share > 0.05 else 'niche',
                    'key_strengths': strengths,
                    'key_weaknesses': weaknesses,
                    'differentiation_factors': [pricing_strategy, f"{listing_count} listings"],
                    'metrics': {
                        'total_listings': listing_count,
                        'average_price': round(avg_price, 2),
                        'price_competitiveness': round(price_competitiveness * 100, 2),
                        'days_on_market': round(dom, 1),
                        'inventory_turnover': round(365 / max(dom, 1), 2),
                        'customer_satisfaction': round(min(1.0, competitive_strength + 0.1) * 100, 1)
                    }
                }
                competitors.append(competitor)

            # Sort competitors by competitive strength
            competitors.sort(key=lambda c: c['competitive_strength'], reverse=True)

            # Market concentration (HHI)
            shares = [s / 100 for s in competitor_shares.values()]
            hhi = sum(s ** 2 for s in shares)

            market_leader = competitors[0]['competitor_name'] if competitors else ''

            # Identify emerging players (small share but growing, or new entrants)
            emerging = [c['competitor_name'] for c in competitors if c['competitive_position'] == 'niche' and c['metrics']['total_listings'] >= 3][:5]

            # Detect market gaps
            segment_counts = {seg.value: len(items) for seg, items in self.market_data.items() if items}
            avg_segment_count = statistics.mean(segment_counts.values()) if segment_counts else 0
            market_gaps = []
            for seg in MarketSegment:
                count = segment_counts.get(seg.value, 0)
                if count < avg_segment_count * 0.5:
                    market_gaps.append(seg.value)

            # Identify competitive advantages across the market
            competitive_advantages = []
            if len(make_data) > 10:
                competitive_advantages.append("Diverse manufacturer ecosystem")
            if all_prices and statistics.stdev(all_prices) / statistics.mean(all_prices) < 0.5:
                competitive_advantages.append("Stable pricing environment")

            # Identify threats
            threats = []
            if hhi > 0.25:
                threats.append({
                    'threat_type': 'concentration',
                    'description': 'Market is highly concentrated among few manufacturers',
                    'severity': round(hhi, 2),
                    'probability': 0.7,
                    'source': 'market_structure',
                    'mitigation_strategies': ['Diversify inventory sources', 'Build relationships with niche manufacturers']
                })
            if overall_median_price > 0 and len([p for p in all_prices if p > overall_median_price * 2]) > len(all_prices) * 0.2:
                threats.append({
                    'threat_type': 'pricing',
                    'description': 'Significant pricing outliers may indicate market instability',
                    'severity': 0.5,
                    'probability': 0.4,
                    'source': 'pricing_analysis',
                    'mitigation_strategies': ['Monitor pricing trends', 'Establish price benchmarks']
                })

            # Identify opportunities
            opportunities = []
            for gap_segment in market_gaps:
                opportunities.append({
                    'opportunity_type': 'market_gap',
                    'description': f"Low inventory in {gap_segment} segment presents expansion opportunity",
                    'potential': 0.7,
                    'feasibility': 0.6,
                    'market': gap_segment,
                    'required_actions': ['Source inventory for this segment', 'Develop marketing strategy']
                })

            # Strategic recommendations
            strategic_recommendations = []
            if market_gaps:
                strategic_recommendations.append({
                    'recommendation_type': 'expansion',
                    'recommendation': f"Expand into underserved segments: {', '.join(market_gaps[:3])}",
                    'priority': 'high',
                    'impact_score': 0.8,
                    'rationale': 'Low competition in these segments creates opportunity for market share growth',
                    'action_steps': ['Identify suppliers', 'Establish pricing strategy', 'Launch targeted marketing']
                })
            if hhi > 0.2:
                strategic_recommendations.append({
                    'recommendation_type': 'diversification',
                    'recommendation': 'Diversify manufacturer portfolio to reduce concentration risk',
                    'priority': 'medium',
                    'impact_score': 0.6,
                    'rationale': f'Market concentration (HHI={hhi:.3f}) suggests over-reliance on few manufacturers',
                    'action_steps': ['Identify alternative manufacturers', 'Negotiate partnerships', 'Evaluate import options']
                })

            # Overall competitive score
            overall_score = round(
                (1 - min(1.0, hhi)) * 0.3 +  # Lower concentration is better
                min(1.0, len(competitors) / 20) * 0.2 +  # More competitors indicates healthy market
                (1 - min(1.0, len(market_gaps) / len(MarketSegment))) * 0.3 +  # Fewer gaps is better
                min(1.0, total_listings / 100) * 0.2,  # More listings indicates active market
                3
            )

            if overall_score > 0.7:
                market_position = 'strong'
            elif overall_score > 0.4:
                market_position = 'moderate'
            else:
                market_position = 'developing'

            self.intelligence_metrics['competitive_analyses'] += 1

            return {
                'success': True,
                'data': {
                    'analysis_id': f"comp_{datetime.now(timezone.utc).strftime('%Y%m%d%H%M%S')}",
                    'analysis_date': datetime.now(timezone.utc).isoformat(),
                    'market_category': 'all',
                    'analysis_scope': 'comprehensive',
                    'overall_competitive_score': round(overall_score * 100, 2),
                    'market_position': market_position,
                    'competitors': competitors[:20],  # Top 20
                    'market_share': {
                        'total_market_size': total_listings,
                        'competitor_shares': dict(sorted(competitor_shares.items(), key=lambda x: x[1], reverse=True)[:20]),
                        'market_leader': market_leader,
                        'market_concentration': round(hhi, 4),
                        'emerging_players': emerging
                    },
                    'competitive_position': {
                        'core_strengths': competitive_advantages,
                        'key_weaknesses': [f"Gap in {g} segment" for g in market_gaps[:3]],
                        'competitive_advantages': competitive_advantages,
                        'vulnerability_areas': [t['description'] for t in threats],
                        'overall_position_score': round(overall_score * 100, 2)
                    },
                    'strategic_recommendations': strategic_recommendations,
                    'threats': threats,
                    'opportunities': opportunities
                }
            }

        except Exception as e:
            logger.error(f"Competitive analysis failed: {e}", exc_info=True)
            return {
                'success': False,
                'error': str(e),
                'data': {}
            }


    async def analyze_competitive_positioning(
        self, 
        target_segment: MarketSegment,
        analysis_depth: str = "standard"
    ) -> Dict[str, Any]:
        """
        Analyze competitive positioning within a specific market segment.
        """
        try:
            logger.info(f"Analyzing competitive positioning for {target_segment.value}")
            
            # Get segment data
            segment_data = await self._get_segment_data(target_segment)
            
            if not segment_data:
                return {
                    'competitive_analysis': 'insufficient_data',
                    'segment': target_segment.value
                }
            
            # Identify market leaders
            market_leaders = await self._identify_market_leaders(segment_data)
            
            # Analyze pricing strategies
            pricing_strategies = await self._analyze_pricing_strategies(segment_data)
            
            # Identify competitive gaps
            market_gaps = await self._identify_market_gaps(segment_data, target_segment)
            
            # Assess competitive threats
            threat_assessment = await self._assess_competitive_threats(segment_data)
            
            # Calculate opportunity scores
            opportunity_analysis = await self._calculate_opportunity_scores(
                segment_data, market_gaps, threat_assessment
            )
            
            # Generate strategic recommendations
            strategic_recommendations = await self._generate_strategic_recommendations(
                market_leaders, pricing_strategies, market_gaps, opportunity_analysis
            )
            
            return {
                'competitive_overview': {
                    'target_segment': target_segment.value,
                    'analysis_depth': analysis_depth,
                    'competitors_analyzed': len(market_leaders),
                    'market_size': len(segment_data),
                    'analysis_date': datetime.now(timezone.utc).isoformat()
                },
                'market_leaders': market_leaders,
                'pricing_strategies': pricing_strategies,
                'market_gaps': market_gaps,
                'competitive_threats': threat_assessment,
                'opportunity_analysis': opportunity_analysis,
                'strategic_recommendations': strategic_recommendations,
                'competitive_positioning_score': await self._calculate_positioning_score(
                    market_leaders, opportunity_analysis
                )
            }
            
        except Exception as e:
            logger.error(f"Competitive positioning analysis failed: {e}")
            return {'error': str(e)}
    
    # Core analysis methods
    

    async def _get_segment_data(self, segment) -> List[Dict]:
        """Get data for a specific market segment"""
        return list(self.market_data.get(segment, []))


    async def _identify_market_leaders(self, segment_data: List) -> List[Dict]:
        """Identify market leaders in segment"""
        try:
            if not segment_data:
                return []

            # Group by make
            make_data = defaultdict(lambda: {'count': 0, 'prices': [], 'ppf_values': []})
            total_listings = len(segment_data)

            for item in segment_data:
                make = item.get('make', '').strip()
                if not make:
                    continue

                make_data[make]['count'] += 1

                price = self._extract_price(item)
                if price and price > 0:
                    make_data[make]['prices'].append(price)

                length = extract_numeric_from_dict(item, ['length', 'loa'])
                if price and length and length > 0:
                    make_data[make]['ppf_values'].append(price / length)

            if not make_data:
                return []

            # Build leader list
            leaders = []
            for make, data in make_data.items():
                avg_price = statistics.mean(data['prices']) if data['prices'] else 0
                avg_ppf = statistics.mean(data['ppf_values']) if data['ppf_values'] else 0
                market_share_pct = (data['count'] / total_listings * 100) if total_listings > 0 else 0

                leaders.append({
                    'make': make,
                    'listing_count': data['count'],
                    'market_share_pct': round(market_share_pct, 2),
                    'avg_price': round(avg_price, 2),
                    'avg_price_per_foot': round(avg_ppf, 2)
                })

            # Sort by listing count descending, return top 5
            leaders.sort(key=lambda x: x['listing_count'], reverse=True)
            return leaders[:5]

        except Exception as e:
            logger.error(f"Error identifying market leaders: {e}")
            return []


    async def _analyze_pricing_strategies(self, segment_data: List) -> Dict[str, Any]:
        """Analyze pricing strategies in segment"""
        try:
            prices = [self._extract_price(item) for item in segment_data if self._extract_price(item)]

            if not prices:
                return {
                    'strategies': [],
                    'dominant_strategy': 'market_rate',
                    'price_stats': {}
                }

            mean_price = statistics.mean(prices)
            median_price = statistics.median(prices)
            std_dev = statistics.stdev(prices) if len(prices) > 1 else 0

            # Determine distribution type
            if mean_price > 0 and std_dev < mean_price * 0.15:
                distribution_type = 'clustered'
            elif mean_price > 0 and std_dev > mean_price * 0.4:
                distribution_type = 'dispersed'
            else:
                distribution_type = 'moderate'

            # Check for bi-modal distribution
            sorted_prices = sorted(prices)
            is_bimodal = False
            if len(sorted_prices) >= 4:
                mid = len(sorted_prices) // 2
                lower_half = sorted_prices[:mid]
                upper_half = sorted_prices[mid:]
                lower_mean = statistics.mean(lower_half)
                upper_mean = statistics.mean(upper_half)
                if (upper_mean - lower_mean) > std_dev:
                    is_bimodal = True

            # Identify strategies
            strategies = []

            if distribution_type == 'clustered':
                strategies.append({
                    'strategy': 'competitive_pricing',
                    'description': 'Prices are tightly clustered around market rate',
                    'relevance': 'high'
                })
            elif distribution_type == 'dispersed':
                strategies.append({
                    'strategy': 'differentiated_pricing',
                    'description': 'Wide price spread indicates varied positioning strategies',
                    'relevance': 'high'
                })

            if is_bimodal:
                strategies.append({
                    'strategy': 'two_tier_market',
                    'description': 'Market shows two distinct price tiers, suggesting segmentation opportunity',
                    'relevance': 'high'
                })

            # Premium vs value
            premium_count = sum(1 for p in prices if p > mean_price * 1.2)
            value_count = sum(1 for p in prices if p < mean_price * 0.8)
            if premium_count > len(prices) * 0.2:
                strategies.append({
                    'strategy': 'premium_positioning',
                    'description': f'{premium_count} listings are priced 20%+ above average',
                    'relevance': 'medium'
                })
            if value_count > len(prices) * 0.2:
                strategies.append({
                    'strategy': 'value_positioning',
                    'description': f'{value_count} listings are priced 20%+ below average',
                    'relevance': 'medium'
                })

            # Determine dominant strategy
            if distribution_type == 'clustered':
                dominant_strategy = 'competitive_pricing'
            elif is_bimodal:
                dominant_strategy = 'two_tier_market'
            elif distribution_type == 'dispersed':
                dominant_strategy = 'differentiated_pricing'
            else:
                dominant_strategy = 'market_rate'

            return {
                'strategies': strategies,
                'dominant_strategy': dominant_strategy,
                'distribution_type': distribution_type,
                'is_bimodal': is_bimodal,
                'price_stats': {
                    'mean': round(mean_price, 2),
                    'median': round(median_price, 2),
                    'std_dev': round(std_dev, 2),
                    'count': len(prices),
                    'min': min(prices),
                    'max': max(prices)
                }
            }

        except Exception as e:
            logger.error(f"Error analyzing pricing strategies: {e}")
            return {
                'strategies': [],
                'dominant_strategy': 'market_rate',
                'price_stats': {}
            }


    async def _identify_market_gaps(self, segment_data: List, segment) -> List[Dict]:
        """Identify gaps in market coverage"""
        try:
            prices = [self._extract_price(item) for item in segment_data if self._extract_price(item)]

            if not prices or len(prices) < 2:
                return []

            min_price = min(prices)
            max_price = max(prices)
            price_range = max_price - min_price

            if price_range <= 0:
                return []

            # Divide into 5 equal bins
            num_bins = 5
            bin_size = price_range / num_bins
            total_listings = len(prices)
            expected_per_bin = total_listings / num_bins

            gaps = []
            for i in range(num_bins):
                bin_min = min_price + (i * bin_size)
                bin_max = min_price + ((i + 1) * bin_size)

                # Count listings in this bin
                if i == num_bins - 1:
                    # Last bin includes the max value
                    count = sum(1 for p in prices if bin_min <= p <= bin_max)
                else:
                    count = sum(1 for p in prices if bin_min <= p < bin_max)

                # Threshold: bin is a gap if count < expected_per_bin / 2
                threshold = expected_per_bin / 2
                if count < threshold:
                    if count == 0:
                        gap_severity = 'high'
                    else:
                        gap_severity = 'medium'

                    gaps.append({
                        'price_range_min': round(bin_min, 2),
                        'price_range_max': round(bin_max, 2),
                        'listing_count': count,
                        'gap_severity': gap_severity,
                        'expected_count': round(expected_per_bin, 1)
                    })

            return gaps

        except Exception as e:
            logger.error(f"Error identifying market gaps: {e}")
            return []


    async def _assess_competitive_threats(self, segment_data: List) -> Dict[str, float]:
        """Assess competitive threats"""
        try:
            if not segment_data:
                return {'overall_threat_level': 0.0}

            make_counter = Counter()
            total = 0

            for item in segment_data:
                make = item.get('make', '').strip()
                if make:
                    make_counter[make] += 1
                    total += 1

            if total == 0:
                return {'overall_threat_level': 0.0}

            # Calculate per-make threat scores based on market share
            threat_scores = {}
            top_share = 0.0
            for make, count in make_counter.items():
                share = count / total
                if share > top_share:
                    top_share = share
                # Threat score: how much of the market this make controls
                threat_scores[make] = round(share, 4)

            # Overall threat level: top make's share / 0.5, capped at 1.0
            overall_threat_level = min(1.0, top_share / 0.5)

            result = {
                'overall_threat_level': round(overall_threat_level, 4)
            }
            # Add per-make threat scores
            for make, score in sorted(threat_scores.items(), key=lambda x: x[1], reverse=True):
                result[make] = score

            return result

        except Exception as e:
            logger.error(f"Error assessing competitive threats: {e}")
            return {'overall_threat_level': 0.3}


    async def _calculate_opportunity_scores(self, data: List, gaps: List, threats: Dict) -> Dict[str, Any]:
        """Calculate opportunity scores"""
        try:
            # Gap score component: number of gaps (normalized)
            gap_count = len(gaps) if gaps else 0
            gap_score = min(1.0, gap_count / 5)  # max 5 gaps for full score

            # Threat score component: inverse of overall threat level
            threat_level = threats.get('overall_threat_level', 0.5) if isinstance(threats, dict) else 0.5
            threat_inverse = 1.0 - threat_level

            # Data volume factor: normalize data size
            data_volume = len(data) if data else 0
            data_volume_factor = min(1.0, data_volume / 50)  # 50+ listings for full score

            # Composite score
            overall_score = (gap_score * 0.3) + (threat_inverse * 0.3) + (data_volume_factor * 0.4)
            overall_score = round(overall_score, 4)

            # Identify top opportunities from gap analysis
            top_opportunities = []
            if gaps:
                sorted_gaps = sorted(
                    gaps,
                    key=lambda g: 0 if g.get('gap_severity') == 'high' else 1
                )
                for gap in sorted_gaps[:3]:
                    top_opportunities.append({
                        'type': 'market_gap',
                        'price_range': f"${gap.get('price_range_min', 0):,.0f} - ${gap.get('price_range_max', 0):,.0f}",
                        'severity': gap.get('gap_severity', 'unknown'),
                        'description': (
                            f"Gap in ${gap.get('price_range_min', 0):,.0f}-${gap.get('price_range_max', 0):,.0f} range "
                            f"with only {gap.get('listing_count', 0)} listing(s)"
                        )
                    })

            return {
                'overall_score': overall_score,
                'top_opportunities': top_opportunities,
                'score_components': {
                    'gap_score': round(gap_score, 4),
                    'threat_inverse_score': round(threat_inverse, 4),
                    'data_volume_factor': round(data_volume_factor, 4)
                },
                'gap_count': gap_count,
                'data_volume': data_volume
            }

        except Exception as e:
            logger.error(f"Error calculating opportunity scores: {e}")
            return {'overall_score': 0.5, 'top_opportunities': []}


    async def _generate_strategic_recommendations(self, leaders: List, pricing: Dict, gaps: List, opportunities: Dict) -> List[str]:
        """Generate strategic recommendations"""
        try:
            recommendations = []

            # Recommendation based on market leaders
            if leaders:
                top_leader = leaders[0]
                leader_make = top_leader.get('make', 'Unknown')
                leader_share = top_leader.get('market_share_pct', 0)
                if leader_share > 30:
                    recommendations.append(
                        f"{leader_make} dominates with {leader_share:.1f}% market share. "
                        f"Consider differentiating through unique features or targeting underserved makes."
                    )
                else:
                    recommendations.append(
                        f"The market is fragmented with {leader_make} leading at only {leader_share:.1f}%. "
                        f"There is opportunity to build brand dominance through volume."
                    )

            # Recommendation based on pricing strategies
            if isinstance(pricing, dict):
                dominant = pricing.get('dominant_strategy', 'market_rate')
                price_stats = pricing.get('price_stats', {})
                if dominant == 'competitive_pricing':
                    recommendations.append(
                        "Prices are tightly clustered. To stand out, focus on value-added services "
                        "or superior condition rather than price competition."
                    )
                elif dominant == 'two_tier_market':
                    recommendations.append(
                        "The market has two distinct price tiers. Position clearly in one tier "
                        "and avoid pricing in the gap between them."
                    )
                elif dominant == 'differentiated_pricing':
                    mean_p = price_stats.get('mean', 0)
                    if mean_p > 0:
                        recommendations.append(
                            f"Wide price dispersion (mean ${mean_p:,.0f}) suggests room for strategic pricing. "
                            f"Research comparables carefully before listing."
                        )

            # Recommendation based on gaps
            if gaps:
                high_severity = [g for g in gaps if g.get('gap_severity') == 'high']
                if high_severity:
                    gap = high_severity[0]
                    recommendations.append(
                        f"A significant market gap exists in the ${gap.get('price_range_min', 0):,.0f}-"
                        f"${gap.get('price_range_max', 0):,.0f} range with no listings. "
                        f"This represents an underserved segment with potential demand."
                    )
                elif gaps:
                    recommendations.append(
                        f"There are {len(gaps)} price range gaps where inventory is thin. "
                        f"Sellers with boats in these ranges may find reduced competition."
                    )

            # Recommendation based on opportunity scores
            if isinstance(opportunities, dict):
                score = opportunities.get('overall_score', 0.5)
                if score > 0.7:
                    recommendations.append(
                        "Market conditions are highly favorable for new entrants. "
                        "Low concentration and multiple gaps create strong opportunities."
                    )
                elif score < 0.3:
                    recommendations.append(
                        "Market is saturated with strong incumbents. "
                        "Focus on niche positioning or wait for more favorable conditions."
                    )

            # Seasonal recommendation
            current_month = datetime.now().month
            seasonal_factor = self.seasonal_factors.get(current_month, 1.0)
            if seasonal_factor >= 1.3:
                recommendations.append(
                    "Current seasonal demand is at peak levels. "
                    "This is an optimal time for sellers to list boats."
                )
            elif seasonal_factor <= 0.8:
                recommendations.append(
                    "Seasonal demand is currently low. "
                    "Buyers can negotiate favorable deals; sellers may want to wait."
                )

            return recommendations if recommendations else ["Continue monitoring market conditions for emerging opportunities."]

        except Exception as e:
            logger.error(f"Error generating strategic recommendations: {e}")
            return ["Continue monitoring market conditions."]


    async def _calculate_positioning_score(self, leaders: List, opportunities: Dict) -> float:
        """Calculate market positioning score based on leader count and opportunity analysis"""
        if not leaders and not opportunities:
            return 0.0

        score = 0.0
        factors = 0

        # Factor 1: Number of market leaders identified (more = more competitive market)
        if leaders:
            leader_count = len(leaders)
            # More leaders means a more established market, score inversely
            leader_score = min(1.0, leader_count / 10.0)
            score += leader_score
            factors += 1

        # Factor 2: Opportunities available
        if opportunities:
            opp_count = len(opportunities) if isinstance(opportunities, list) else len(opportunities.keys())
            opp_score = min(1.0, opp_count / 5.0)
            score += opp_score
            factors += 1

        return round(score / max(factors, 1), 2)


    async def _analyze_competitive_landscape(self, segmented_data: Dict) -> Dict[str, Any]:
        """Analyze competitive landscape"""
        try:
            make_counter = Counter()
            total_listings = 0

            for segment, data in segmented_data.items():
                for item in data:
                    make = item.get('make', '').strip()
                    if make:
                        make_counter[make] += 1
                        total_listings += 1

            if total_listings == 0:
                return {
                    'market_concentration': 0.0,
                    'top_competitors': [],
                    'market_dynamics': 'insufficient_data',
                    'market_shares': {}
                }

            # Calculate market shares
            market_shares = {
                make: count / total_listings
                for make, count in make_counter.items()
            }

            # HHI = sum of squared market shares
            hhi = sum(share ** 2 for share in market_shares.values())

            # Top 5 competitors by listing count
            top_5 = make_counter.most_common(5)
            top_competitors = [
                {
                    'make': make,
                    'listing_count': count,
                    'market_share_pct': round((count / total_listings) * 100, 2)
                }
                for make, count in top_5
            ]

            # Determine market dynamics
            if hhi > 0.25:
                market_dynamics = 'concentrated'
            elif hhi < 0.15:
                market_dynamics = 'competitive'
            else:
                market_dynamics = 'moderate'

            return {
                'market_concentration': round(hhi, 4),
                'top_competitors': top_competitors,
                'market_dynamics': market_dynamics,
                'total_listings': total_listings,
                'unique_makes': len(make_counter),
                'market_shares': {
                    make: round(share * 100, 2)
                    for make, share in sorted(market_shares.items(), key=lambda x: x[1], reverse=True)[:10]
                }
            }

        except Exception as e:
            logger.error(f"Error analyzing competitive landscape: {e}")
            return {
                'market_concentration': 0.0,
                'top_competitors': [],
                'market_dynamics': 'error'
            }


