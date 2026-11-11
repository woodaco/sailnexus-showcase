"""
URL Discovery Service

Intelligent URL discovery and prioritization using semantic analysis and pattern learning.
Discovers high-value URLs for crawling sailboat listings and related content.
"""

from typing import Callable, Dict, List, Optional, Any

from adaptive.url_discovery.robots import (
    RobotsMixin,
    URLDiscoveryCancelledException,
    ROBOTS_TXT_AVAILABLE,
)
from adaptive.url_discovery.extraction import ExtractionMixin, is_valid_url
from adaptive.url_discovery.prioritization import PrioritizationMixin
from adaptive.url_discovery.patterns import PatternsMixin
from adaptive.url_discovery.metrics import MetricsMixin

import structlog

logger = structlog.get_logger(__name__)
if ROBOTS_TXT_AVAILABLE:
    from services.robots_txt_service import get_robots_txt_service, RobotsTxtService
else:
    RobotsTxtService = None  # type: ignore


class URLDiscoveryService(
    RobotsMixin,
    ExtractionMixin,
    PrioritizationMixin,
    PatternsMixin,
    MetricsMixin,
):
    """Intelligent URL discovery with semantic prioritization"""

    def __init__(
        self,
        vector_service=None,
        pattern_learning=None,
        respect_robots_txt: bool = True,
        keyword_scorer=None,
        url_exclusion_service=None,
    ):
        self.vector_service = vector_service
        self.pattern_learning = pattern_learning
        self.keyword_scorer = keyword_scorer  # Optional KeywordRelevanceScorer for query-based boosting
        # Database-driven URL exclusion service. Replaces the hardcoded
        # keyword/path-pattern list that used to live in
        # _initialize_priority_rules. Injected for tests; falls through to
        # the module-level singleton at runtime so production always hits
        # the shared cache.
        if url_exclusion_service is None:
            from services.url_exclusion_service import get_url_exclusion_service
            url_exclusion_service = get_url_exclusion_service()
        self.url_exclusion_service = url_exclusion_service
        self.discovered_urls = {}
        self.url_patterns = {}
        self.crawl_history = {}

        # robots.txt configuration
        self._respect_robots_txt = respect_robots_txt
        self._robots_txt_service: Optional["RobotsTxtService"] = None
        if respect_robots_txt and ROBOTS_TXT_AVAILABLE:
            self._robots_txt_service = get_robots_txt_service()
            logger.info("robots.txt filtering enabled for URL discovery")

        # Cancellation support
        self._current_run_id: Optional[int] = None
        self._cancellation_check_interval: int = 10  # Check every 10 URLs processed

        self.discovery_metrics = {
            'urls_discovered': 0,
            'high_priority_urls': 0,
            'duplicate_urls_filtered': 0,
            'patterns_learned': 0,
            'crawl_depth_reached': 0,
            'urls_blocked_by_robots_txt': 0
        }

    async def discover_urls(
        self,
        seed_url: str,
        max_urls: int = 1000,
        max_depth: int = 3,
        site_analysis: Optional[Dict] = None,
        content_patterns: Optional[List[str]] = None,
        content_type: Optional[str] = None,
        use_adaptive_patterns: bool = False,
        progress_callback: Optional[Callable] = None,
        max_discovery_time_seconds: int = 300,
        **_ignored_kwargs: Any
    ) -> Dict[str, Any]:
        """
        Discover URLs via the best-first frontier (replaces the old BFS deque).

        This method preserves the dict return shape that existing callers
        expect but internally delegates to FrontierService for ranked
        discovery. Every URL is scored by the two-tier scorer (pattern
        cache → keyword → LLM), and URLs are visited in best-score order
        rather than FIFO.

        Args:
        seed_url: Starting URL for discovery
        max_urls: Maximum number of URLs to discover
        max_depth: Maximum crawl depth from seed URL
        site_analysis: Optional site analysis results for optimization
        content_patterns: Optional content patterns (used as domain_context hint)
        content_type: Optional content type hint
        use_adaptive_patterns: Ignored (frontier always uses adaptive patterns)
        progress_callback: Optional async (dict) callback for progress
        max_discovery_time_seconds: Ignored (frontier uses max_urls/max_depth as bounds)

        Returns:
        Dict with discovered_urls, url_details, total_discovered, etc.
        """
        try:
            logger.info(f"Starting frontier-backed URL discovery from {seed_url} (max_urls={max_urls}, max_depth={max_depth})")

            # Build the domain context hint for the LLM scorer from
            # content_patterns or content_type.
            domain_context = None
            if content_patterns:
                domain_context = f"Discover URLs related to: {', '.join(content_patterns[:5])}"
            elif content_type:
                domain_context = f"Discover URLs for {content_type}"

            # Import the frontier stack. These are deferred imports to keep
            # URLDiscoveryService importable without pulling the full scorer
            # dependency chain at module-load time.
            from adaptive.frontier_service import FrontierService, ProcessOutcome
            from adaptive.keyword_scorer import KeywordRelevanceScorer
            from adaptive.url_scoring_service import UrlScoringService
            from transport import get_transport
            from services.url_exclusion_service import get_url_exclusion_service
            from services.url_pattern_service import get_url_pattern_service

            try:
                from config import get_config
                config = get_config().llm
                max_calls_per_run = getattr(config, 'max_llm_url_ranking_calls_per_run', 20)
                max_calls_per_domain = getattr(config, 'max_llm_url_ranking_calls_per_domain', 10)
                batch_size = getattr(config, 'llm_url_ranking_batch_size', 25)
            except Exception:
                max_calls_per_run = 20
                max_calls_per_domain = 10
                batch_size = 25

            scorer = UrlScoringService(
                transport=get_transport(),
                pattern_service=get_url_pattern_service(),
                exclusion_service=get_url_exclusion_service(),
                keyword_scorer=KeywordRelevanceScorer(keywords=[], include_default_boat_keywords=True),
                max_llm_calls_per_run=max_calls_per_run,
                max_llm_calls_per_domain=max_calls_per_domain,
                llm_batch_size=batch_size,
            )
            frontier = FrontierService(scoring_service=scorer, rerank_batch_size=batch_size)

            # Collect every URL the frontier discovers (not just the ones it
            # visits). We hook into the frontier's internal state to build the
            # legacy dict shape callers expect.
            discovered_urls: List[str] = []
            url_details: Dict[str, Dict] = {}

            # Use the AntiBotFetcher for HTML fetching. The frontier just
            # needs the raw HTML back to extract links; extraction happens
            # separately in the caller's pipeline.
            try:
                from integrations.anti_bot import get_global_fetcher, FetchStrategy
                _anti_bot_fetcher = await get_global_fetcher()
                anti_bot_available = True
            except Exception as e:
                _anti_bot_fetcher = None
                anti_bot_available = False
                logger.warning(f"AntiBotFetcher not available: {e}")

            # ── Frontier-driven discovery ──────────────────────────────
            #
            # The frontier fetches each URL, extracts links from the HTML,
            # and scores them. For discover_urls, the process_fn is a
            # lightweight no-op (we just want URLs, not extractions).

            import httpx
            from transport.http_pool import HttpClientKind, get_client

            async def _fetch(url: str) -> Optional[str]:
                """Fetch HTML for link extraction via AntiBotFetcher."""
                if self._current_run_id:
                    try:
                        await self._check_cancellation()
                    except URLDiscoveryCancelledException:
                        raise
                try:
                    if anti_bot_available and _anti_bot_fetcher:
                        result = await _anti_bot_fetcher.fetch(
                            url, strategy=FetchStrategy.AUTO,
                        )
                        html = getattr(result, 'html', None) or getattr(result, 'content', None) or ''
                        return html if isinstance(html, str) else str(html)
                    else:
                        sess = get_client(HttpClientKind.Discovery)
                        resp = await sess.get(
                            url,
                            timeout=httpx.Timeout(
                                connect=10.0, read=30.0, write=10.0, pool=10.0,
                            ),
                        )
                        if resp.status_code == 200:
                            return resp.text
                        return None
                except URLDiscoveryCancelledException:
                    raise
                except Exception as exc:
                    logger.debug(f"Fetch failed for {url}: {exc}")
                    return None

            async def _process(url: str, html: str, entry) -> ProcessOutcome:
                """Discovery-only — no extraction. Just record that the URL was visited."""
                # Track the URL in our result dicts.
                discovered_urls.append(url)
                url_details[url] = {
                    'url': url,
                    'category': entry.category or 'unknown',
                    'priority_score': entry.best_available_score(),
                    'score_source': getattr(entry, 'reason', ''),
                    'depth': entry.depth,
                }
                return ProcessOutcome(success=True, category=entry.category)

            async def _progress(metrics: dict) -> None:
                if progress_callback:
                    try:
                        await progress_callback(metrics)
                    except Exception as exc:
                        logger.debug(f"URL-discovery progress_callback raised: {exc}")

            frontier_result = await frontier.run(
                seed_url=seed_url,
                max_urls=max_urls,
                max_depth=max_depth,
                fetch_fn=_fetch,
                process_fn=_process,
                progress_fn=_progress if progress_callback else None,
                domain_context=domain_context,
            )

            # Also include the frontier's discovered-but-unvisited URLs
            # so the caller sees the full frontier, not just visited ones.
            for url_in_seen in frontier._seen:
                if url_in_seen not in url_details:
                    discovered_urls.append(url_in_seen)
                    url_details[url_in_seen] = {
                        'url': url_in_seen,
                        'category': 'pending',
                        'priority_score': 0.0,
                        'depth': 0,
                    }

            result = {
                'discovered_urls': discovered_urls,
                'url_details': url_details,
                'total_discovered': len(discovered_urls),
                'seed_url': seed_url,
                'visited_count': frontier_result.visited_count,
                'frontier_metrics': frontier.get_metrics_snapshot(),
            }

            if len(discovered_urls) == 0:
                result['error'] = 'no_urls_discovered'
                result['error_message'] = (
                    f'Frontier visited {frontier_result.visited_count} page(s) from {seed_url} '
                    f'but discovered 0 usable URLs.'
                )
                logger.error(
                    f"URL discovery found 0 URLs from {seed_url} "
                    f"(frontier visited {frontier_result.visited_count} pages)"
                )

            return result

        except URLDiscoveryCancelledException as ce:
            logger.info(f"URL discovery cancelled for {seed_url}: {ce}")
            return {
                'discovered_urls': discovered_urls if 'discovered_urls' in dir() else [],
                'url_details': url_details if 'url_details' in dir() else {},
                'total_discovered': len(discovered_urls) if 'discovered_urls' in dir() else 0,
                'seed_url': seed_url,
                'cancelled': True,
                'cancellation_run_id': ce.run_id,
            }

        except Exception as e:
            logger.error(f"URL discovery failed for {seed_url}: {e}")
            return {
                'discovered_urls': [],
                'url_details': {},
                'total_discovered': 0,
                'seed_url': seed_url,
                'error': str(e),
            }

    # NOTE: The old 300-line BFS deque loop was deleted in the Phase 5
    # rewrite. discover_urls now delegates to FrontierService.

    async def discover_urls_from_content(
        self,
        crawl_result: Any,
        base_url: str,
        max_urls: int = 1000,
        include_external: bool = False
    ) -> Dict[str, Any]:
        """Discover URLs from crawled content with intelligent prioritization"""
        try:
            logger.info(f"Discovering URLs from {base_url}")

            discovery_result = {
                'base_url': base_url,
                'urls_discovered': [],
                'url_categories': {},
                'priority_distribution': {},
                'patterns_identified': [],
                'recommendations': []
            }

            # Extract URLs from content
            raw_urls = self._extract_urls_from_content(crawl_result, base_url)

            if not raw_urls:
                logger.warning(f"No URLs found in content from {base_url}")
                return discovery_result

            # Filter and normalize URLs
            normalized_urls = self._normalize_and_filter_urls(
                raw_urls, base_url, include_external
            )

            # Categorize and prioritize URLs
            categorized_urls = await self._categorize_and_prioritize_urls(
                normalized_urls, base_url
            )

            # Apply filtering
            filtered_urls = self._apply_filtering(
                categorized_urls, max_urls
            )

            # Learn URL patterns
            patterns = self._learn_url_patterns(filtered_urls, base_url)

            # Store discovered URLs
            self._store_discovered_urls(filtered_urls, base_url)

            # Build discovery result
            discovery_result['urls_discovered'] = filtered_urls[:max_urls]
            discovery_result['url_categories'] = self._group_urls_by_category(filtered_urls)
            discovery_result['priority_distribution'] = self._analyze_priority_distribution(filtered_urls)
            discovery_result['patterns_identified'] = patterns
            discovery_result['recommendations'] = self._generate_discovery_recommendations(filtered_urls, base_url)

            # Update metrics
            self.discovery_metrics['urls_discovered'] += len(filtered_urls)
            self.discovery_metrics['high_priority_urls'] += len([u for u in filtered_urls if u['priority_score'] > 0.7])
            self.discovery_metrics['patterns_learned'] += len(patterns)

            logger.info(f"URL discovery completed: {len(filtered_urls)} URLs found and prioritized")
            return discovery_result

        except Exception as e:
            logger.error(f"Failed to discover URLs from {base_url}: {e}")
            return {'error': str(e)}

    @classmethod
    def create_with_query_scorer(
        cls,
        query: str,
        vector_service=None,
        pattern_learning=None,
        respect_robots_txt: bool = True,
        **kwargs
    ) -> 'URLDiscoveryService':
        """
        Factory method to create a URLDiscoveryService with a keyword scorer
        configured from a search query.

        This is useful when discovering URLs for a specific search context,
        as it will prioritize URLs that match the query keywords.

        Args:
        query: Search query string (e.g., "1985 catalina 30 sailboat")
        vector_service: Optional vector service for semantic boosting
        pattern_learning: Optional pattern learning service
        respect_robots_txt: Whether to respect robots.txt
        **kwargs: Additional arguments passed to constructor

        Returns:
        URLDiscoveryService configured with query-based keyword scoring
        """
        from adaptive.keyword_scorer import KeywordRelevanceScorer

        # Create scorer from query
        scorer = KeywordRelevanceScorer.create_from_query(query)

        logger.info(f"Created URLDiscoveryService with query scorer for: '{query}'")

        return cls(
            vector_service=vector_service,
            pattern_learning=pattern_learning,
            respect_robots_txt=respect_robots_txt,
            keyword_scorer=scorer,
            **kwargs
        )


__all__ = [
    "URLDiscoveryService",
    "URLDiscoveryCancelledException",
    "is_valid_url",
]
