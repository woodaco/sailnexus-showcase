"""Navigation pattern analysis + content pattern identification."""
from __future__ import annotations

from collections import defaultdict
from typing import Any, Dict, List
from urllib.parse import parse_qs, urlparse

import structlog

logger = structlog.get_logger(__name__)
class _NavigationContentMixin:
    async def _analyze_navigation_patterns(
        self, base_url: str, sample_urls: List[str] = None, crawl_result=None
    ) -> Dict[str, Any]:
        """Analyze navigation patterns and menu structures"""
        try:
            navigation = {
                'menu_structure': {},
                'breadcrumb_patterns': [],
                'pagination_style': 'unknown',
                'search_interface': {},
                'filter_mechanisms': [],
                'navigation_complexity': 'medium'
            }

            if crawl_result:
                nav_analysis = self._extract_navigation_elements(crawl_result)
                navigation.update(nav_analysis)

            if sample_urls:
                url_nav_analysis = self._analyze_navigation_from_urls(sample_urls)
                navigation['url_patterns'] = url_nav_analysis

            complexity_score = 0
            if len(navigation.get('menu_structure', {})) > 5:
                complexity_score += 1
            if len(navigation.get('filter_mechanisms', [])) > 3:
                complexity_score += 1
            if navigation.get('pagination_style') in ['infinite_scroll', 'load_more']:
                complexity_score += 1

            if complexity_score >= 2:
                navigation['navigation_complexity'] = 'high'
            elif complexity_score == 1:
                navigation['navigation_complexity'] = 'medium'
            else:
                navigation['navigation_complexity'] = 'low'

            return navigation

        except Exception as e:
            logger.error(f"Failed to analyze navigation patterns: {e}")
            return {}

    def _extract_navigation_elements(self, crawl_result) -> Dict[str, Any]:
        """Extract navigation elements from crawl result"""
        try:
            nav_elements = {
                'menu_items': [],
                'pagination_detected': False,
                'search_form': False,
                'filters_detected': []
            }

            content = ''
            if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
                content = str(crawl_result.markdown).lower()
            elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
                content = str(crawl_result.cleaned_html).lower()

            pagination_indicators = ['next', 'previous', 'page', 'more results', '...', '»', '«']
            if any(indicator in content for indicator in pagination_indicators):
                nav_elements['pagination_detected'] = True

            search_indicators = ['search', 'find', 'query', 'lookup']
            if any(indicator in content for indicator in search_indicators):
                nav_elements['search_form'] = True

            filter_indicators = ['filter', 'sort', 'category', 'price range', 'year', 'make', 'model']
            detected_filters = [indicator for indicator in filter_indicators if indicator in content]
            nav_elements['filters_detected'] = detected_filters

            if hasattr(crawl_result, 'links') and crawl_result.links:
                nav_elements['menu_items'] = crawl_result.links[:20]

            return nav_elements

        except Exception as e:
            logger.debug(f"Failed to extract navigation elements: {e}")
            return {}

    def _analyze_navigation_from_urls(self, urls: List[str]) -> Dict[str, Any]:
        """Analyze navigation patterns from URL structure"""
        try:
            patterns = {
                'parameter_patterns': defaultdict(int),
                'path_patterns': defaultdict(int),
                'navigation_depth': {}
            }

            for url in urls:
                try:
                    parsed_url = urlparse(url)

                    if parsed_url.query:
                        query_params = parse_qs(parsed_url.query)
                        for param in query_params.keys():
                            patterns['parameter_patterns'][param] += 1

                    path = parsed_url.path.strip('/')
                    if path:
                        path_segments = path.split('/')
                        for segment in path_segments:
                            patterns['path_patterns'][segment] += 1

                        patterns['navigation_depth'][url] = len(path_segments)

                except Exception as e:
                    logger.debug(f"Failed to analyze navigation for URL {url}: {e}")
                    continue

            patterns['parameter_patterns'] = dict(patterns['parameter_patterns'])
            patterns['path_patterns'] = dict(patterns['path_patterns'])

            return patterns

        except Exception as e:
            logger.debug(f"Failed to analyze navigation from URLs: {e}")
            return {}

    async def _identify_content_patterns(
        self, base_url: str, sample_urls: List[str] = None, crawl_result=None
    ) -> Dict[str, Any]:
        """Identify content patterns specific to the domain (content structure only, NOT URL categorization)"""
        try:
            patterns = {
                'content_types': [],
                'data_structures': {}
            }

            if crawl_result:
                content_analysis = self._analyze_content_structure(crawl_result)
                patterns['content_types'] = content_analysis.get('content_types', [])
                patterns['data_structures'] = content_analysis.get('data_structures', {})

            return patterns

        except Exception as e:
            logger.error(f"Failed to identify content patterns: {e}")
            return {}

    def _analyze_content_structure(self, crawl_result) -> Dict[str, Any]:
        """Analyze content structure from crawl result"""
        try:
            analysis = {
                'content_types': [],
                'data_structures': {},
                'information_density': 'medium'
            }

            content = ''
            if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
                content = str(crawl_result.markdown)
            elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
                content = str(crawl_result.cleaned_html)

            if not content:
                return analysis

            content_indicators = {
                'listings': ['price', 'for sale', 'contact', 'year', 'make', 'model'],
                'specifications': ['length', 'beam', 'draft', 'engine', 'fuel'],
                'images': ['image', 'photo', 'picture', 'gallery'],
                'contact_info': ['phone', 'email', 'contact', 'address'],
                'navigation': ['menu', 'browse', 'search', 'category']
            }

            content_lower = content.lower()
            for content_type, indicators in content_indicators.items():
                if any(indicator in content_lower for indicator in indicators):
                    analysis['content_types'].append(content_type)

            if 'specifications' in analysis['content_types']:
                spec_patterns = self._extract_specification_patterns(content)
                analysis['data_structures']['specifications'] = spec_patterns

            return analysis

        except Exception as e:
            logger.debug(f"Failed to analyze content structure: {e}")
            return {'content_types': [], 'data_structures': {}}

    def _extract_specification_patterns(self, content: str) -> Dict[str, Any]:
        """Extract specification patterns from content"""
        try:
            patterns = {
                'common_fields': [],
                'data_format': 'mixed',
                'structured_data': False
            }

            spec_fields = [
                'length', 'beam', 'draft', 'displacement', 'ballast',
                'engine', 'fuel capacity', 'water capacity', 'year',
                'make', 'model', 'hull material'
            ]

            content_lower = content.lower()
            for field in spec_fields:
                if field in content_lower:
                    patterns['common_fields'].append(field)

            structured_indicators = [':', '|', 'ft', 'lbs', 'hp', 'gallons']
            if any(indicator in content for indicator in structured_indicators):
                patterns['structured_data'] = True

            return patterns

        except Exception as e:
            logger.debug(f"Failed to extract specification patterns: {e}")
            return {}
