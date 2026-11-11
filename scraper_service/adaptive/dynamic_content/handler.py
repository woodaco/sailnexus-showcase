"""
Dynamic Content Handler

Advanced handling of dynamic content including infinite scroll, pagination,
AJAX loading, and complex JavaScript interactions for maximum content extraction.
"""

from typing import Any, Dict

from ._logger import logger
from .detection import DetectionMixin
from .interaction import InteractionMixin
from .scripts import DetectionScriptsMixin


class DynamicContentHandler(DetectionMixin, InteractionMixin, DetectionScriptsMixin):
    """Advanced dynamic content handling and interaction automation"""

    def __init__(self, vector_service=None):
        self.vector_service = vector_service
        self.interaction_patterns = {
            'infinite_scroll': {
                'indicators': ['infinite-scroll', 'endless-scroll', 'auto-load', 'scroll-load'],
                'triggers': ['scroll', 'wheel', 'touchmove'],
                'detection_script': self._get_infinite_scroll_detection_script()
            },
            'load_more_button': {
                'selectors': [
                    'button:contains("Load More")', 'button:contains("Show More")',
                    'button:contains("View More")', '[class*="load-more"]',
                    '[class*="show-more"]', '[data-action*="load"]'
                ],
                'detection_script': self._get_load_more_detection_script()
            },
            'pagination': {
                'selectors': [
                    '.pagination a', '.pager a', '[class*="page"] a',
                    'a[href*="page"]', 'a[href*="p="]', '[data-page]'
                ],
                'detection_script': self._get_pagination_detection_script()
            },
            'ajax_content': {
                'indicators': ['xhr', 'fetch', 'ajax', 'json'],
                'detection_script': self._get_ajax_detection_script()
            },
            'lazy_loading': {
                'selectors': [
                    'img[data-src]', '[data-lazy]', '.lazy',
                    '[loading="lazy"]', '[data-srcset]'
                ],
                'detection_script': self._get_lazy_loading_detection_script()
            }
        }
        self.interaction_metrics = {
            'total_interactions': 0,
            'successful_interactions': 0,
            'content_loaded': 0,
            'failed_interactions': 0,
            'interaction_types': {}
        }

    def _extract_page_content(self, crawl_result: Any) -> str:
        """Extract page content for analysis"""
        if hasattr(crawl_result, 'html') and crawl_result.html:
            return str(crawl_result.html)
        elif hasattr(crawl_result, 'markdown') and crawl_result.markdown:
            return str(crawl_result.markdown)
        elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
            return str(crawl_result.cleaned_html)
        elif isinstance(crawl_result, str):
            return crawl_result
        else:
            return ""

    def _calculate_complexity_score(self, detection_result: Dict[str, Any]) -> float:
        """Calculate complexity score based on detected patterns"""
        complexity = 0.0

        pattern_weights = {
            'infinite_scroll': 0.3,
            'load_more_button': 0.2,
            'pagination': 0.1,
            'ajax_content': 0.25,
            'lazy_loading': 0.15
        }

        for pattern in detection_result['patterns_detected']:
            pattern_type = pattern['type']
            confidence = pattern['confidence']
            weight = pattern_weights.get(pattern_type, 0.1)

            complexity += confidence * weight

        return min(complexity, 1.0)

    def _estimate_additional_content(self, detection_result: Dict[str, Any]) -> int:
        """Estimate how much additional content might be available"""
        estimate = 0

        content_multipliers = {
            'infinite_scroll': 5,
            'load_more_button': 3,
            'pagination': 10,
            'ajax_content': 2,
            'lazy_loading': 1
        }

        for pattern in detection_result['patterns_detected']:
            pattern_type = pattern['type']
            confidence = pattern['confidence']
            multiplier = content_multipliers.get(pattern_type, 1)

            estimate += int(confidence * multiplier)

        return estimate

    def get_interaction_metrics(self) -> Dict[str, Any]:
        """Get interaction metrics"""
        total_interactions = self.interaction_metrics['total_interactions']

        return {
            **self.interaction_metrics,
            'success_rate': (
                self.interaction_metrics['successful_interactions'] / max(1, total_interactions)
            ),
            'average_content_per_interaction': (
                self.interaction_metrics['content_loaded'] / max(1, self.interaction_metrics['successful_interactions'])
            ),
            'most_used_interaction': max(
                self.interaction_metrics['interaction_types'].items(),
                key=lambda x: x[1], default=('none', 0)
            )[0]
        }

    def reset_interaction_metrics(self):
        """Reset interaction metrics"""
        self.interaction_metrics = {
            'total_interactions': 0,
            'successful_interactions': 0,
            'content_loaded': 0,
            'failed_interactions': 0,
            'interaction_types': {}
        }
        logger.info("Interaction metrics reset")
