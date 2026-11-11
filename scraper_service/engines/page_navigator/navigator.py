"""
Page Navigator - URL loading, browser interaction, and content fetching.

Extracted from ScrapingOrchestrator to handle:
- Getting optimized browser sessions
- Fetching page content via Crawl4AI and FlareSolverr
- HTML-to-markdown conversion
- Content expansion (JS and static)
- Boilerplate detection and cleanup
- Template-based HTML preprocessing
- DOM capture initialization
- Error page detection
"""

from .pipeline_capture import PipelineCaptureMixin
from .helpers import HelpersMixin
from .fetch import FetchMixin


class PageNavigator(PipelineCaptureMixin, HelpersMixin, FetchMixin):
    """
    Handles URL loading, anti-bot fetch routing, and page content processing.

    This class is a thin coordinator: the heavy lifting of getting past
    bot protection lives in AntiBotFetcher. PageNavigator's job is:
    - Call AntiBotFetcher.fetch(url) to get real HTML
    - (Optional) Run Crawl4AI with fetch result's cookies/UA/proxy
    to expand lazy-loaded content and dynamic UI (show-more, etc.)
    - Convert HTML → markdown via template preprocessing + boilerplate
    detection
    - Feed markdown to the LLM processor
    - Manage DOM capture for visual replay
    """

    def __init__(
        self,
        anti_bot_fetcher=None,
        llm_processor=None,
        session_manager=None,
    ):
        """
        Args:
        anti_bot_fetcher: AntiBotFetcher instance. Required for any
        real fetch — if None, fetch_page_content raises.
        llm_processor: An :class:`extraction_pipeline.ExtractionPipeline`
        instance. The parameter keeps its legacy name so existing
        orchestrator wiring still builds; the old
        ``LLMProcessor`` class was deleted in Phase 2e.
        session_manager: SessionManager for cancellation checks and
        task tracking.
        """
        self._anti_bot_fetcher = anti_bot_fetcher
        self._llm_processor = llm_processor
        self._session_manager = session_manager
