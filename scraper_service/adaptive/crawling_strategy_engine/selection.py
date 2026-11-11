"""Strategy selection, customization, confidence and reasoning helpers.

Mixin for CrawlingStrategyEngine. Behavior unchanged.
"""

from typing import Any, Dict, List, Optional

import structlog

logger = structlog.get_logger(__name__)
class SelectionMixin:
    """Mixin: optimal strategy selection + per-site customization."""

    async def select_optimal_strategy(
        self,
        url: str,
        site_analysis: Optional[Dict[str, Any]] = None,
        previous_attempts: Optional[List[Dict[str, Any]]] = None
    ) -> Dict[str, Any]:
        """Select optimal crawling strategy based on analysis and history"""
        from .engine import CrawlingStrategy
        try:
            logger.info(f"Selecting optimal strategy for {url}")

            # Get or create site analysis
            if not site_analysis and self.site_analyzer:
                site_analysis = await self.site_analyzer.analyze_site_comprehensively(url)

            if not site_analysis:
                logger.warning(f"No site analysis available for {url}, using basic strategy")
                return {
                    'strategy': CrawlingStrategy.BASIC.value,
                    'config': self.strategy_configs[CrawlingStrategy.BASIC.value],
                    'confidence': 0.3,
                    'reasoning': 'No site analysis available'
                }

            # Analyze previous attempts
            failed_strategies = []
            if previous_attempts:
                failed_strategies = [attempt['strategy'] for attempt in previous_attempts if not attempt.get('success', False)]

            # Get strategy recommendation from site analysis
            recommended_strategies = site_analysis.get('recommended_strategies', {})
            primary_strategy = recommended_strategies.get('primary_strategy', 'basic')
            fallback_strategies = recommended_strategies.get('fallback_strategies', [])

            # Apply pattern learning enhancements if available
            if self.pattern_learning:
                learned_strategy = await self._get_learned_strategy_for_domain(url)
                if learned_strategy and learned_strategy not in failed_strategies:
                    logger.info(f"Applying learned strategy {learned_strategy} for domain")
                    primary_strategy = learned_strategy

            # Adjust strategy based on previous failures
            if primary_strategy in failed_strategies:
                # Try fallback strategies
                for fallback in fallback_strategies:
                    if fallback not in failed_strategies:
                        primary_strategy = fallback
                        break
                else:
                    # All strategies failed, try aggressive approach
                    if CrawlingStrategy.AGGRESSIVE_CRAWLING.value not in failed_strategies:
                        primary_strategy = CrawlingStrategy.AGGRESSIVE_CRAWLING.value
                    else:
                        primary_strategy = CrawlingStrategy.CONSERVATIVE_CRAWLING.value

            # Get base configuration
            base_config = self.strategy_configs.get(primary_strategy, self.strategy_configs[CrawlingStrategy.BASIC.value])

            # Customize configuration based on site analysis
            customized_config = await self._customize_strategy_config(base_config, site_analysis, url)

            # Calculate confidence
            confidence = self._calculate_strategy_confidence(primary_strategy, site_analysis, failed_strategies)

            # Generate reasoning
            reasoning = self._generate_strategy_reasoning(primary_strategy, site_analysis, failed_strategies)

            return {
                'strategy': primary_strategy,
                'config': customized_config,
                'confidence': confidence,
                'reasoning': reasoning,
                'fallback_strategies': [s for s in fallback_strategies if s not in failed_strategies],
                'estimated_success_rate': recommended_strategies.get('estimated_success_rate', 0.7)
            }

        except Exception as e:
            logger.error(f"Failed to select optimal strategy for {url}: {e}")
            return {
                'strategy': CrawlingStrategy.BASIC.value,
                'config': self.strategy_configs[CrawlingStrategy.BASIC.value],
                'confidence': 0.2,
                'reasoning': f'Error in strategy selection: {e}'
            }

    async def _customize_strategy_config(
        self,
        base_config: Dict[str, Any],
        site_analysis: Dict[str, Any],
        url: str
    ) -> Dict[str, Any]:
        """Customize strategy configuration based on site analysis"""
        config = base_config.copy()

        try:
            # Get relevant analysis sections
            crawling_requirements = site_analysis.get('crawling_requirements', {})
            performance_chars = site_analysis.get('performance_characteristics', {})
            technical_analysis = site_analysis.get('technical_analysis', {})

            # Adjust timeouts based on performance
            estimated_load_time = performance_chars.get('estimated_load_time', 5.0)
            if estimated_load_time > 10:
                config['timeout_ms'] = min(config['timeout_ms'] * 2, 300000)
                config['delay_before_return_html'] = config.get('delay_before_return_html', 3000) * 2
            elif estimated_load_time < 3:
                config['timeout_ms'] = max(config['timeout_ms'] // 2, 15000)

            # Adjust wait conditions based on requirements
            if crawling_requirements.get('javascript_required', False):
                config['js_enabled'] = True
                config['wait_for_render'] = True
                if not config.get('wait_for'):
                    config['wait_for'] = 'domcontentloaded'

            # Adjust interaction requirements
            if crawling_requirements.get('interaction_required', False):
                config['interaction_required'] = True
                scroll_strategy = crawling_requirements.get('scroll_strategy', 'none')

                if scroll_strategy == 'infinite_scroll':
                    config['js_code'] = self._get_infinite_scroll_script()
                elif scroll_strategy == 'load_more_buttons':
                    config['js_code'] = self._get_load_more_script()
                elif scroll_strategy != 'none':
                    config['js_code'] = self._get_interaction_script()

            # Adjust rate limiting
            if crawling_requirements.get('rate_limiting_needed', False):
                config['delay_between_requests'] = max(config['delay_between_requests'], 2.0)
                config['retry_attempts'] = min(config['retry_attempts'], 3)

            # Adjust caching based on dynamic content
            if crawling_requirements.get('interaction_required', False):
                config['cache_enabled'] = False
                config['bypass_cache'] = True

            # Set user agent rotation for complex sites
            if (crawling_requirements.get('javascript_required', False) or
                technical_analysis.get('framework_detected') != 'unknown'):
                config['user_agent_rotation'] = True

            return config

        except Exception as e:
            logger.warning(f"Failed to customize strategy config: {e}")
            return base_config

    def _calculate_strategy_confidence(
        self,
        strategy: str,
        site_analysis: Dict[str, Any],
        failed_strategies: List[str]
    ) -> float:
        """Calculate confidence in strategy selection"""
        from .engine import CrawlingStrategy
        base_confidence = 0.7

        # Reduce confidence for each failed strategy
        confidence_penalty = len(failed_strategies) * 0.1
        base_confidence -= confidence_penalty

        # Adjust based on site analysis quality
        quality_assessment = site_analysis.get('quality_assessment', {})
        overall_score = quality_assessment.get('overall_score', 0.5)

        # Higher site quality = higher confidence in strategy
        quality_bonus = (overall_score - 0.5) * 0.3
        base_confidence += quality_bonus

        # Adjust based on strategy complexity vs site requirements
        crawling_requirements = site_analysis.get('crawling_requirements', {})

        if strategy == CrawlingStrategy.BASIC.value:
            if not crawling_requirements.get('javascript_required', False):
                base_confidence += 0.2
            else:
                base_confidence -= 0.3

        elif strategy == CrawlingStrategy.JAVASCRIPT_ENABLED.value:
            if crawling_requirements.get('javascript_required', False):
                base_confidence += 0.2

        elif strategy == CrawlingStrategy.JS_WITH_INTERACTION.value:
            if crawling_requirements.get('interaction_required', False):
                base_confidence += 0.3
            else:
                base_confidence -= 0.2

        return max(0.1, min(1.0, base_confidence))

    def _generate_strategy_reasoning(
        self,
        strategy: str,
        site_analysis: Dict[str, Any],
        failed_strategies: List[str]
    ) -> str:
        """Generate human-readable reasoning for strategy selection"""
        from .engine import CrawlingStrategy
        reasons = []

        # Site type reasoning
        site_type = site_analysis.get('site_structure', {}).get('site_type', 'unknown')
        if site_type != 'unknown':
            reasons.append(f"Site identified as {site_type}")

        # Technical requirements
        crawling_requirements = site_analysis.get('crawling_requirements', {})
        if crawling_requirements.get('javascript_required', False):
            reasons.append("JavaScript execution required")

        if crawling_requirements.get('interaction_required', False):
            reasons.append("User interaction needed for content loading")

        # Failed strategies
        if failed_strategies:
            reasons.append(f"Previous strategies failed: {', '.join(failed_strategies)}")

        # Quality assessment
        quality_assessment = site_analysis.get('quality_assessment', {})
        extraction_potential = quality_assessment.get('data_extraction_potential', 'medium')
        if extraction_potential == 'high':
            reasons.append("High data extraction potential identified")
        elif extraction_potential == 'low':
            reasons.append("Low extraction potential - using conservative approach")

        # Strategy-specific reasoning
        if strategy == CrawlingStrategy.AGGRESSIVE_CRAWLING.value:
            reasons.append("Using aggressive strategy to overcome extraction challenges")
        elif strategy == CrawlingStrategy.CONSERVATIVE_CRAWLING.value:
            reasons.append("Using conservative strategy to ensure stability")

        return "; ".join(reasons) if reasons else "Standard strategy selection"

    async def _get_learned_strategy_for_domain(self, url: str) -> Optional[str]:
        """Get learned optimal strategy for a domain from pattern learning"""
        try:
            from urllib.parse import urlparse
            domain = urlparse(url).netloc.lower()

            if not hasattr(self, 'domain_strategies') or domain not in self.domain_strategies:
                return None

            domain_data = self.domain_strategies[domain]
            best_strategy_info = domain_data.get('best_strategy')

            if best_strategy_info and best_strategy_info.get('sample_size', 0) >= 3:
                # Only use learned strategy if we have enough data points
                return best_strategy_info['method']

            return None

        except Exception as e:
            logger.debug(f"Failed to get learned strategy for domain: {e}")
            return None

    def apply_adaptive_threshold_adjustment(self, base_threshold: float, domain_performance: Dict[str, Any]) -> float:
        """Apply adaptive threshold adjustment based on domain performance"""
        try:
            if not domain_performance:
                return base_threshold

            success_rate = domain_performance.get('success_rate', 0.5)
            avg_quality = domain_performance.get('average_quality', 0.7)
            sample_size = domain_performance.get('sample_size', 0)

            # Only adjust if we have enough data
            if sample_size < 5:
                return base_threshold

            # Calculate adjustment factor
            adjustment = 0.0

            # If success rate is low, lower threshold to be more permissive
            if success_rate < 0.6:
                adjustment -= 0.1 * (0.6 - success_rate)

            # If quality is consistently high, we can afford to be more strict
            if avg_quality > 0.8 and success_rate > 0.7:
                adjustment += 0.05

            # Apply adjustment with bounds
            adjusted_threshold = base_threshold + adjustment
            return max(0.3, min(0.9, adjusted_threshold))

        except Exception as e:
            logger.debug(f"Failed to apply adaptive threshold adjustment: {e}")
            return base_threshold
