"""Single-event broadcast callbacks (analysis progress, market update,
recommendations, learning event, quality prediction, adaptive learning)."""
from __future__ import annotations

from datetime import datetime, timezone
from typing import Any, Dict, List, Optional, Union

import pydantic
import redis.exceptions as _redis_exc

from streams.schemas import (
    AnalysisCompletePayload,
    AnalysisProgressPayload,
    LearningEventPayload,
    LearningFeedbackPayload,
    MarketUpdatePayload,
    QualityPredictionPayload,
    RecommendationGeneratedPayload,
)

from ._helpers import _coerce_run_id, logger

_PUBLISH_ERRORS = (
    pydantic.ValidationError,
    _redis_exc.RedisError,
    TypeError,
    ValueError,
)


class BroadcastsMixin:
    """Per-event broadcast callbacks (no run context required)."""

    # ── semantic (broadcasts) ─────────────────────────────────────

    async def report_analysis_progress(
        self, analysis_id: str, stage: str, percent: int, message: str
    ) -> Optional[str]:
        try:
            payload = AnalysisProgressPayload(
                analysis_id=analysis_id,
                stage=stage,
                percent=float(percent),
                message=message,
            )
            return await self._publisher.publish_analysis_progress(
                run_id=0, payload=payload
            )
        except _PUBLISH_ERRORS as e:
            logger.error("report_analysis_progress failed: %s", e)
            return None

    async def report_analysis_complete(
        self,
        analysis_id: str,
        success: bool,
        result_summary: Optional[Dict[str, Any]] = None,
    ) -> Optional[str]:
        try:
            payload = AnalysisCompletePayload(
                analysis_id=analysis_id,
                success=bool(success),
                result_summary=result_summary or {},
            )
            return await self._publisher.publish_analysis_complete(
                run_id=0, payload=payload
            )
        except _PUBLISH_ERRORS as e:
            logger.error("report_analysis_complete failed: %s", e)
            return None

    async def report_market_update(
        self,
        update_type: str,
        segments: Optional[List[str]] = None,
        timestamp: Optional[str] = None,
    ) -> Optional[str]:
        try:
            payload = MarketUpdatePayload(
                update_type=update_type,
                segments=segments or [],
                metadata={"timestamp": timestamp} if timestamp else {},
            )
            return await self._publisher.publish_market_update(
                run_id=0, payload=payload
            )
        except _PUBLISH_ERRORS as e:
            logger.error("report_market_update failed: %s", e)
            return None

    async def report_recommendation_generated(
        self,
        user_id: str,
        count: int,
        types: Optional[List[str]] = None,
    ) -> Optional[str]:
        try:
            payload = RecommendationGeneratedPayload(
                user_id=user_id,
                recommendation_count=int(count),
                recommendation_types=types or [],
            )
            return await self._publisher.publish_recommendation_generated(
                run_id=0, payload=payload
            )
        except _PUBLISH_ERRORS as e:
            logger.error("report_recommendation_generated failed: %s", e)
            return None

    async def report_learning_event(
        self, event_type: str, domain: str, impact: Any
    ) -> Optional[str]:
        try:
            impact_dict: Dict[str, Any]
            if isinstance(impact, dict):
                impact_dict = impact
            else:
                impact_dict = {"value": impact}
            payload = LearningEventPayload(
                event_type=event_type,
                domain=domain,
                impact=impact_dict,
            )
            return await self._publisher.publish_learning_event(
                run_id=0, payload=payload
            )
        except _PUBLISH_ERRORS as e:
            logger.error("report_learning_event failed: %s", e)
            return None

    async def report_quality_prediction(
        self, url: str, quality_score: float, confidence: float
    ) -> Optional[str]:
        try:
            payload = QualityPredictionPayload(
                url=url,
                quality_score=float(quality_score),
                confidence=float(confidence),
            )
            return await self._publisher.publish_quality_prediction(
                run_id=0, payload=payload
            )
        except _PUBLISH_ERRORS as e:
            logger.error("report_quality_prediction failed: %s", e)
            return None

    async def send_learning_callback(
        self, learning_data: Dict[str, Any]
    ) -> Optional[str]:
        try:
            d = learning_data or {}
            payload = LearningFeedbackPayload(
                scraper_id=int(d.get("scraper_id") or 0),
                domain=d.get("domain"),
                event_type=str(d.get("event_type") or "learning_completed"),
                impact_score=(
                    float(d.get("learning_value"))
                    if d.get("learning_value") is not None
                    else None
                ),
                details={
                    "category": d.get("category"),
                    "new_rules_created": d.get("new_rules_created", 0),
                    "adaptations_applied": d.get("adaptations_applied", 0),
                    "patterns_processed": d.get("patterns_processed", 0),
                    "expected_improvement": d.get("expected_improvement", 0),
                    "timestamp": d.get(
                        "timestamp", datetime.now(timezone.utc).isoformat()
                    ),
                },
            )
            return await self._publisher.publish_learning_feedback(
                run_id=_coerce_run_id(d.get("run_id") or 0),
                payload=payload,
            )
        except _PUBLISH_ERRORS as e:
            logger.error("send_learning_callback failed: %s", e)
            return None

    # report_adaptive_learning_update was removed during the Adaptive Learning
    # rebuild. Rule updates now flow through publish_rule_proposed /
    # publish_rule_applied / publish_rule_deactivated /
    # publish_rule_metric_updated on the scraper:learning_rules stream.
