"""Pipeline-capture reporting mixin (synchronous-retry + drop counter)."""

from typing import Optional

from ._shared import logger


class PipelineCaptureMixin:
    """Mixin: ``_report_pipeline_capture`` + drop counter accessors."""

    async def _report_pipeline_capture(self, capture, dom_capture=None) -> Optional[int]:
        """Send pipeline capture to ASP.NET backend, returning the capture ID or None.

        Retries synchronously up to 3 times with exponential backoff (0.5s, 1.5s, 3s)
        because the caller needs the ID *immediately* to link the DOM capture. The
        async capture retry queue still catches genuine long-term outages, but for
        transient latency/timeouts we'd rather wait a few seconds than silently
        drop the DOM capture link — dropped links make the scrape un-promotable
        to the fixture library.

        On total failure, logs at ERROR level with enough context for manual
        recovery and bumps ``self._dropped_pipeline_capture_count`` so the
        orchestrator can surface it as a metric.
        """
        import asyncio as _asyncio

        try:
            from integrations.callback_publisher import get_callback_publisher
            client = get_callback_publisher()
            if not client:
                logger.error(
                    "No ASP.NET client available to send pipeline capture (dropped) url=%s run_id=%s",
                    getattr(capture, "source_url", "?"),
                    getattr(capture, "scraper_run_id", "?"),
                )
                self._bump_drop_counter()
                return None

            payload = capture.to_api_payload()
            source_url = payload.get("source_url", "unknown")

            # Synchronous retry. Delays chosen to cover the common transient
            # cases (brief DB contention, GC pause, network blip) without
            # stalling the scrape for too long on persistent outages.
            backoff_seconds = (0.5, 1.5, 3.0)
            last_err: Optional[str] = None
            for attempt, delay in enumerate(backoff_seconds, start=1):
                try:
                    # queue_on_failure=False for the first attempts — we don't
                    # want the background queue racing us for the same payload.
                    # On the final attempt, queue_on_failure=True so the async
                    # retry service still catches it if the backend is down.
                    is_last = attempt == len(backoff_seconds)
                    pipeline_capture_id = await client.report_pipeline_capture(
                        payload, queue_on_failure=is_last,
                    )
                    if pipeline_capture_id:
                        if attempt > 1:
                            logger.info(
                                "Pipeline capture sent on attempt %d: ID=%s url=%s",
                                attempt, pipeline_capture_id, source_url[:80],
                            )
                        else:
                            logger.info(f"Pipeline capture sent: ID={pipeline_capture_id}")
                        if dom_capture:
                            dom_capture.extraction_capture_id = pipeline_capture_id
                        return pipeline_capture_id
                    last_err = "backend returned no id"
                except Exception as inner:
                    last_err = f"{type(inner).__name__}: {inner}"
                    logger.warning(
                        "Pipeline capture attempt %d/%d failed (%s), retrying in %.1fs",
                        attempt, len(backoff_seconds), last_err, delay,
                    )

                if attempt < len(backoff_seconds):
                    await _asyncio.sleep(delay)

            # All synchronous attempts exhausted. The async retry queue may
            # still succeed later, but the dom_capture link is lost for this
            # request — surface at ERROR so operators see it.
            has_dom = dom_capture is not None and bool(getattr(dom_capture, "full_html", ""))
            logger.error(
                "Pipeline capture DROPPED after %d attempts (last_err=%s) "
                "url=%s run_id=%s has_dom_capture=%s html_size=%d — "
                "fixture promotion will be unavailable for this scrape",
                len(backoff_seconds), last_err,
                source_url[:80],
                payload.get("scraper_run_id", "?"),
                has_dom,
                getattr(dom_capture, "original_size", 0) if dom_capture else 0,
            )
            self._bump_drop_counter()
            return None
        except Exception as err:
            logger.error(f"Failed to send pipeline capture: {err}", exc_info=True)
            self._bump_drop_counter()
            return None

    def _bump_drop_counter(self) -> None:
        """Increment the dropped-pipeline-capture counter.

        The counter lives on the navigator instance so callers (orchestrator
        / metrics endpoint) can read it via ``dom_capture_drops``.
        """
        self._dropped_pipeline_capture_count = (
            getattr(self, "_dropped_pipeline_capture_count", 0) + 1
        )

    @property
    def dom_capture_drops(self) -> int:
        """Total count of pipeline captures that were dropped after retries,
        losing their associated DOM capture link. Surfaced as a metric so
        operators can monitor fixture-promotion eligibility health."""
        return getattr(self, "_dropped_pipeline_capture_count", 0)
