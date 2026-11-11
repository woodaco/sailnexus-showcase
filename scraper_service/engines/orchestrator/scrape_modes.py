"""Scrape entry point and mode dispatchers (single, batch, adaptive, deep, sailboat).

Auto-extracted from scraping_orchestrator.py during the orchestrator split.
Behavior unchanged. State (self.* attributes) lives on ScrapingOrchestrator.
"""

import asyncio
import time
from typing import Any, List, Optional, TYPE_CHECKING, Union
from urllib.parse import urlparse

if TYPE_CHECKING:
    # ScrapingRequest / ScrapingResult are defined in
    # engines.scraping_orchestrator which imports from this module via
    # engines/orchestrator/__init__.py — concrete import would cycle.
    from engines.scraping_orchestrator import ScrapingRequest, ScrapingResult

import structlog

logger = structlog.get_logger(__name__)
from integrations.load_balancer import get_load_balancer, OperationType

from models.scraper_phases import (
    ScraperPhase,
    InitializationSubPhase,
    DiscoverySubPhase,
    NavigationSubPhase,
)
from models.progress_events import DiscoveryStats
from engines.session_manager import ScrapingCancelledException

from observability.run_context import current_run_id, current_worker_id

# SimilarityMethod is re-exported here for downstream callers that
# import via ``engines.orchestrator.scrape_modes``; the try/except gives
# a usable fallback if quality.duplicate_detector is unimportable.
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
    # Also covers ScrapingResult / ScrapingRequest / ScrapingMode which
    # are referenced at runtime in this module's bodies but defined in
    # engines.scraping_orchestrator (concrete top-level import would
    # cycle through engines/orchestrator/__init__.py).
    if name in ('config', 'get_component', 'ScrapingResult',
                'ScrapingRequest', 'ScrapingMode'):
        from engines import scraping_orchestrator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class ScrapeModesMixin:
    async def scrape(self, request: "ScrapingRequest") -> "ScrapingResult":
        """Execute intelligent scraping request."""
        start_time = time.time()

        self.session.reset_cancellation_state()
        resolved_run_id: Optional[Union[int, str]] = None
        if request.run_id:
            run_id = int(request.run_id) if isinstance(request.run_id, str) else request.run_id
            resolved_run_id = run_id
            await self.session.start_run(run_id)

        if not self.is_initialized:
            await self.initialize()

        # Push run_id (and worker_id, if available on the request) onto
        # the contextvars stack so RunContextLogFilter stamps every log
        # record emitted by downstream components for the duration of
        # this run. We use raw token-based set/reset (rather than the
        # set_run_context context manager) so we can preserve the
        # existing flat try/except/finally structure below without
        # re-indenting the entire method body.
        _run_token = current_run_id.set(resolved_run_id)
        _worker_token = current_worker_id.set(getattr(request, "worker_id", None))

        try:
            logger.info(f"Starting scraping request: {request.mode.value} strategy: {request.strategy}")

            if self.session.current_run_id:
                await self.session.check_cancellation(force=True)

            urls = [request.urls] if isinstance(request.urls, str) else request.urls

            # Warm up the anti-bot pipeline for every unique domain in the
            # URL list. Establishes cf_clearance cookies + pooled sessions
            # BEFORE real requests go out, so the first real fetch for each
            # domain reuses a warm session instead of cold-solving a challenge.
            # Gated by AntiBotConfig.enable_session_warmup.
            try:
                fetcher = await self.get_anti_bot_fetcher()
                from config import get_config
                from integrations.anti_bot.warmup import warmup_domains
                anti_bot_cfg = get_config().anti_bot
                if fetcher is not None and anti_bot_cfg.enable_session_warmup:
                    await warmup_domains(fetcher, urls, anti_bot_cfg)
            except Exception as warmup_err:
                logger.debug(f"Warmup skipped (non-fatal): {warmup_err}")

            if request.mode == ScrapingMode.SINGLE_URL:
                result = await self._scrape_single_url(urls[0], request)
            elif request.mode == ScrapingMode.BATCH_URLS:
                result = await self._scrape_batch_urls(urls, request)
            elif request.mode == ScrapingMode.ADAPTIVE_DISCOVERY:
                result = await self._scrape_adaptive_discovery(urls[0], request)
            elif request.mode == ScrapingMode.DEEP_CRAWL:
                result = await self._scrape_deep_crawl(urls[0], request)
            elif request.mode == ScrapingMode.SAILBOAT_DISCOVERY:
                result = await self._scrape_sailboat_discovery(urls[0], request)
            else:
                raise ValueError(f"Unknown scraping mode: {request.mode}")

            processing_time = (time.time() - start_time) * 1000
            await self._update_metrics(result, processing_time)

            if result.success:
                if not result.extracted_data:
                    result.success = False
                    if not result.errors:
                        result.errors = []
                    result.errors.append("No data extracted despite successful scrape")

            return result

        except ScrapingCancelledException as ce:
            processing_time = (time.time() - start_time) * 1000
            return ScrapingResult(
                success=False, extracted_data=[],
                metadata={'cancelled': True, 'cancellation_reason': ce.reason, 'run_id': ce.run_id},
                quality_scores={}, performance_metrics={},
                errors=[f"Cancelled by user: {ce.reason}"], warnings=[],
                processing_time_ms=processing_time
            )

        except Exception as e:
            processing_time = (time.time() - start_time) * 1000
            return ScrapingResult(
                success=False, extracted_data=[],
                metadata={'error': str(e)},
                quality_scores={}, performance_metrics={},
                errors=[str(e)], warnings=[],
                processing_time_ms=processing_time
            )

        finally:
            await self.session.complete_run()
            current_worker_id.reset(_worker_token)
            current_run_id.reset(_run_token)


    async def _scrape_single_url(self, url: str, request: "ScrapingRequest") -> "ScrapingResult":
        """Scrape a single URL with full intelligence pipeline."""
        start_time = time.time()

        if not await self.robots.is_url_allowed(url):
            return ScrapingResult(
                success=False, extracted_data=[],
                metadata={'url': url, 'blocked_by': 'robots.txt'},
                quality_scores={}, performance_metrics={},
                errors=['URL blocked by robots.txt'], warnings=[],
                processing_time_ms=int((time.time() - start_time) * 1000)
            )

        lb = get_load_balancer()
        slot = await lb.acquire(op_type=OperationType.SCRAPING, priority=5, estimated_duration_ms=30000, timeout=60.0)
        if slot is None:
            return ScrapingResult(
                success=False, extracted_data=[],
                metadata={'url': url, 'error': 'Load balancer queue timeout'},
                quality_scores={}, performance_metrics={},
                errors=['Could not acquire scraping slot'], warnings=[],
                processing_time_ms=int((time.time() - start_time) * 1000)
            )

        async with slot:
            try:
                await self.session.check_cancellation()

                # Preload learned rules
                domain = urlparse(url).netloc
                learned_rules_context = []
                try:
                    rules = await self.learned_rules_service.get_rules_for_domain(domain)
                    if rules.rules_count > 0:
                        logger.info(f"Loaded {rules.rules_count} learned rules for {domain}")
                        if hasattr(rules, 'to_prompt_context'):
                            learned_rules_context = rules.to_prompt_context()
                except Exception as exc:
                    logger.warning("learned-rules fetch failed for %s: %s", domain, exc)
                if not hasattr(request, 'custom_config') or request.custom_config is None:
                    request.custom_config = {}
                request.custom_config['learned_rules'] = learned_rules_context

                site_analysis = await self.site_analyzer.analyze_site(url)
                await self.session.check_cancellation()

                # AntiBotFetcher owns its own session pool, so there's no
                # browser session to acquire/return here. Pass None for the
                # legacy `session` parameter — PageNavigator.fetch_page_content
                # ignores it.
                page_data = await self.navigator.fetch_page_content(url, None, site_analysis, request)
                await self.session.check_cancellation()

                extracted_items = await self.extractor.extract_and_classify_content(page_data, site_analysis)
                await self.session.check_cancellation()

                validated_items = await self.processor.validate_and_enrich_content(extracted_items, request)
                quality_scores = self.processor.calculate_quality_scores(validated_items)

                slot.mark_success()
                return ScrapingResult(
                    success=True, extracted_data=validated_items,
                    metadata={'site_analysis': site_analysis, 'extraction_method': 'single_url_intelligent', 'url': url},
                    quality_scores=quality_scores,
                    performance_metrics=await self._get_performance_metrics(),
                    errors=[], warnings=[], processing_time_ms=int((time.time() - start_time) * 1000)
                )

            except Exception as e:
                logger.error(f"Single URL scraping failed for {url}: {e}")
                slot.mark_failure()
                return ScrapingResult(
                    success=False, extracted_data=[],
                    metadata={'url': url, 'error': str(e)},
                    quality_scores={}, performance_metrics={},
                    errors=[str(e)], warnings=[], processing_time_ms=int((time.time() - start_time) * 1000)
                )

    async def _scrape_batch_urls(self, urls: List[str], request: "ScrapingRequest") -> "ScrapingResult":
        """Scrape multiple URLs efficiently using parallel domain processing."""
        batch_start_time = time.time()
        try:
            all_extracted_data = []
            all_errors = []
            all_warnings = []
            quality_scores = {}

            domain_groups = {}
            for url in urls:
                domain = urlparse(url).netloc
                domain_groups.setdefault(domain, []).append(url)

            max_concurrent = config.get_int('MAX_CONCURRENT_SCRAPERS', 10)
            domain_semaphore = asyncio.Semaphore(max_concurrent)

            domain_tasks = [
                self._process_single_domain(domain, domain_urls, request, domain_semaphore)
                for domain, domain_urls in domain_groups.items()
            ]
            domain_results = await asyncio.gather(*domain_tasks, return_exceptions=True)

            cancellation_exception = None
            for i, result in enumerate(domain_results):
                domain = list(domain_groups.keys())[i]
                if isinstance(result, ScrapingCancelledException):
                    cancellation_exception = result
                    continue
                if isinstance(result, Exception):
                    all_errors.append(f"Domain {domain} failed: {str(result)}")
                    continue
                all_extracted_data.extend(result.get('extracted_data', []))
                all_errors.extend(result.get('errors', []))
                all_warnings.extend(result.get('warnings', []))
                quality_scores.update(result.get('quality_scores', {}))

            if cancellation_exception:
                raise cancellation_exception

            if request.enable_deduplication and len(all_extracted_data) > 1:
                dedup_result = await self.duplicate_detector.detect_duplicates(all_extracted_data, method=SimilarityMethod.COMPOSITE)
                all_extracted_data = self.processor.extract_unique_items(all_extracted_data, dedup_result)
                all_warnings.append(f"Removed {dedup_result.duplicates_found} duplicates")

            return ScrapingResult(
                success=len(all_extracted_data) > 0, extracted_data=all_extracted_data,
                metadata={'batch_size': len(urls), 'domains_processed': len(domain_groups)},
                quality_scores=quality_scores,
                performance_metrics=await self._get_performance_metrics(),
                errors=all_errors, warnings=all_warnings,
                processing_time_ms=(time.time() - batch_start_time) * 1000
            )
        except Exception as e:
            return ScrapingResult(
                success=False, extracted_data=[],
                metadata={'batch_size': len(urls), 'error': str(e)},
                quality_scores={}, performance_metrics={},
                errors=[str(e)], warnings=[],
                processing_time_ms=(time.time() - batch_start_time) * 1000
            )

    async def _process_single_domain(self, domain, domain_urls, request, semaphore):
        """Process all URLs for a single domain with parallel LLM extraction.

        Page fetches are staggered by the robots.txt crawl delay to be polite,
        but LLM extraction runs concurrently across URLs so we fully utilise
        the llama-server's parallel slots.
        """
        async with semaphore:
            domain_extracted_data = []
            domain_errors = []
            domain_warnings = []
            domain_quality_scores = {}

            site_analysis = await self.site_analyzer.analyze_site(domain_urls[0])
            # AntiBotFetcher owns session lifecycle — no per-domain session to acquire here.
            session = None

            try:
                domain_crawl_delay = await self.robots.get_crawl_delay(domain_urls[0])

                # Determine per-domain URL parallelism. The old scraper service
                # config had a MaxConcurrentRequests field that was a ghost
                # (never stored on the entity). Hardcoded to 4 here because
                # per-domain URL parallelism is not a user-tunable knob —
                # domain-level concurrency is governed by the anti-bot rate
                # limiter, not scraper service config.
                max_parallel = 4
                url_semaphore = asyncio.Semaphore(max_parallel)

                async def _process_single_url(url_index, url):
                    """Process one URL with staggered start for crawl delay."""
                    await self.session.check_cancellation()
                    if not await self.robots.is_url_allowed(url):
                        return None

                    # Check visited URL tracking
                    if self.visited_url_service:
                        should_scrape, _ = await self.visited_url_service.should_scrape_url(url)
                        if not should_scrape:
                            return None
                        await self.visited_url_service.mark_url_in_progress(url)

                    # Stagger page fetches to respect crawl delay
                    if domain_crawl_delay and url_index > 0:
                        await asyncio.sleep(domain_crawl_delay * url_index)

                    async with url_semaphore:
                        try:
                            page_data = await self.navigator.fetch_page_content(url, session, site_analysis, request)
                            extracted_items = await self.extractor.extract_and_classify_content(page_data, site_analysis)
                            if extracted_items:
                                validated_items = await self.processor.validate_and_enrich_content(extracted_items, request)
                                if self.visited_url_service:
                                    await self.visited_url_service.mark_url_success(url, 0.0, len(validated_items))
                                return {'items': validated_items, 'scores': self.processor.calculate_quality_scores(validated_items)}
                            elif self.visited_url_service:
                                await self.visited_url_service.mark_url_success(url, 0.0, 0)
                            return None
                        except ScrapingCancelledException:
                            raise
                        except Exception as e:
                            if self.visited_url_service:
                                try:
                                    await self.visited_url_service.mark_url_failed(url, str(e))
                                except Exception as mark_exc:
                                    logger.debug("mark_url_failed bookkeeping failed for %s: %s", url, mark_exc)
                            return {'error': f"Failed to scrape {url}: {str(e)}"}

                # Launch all URLs in parallel (staggered by crawl delay, capped by semaphore)
                url_tasks = [_process_single_url(i, url) for i, url in enumerate(domain_urls)]
                url_results = await asyncio.gather(*url_tasks, return_exceptions=True)

                for result in url_results:
                    if isinstance(result, ScrapingCancelledException):
                        raise result
                    if isinstance(result, Exception):
                        domain_errors.append(str(result))
                        continue
                    if result is None:
                        continue
                    if 'error' in result:
                        domain_errors.append(result['error'])
                    elif 'items' in result:
                        domain_extracted_data.extend(result['items'])
                        domain_quality_scores.update(result.get('scores', {}))

            finally:
                # AntiBotFetcher sessions are pool-managed — nothing to release per domain.
                pass

            return {'extracted_data': domain_extracted_data, 'errors': domain_errors, 'warnings': domain_warnings, 'quality_scores': domain_quality_scores}

    async def _scrape_adaptive_discovery(self, seed_url: str, request: "ScrapingRequest") -> "ScrapingResult":
        """Intelligent URL discovery and scraping via the best-first frontier.

        Phase 5 rewrite — the two-phase "BFS discover → post-hoc LLM rank → crawl
        top N" flow is replaced with a single best-first crawl driven by
        FrontierService. The frontier interleaves discovery, tier-1 scoring
        (pattern cache + keyword heuristic + exclusion), tier-2 LLM reranking,
        fetching, extraction, validation, and outcome recording in one pass.
        """
        from adaptive.frontier_service import ProcessOutcome

        start_time = time.time()
        all_extracted_data: list[dict] = []
        all_errors: list[str] = []
        all_warnings: list[str] = []

        try:
            site_analysis = await self.site_analyzer.analyze_site(seed_url)
            domain_context = (
                f"boat listings on {urlparse(seed_url).netloc}"
                if urlparse(seed_url).netloc else "boat listings"
            )

            # The frontier calls fetch_fn to get HTML it can extract links
            # from. The orchestrator uses the navigator to do the actual
            # fetch (which also runs LLM extraction inline via Crawl4AI).
            # We stash the page_data between fetch and process so
            # process_fn doesn't re-fetch.
            page_data_by_url: dict[str, Any] = {}

            async def fetch_fn(url: str) -> Optional[str]:
                await self.session.check_cancellation()
                try:
                    page_data = await self.navigator.fetch_page_content(
                        url, None, site_analysis, request,
                    )
                except Exception as exc:
                    all_errors.append(f"Fetch failed {url}: {exc}")
                    return None
                if page_data is None:
                    return None
                page_data_by_url[url] = page_data
                html = getattr(page_data, "html", None) or getattr(page_data, "cleaned_html", None) or ""
                return html if isinstance(html, str) else str(html)

            async def process_fn(url: str, html: str, entry) -> ProcessOutcome:
                page_data = page_data_by_url.pop(url, None)
                if page_data is None:
                    return ProcessOutcome(success=False, reason="page_data missing")

                # Thread frontier metadata into the pipeline capture so it
                # flows through to the ExtractionPipelineCapture row and
                # the fixture pipeline's metadata.json.
                try:
                    from extraction.debug_capture import get_pipeline_capture
                    from adaptive.url_template_normalizer import template_hash_for
                    cap = get_pipeline_capture()
                    cap.record_frontier_metadata(
                        score=entry.best_available_score(),
                        category=entry.category or "unknown",
                        score_tier="llm" if entry.llm_score is not None else ("pattern_cache" if entry.pattern_score is not None else "keyword"),
                        template_hash=template_hash_for(url),
                    )
                except Exception as exc:
                    logger.debug("pipeline-capture metadata record failed: %s", exc)  # Never block extraction on metadata recording

                try:
                    extracted_items = await self.extractor.extract_and_classify_content(
                        page_data, site_analysis,
                    )
                    if not extracted_items:
                        await self.session.pop_dom_capture(url)
                        return ProcessOutcome(success=False, category="navigation")

                    validated_items = await self.processor.validate_and_enrich_content(
                        extracted_items, request,
                    )
                    high_quality = [
                        i for i in validated_items
                        if i.get("_quality_score", 0) >= request.quality_threshold
                    ]
                    if not high_quality:
                        await self.session.pop_dom_capture(url)
                        return ProcessOutcome(success=False, category="navigation")

                    all_extracted_data.extend(high_quality)
                    if request.run_id and self.aspnet_client:
                        await self._send_listings_to_backend(high_quality, url, request)
                    if self.visited_url_service:
                        avg_q = sum(i.get("_quality_score", 0) for i in high_quality) / len(high_quality)
                        await self.visited_url_service.mark_url_success(url, avg_q, len(high_quality))

                    return ProcessOutcome(
                        success=True,
                        category="detail",
                        extracted_count=len(high_quality),
                    )
                except ScrapingCancelledException:
                    raise
                except Exception as exc:
                    all_errors.append(f"Process failed {url}: {exc}")
                    await self.session.pop_dom_capture(url)
                    if self.visited_url_service:
                        try:
                            await self.visited_url_service.mark_url_failed(url, str(exc))
                        except Exception as mark_exc:
                            logger.debug("mark_url_failed bookkeeping failed for %s: %s", url, mark_exc)
                    return ProcessOutcome(success=False, reason=str(exc))

            frontier_result = await self.frontier_service.run(
                seed_url=seed_url,
                max_urls=request.max_pages,
                max_depth=request.max_depth,
                fetch_fn=fetch_fn,
                process_fn=process_fn,
                domain_context=domain_context,
            )

            # Final cross-URL dedup in case process_fn emitted overlapping
            # items from multiple pages (e.g. paginated listings).
            if request.enable_deduplication and len(all_extracted_data) > 1:
                dedup_result = await self.duplicate_detector.detect_duplicates(all_extracted_data)
                all_extracted_data = self.processor.extract_unique_items(all_extracted_data, dedup_result)

            return ScrapingResult(
                success=len(all_extracted_data) > 0,
                extracted_data=all_extracted_data,
                metadata={
                    "seed_url": seed_url,
                    "pages_scraped": frontier_result.visited_count,
                    "frontier_metrics": self.frontier_service.get_metrics_snapshot(),
                    "frontier_result": {
                        "visited": frontier_result.visited_count,
                        "extracted": frontier_result.extracted_count,
                        "discovered": frontier_result.discovered_count,
                        "skipped_excluded": frontier_result.skipped_excluded,
                        "skipped_fetch_failed": frontier_result.skipped_fetch_failed,
                        "score_buckets": frontier_result.score_buckets,
                    },
                },
                quality_scores=self.processor.calculate_quality_scores(all_extracted_data),
                performance_metrics=await self._get_performance_metrics(),
                errors=all_errors,
                warnings=all_warnings,
                processing_time_ms=int((time.time() - start_time) * 1000),
            )
        except ScrapingCancelledException:
            raise
        except Exception as e:
            return ScrapingResult(
                success=False, extracted_data=[],
                metadata={"seed_url": seed_url, "error": str(e)},
                quality_scores={}, performance_metrics={},
                errors=[str(e)], warnings=[],
                processing_time_ms=int((time.time() - start_time) * 1000),
            )

    async def _scrape_sailboat_discovery(self, seed_url: str, request: "ScrapingRequest") -> "ScrapingResult":
        """ sailboat listing discovery via the best-first frontier.

        Phase 5 rewrite — mirrors ``_scrape_adaptive_discovery`` but plugs in
        the sailboat-specific extraction pipeline
        (``extract_sailboat_content`` + ``validate_and_enrich_sailboat_content``)
        via the ``process_fn`` closure. The legacy two-phase
        discover→categorize→prioritize loop is gone; the frontier orders
        URLs by LLM-driven priority and interleaves discovery with fetching.
        """
        from adaptive.frontier_service import ProcessOutcome

        start_time = time.time()
        all_extracted_data: list[dict] = []
        all_errors: list[str] = []
        all_warnings: list[str] = []
        discovery_stats: dict[str, Any] = {
            "total_urls_discovered": 0,
            "sailboat_urls_identified": 0,
            "listing_pages_found": 0,
            "detail_pages_found": 0,
            "duplicates_avoided": 0,
            "pages_scraped": 0,
        }

        progress_tracker = None
        if request.run_id and request.scraper_id:
            progress_tracker = self._create_progress_tracker(
                run_id=int(request.run_id) if isinstance(request.run_id, str) and request.run_id.isdigit() else request.run_id,
                scraper_id=request.scraper_id,
            )
            await progress_tracker.start_phase(
                ScraperPhase.INITIALIZATION.value,
                InitializationSubPhase.VALIDATING_TARGET.value,
                f"Validating target: {seed_url}",
            )

        try:
            if not self.site_analyzer:
                raise Exception("Site analyzer not available")

            if progress_tracker:
                await progress_tracker.start_phase(
                    ScraperPhase.DISCOVERY.value,
                    DiscoverySubPhase.ANALYZING_SITE_STRUCTURE.value,
                    f"Analyzing: {seed_url}",
                )

            site_analysis = await self.site_analyzer.analyze_site(seed_url)

            # Preload learned rules for the domain — these tune the
            # extraction prompt, not URL ranking. Separate feedback loop.
            domain = urlparse(seed_url).netloc
            learned_rules_context = []
            try:
                rules = await self.learned_rules_service.get_rules_for_domain(domain)
                if rules.rules_count > 0:
                    logger.info(f"Loaded {rules.rules_count} learned rules for {domain}")
                    if hasattr(rules, "to_prompt_context"):
                        learned_rules_context = rules.to_prompt_context()
            except Exception as exc:
                logger.warning("learned-rules fetch failed for %s: %s", domain, exc)
            if not hasattr(request, "custom_config") or request.custom_config is None:
                request.custom_config = {}
            request.custom_config["learned_rules"] = learned_rules_context

            domain_context = f"sailboat and yacht listings on {domain}" if domain else "sailboat listings"

            if progress_tracker:
                await progress_tracker.start_phase(
                    ScraperPhase.DISCOVERY.value,
                    DiscoverySubPhase.DISCOVERING_URLS.value,
                    f"Discovering URLs from {seed_url}",
                )

            domain_crawl_delay = await self.robots.get_crawl_delay(seed_url)
            page_data_by_url: dict[str, Any] = {}
            fetch_counter = {"count": 0}

            async def fetch_fn(url: str) -> Optional[str]:
                await self.session.check_cancellation()
                if not await self.robots.is_url_allowed(url):
                    return None
                # Apply per-domain crawl delay between successive fetches.
                if domain_crawl_delay and fetch_counter["count"] > 0:
                    await asyncio.sleep(domain_crawl_delay)
                fetch_counter["count"] += 1
                try:
                    sailboat_pattern = await self.extractor.get_sailboat_extraction_pattern(url, site_analysis)
                    page_data = await self.navigator.fetch_page_content(
                        url, None, site_analysis, request, sailboat_pattern,
                    )
                except Exception as exc:
                    all_errors.append(f"Fetch failed {url}: {exc}")
                    return None
                if page_data is None:
                    return None
                page_data_by_url[url] = (page_data, sailboat_pattern)
                if progress_tracker:
                    await progress_tracker.page_loaded(len(str(page_data)))
                html = getattr(page_data, "html", None) or getattr(page_data, "cleaned_html", None) or ""
                return html if isinstance(html, str) else str(html)

            async def process_fn(url: str, html: str, entry) -> ProcessOutcome:
                stash = page_data_by_url.pop(url, None)
                if stash is None:
                    return ProcessOutcome(success=False, reason="page_data missing")
                page_data, sailboat_pattern = stash

                # Thread frontier metadata into the pipeline capture.
                try:
                    from extraction.debug_capture import get_pipeline_capture
                    from adaptive.url_template_normalizer import template_hash_for
                    cap = get_pipeline_capture()
                    cap.record_frontier_metadata(
                        score=entry.best_available_score(),
                        category=entry.category or "unknown",
                        score_tier="llm" if entry.llm_score is not None else ("pattern_cache" if entry.pattern_score is not None else "keyword"),
                        template_hash=template_hash_for(url),
                    )
                except Exception as exc:
                    logger.debug("pipeline-capture metadata record failed: %s", exc)

                try:
                    url_info = {
                        "url": url,
                        "type": entry.category or "unknown",
                        "priority_score": entry.best_available_score(),
                    }
                    sailboat_items = await self.extractor.extract_sailboat_content(
                        page_data, site_analysis, sailboat_pattern, url_info,
                        listing_processor=self.processor,
                    )
                    if not sailboat_items:
                        await self.session.pop_dom_capture(url)
                        return ProcessOutcome(success=False, category="navigation")

                    validated_items = await self.processor.validate_and_enrich_sailboat_content(
                        sailboat_items, request, url_info,
                    )
                    high_quality = [
                        item for item in validated_items
                        if item.get("_quality_score", 0) >= request.quality_threshold
                    ]
                    if not high_quality:
                        await self.session.pop_dom_capture(url)
                        return ProcessOutcome(success=False, category="navigation")

                    all_extracted_data.extend(high_quality)
                    discovery_stats["pages_scraped"] += 1
                    if entry.category == "detail":
                        discovery_stats["detail_pages_found"] += 1
                    elif entry.category == "listing":
                        discovery_stats["listing_pages_found"] += 1

                    if request.run_id and self.aspnet_client:
                        await self._send_listings_to_backend(high_quality, url, request)
                    if self.visited_url_service:
                        avg_q = sum(item.get("_quality_score", 0) for item in high_quality) / len(high_quality)
                        await self.visited_url_service.mark_url_success(url, avg_q, len(high_quality))

                    return ProcessOutcome(
                        success=True,
                        category=entry.category or "detail",
                        extracted_count=len(high_quality),
                    )
                except ScrapingCancelledException:
                    raise
                except Exception as exc:
                    all_errors.append(f"Process failed {url}: {exc}")
                    await self.session.pop_dom_capture(url)
                    if self.visited_url_service:
                        try:
                            await self.visited_url_service.mark_url_failed(url, str(exc))
                        except Exception as mark_exc:
                            logger.debug("mark_url_failed bookkeeping failed for %s: %s", url, mark_exc)
                    return ProcessOutcome(success=False, reason=str(exc))

            async def progress_fn(metrics: dict[str, Any]) -> None:
                if progress_tracker is None:
                    return
                try:
                    discovery_stats["total_urls_discovered"] = metrics.get("discovered", 0)
                    ds = DiscoveryStats(
                        total_urls_discovered=metrics.get("discovered", 0),
                        urls_in_queue=metrics.get("heap_size", 0),
                        urls_processed=metrics.get("visited", 0),
                    )
                    progress_tracker.update_discovery_stats(ds)
                    visited = metrics.get("visited", 0)
                    max_target = max(request.max_pages, 1)
                    pct = min(95, int((visited / max_target) * 100))
                    await progress_tracker.update_progress(
                        phase_progress=pct,
                        action=f"Crawling ({visited}/{max_target})",
                    )
                except Exception as exc:
                    logger.debug("frontier progress_tracker update failed: %s", exc)

            if progress_tracker:
                await progress_tracker.start_phase(
                    ScraperPhase.NAVIGATION.value,
                    NavigationSubPhase.LOADING_PAGE.value,
                    f"Frontier-driven crawl from {seed_url}",
                )

            frontier_result = await self.frontier_service.run(
                seed_url=seed_url,
                max_urls=request.max_pages,
                max_depth=max(request.max_depth, 4),
                fetch_fn=fetch_fn,
                process_fn=process_fn,
                progress_fn=progress_fn,
                domain_context=domain_context,
            )

            discovery_stats["total_urls_discovered"] = frontier_result.discovered_count
            discovery_stats["sailboat_urls_identified"] = frontier_result.visited_count

            # Final dedup across pages.
            if request.enable_deduplication and len(all_extracted_data) > 1:
                dedup_result = await self.processor.deduplicate_sailboat_listings(all_extracted_data)
                all_extracted_data = self.processor.extract_unique_items(all_extracted_data, dedup_result)
                discovery_stats["duplicates_avoided"] += dedup_result.duplicates_found

            quality_scores = self.processor.calculate_sailboat_quality_scores(all_extracted_data)

            if progress_tracker:
                await progress_tracker.complete(success=len(all_extracted_data) > 0)

            return ScrapingResult(
                success=len(all_extracted_data) > 0,
                extracted_data=all_extracted_data,
                metadata={
                    "seed_url": seed_url,
                    "discovery_type": "comprehensive_sailboat_discovery",
                    "discovery_stats": discovery_stats,
                    "frontier_metrics": self.frontier_service.get_metrics_snapshot(),
                },
                quality_scores=quality_scores,
                performance_metrics=await self._get_performance_metrics(),
                errors=all_errors,
                warnings=all_warnings,
                processing_time_ms=int((time.time() - start_time) * 1000),
            )
        except ScrapingCancelledException:
            raise
        except Exception as e:
            return ScrapingResult(
                success=False,
                extracted_data=[],
                metadata={
                    "seed_url": seed_url,
                    "error": str(e),
                    "discovery_stats": discovery_stats,
                    "phase": "discovery" if not discovery_stats.get("total_urls_discovered", 0) else "scraping",
                },
                quality_scores={},
                performance_metrics={},
                errors=[str(e)],
                warnings=[],
                processing_time_ms=int((time.time() - start_time) * 1000),
            )

    async def _scrape_deep_crawl(self, seed_url: str, request: "ScrapingRequest") -> "ScrapingResult":
        """Deep crawl delegates to adaptive discovery with higher limits."""
        try:
            modified_request = ScrapingRequest(
                urls=seed_url, mode=ScrapingMode.ADAPTIVE_DISCOVERY, strategy=request.strategy,
                max_pages=request.max_pages * 2, max_depth=request.max_depth + 1,
                quality_threshold=request.quality_threshold * 0.8,
                enable_deduplication=True, enable_enrichment=request.enable_enrichment,
                enable_semantic_analysis=request.enable_semantic_analysis,
                run_id=request.run_id,
                scraper_id=request.scraper_id
            )
            result = await self._scrape_adaptive_discovery(seed_url, modified_request)
            result.metadata['crawl_type'] = 'deep_crawl'
            return result
        except ScrapingCancelledException:
            raise
        except Exception as e:
            return ScrapingResult(
                success=False, extracted_data=[], metadata={'seed_url': seed_url, 'error': str(e)},
                quality_scores={}, performance_metrics={}, errors=[str(e)], warnings=[], processing_time_ms=0
            )
