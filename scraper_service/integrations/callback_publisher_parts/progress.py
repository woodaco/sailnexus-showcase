"""Progress publishers (legacy dict + typed event variants)."""
from __future__ import annotations

from typing import Any, Dict, Optional, Union

from streams.schemas import ProgressPayload

from ._helpers import PUBLISH_ERRORS, _coerce_run_id, logger


class ProgressMixin:
    """Forward progress dicts/events to the progress stream."""

    # ── progress ──────────────────────────────────────────────────

    async def report_progress(
        self,
        run_id: Union[int, str],
        progress: Dict[str, Any],
    ) -> Optional[str]:
        return await self._publish_progress_dict(run_id, progress or {})

    async def report_detailed_progress(self, event: Any) -> Optional[str]:
        if event is None:
            return None
        try:
            if hasattr(event, "to_progress_dict"):
                progress = event.to_progress_dict()
            elif isinstance(event, dict):
                progress = event
            else:
                progress = {}
            run_id = getattr(event, "run_id", 0) or progress.get("run_id", 0)
            return await self._publish_progress_dict(run_id, progress)
        except PUBLISH_ERRORS as e:
            logger.error("report_detailed_progress failed: %s", e)
            return None

    async def _publish_progress_dict(
        self, run_id: Union[int, str], progress: Dict[str, Any]
    ) -> Optional[str]:
        try:
            known = {
                "phase", "subphase", "percent", "message",
                "items_found", "items_processed", "items_added",
                "items_updated", "items_skipped", "items_errored",
                "urls_visited", "urls_pending", "current_url",
            }
            kwargs: Dict[str, Any] = {}
            metadata: Dict[str, Any] = {}
            for k, v in progress.items():
                if k == "sub_phase":
                    kwargs["subphase"] = v
                elif k == "progress_percentage":
                    # cast to float
                    try:
                        kwargs["percent"] = float(v) if v is not None else None
                    except (TypeError, ValueError):
                        pass
                elif k in known:
                    kwargs[k] = v
                elif k == "current_action":
                    kwargs["message"] = v
                else:
                    metadata[k] = v
            if metadata:
                kwargs["metadata"] = metadata
            payload = ProgressPayload(**kwargs)
            return await self._publisher.publish_progress(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("publish_progress failed: %s", e)
            return None
