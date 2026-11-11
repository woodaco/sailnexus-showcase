"""Main page-fetch pipeline mixin: HTML fetch → expansion → markdown → LLM extract."""

import json
from types import SimpleNamespace
from typing import Any, Dict, Optional

from ._shared import html_to_markdown, logger


class FetchMixin:
    """Mixin: ``fetch_page_content`` — the master fetch+extract pipeline."""

    async def fetch_page_content(
        self,
        url: str,
        session,
        site_analysis: Dict[str, Any],
        request,
        cached_pattern: Optional[Dict[str, Any]] = None
    ) -> Any:
        """
        Fetch page content using Crawl4AI with intelligent configuration.

        This is the main page loading method. It:
        1. Determines if FlareSolverr is needed
        2. Fetches HTML via Crawl4AI or FlareSolverr
        3. Applies content expansion (JS + static)
        4. Converts to markdown
        5. Applies template preprocessing and boilerplate detection
        6. Extracts images from raw HTML
        7. Sends content to LLM for extraction
        8. Merges images into extraction results
        9. Initializes DOM capture

        Returns the CrawlResult-like object with extracted_content.
        """
        from cancellation.poller import raise_if_cancelled, watchdog
        from extraction.dom_capture import capture_html_state
        from extraction.image_extractor import extract_listing_images

        # Reset task-local state to prevent bleed from previous URLs in batch/discovery mode
        from extraction.debug_capture import _capture_var
        from extraction.dom_capture import reset_dom_capture
        from extraction.element_tracker import reset_element_tracker

        _capture_var.set(None)  # Forces fresh PipelineCapture on next get_pipeline_capture()
        reset_dom_capture()
        reset_element_tracker()

        from extraction.debug_capture import get_pipeline_capture

        capture = get_pipeline_capture()
        capture.start_capture(
            scraper_run_id=getattr(request, 'run_id', 0),
            scraper_config_id=getattr(request, 'scraper_id', 0),
            url=url
        )

        capture.record_stage(
            "url_input",
            input_data={"url": url},
            output_data={
                "domain": url.split('/')[2] if '/' in url else url,
                "run_id": getattr(request, 'run_id', 0),
                "scraper_id": getattr(request, 'scraper_id', 0)
            },
            success=True
        )

        capture.start_stage("content_analysis")
        capture.record_stage(
            "content_analysis",
            input_data={"url": url},
            output_data={
                "site_type": site_analysis.get("site_type", "unknown"),
                "page_type": site_analysis.get("page_type", "unknown"),
                "extraction_strategy": site_analysis.get("extraction_strategy", {}),
                "has_pagination": site_analysis.get("has_pagination", False),
                "has_filters": site_analysis.get("has_filters", False)
            } if site_analysis else {"analyzed": False},
            metadata={
                "analyzer": "site_analyzer",
                "analysis_keys": list(site_analysis.keys()) if site_analysis else []
            },
            success=bool(site_analysis)
        )

        capture.start_stage("pattern_cache")
        if cached_pattern:
            capture.record_stage(
                "pattern_cache",
                input_data={"url": url},
                output_data={
                    "cache_hit": True,
                    "pattern_name": cached_pattern.get("name", "unknown"),
                    "pattern_type": cached_pattern.get("type", "unknown"),
                    "fields_count": len(cached_pattern.get("fields", []))
                },
                metadata={"pattern_keys": list(cached_pattern.keys())},
                success=True,
                decision="cache_hit"
            )
        else:
            capture.record_stage(
                "pattern_cache",
                input_data={"url": url},
                output_data={"cache_hit": False},
                metadata={},
                success=True,
                decision="cache_miss"
            )

        try:
            if self._session_manager:
                await self._session_manager.check_cancellation()

            try:
                from utils.html_expander import expand_all_content

                logger.info(
                    "Using HYBRID approach: AntiBotFetcher → HTML, "
                    "ExtractionPipeline for extraction"
                )
                logger.info(f"Target URL: {url}")

                if self._anti_bot_fetcher is None:
                    raise RuntimeError(
                        "PageNavigator requires an AntiBotFetcher. "
                        "Ensure the orchestrator wires one during startup."
                    )

                # Schema + instruction text used to be resolved here and
                # fed into ``LLMProcessor.comprehensive_analysis``. The
                # DB-driven ``ExtractionPipeline`` loads the schema, the
                # prompt template, and the truncation policy directly from
                # the seed data via ``TemplateLoader``, so PageNavigator
                # no longer needs to assemble an extraction_strategy_obj
                # here. The schema lookup is kept as a validation step so
                # we still fail fast on misconfigured scrapers.
                self._get_schema(request)

                capture.start_stage("html_fetch")

                # --- STEP 1: Fetch via anti-bot pipeline ---
                # The fetcher handles direct-vs-FlareSolverr routing, proxy
                # selection, rate limiting, per-domain circuit breakers, and
                # response classification. The returned FetchResult has the
                # final HTML, cookies, UA, and the exact proxy used — which
                # we pass to Phase 2 expansion so Cloudflare sees IP + UA
                # continuity.
                strategy = self._resolve_strategy(request)
                # Thread the run id through so the fetcher can race the
                # FlareSolverr request_get against the cancellation signal —
                # otherwise a 60-120s challenge solve ignores .NET cancels.
                run_id_for_fetch = getattr(request, "run_id", None)
                fetch_result = await self._anti_bot_fetcher.fetch(
                    url, strategy=strategy, run_id=run_id_for_fetch,
                )

                if not fetch_result.success:
                    logger.error(
                        f"[FAIL] AntiBotFetcher failed for {url}: "
                        f"classification={fetch_result.classification.value} "
                        f"strategy={fetch_result.strategy_used} "
                        f"error={fetch_result.error}"
                    )
                    capture.record_stage(
                        "html_fetch",
                        input_data={"url": url, "strategy": strategy},
                        output_data={
                            "classification": fetch_result.classification.value,
                            "strategy_used": fetch_result.strategy_used,
                        },
                        success=False,
                        error=fetch_result.error,
                    )
                    return {
                        "success": False,
                        "error": fetch_result.error or fetch_result.classification.value,
                        "error_type": fetch_result.classification.value,
                        "url": url,
                        "listings": [],
                    }

                raw_html = fetch_result.html

                # Phase 2: Browser JS interaction for content expansion.
                # Only runs when FlareSolverr was used — those are the JS-heavy
                # protected sites that benefit from clicking Show More buttons,
                # scrolling for lazy loading, and expanding accordions.
                # Reuses FlareSolverr cookies/UA for Cloudflare continuity.
                if raw_html and fetch_result.strategy_used in ("flaresolverr", "flaresolverr_with_proxy"):
                    # Phase 2 drives a full Playwright/Crawl4AI session
                    # (page.goto, wait_for_load_state, click "show more",
                    # scroll for lazy load) and can run 30-90s. Race it
                    # against the cancel poll so an operator cancel between
                    # FlareSolverr return and Phase 2 completion is honoured.
                    await raise_if_cancelled(run_id_for_fetch)
                    try:
                        from utils.browser_interaction import expand_page_with_browser
                        phase2_html, phase2_ok = await watchdog(
                            run_id_for_fetch,
                            lambda: expand_page_with_browser(
                                url=url, fetch_result=fetch_result,
                            ),
                            label="phase2_browser_expand",
                        )
                        if phase2_ok:
                            raw_html = phase2_html
                    except Exception as e:
                        # RunCancelledError is a subclass of Exception; re-raise
                        # so the orchestrator's ScrapingCancelledException
                        # handler unwinds cleanly.
                        from cancellation.poller import RunCancelledError
                        if isinstance(e, RunCancelledError):
                            raise
                        logger.warning(f"Phase 2 JS interaction failed (using FlareSolverr HTML): {e}")

                # Static HTML expansion — safety net for anything Phase 2 missed
                if raw_html:
                    await raise_if_cancelled(run_id_for_fetch)
                    expanded_html, expansion_count = expand_all_content(raw_html)
                    if expansion_count > 0:
                        logger.info(f"Expanded {expansion_count} collapsed sections in HTML")
                        raw_html = expanded_html
                    self._check_remaining_truncation(raw_html, url)

                markdown_content = html_to_markdown(raw_html) if raw_html else ""
                if markdown_content:
                    markdown_content = self.clean_markdown_for_extraction(markdown_content, url)

                if not markdown_content:
                    logger.error("[FAIL] No markdown content from page fetch")
                    capture.record_stage(
                        "html_fetch",
                        input_data={"url": url},
                        output_data=None,
                        success=False,
                        error="No markdown content",
                    )
                    raise Exception("Failed to get markdown content from page")

                # Build a result stand-in so downstream extraction code keeps
                # the SimpleNamespace contract it expects (url, html, markdown,
                # extracted_content, success, error_message).
                result = SimpleNamespace(
                    success=True,
                    url=fetch_result.final_url or url,
                    html=raw_html,
                    markdown=markdown_content,
                    fit_markdown=markdown_content,
                    extracted_content=None,
                    status_code=fetch_result.status_code,
                    error_message=None,
                )

                logger.info(
                    f"[OK] Page fetched via {fetch_result.strategy_used}: "
                    f"html={len(raw_html)}B, markdown={len(markdown_content)} chars"
                )

                if self._session_manager:
                    await self._session_manager.check_cancellation()

                # DOM capture — uses the fetch result's cookies + UA for replay
                flare_cookies_for_capture = [c.to_flaresolverr() for c in fetch_result.cookies] if fetch_result.cookies else None
                dom_capture = None
                try:
                    if raw_html:
                        # capture_html_state spins up Playwright to render
                        # the captured HTML for visual replay — non-trivial
                        # latency, worth a cancel check first.
                        await raise_if_cancelled(run_id_for_fetch)
                        dom_capture = await capture_html_state(
                            html=raw_html,
                            extraction_capture_id=0,  # Placeholder; real ID set after report_pipeline_capture returns
                            page_title=None,
                            source_url=url,
                            cookies=flare_cookies_for_capture,
                            user_agent=fetch_result.user_agent,
                        )
                        logger.info(f"DOM capture initialized: {dom_capture.original_size} bytes")
                except Exception as dom_err:
                    logger.warning(f"Failed to initialize DOM capture: {dom_err}")

                # STEP 1.1: Extract images from raw HTML
                extracted_images_data = None
                if raw_html:
                    try:
                        extracted_images_data = extract_listing_images(raw_html, url)
                        if extracted_images_data.get('images'):
                            logger.info(f"Extracted {len(extracted_images_data['images'])} listing images")
                    except Exception as img_err:
                        logger.warning(f"Image extraction failed: {img_err}")

                # Record HTML fetch stage
                capture.record_stage(
                    "html_fetch",
                    input_data={"url": url, "strategy": strategy},
                    output_data={
                        "html_length": len(raw_html) if raw_html else 0,
                        "markdown_length": len(markdown_content),
                        "fetch_method": fetch_result.strategy_used,
                        "classification": fetch_result.classification.value,
                        "status_code": fetch_result.status_code,
                        "response_time_ms": fetch_result.response_time_ms,
                    },
                    metadata={
                        "attempts": fetch_result.attempts,
                        "proxy_used": fetch_result.proxy_url is not None,
                    },
                    success=True,
                )

                # STEP 1.2: Template preprocessing
                markdown_content, extracted_images_data = self._apply_template_preprocessing(
                    url, raw_html, markdown_content, extracted_images_data, capture
                )

                # STEP 1.5: Boilerplate detection
                markdown_content = await self._apply_boilerplate_detection(url, markdown_content, capture)

                logger.info(f"Cleaned markdown preview (first 500 chars):\n{markdown_content[:500]}...")

                if self._session_manager:
                    await self._session_manager.check_cancellation()

                # Error page check
                if self.is_error_page_content(markdown_content):
                    logger.warning(f"[FAIL] ERROR PAGE DETECTED - skipping LLM extraction for {url}")
                    return {
                        'success': False,
                        'error': 'Error page detected - site may be blocking access',
                        'error_type': 'blocked_content',
                        'url': url,
                        'listings': []
                    }

                # Record semantic classification
                capture.start_stage("semantic_classification")
                capture.record_stage(
                    "semantic_classification",
                    input_data={"content_length": len(markdown_content)},
                    output_data={
                        "content_type": "boat_listing",
                        "confidence": 1.0,
                    },
                    metadata={"classification_method": "scraper_config_default"},
                    success=True,
                    decision="boat_listing"
                )

                # STEP 2: LLM extraction via the DB-driven ExtractionPipeline.
                logger.info("===== STEP 2: EXTRACTION PIPELINE =====")

                if self._llm_processor is None:
                    raise RuntimeError(
                        "PageNavigator requires an ExtractionPipeline (legacy "
                        "`llm_processor` slot). The orchestrator must wire "
                        "`dependency_injection.get_extraction_pipeline()` "
                        "before the first fetch."
                    )

                extraction_result = await self._llm_processor.extract(
                    content=markdown_content,
                    url=url,
                    template_key="boat_listing",
                    scraper_id=getattr(request, "scraper_id", 0) or 0,
                    run_id=getattr(request, "run_id", 0) or 0,
                )

                extracted_data = (
                    extraction_result.extracted_data if extraction_result else None
                )
                # ``ExtractionPipeline`` returns the quality score on the
                # top-level result. PageNavigator's old code path read
                # ``extraction_result.metrics`` (a dataclass with per-axis
                # sub-scores); translate to a SimpleNamespace so the
                # downstream capture code works unchanged.
                extraction_metrics = None
                if extraction_result and extraction_result.success:
                    quality_score = float(extraction_result.quality_score or 0.0)
                    if quality_score >= 0.85:
                        quality_level = "EXCELLENT"
                    elif quality_score >= 0.7:
                        quality_level = "GOOD"
                    elif quality_score >= 0.5:
                        quality_level = "FAIR"
                    elif quality_score > 0:
                        quality_level = "POOR"
                    else:
                        quality_level = "FAILED"
                    extraction_metrics = SimpleNamespace(
                        quality_score=quality_score,
                        quality_level=SimpleNamespace(value=quality_level),
                        completeness_score=quality_score,
                        semantic_relevance=0.0,
                        schema_compliance=0.0,
                        accuracy_score=quality_score,
                        confidence_score=quality_score,
                        field_confidence={},
                        total_tokens=extraction_result.tokens_used,
                    )

                if result is None:
                    result = SimpleNamespace(
                        success=False, url=url, html="",
                        markdown=markdown_content, fit_markdown=markdown_content,
                        extracted_content=None, status_code=0, error_message=None
                    )

                if extraction_result and extraction_result.success and extracted_data:
                    logger.info(f"[OK] ExtractionPipeline returned data for {url}")
                    if isinstance(extracted_data, (dict, list)):
                        result.extracted_content = json.dumps(extracted_data)
                        result.success = True
                    else:
                        result.extracted_content = None
                        result.success = False
                else:
                    error_detail = (
                        extraction_result.error
                        if extraction_result and extraction_result.error
                        else "LLM extraction returned no data"
                    )
                    logger.error(
                        f"[FAIL] ExtractionPipeline returned no data for {url}: "
                        f"{error_detail}"
                    )
                    result.extracted_content = None
                    result.success = False
                    result.error_message = error_detail

                # Check for URL redirects
                if result and hasattr(result, 'url') and result.url != url:
                    logger.warning(f"URL changed during crawl: {url} -> {result.url}")

                if result.success and result.extracted_content:
                    try:
                        parsed_data = json.loads(result.extracted_content)

                        # STEP 2.5: Merge images
                        if extracted_images_data and extracted_images_data.get('images'):
                            parsed_data = self._merge_images_into_listings(
                                parsed_data, extracted_images_data
                            )
                            result.extracted_content = json.dumps(parsed_data)

                        # Track DOM elements for visual replay highlighting
                        if dom_capture and parsed_data:
                            try:
                                data_to_track = parsed_data if isinstance(parsed_data, dict) else (parsed_data[0] if parsed_data else {})
                                confidence_map = None
                                if extraction_metrics and hasattr(extraction_metrics, 'field_confidence') and extraction_metrics.field_confidence:
                                    confidence_map = extraction_metrics.field_confidence
                                tracked_elements = dom_capture.track_extraction(
                                    extracted_data=data_to_track,
                                    stage="llm_extraction",
                                    step_number=len(capture.stages),
                                    confidence_map=confidence_map
                                )
                                logger.info(f"DOM element tracking: {len(tracked_elements)} elements tracked, "
                                           f"{len(dom_capture.get_flagged_elements())} flagged")
                            except Exception as track_err:
                                logger.error(f"DOM element tracking failed: {track_err}", exc_info=True)

                    except json.JSONDecodeError as e:
                        logger.error(f"[FAIL] JSON parsing error: {e}")
                        result.success = False
                        result.extracted_content = None

                    # Record quality and final output
                    capture.start_stage("quality_assessment")
                    try:
                        if extraction_metrics:
                            capture.record_quality_stage(
                                quality_score=extraction_metrics.quality_score,
                                quality_level=extraction_metrics.quality_level.value,
                                completeness=extraction_metrics.completeness_score,
                                semantic_relevance=extraction_metrics.semantic_relevance,
                                schema_compliance=extraction_metrics.schema_compliance,
                                content_accuracy=extraction_metrics.accuracy_score,
                                extraction_confidence=extraction_metrics.confidence_score
                            )
                        else:
                            capture.record_quality_stage(
                                quality_score=0.0,
                                quality_level="FAILED",
                                completeness=0.0,
                                semantic_relevance=0.0,
                                schema_compliance=0.0
                            )
                    except Exception as q_exc:
                        logger.debug("pipeline-capture quality_stage record failed: %s", q_exc)

                    capture.record_final_output(
                        success=result.success,
                        extracted_data=parsed_data if 'parsed_data' in locals() else None
                    )

                    if self._session_manager:
                        await self._session_manager.check_cancellation()

                    # Send pipeline capture to backend on success (not just failures)
                    pipeline_capture_id = await self._report_pipeline_capture(capture, dom_capture)

                    # Only store DOM capture if we got a real pipeline capture ID
                    # (otherwise the orchestrator would send it with the wrong extraction_capture_id)
                    if dom_capture and pipeline_capture_id:
                        if self._session_manager:
                            try:
                                await self._session_manager.store_dom_capture(url, dom_capture)
                                logger.info(f"DOM capture stored for URL: {url[:80]}...")
                            except Exception as store_err:
                                logger.warning(f"Failed to store DOM capture: {store_err}")

                    return result
                else:
                    error_msg = getattr(result, 'error_message', 'No extraction data')
                    capture.record_final_output(success=False, extracted_data=None, error=f"Extraction failed: {error_msg}")
                    await self._report_pipeline_capture(capture, dom_capture)
                    raise Exception(f"Hybrid extraction failed: {error_msg}")

            except ImportError as e:
                error_msg = "Crawl4AI is required but not installed"
                logger.error(f"[FAIL] {error_msg}")
                capture.record_final_output(success=False, extracted_data=None, error=error_msg)
                await self._report_pipeline_capture(capture, dom_capture)
                raise RuntimeError(error_msg) from e

        except Exception as e:
            error_msg = f"Extraction failed: {str(e)}"
            logger.error(f"[FAIL] Intelligent page scraping failed for {url}: {e}")
            if 'capture' in locals():
                capture.record_final_output(success=False, extracted_data=None, error=error_msg)
                dom_cap = dom_capture if 'dom_capture' in locals() else None
                await self._report_pipeline_capture(capture, dom_cap)
            raise
