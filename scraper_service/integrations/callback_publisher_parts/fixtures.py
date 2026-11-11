"""Fixture pipeline + seed item callbacks."""
from __future__ import annotations

from datetime import datetime, timezone
from typing import Any, Dict, Optional

from streams.schemas import FixturePipelinePayload, FixtureSeedItemPayload

from ._helpers import PUBLISH_ERRORS, logger


class FixturesMixin:
    """Fixture pipeline + seed item callbacks."""

    # ── fixtures ──────────────────────────────────────────────────

    async def report_fixture_pipeline_completed(
        self, listings_count: int, models_count: int
    ) -> Optional[str]:
        try:
            payload = FixturePipelinePayload(
                pipeline_id=f"fixture_{datetime.now(timezone.utc).isoformat()}",
                status="completed",
                results={
                    "listings_count": int(listings_count),
                    "models_count": int(models_count),
                    "completed_at": datetime.now(timezone.utc).isoformat(),
                },
            )
            return await self._publisher.publish_fixture_pipeline(
                run_id=0, payload=payload
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_fixture_pipeline_completed failed: %s", e)
            return None

    async def report_fixture_seed_item(
        self, item_type: str, seed_data: Dict[str, Any]
    ) -> Optional[str]:
        try:
            payload = FixtureSeedItemPayload(
                seed_id=f"{item_type}_{datetime.now(timezone.utc).timestamp()}",
                item_data={
                    "item_type": item_type,
                    "data": seed_data or {},
                },
            )
            return await self._publisher.publish_fixture_seed_item(
                run_id=0, payload=payload
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_fixture_seed_item failed: %s", e)
            return None
