"""Detection mixin for :class:`DynamicContentHandler`.

Pattern-detection methods that analyse already-fetched page content for
infinite-scroll / load-more / pagination / AJAX / lazy-loading markers.
"""

import re
from typing import Any, Dict

from ._logger import logger


class DetectionMixin:
    async def detect_dynamic_content_patterns(
        self,
        crawl_result: Any,
        url: str
    ) -> Dict[str, Any]:
        """Detect all dynamic content patterns on the page"""
        try:
            logger.info(f"Detecting dynamic content patterns for {url}")

            detection_result = {
                'url': url,
                'patterns_detected': [],
                'interaction_requirements': {},
                'recommended_strategies': [],
                'complexity_score': 0,
                'estimated_additional_content': 0
            }

            # Extract content for analysis
            page_content = self._extract_page_content(crawl_result)
            if not page_content:
                logger.warning("No content available for dynamic pattern detection")
                return detection_result

            # Detect each pattern type
            for pattern_name, pattern_config in self.interaction_patterns.items():
                pattern_result = await self._detect_single_pattern(
                    pattern_name, pattern_config, page_content, url
                )

                if pattern_result['detected']:
                    detection_result['patterns_detected'].append({
                        'type': pattern_name,
                        'confidence': pattern_result['confidence'],
                        'evidence': pattern_result['evidence'],
                        'strategy': pattern_result['strategy']
                    })

                    detection_result['interaction_requirements'][pattern_name] = pattern_result['requirements']
                    detection_result['recommended_strategies'].extend(pattern_result['strategies'])

            # Calculate complexity score
            detection_result['complexity_score'] = self._calculate_complexity_score(detection_result)

            # Estimate additional content potential
            detection_result['estimated_additional_content'] = self._estimate_additional_content(detection_result)

            logger.info(f"Dynamic content detection completed: {len(detection_result['patterns_detected'])} patterns found")
            return detection_result

        except Exception as e:
            logger.error(f"Failed to detect dynamic content patterns: {e}")
            return {'error': str(e)}

    async def _detect_single_pattern(
        self,
        pattern_name: str,
        pattern_config: Dict[str, Any],
        page_content: str,
        url: str
    ) -> Dict[str, Any]:
        """Detect a single dynamic content pattern"""
        result = {
            'detected': False,
            'confidence': 0.0,
            'evidence': [],
            'strategy': None,
            'requirements': {},
            'strategies': []
        }

        try:
            if pattern_name == 'infinite_scroll':
                result = await self._detect_infinite_scroll(page_content)
            elif pattern_name == 'load_more_button':
                result = await self._detect_load_more_buttons(page_content)
            elif pattern_name == 'pagination':
                result = await self._detect_pagination(page_content)
            elif pattern_name == 'ajax_content':
                result = await self._detect_ajax_content(page_content)
            elif pattern_name == 'lazy_loading':
                result = await self._detect_lazy_loading(page_content)

        except Exception as e:
            logger.error(f"Failed to detect {pattern_name}: {e}")

        return result

    async def _detect_infinite_scroll(self, page_content: str) -> Dict[str, Any]:
        """Detect infinite scroll patterns"""
        result = {
            'detected': False,
            'confidence': 0.0,
            'evidence': [],
            'strategy': 'scroll_and_wait',
            'requirements': {'scroll_strategy': 'infinite', 'max_scrolls': 10},
            'strategies': ['infinite_scroll_handler']
        }

        # Check for infinite scroll indicators
        infinite_indicators = [
            'infinite', 'endless', 'auto-load', 'scroll-load',
            'onscroll', 'scroll-trigger', 'lazy-load-trigger'
        ]

        indicator_count = sum(1 for indicator in infinite_indicators if indicator in page_content.lower())

        # Check for JavaScript scroll handlers
        js_scroll_patterns = [
            r'addEventListener\s*\(\s*[\'"]scroll[\'"]',
            r'onscroll\s*=',
            r'$(window)\.scroll',
            r'window\.addEventListener\s*\(\s*[\'"]scroll[\'"]'
        ]

        js_matches = sum(len(re.findall(pattern, page_content, re.IGNORECASE)) for pattern in js_scroll_patterns)

        # Check for infinite scroll libraries
        library_indicators = ['infinite-scroll', 'masonry', 'isotope', 'waypoints']
        library_count = sum(1 for lib in library_indicators if lib in page_content.lower())

        # Calculate confidence
        confidence = 0
        if indicator_count > 0:
            confidence += min(indicator_count * 0.2, 0.4)
            result['evidence'].append(f"Found {indicator_count} infinite scroll indicators")

        if js_matches > 0:
            confidence += min(js_matches * 0.15, 0.3)
            result['evidence'].append(f"Found {js_matches} scroll event handlers")

        if library_count > 0:
            confidence += min(library_count * 0.25, 0.3)
            result['evidence'].append(f"Found {library_count} infinite scroll libraries")

        result['confidence'] = confidence
        result['detected'] = confidence > 0.3

        return result

    async def _detect_load_more_buttons(self, page_content: str) -> Dict[str, Any]:
        """Detect load more button patterns"""
        result = {
            'detected': False,
            'confidence': 0.0,
            'evidence': [],
            'strategy': 'click_and_wait',
            'requirements': {'interaction_type': 'button_click', 'max_clicks': 20},
            'strategies': ['load_more_handler']
        }

        # Search for load more button patterns
        button_patterns = [
            r'<button[^>]*>.*?(?:load\s+more|show\s+more|view\s+more).*?</button>',
            r'<a[^>]*class="[^"]*(?:load-more|show-more)[^"]*"',
            r'data-action="[^"]*load[^"]*"',
            r'class="[^"]*load[^"]*"[^>]*>.*?(?:More|Load)',
        ]

        button_matches = 0
        for pattern in button_patterns:
            matches = re.findall(pattern, page_content, re.IGNORECASE | re.DOTALL)
            button_matches += len(matches)
            if matches:
                result['evidence'].append(f"Found {len(matches)} buttons with pattern: {pattern[:30]}...")

        # Check for specific text content
        load_more_texts = ['load more', 'show more', 'view more', 'see more', 'more results', 'load additional']
        text_matches = sum(page_content.lower().count(text) for text in load_more_texts)

        if text_matches > 0:
            result['evidence'].append(f"Found {text_matches} load more text instances")

        # Calculate confidence
        confidence = min(button_matches * 0.3 + text_matches * 0.1, 0.9)
        result['confidence'] = confidence
        result['detected'] = confidence > 0.2

        return result

    async def _detect_pagination(self, page_content: str) -> Dict[str, Any]:
        """Detect pagination patterns"""
        result = {
            'detected': False,
            'confidence': 0.0,
            'evidence': [],
            'strategy': 'pagination_navigation',
            'requirements': {'interaction_type': 'pagination', 'max_pages': 50},
            'strategies': ['pagination_handler']
        }

        # Check for pagination elements
        pagination_patterns = [
            r'<nav[^>]*class="[^"]*pagination[^"]*"',
            r'<ul[^>]*class="[^"]*pagination[^"]*"',
            r'<div[^>]*class="[^"]*pager[^"]*"',
            r'<a[^>]*href="[^"]*page[=\/]\d+',
            r'<a[^>]*>.*?(?:Next|Previous|»|«).*?</a>'
        ]

        pagination_matches = 0
        for pattern in pagination_patterns:
            matches = re.findall(pattern, page_content, re.IGNORECASE)
            pagination_matches += len(matches)
            if matches:
                result['evidence'].append(f"Found pagination pattern: {len(matches)} matches")

        # Check for page numbers
        page_number_pattern = r'\b(?:page\s+)?(\d+)\s+of\s+(\d+)\b'
        page_numbers = re.findall(page_number_pattern, page_content, re.IGNORECASE)

        if page_numbers:
            result['evidence'].append(f"Found page numbers: {len(page_numbers)} instances")
            # Extract total pages for requirements
            max_pages = max(int(total) for current, total in page_numbers if total.isdigit())
            result['requirements']['max_pages'] = min(max_pages, 100)  # Cap at 100 pages

        # Calculate confidence
        confidence = min(pagination_matches * 0.2 + len(page_numbers) * 0.3, 0.9)
        result['confidence'] = confidence
        result['detected'] = confidence > 0.3

        return result

    async def _detect_ajax_content(self, page_content: str) -> Dict[str, Any]:
        """Detect AJAX-loaded content patterns"""
        result = {
            'detected': False,
            'confidence': 0.0,
            'evidence': [],
            'strategy': 'ajax_monitoring',
            'requirements': {'wait_for_ajax': True, 'ajax_timeout': 10000},
            'strategies': ['ajax_handler']
        }

        # Check for AJAX indicators
        ajax_patterns = [
            r'XMLHttpRequest',
            r'\.ajax\(',
            r'fetch\(',
            r'axios\.',
            r'$.get\(',
            r'$.post\(',
            r'api/',
            r'endpoint'
        ]

        ajax_matches = 0
        for pattern in ajax_patterns:
            matches = len(re.findall(pattern, page_content, re.IGNORECASE))
            ajax_matches += matches
            if matches > 0:
                result['evidence'].append(f"Found AJAX pattern '{pattern}': {matches} matches")

        # Check for dynamic content containers
        dynamic_containers = [
            r'<div[^>]*data-ajax[^>]*>',
            r'<div[^>]*class="[^"]*dynamic[^"]*"',
            r'<div[^>]*id="[^"]*content[^"]*"[^>]*data-',
        ]

        container_matches = 0
        for pattern in dynamic_containers:
            matches = len(re.findall(pattern, page_content, re.IGNORECASE))
            container_matches += matches

        if container_matches > 0:
            result['evidence'].append(f"Found {container_matches} dynamic content containers")

        # Calculate confidence
        confidence = min(ajax_matches * 0.1 + container_matches * 0.2, 0.8)
        result['confidence'] = confidence
        result['detected'] = confidence > 0.3

        return result

    async def _detect_lazy_loading(self, page_content: str) -> Dict[str, Any]:
        """Detect lazy loading patterns"""
        result = {
            'detected': False,
            'confidence': 0.0,
            'evidence': [],
            'strategy': 'lazy_load_trigger',
            'requirements': {'trigger_lazy_load': True, 'scroll_to_elements': True},
            'strategies': ['lazy_loading_handler']
        }

        # Check for lazy loading attributes
        lazy_patterns = [
            r'data-src="[^"]*"',
            r'data-lazy="[^"]*"',
            r'loading="lazy"',
            r'class="[^"]*lazy[^"]*"',
            r'data-srcset="[^"]*"'
        ]

        lazy_matches = 0
        for pattern in lazy_patterns:
            matches = len(re.findall(pattern, page_content, re.IGNORECASE))
            lazy_matches += matches
            if matches > 0:
                result['evidence'].append(f"Found lazy loading pattern: {matches} elements")

        # Check for intersection observer (modern lazy loading)
        observer_patterns = [
            r'IntersectionObserver',
            r'intersectionRatio',
            r'isIntersecting'
        ]

        observer_matches = sum(len(re.findall(pattern, page_content, re.IGNORECASE)) for pattern in observer_patterns)

        if observer_matches > 0:
            result['evidence'].append(f"Found {observer_matches} intersection observer references")

        # Calculate confidence
        confidence = min(lazy_matches * 0.15 + observer_matches * 0.2, 0.9)
        result['confidence'] = confidence
        result['detected'] = confidence > 0.2

        return result
