"""Crawl strategy + technical / performance analysis + recommendation generator."""
from __future__ import annotations

from typing import Any, Dict
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
class _StrategyMixin:
    async def _determine_crawling_strategy(self, analysis_result: Dict[str, Any]) -> Dict[str, Any]:
        """Determine optimal crawling strategy based on analysis"""
        try:
            strategy = {
                'primary_strategy': 'adaptive',
                'secondary_strategies': [],
                'crawl_depth': 3,
                'concurrent_requests': 5,
                'delay_between_requests': 1.0,
                'javascript_required': False,
                'session_management': 'cookies',
                'priority_urls': [],
                'avoid_patterns': []
            }

            site_structure = analysis_result.get('site_structure', {})
            navigation = analysis_result.get('navigation_analysis', {})
            content_patterns = analysis_result.get('content_patterns', {})

            site_type = site_structure.get('site_type', 'unknown')
            nav_complexity = navigation.get('navigation_complexity', 'medium')

            if site_type in ['boat_marketplace', 'e_commerce']:
                if nav_complexity == 'high':
                    strategy['primary_strategy'] = 'adaptive'
                    strategy['javascript_required'] = True
                else:
                    strategy['primary_strategy'] = 'structured'
            elif site_type == 'directory':
                strategy['primary_strategy'] = 'breadth_first'
            else:
                strategy['primary_strategy'] = 'adaptive'

            hierarchy = site_structure.get('hierarchy_analysis', {})
            max_depth = hierarchy.get('max_depth', 3)
            if max_depth > 5:
                strategy['crawl_depth'] = min(max_depth, 6)
            else:
                strategy['crawl_depth'] = max_depth + 1

            if nav_complexity == 'high':
                strategy['concurrent_requests'] = 3
                strategy['delay_between_requests'] = 2.0
            elif nav_complexity == 'low':
                strategy['concurrent_requests'] = 8
                strategy['delay_between_requests'] = 0.5

            domain_patterns = content_patterns.get('domain_specific_patterns', {})
            if domain_patterns:
                strategy['priority_urls'].extend(domain_patterns.get('listing_pages', []))
                strategy['priority_urls'].extend(domain_patterns.get('detail_pages', []))

            url_patterns = site_structure.get('url_patterns', {})
            file_extensions = url_patterns.get('file_extensions', {})

            avoid_extensions = ['pdf', 'jpg', 'png', 'gif', 'css', 'js', 'xml']
            for ext in avoid_extensions:
                if ext in file_extensions:
                    strategy['avoid_patterns'].append(f'*.{ext}')

            return strategy

        except Exception as e:
            logger.error(f"Failed to determine crawling strategy: {e}")
            return {'primary_strategy': 'adaptive', 'error': str(e)}

    async def _perform_technical_analysis(self, base_url: str, crawl_result=None) -> Dict[str, Any]:
        """Perform technical analysis of the website"""
        try:
            technical = {
                'javascript_heavy': False,
                'spa_indicators': False,
                'ajax_content': False,
                'authentication_required': False,
                'rate_limiting': 'unknown',
                'cdn_usage': False,
                'mobile_responsive': 'unknown',
                'performance_indicators': {}
            }

            if crawl_result:
                content = ''
                if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
                    content = str(crawl_result.markdown)
                elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
                    content = str(crawl_result.cleaned_html)

                content_lower = content.lower()

                js_indicators = ['javascript', 'ajax', 'react', 'angular', 'vue', 'jquery']
                if any(indicator in content_lower for indicator in js_indicators):
                    technical['javascript_heavy'] = True

                spa_indicators = ['single page', 'spa', 'router', 'hash routing']
                if any(indicator in content_lower for indicator in spa_indicators):
                    technical['spa_indicators'] = True

                ajax_indicators = ['load more', 'infinite scroll', 'dynamic content']
                if any(indicator in content_lower for indicator in ajax_indicators):
                    technical['ajax_content'] = True

                auth_indicators = ['login', 'sign in', 'register', 'account', 'password']
                if any(indicator in content_lower for indicator in auth_indicators):
                    technical['authentication_required'] = True

            parsed_url = urlparse(base_url)
            domain = parsed_url.netloc

            cdn_indicators = ['cdn', 'cloudflare', 'amazonaws', 'cloudfront']
            if any(indicator in domain.lower() for indicator in cdn_indicators):
                technical['cdn_usage'] = True

            return technical

        except Exception as e:
            logger.error(f"Failed to perform technical analysis: {e}")
            return {}

    async def _analyze_performance_characteristics(self, base_url: str, crawl_result=None) -> Dict[str, Any]:
        """Analyze performance characteristics"""
        try:
            performance = {
                'estimated_page_load_time': 'medium',
                'content_size_category': 'medium',
                'image_heavy': False,
                'external_dependencies': [],
                'caching_indicators': [],
                'optimization_score': 0.5
            }

            if crawl_result:
                content_size = 0
                if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
                    content_size = len(str(crawl_result.markdown))
                elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
                    content_size = len(str(crawl_result.cleaned_html))

                if content_size > 50000:
                    performance['content_size_category'] = 'large'
                elif content_size < 10000:
                    performance['content_size_category'] = 'small'

                content = str(
                    crawl_result.markdown if hasattr(crawl_result, 'markdown')
                    else crawl_result.cleaned_html if hasattr(crawl_result, 'cleaned_html') else ''
                )
                image_indicators = ['image', 'img', 'photo', 'picture', 'gallery']
                image_count = sum(content.lower().count(indicator) for indicator in image_indicators)

                if image_count > 10:
                    performance['image_heavy'] = True

            score_factors = []

            if performance['content_size_category'] == 'small':
                score_factors.append(0.8)
            elif performance['content_size_category'] == 'medium':
                score_factors.append(0.6)
            else:
                score_factors.append(0.4)

            if not performance['image_heavy']:
                score_factors.append(0.7)
            else:
                score_factors.append(0.5)

            if score_factors:
                performance['optimization_score'] = sum(score_factors) / len(score_factors)

            return performance

        except Exception as e:
            logger.error(f"Failed to analyze performance characteristics: {e}")
            return {}

    def _generate_recommended_settings(self, analysis_result: Dict[str, Any]) -> Dict[str, Any]:
        """Generate recommended crawling settings based on analysis"""
        try:
            recommendations = {
                'browser_settings': {},
                'crawl_parameters': {},
                'extraction_settings': {},
                'performance_settings': {},
                'monitoring_settings': {}
            }

            technical_analysis = analysis_result.get('technical_analysis', {})
            performance = analysis_result.get('performance_characteristics', {})
            strategy = analysis_result.get('crawling_strategy', {})

            if technical_analysis.get('javascript_heavy'):
                recommendations['browser_settings'] = {
                    'js_enabled': True,
                    'wait_for': 'domcontentloaded',
                    'page_timeout': 30000,
                    'simulate_user': True
                }
            else:
                recommendations['browser_settings'] = {
                    'js_enabled': False,
                    'page_timeout': 10000,
                    'simulate_user': False
                }

            recommendations['crawl_parameters'] = {
                'strategy': strategy.get('primary_strategy', 'adaptive'),
                'max_depth': strategy.get('crawl_depth', 3),
                'concurrent_requests': strategy.get('concurrent_requests', 5),
                'delay_ms': int(strategy.get('delay_between_requests', 1.0) * 1000),
                'respect_robots_txt': True,
                'follow_redirects': True
            }

            nav_analysis = analysis_result.get('navigation_analysis', {})
            if nav_analysis.get('pagination_detected'):
                recommendations['extraction_settings'] = {
                    'extract_pagination': True,
                    'follow_pagination': True,
                    'max_pages': 50
                }

            if performance.get('optimization_score', 0.5) < 0.5:
                recommendations['performance_settings'] = {
                    'cache_enabled': True,
                    'compression': True,
                    'image_loading': 'lazy',
                    'memory_limit_mb': 512
                }

            recommendations['monitoring_settings'] = {
                'log_level': 'INFO',
                'metrics_enabled': True,
                'error_threshold': 0.1,
                'timeout_threshold_ms': 30000
            }

            return recommendations

        except Exception as e:
            logger.error(f"Failed to generate recommended settings: {e}")
            return {}
