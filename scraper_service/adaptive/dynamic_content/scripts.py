"""Detection-script bag for :class:`DynamicContentHandler`.

These methods return the JS strings used by ``interaction_patterns`` for
in-browser pattern detection. Hoisted into a mixin so the constructor in
:mod:`handler` can populate ``self.interaction_patterns`` cleanly.
"""


class DetectionScriptsMixin:
    def _get_infinite_scroll_detection_script(self) -> str:
        """Get script for detecting infinite scroll"""
        return """
        (function() {
        const indicators = document.querySelectorAll('[class*="infinite"], [class*="endless"], [data-infinite]');
        const scrollHandlers = document.body.innerHTML.includes('onscroll') || document.body.innerHTML.includes('addEventListener("scroll"');
        return {
        indicators: indicators.length,
        scrollHandlers: scrollHandlers,
        detected: indicators.length > 0 || scrollHandlers
        };
        })();
        """

    def _get_load_more_detection_script(self) -> str:
        """Get script for detecting load more buttons"""
        return """
        (function() {
        const buttons = document.querySelectorAll('button:contains("Load More"), button:contains("Show More"), [class*="load-more"]');
        return {
        buttons: buttons.length,
        detected: buttons.length > 0
        };
        })();
        """

    def _get_pagination_detection_script(self) -> str:
        """Get script for detecting pagination"""
        return """
        (function() {
        const pagination = document.querySelectorAll('.pagination,.pager, [class*="page-"]');
        const pageLinks = document.querySelectorAll('a[href*="page"]');
        return {
        pagination: pagination.length,
        pageLinks: pageLinks.length,
        detected: pagination.length > 0 || pageLinks.length > 0
        };
        })();
        """

    def _get_ajax_detection_script(self) -> str:
        """Get script for detecting AJAX content"""
        return """
        (function() {
        const ajaxIndicators = document.body.innerHTML.includes('XMLHttpRequest') ||
        document.body.innerHTML.includes('.ajax(') ||
        document.body.innerHTML.includes('fetch(');
        return {
        detected: ajaxIndicators
        };
        })();
        """

    def _get_lazy_loading_detection_script(self) -> str:
        """Get script for detecting lazy loading"""
        return """
        (function() {
        const lazyImages = document.querySelectorAll('img[data-src], [data-lazy],.lazy, [loading="lazy"]');
        return {
        lazyElements: lazyImages.length,
        detected: lazyImages.length > 0
        };
        })();
        """
