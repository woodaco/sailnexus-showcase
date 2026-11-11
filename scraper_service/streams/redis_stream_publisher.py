"""Redis Streams publisher for scraper events.

Publishes scraper lifecycle events (status, progress, listings, errors,
enrichment, fixture, worker) to Redis Streams for consumption by the
.NET backend.

Every message is wrapped in a typed `StreamEnvelope[TPayload]` so the
consumer deserializes into a matching C# record. Legacy flat-field
layouts have been removed — all streams use the envelope shape.
"""

from __future__ import annotations

import base64
import gzip
import logging
import time
from typing import Any, Dict, Optional, cast

import redis.asyncio as aioredis

from decimal import Decimal

from streams.schemas import (
    AnalysisCompletePayload,
    AnalysisProgressPayload,
    DiscoveryPayload,
    DomCapturePayload,
    ErrorPayload,
    FixturePipelinePayload,
    FixtureSeedItemPayload,
    HeartbeatPayload,
    LearningEventPayload,
    LearningFeedbackPayload,
    LearningRuleAppliedPayload,
    LearningRuleDeactivatedPayload,
    LearningRuleMetricUpdatedPayload,
    LearningRuleProposedPayload,
    ListingsPayload,
    MarketIntelligencePayload,
    MarketUpdatePayload,
    ProgressPayload,
    QualityPredictionPayload,
    RecommendationGeneratedPayload,
    RecommendationsPayload,
    SemanticAnalysisPayload,
    StatusPayload,
    StreamEnvelope,
    WorkerFailedPayload,
)
from streams.stream_constants import (
    ACK_REQUIRED_STREAMS,
    CONSUMER_GROUP,
    KIND_ENRICHMENT_DOM_CAPTURE,
    KIND_FIXTURE_PIPELINE_COMPLETED,
    KIND_FIXTURE_SEED_ITEM,
    KIND_LEARNING_RULE_APPLIED,
    KIND_LEARNING_RULE_DEACTIVATED,
    KIND_LEARNING_RULE_METRIC_UPDATED,
    KIND_LEARNING_RULE_PROPOSED,
    KIND_LISTINGS_BOAT,
    KIND_LISTINGS_DISCOVERY,
    KIND_SEMANTIC_ANALYSIS,
    KIND_SEMANTIC_ANALYSIS_COMPLETE,
    KIND_SEMANTIC_ANALYSIS_PROGRESS,
    KIND_SEMANTIC_LEARNING_EVENT,
    KIND_SEMANTIC_LEARNING_FEEDBACK,
    KIND_SEMANTIC_MARKET_INTELLIGENCE,
    KIND_SEMANTIC_MARKET_UPDATE,
    KIND_SEMANTIC_QUALITY_PREDICTION,
    KIND_SEMANTIC_RECOMMENDATION_GENERATED,
    KIND_SEMANTIC_RECOMMENDATIONS,
    KIND_WORKER_FAILED,
    MAXLEN,
    STREAM_ENRICHMENT,
    STREAM_ERRORS,
    STREAM_FIXTURE,
    STREAM_HEARTBEAT,
    STREAM_LEARNING_RULES,
    STREAM_LISTINGS,
    STREAM_PROGRESS,
    STREAM_SEMANTIC,
    STREAM_STATUS,
    STREAM_WORKER,
)

logger = logging.getLogger(__name__)

# Fallback compression threshold (32 KiB) used only when the bootstrap
# config has not yet been loaded — e.g. inside unit tests that instantiate
# the publisher directly with a fake redis. Production runs always read
# the live value from ``ScraperServiceConfigSchema.stream_compression_threshold_bytes``
# (operator-tunable via the admin UI), refreshed every publish call so a
# config hot-reload takes effect on the next event.
_COMPRESSION_THRESHOLD_FALLBACK = 32_768


def _resolve_compression_threshold() -> int:
    """Return the live threshold from bootstrap config, or the fallback.

    Read on every publish so a config hot-reload (admin saves a new value
    → backend pushes it to ``/api/config/python-reload`` → ConfigLoader
    swaps the in-process snapshot) takes effect without restarting the
    worker. Import is local to avoid a circular dependency on bootstrap
    at module import time (the publisher is wired up before ConfigLoader
    has finished its first fetch in some test paths).
    """
    try:
        from config import get_config  # local import — see docstring

        return int(get_config().scraper_service.stream_compression_threshold_bytes)
    except Exception:
        return _COMPRESSION_THRESHOLD_FALLBACK


class RedisStreamPublisher:
    """Publishes typed scraper events to Redis Streams.

    Every publish method is resilient: if Redis is unavailable they log
    and return ``None`` instead of raising. The caller never blocks on
    delivery; at-least-once semantics are guaranteed by the .NET
    consumer group + pending-list claim on idle messages.
    """

    def __init__(self, redis_client: aioredis.Redis) -> None:
        self._redis = redis_client

    # ------------------------------------------------------------------
    # Initialization
    # ------------------------------------------------------------------

    async def initialize_streams(self) -> None:
        """Create consumer groups for every ACK-required stream.

        Idempotent: pre-checks with XINFO GROUPS so the common "already
        exists" path never raises BUSYGROUP.
        """
        for stream in ACK_REQUIRED_STREAMS:
            if await self._group_exists(stream, CONSUMER_GROUP):
                logger.debug(
                    "Consumer group '%s' already exists on stream '%s'",
                    CONSUMER_GROUP,
                    stream,
                )
                continue

            try:
                await self._redis.xgroup_create(
                    name=stream,
                    groupname=CONSUMER_GROUP,
                    id="0",
                    mkstream=True,
                )
                logger.info(
                    "Created consumer group '%s' on stream '%s'",
                    CONSUMER_GROUP,
                    stream,
                )
            except aioredis.ResponseError as exc:
                # Narrow race window: another process created the group
                # between our XINFO check and our XGROUP CREATE. Tolerate.
                if "BUSYGROUP" not in str(exc):
                    raise

    async def _group_exists(self, stream: str, group_name: str) -> bool:
        try:
            groups = await self._redis.xinfo_groups(stream)
        except aioredis.ResponseError as exc:
            msg = str(exc).lower()
            if "no such key" in msg:
                return False
            raise

        for g in (groups or []):
            name_b = g.get(b"name") if isinstance(g, dict) else None
            name_s = g.get("name") if isinstance(g, dict) else None
            if name_b is not None:
                try:
                    decoded = name_b.decode() if isinstance(name_b, bytes) else str(name_b)
                except Exception:
                    decoded = ""
                if decoded == group_name:
                    return True
            if isinstance(name_s, str) and name_s == group_name:
                return True
        return False

    # ------------------------------------------------------------------
    # Low-level publish
    # ------------------------------------------------------------------

    async def _xadd(
        self,
        stream: str,
        fields: Dict[str, Any],
    ) -> Optional[str]:
        maxlen = MAXLEN.get(stream, 10_000)
        try:
            message_id = await self._redis.xadd(
                name=stream,
                fields=cast(Any, fields),
                maxlen=maxlen,
                approximate=True,
            )
            if isinstance(message_id, bytes):
                message_id = message_id.decode()
            return cast(Optional[str], message_id)
        except Exception:
            logger.error(
                "Failed to publish to stream '%s' kind=%s run_id=%s",
                stream,
                fields.get("kind"),
                fields.get("run_id"),
                exc_info=True,
            )
            return None

    async def publish_envelope(
        self,
        stream: str,
        envelope: StreamEnvelope[Any],
    ) -> Optional[str]:
        """Publish a typed envelope to ``stream``.

        The envelope's ``payload`` is serialized to JSON (gzip+base64
        framed when it exceeds the configured threshold from
        ``ScraperServiceConfigSchema.stream_compression_threshold_bytes``).
        Every frame carries ``kind``, ``correlation_id``, ``occurred_at``,
        ``run_id``, ``scraper_id?``, ``payload`` / ``payload_compressed``.
        """
        payload_json = envelope.payload.model_dump_json()
        payload_bytes = payload_json.encode("utf-8")
        compressed = len(payload_bytes) > _resolve_compression_threshold()

        if compressed:
            payload_field = base64.b64encode(gzip.compress(payload_bytes)).decode("ascii")
        else:
            payload_field = payload_json

        fields: Dict[str, str] = {
            "kind": envelope.kind,
            "run_id": str(envelope.run_id),
            "correlation_id": envelope.correlation_id,
            "occurred_at": envelope.occurred_at.isoformat(),
            "payload": payload_field,
            "payload_compressed": "1" if compressed else "0",
            "timestamp": str(time.time()),
        }
        if envelope.scraper_id is not None:
            fields["scraper_id"] = str(envelope.scraper_id)

        return await self._xadd(stream, fields)

    # ------------------------------------------------------------------
    # Typed publish helpers (one per logical event)
    # ------------------------------------------------------------------

    async def publish_status(
        self,
        run_id: int,
        payload: StatusPayload,
        scraper_id: Optional[int] = None,
    ) -> Optional[str]:
        env: StreamEnvelope[StatusPayload] = StreamEnvelope(
            kind="status",
            run_id=run_id,
            scraper_id=scraper_id if scraper_id is not None else payload.scraper_configuration_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_STATUS, env)

    async def publish_progress(
        self,
        run_id: int,
        payload: ProgressPayload,
        scraper_id: Optional[int] = None,
    ) -> Optional[str]:
        env: StreamEnvelope[ProgressPayload] = StreamEnvelope(
            kind="progress",
            run_id=run_id,
            scraper_id=scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_PROGRESS, env)

    async def publish_listings(
        self,
        run_id: int,
        payload: ListingsPayload,
        scraper_id: Optional[int] = None,
    ) -> Optional[str]:
        env: StreamEnvelope[ListingsPayload] = StreamEnvelope(
            kind=KIND_LISTINGS_BOAT,
            run_id=run_id,
            scraper_id=scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_LISTINGS, env)

    async def publish_discovery(
        self,
        run_id: int,
        payload: DiscoveryPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[DiscoveryPayload] = StreamEnvelope(
            kind=KIND_LISTINGS_DISCOVERY,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_LISTINGS, env)

    async def publish_semantic_analysis(
        self,
        run_id: int,
        payload: SemanticAnalysisPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[SemanticAnalysisPayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_ANALYSIS,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_market_intelligence(
        self,
        run_id: int,
        payload: MarketIntelligencePayload,
    ) -> Optional[str]:
        env: StreamEnvelope[MarketIntelligencePayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_MARKET_INTELLIGENCE,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_recommendations(
        self,
        run_id: int,
        payload: RecommendationsPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[RecommendationsPayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_RECOMMENDATIONS,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_learning_feedback(
        self,
        run_id: int,
        payload: LearningFeedbackPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[LearningFeedbackPayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_LEARNING_FEEDBACK,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    # publish_adaptive_learning (the legacy kind="adaptive_learning"
    # envelope on scraper:semantic) was removed during the Adaptive
    # Learning rebuild. All rule data now flows through
    # publish_rule_proposed / publish_rule_applied / publish_rule_deactivated /
    # publish_rule_metric_updated on the dedicated scraper:learning_rules
    # stream.

    async def publish_analysis_progress(
        self,
        run_id: int,
        payload: AnalysisProgressPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[AnalysisProgressPayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_ANALYSIS_PROGRESS,
            run_id=run_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_analysis_complete(
        self,
        run_id: int,
        payload: AnalysisCompletePayload,
    ) -> Optional[str]:
        env: StreamEnvelope[AnalysisCompletePayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_ANALYSIS_COMPLETE,
            run_id=run_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_market_update(
        self,
        run_id: int,
        payload: MarketUpdatePayload,
    ) -> Optional[str]:
        env: StreamEnvelope[MarketUpdatePayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_MARKET_UPDATE,
            run_id=run_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_recommendation_generated(
        self,
        run_id: int,
        payload: RecommendationGeneratedPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[RecommendationGeneratedPayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_RECOMMENDATION_GENERATED,
            run_id=run_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_learning_event(
        self,
        run_id: int,
        payload: LearningEventPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[LearningEventPayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_LEARNING_EVENT,
            run_id=run_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_quality_prediction(
        self,
        run_id: int,
        payload: QualityPredictionPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[QualityPredictionPayload] = StreamEnvelope(
            kind=KIND_SEMANTIC_QUALITY_PREDICTION,
            run_id=run_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_SEMANTIC, env)

    async def publish_heartbeat(
        self,
        run_id: int,
        payload: Optional[HeartbeatPayload] = None,
    ) -> Optional[str]:
        env: StreamEnvelope[HeartbeatPayload] = StreamEnvelope(
            kind="heartbeat",
            run_id=run_id,
            scraper_id=payload.scraper_id if payload else None,
            payload=payload or HeartbeatPayload(),
        )
        return await self.publish_envelope(STREAM_HEARTBEAT, env)

    async def publish_error(
        self,
        run_id: int,
        payload: ErrorPayload,
        scraper_id: Optional[int] = None,
    ) -> Optional[str]:
        env: StreamEnvelope[ErrorPayload] = StreamEnvelope(
            kind="error",
            run_id=run_id,
            scraper_id=scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_ERRORS, env)

    async def publish_dom_capture(
        self,
        run_id: int,
        payload: DomCapturePayload,
    ) -> Optional[str]:
        env: StreamEnvelope[DomCapturePayload] = StreamEnvelope(
            kind=KIND_ENRICHMENT_DOM_CAPTURE,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_ENRICHMENT, env)

    async def publish_fixture_pipeline(
        self,
        run_id: int,
        payload: FixturePipelinePayload,
    ) -> Optional[str]:
        env: StreamEnvelope[FixturePipelinePayload] = StreamEnvelope(
            kind=KIND_FIXTURE_PIPELINE_COMPLETED,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_FIXTURE, env)

    async def publish_fixture_seed_item(
        self,
        run_id: int,
        payload: FixtureSeedItemPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[FixtureSeedItemPayload] = StreamEnvelope(
            kind=KIND_FIXTURE_SEED_ITEM,
            run_id=run_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_FIXTURE, env)

    async def publish_worker_failed(
        self,
        run_id: int,
        payload: WorkerFailedPayload,
    ) -> Optional[str]:
        env: StreamEnvelope[WorkerFailedPayload] = StreamEnvelope(
            kind=KIND_WORKER_FAILED,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_WORKER, env)

    # ------------------------------------------------------------------
    # scraper:learning_rules (adaptive-learning rule lifecycle)
    # ------------------------------------------------------------------

    async def publish_rule_proposed(
        self,
        run_id: int,
        payload: LearningRuleProposedPayload,
    ) -> Optional[str]:
        """Publish a candidate rule for .NET materialization.

        .NET keys the row by ``source_rule_id`` (falls back to a
        deterministic slug if absent), so callers that re-publish the
        same logical rule should always pass the same ``source_rule_id``
        to enable idempotent upsert + RuleVersion bump on edits.
        """
        env: StreamEnvelope[LearningRuleProposedPayload] = StreamEnvelope(
            kind=KIND_LEARNING_RULE_PROPOSED,
            run_id=run_id,
            scraper_id=payload.scraper_id,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_LEARNING_RULES, env)

    async def publish_rule_applied(
        self,
        run_id: int,
        payload: LearningRuleAppliedPayload,
    ) -> Optional[str]:
        """Publish a single rule application outcome."""
        env: StreamEnvelope[LearningRuleAppliedPayload] = StreamEnvelope(
            kind=KIND_LEARNING_RULE_APPLIED,
            run_id=run_id,
            scraper_id=None,  # rule_applied envelopes are per-rule, not per-scraper
            payload=payload,
        )
        return await self.publish_envelope(STREAM_LEARNING_RULES, env)

    async def publish_rule_deactivated(
        self,
        run_id: int,
        source_rule_id: str,
        reason: str,
    ) -> Optional[str]:
        """Publish a deactivation transition for a known rule."""
        payload = LearningRuleDeactivatedPayload(
            source_rule_id=source_rule_id,
            reason=reason,
        )
        env: StreamEnvelope[LearningRuleDeactivatedPayload] = StreamEnvelope(
            kind=KIND_LEARNING_RULE_DEACTIVATED,
            run_id=run_id,
            scraper_id=None,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_LEARNING_RULES, env)

    async def publish_rule_metric_updated(
        self,
        run_id: int,
        source_rule_id: str,
        *,
        confidence_score: Optional[Decimal] = None,
        impact_score: Optional[Decimal] = None,
        performance_score: Optional[Decimal] = None,
        priority: Optional[int] = None,
    ) -> Optional[str]:
        """Publish a partial-metric update for a known rule.

        Any kwarg left as ``None`` is omitted; .NET treats missing fields
        as "leave as-is" (the consumer only mutates fields whose ``HasValue``
        is true).
        """
        payload = LearningRuleMetricUpdatedPayload(
            source_rule_id=source_rule_id,
            confidence_score=confidence_score,
            impact_score=impact_score,
            performance_score=performance_score,
            priority=priority,
        )
        env: StreamEnvelope[LearningRuleMetricUpdatedPayload] = StreamEnvelope(
            kind=KIND_LEARNING_RULE_METRIC_UPDATED,
            run_id=run_id,
            scraper_id=None,
            payload=payload,
        )
        return await self.publish_envelope(STREAM_LEARNING_RULES, env)
