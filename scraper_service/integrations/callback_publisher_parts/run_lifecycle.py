"""Run lifecycle callbacks: started / completed / failed / stopped."""
from __future__ import annotations

from datetime import datetime, timezone
from typing import Any, Dict, Optional, Union

from streams.schemas import CrawlResultSummary, StatusPayload

from ._helpers import PUBLISH_ERRORS, _coerce_run_id, logger


class RunLifecycleMixin:
    """Status transitions for a scraper run."""

    # ── run lifecycle ─────────────────────────────────────────────

    async def report_scraping_started(
        self,
        run_id: Union[int, str],
        scraper_id: int,
        details: Dict[str, Any],
    ) -> Optional[str]:
        try:
            payload = StatusPayload(
                status="running",
                scraper_configuration_id=int(scraper_id),
                session_id=f"{run_id}_{scraper_id}",
                details=details or {},
            )
            return await self._publisher.publish_status(
                run_id=_coerce_run_id(run_id),
                payload=payload,
                scraper_id=int(scraper_id),
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_scraping_started failed: %s", e)
            return None

    async def report_scraping_completed(
        self,
        run_id: Union[int, str],
        scraper_id: int,
        results: Dict[str, Any],
    ) -> Optional[str]:
        try:
            summary: Optional[CrawlResultSummary] = None
            if isinstance(results, dict):
                try:
                    summary = CrawlResultSummary(**{
                        k: v for k, v in results.items()
                        if k in (
                            "url", "success", "status_code",
                            "extracted_content", "media_count",
                            "link_count", "duration_seconds",
                        )
                    })
                except PUBLISH_ERRORS:
                    summary = None
            items_scraped = 0
            if isinstance(results, dict):
                items_scraped = int(
                    results.get("items_scraped")
                    or results.get("item_count")
                    or results.get("count")
                    or 0
                )
            payload = StatusPayload(
                status="completed",
                scraper_configuration_id=int(scraper_id),
                session_id=f"{run_id}_{scraper_id}",
                items_scraped=items_scraped,
                details=results if isinstance(results, dict) else {},
                results=summary,
            )
            return await self._publisher.publish_status(
                run_id=_coerce_run_id(run_id),
                payload=payload,
                scraper_id=int(scraper_id),
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_scraping_completed failed: %s", e)
            return None

    async def report_scraping_failed(
        self,
        run_id: Union[int, str],
        scraper_id: int,
        error: str,
        stack_trace: Optional[str] = None,
    ) -> Optional[str]:
        try:
            safe_error = (str(error) if error else "Unknown error")[:1000]
            safe_stack = (str(stack_trace) if stack_trace else None)
            if safe_stack:
                safe_stack = safe_stack[:2000]
            payload = StatusPayload(
                status="failed",
                scraper_configuration_id=int(scraper_id),
                session_id=f"{run_id}_{scraper_id}",
                error_message=safe_error,
                stack_trace=safe_stack,
            )
            return await self._publisher.publish_status(
                run_id=_coerce_run_id(run_id),
                payload=payload,
                scraper_id=int(scraper_id),
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_scraping_failed failed: %s", e)
            return None

    async def report_scraper_stopped(
        self,
        scraper_id: int,
        run_id: int,
        sessions_stopped: int,
        reason: str = "Admin request",
    ) -> Optional[str]:
        try:
            payload = StatusPayload(
                status="stopped",
                scraper_configuration_id=int(scraper_id),
                details={
                    "sessions_stopped": int(sessions_stopped),
                    "reason": reason,
                    "timestamp": datetime.now(timezone.utc).isoformat(),
                },
            )
            return await self._publisher.publish_status(
                run_id=_coerce_run_id(run_id),
                payload=payload,
                scraper_id=int(scraper_id),
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_scraper_stopped failed: %s", e)
            return None
