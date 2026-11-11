"""Backward-compatible alias properties and helper methods.

Auto-extracted from scraping_orchestrator.py during the orchestrator split.
Behavior unchanged. State (self.* attributes) lives on ScrapingOrchestrator.
"""

import structlog

logger = structlog.get_logger(__name__)

from engines.page_navigator import PageNavigator
from engines.listing_processor import ListingProcessor

# SimilarityMethod is re-exported here for downstream callers that import
# it via ``engines.orchestrator.helpers``; the try/except gives a usable
# fallback if quality.duplicate_detector is unimportable in a stripped
# environment (e.g. tests without sklearn).
try:
    from quality.duplicate_detector import SimilarityMethod  # noqa: F401
except ImportError:
    from enum import Enum
    class SimilarityMethod(Enum):  # noqa: F811
        COSINE = "cosine"
        JACCARD = "jaccard"
        COMPOSITE = "composite"


def __getattr__(name):
    # Forward attribute lookup to engines.scraping_orchestrator so
    # mock.patch('engines.scraping_orchestrator.NAME', ...) reaches
    # mixin call sites (config, get_component, ...). Falls back to
    # ImportError-equivalent AttributeError for unknown names.
    if name in ('config', 'get_component'):
        from engines import scraping_orchestrator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class HelpersMixin:
    # Backward-compatible aliases (used by existing code)

    async def check_cancellation(self, force: bool = False) -> bool:
        return await self.session.check_cancellation(force)

    def reset_cancellation_state(self):
        self.session.reset_cancellation_state()

    @property
    def _current_run_id(self):
        return self.session.current_run_id

    @_current_run_id.setter
    def _current_run_id(self, value):
        self.session._current_run_id = value

    @property
    def _cancelled(self):
        return self.session.cancelled

    @_cancelled.setter
    def _cancelled(self, value):
        self.session._cancelled = value

    @property
    def _cancellation_check_interval(self):
        return self.session._cancellation_check_interval

    @property
    def _submitted_listing_ids_by_run(self):
        return self.session._submitted_listing_ids_by_run

    @property
    def _dom_captures_by_url(self):
        return self.session.dom_captures_by_url

    @property
    def _background_tasks(self):
        return self.session.background_tasks

    @staticmethod
    def _canonicalize_url(u: str) -> str:
        return ListingProcessor.canonicalize_url(u)

    def _calculate_quality_scores(self, items):
        return self.processor.calculate_quality_scores(items)

    def _validate_sailboat_data(self, item):
        return self.processor.validate_sailboat_data(item)

    def _normalize_data_types(self, item):
        return self.processor.normalize_data_types(item)

    def _is_sailboat_content(self, item):
        return self.processor.is_sailboat_content(item)

    def _is_error_page_content(self, content):
        return PageNavigator.is_error_page_content(content)

    def _get_sailboat_schema(self):
        return self.navigator._get_default_sailboat_schema()

    def _check_remaining_truncation(self, html_content, url):
        return PageNavigator._check_remaining_truncation(html_content, url)

    def _cleanup_run_submission_dedup(self, run_id):
        """Remove dedup state for a completed run."""
        if run_id is not None:
            self.session._submitted_listing_ids_by_run.pop(str(run_id), None)

    async def _is_url_allowed_by_robots_txt(self, url: str) -> bool:
        return await self.robots.is_url_allowed(url)

    async def _get_crawl_delay(self, url: str):
        return await self.robots.get_crawl_delay(url)

    @property
    def _respect_robots_txt(self):
        return self.robots.respect_robots_txt

    @_respect_robots_txt.setter
    def _respect_robots_txt(self, value):
        self.robots.respect_robots_txt = value

    @property
    def _robots_txt_service(self):
        return self.robots._robots_txt_service

    @_robots_txt_service.setter
    def _robots_txt_service(self, value):
        self.robots._robots_txt_service = value
