"""Heartbeat, worker-failed, and listings-error callbacks."""
from __future__ import annotations

import traceback
from typing import Any, Dict, Optional, Union

from streams.schemas import (
    ErrorPayload,
    HeartbeatPayload,
    ScraperErrorType,
    WorkerFailedPayload,
)
from streams.stream_constants import ScraperErrorCode

from ._helpers import PUBLISH_ERRORS, _coerce_run_id, logger


class WorkerErrorsMixin:
    """Heartbeat / worker-failed / listings-error publishers."""

    # ── heartbeat / worker ────────────────────────────────────────

    async def report_heartbeat(
        self,
        scraper_id: int,
        run_id: Union[int, str, None] = None,
        details: Optional[Dict[str, Any]] = None,
    ) -> Optional[str]:
        try:
            payload = HeartbeatPayload(
                scraper_id=int(scraper_id),
                status=(details or {}).get("status"),
                item_count=int((details or {}).get("item_count", 0) or 0),
            )
            return await self._publisher.publish_heartbeat(
                run_id=_coerce_run_id(run_id or 0),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_heartbeat failed: %s", e)
            return None

    async def report_worker_failed(
        self, worker_id: int, error_message: str
    ) -> Optional[str]:
        try:
            payload = WorkerFailedPayload(
                worker_id=str(worker_id),
                error_message=str(error_message)[:2000],
            )
            return await self._publisher.publish_worker_failed(
                run_id=0,
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_worker_failed failed: %s", e)
            return None

    async def report_listings_error(
        self,
        run_id: Union[int, str],
        message: str,
        error_code: ScraperErrorCode = ScraperErrorCode.Unknown,
        scraper_id: Optional[int] = None,
        *,
        error_type: Optional[ScraperErrorType] = None,
        url: Optional[str] = None,
        worker_id: Optional[str] = None,
        retry_after: Optional[int] = None,
    ) -> Optional[str]:
        try:
            coerced_run_id = _coerce_run_id(run_id)
            payload = ErrorPayload.build(
                message=message,
                error_code=error_code,
                error_type=error_type,
                url=url,
                run_id=str(coerced_run_id) if coerced_run_id else None,
                scraper_id=scraper_id,
                worker_id=worker_id,
                stack=traceback.format_exc(),
                retry_after=retry_after,
            )
            return await self._publisher.publish_error(
                run_id=coerced_run_id,
                payload=payload,
                scraper_id=scraper_id,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_listings_error failed: %s", e)
            return None
