"""Typed Pydantic schemas for every Redis-stream envelope and payload.

Every scraper-→-backend message flows through one of these streams
(`stream_constants.ALL_STREAMS`) and carries a strongly-typed payload
that mirrors a matching C# record in `DTOs/Scrapers/Streams/`.
"""

from __future__ import annotations

from datetime import datetime, timezone
from decimal import Decimal
from enum import Enum
from typing import Any, Dict, Generic, List, Optional, TypeVar
from uuid import uuid4

from pydantic import BaseModel, ConfigDict, Field

from streams.stream_constants import ScraperErrorCode

TPayload = TypeVar("TPayload", bound=BaseModel)


def _now_utc() -> datetime:
    return datetime.now(tz=timezone.utc)


def _new_correlation_id() -> str:
    return uuid4().hex


class StreamEnvelope(BaseModel, Generic[TPayload]):
    """Uniform wrapper around every stream message.

    The C# consumer deserializes the field layout; payload JSON is
    discriminated by ``kind``.
    """

    kind: str
    run_id: int
    scraper_id: Optional[int] = None
    correlation_id: str = Field(default_factory=_new_correlation_id)
    occurred_at: datetime = Field(default_factory=_now_utc)
    payload: TPayload

    model_config = ConfigDict(frozen=True, extra="forbid")


# ---------------------------------------------------------------------------
# scraper:status
# ---------------------------------------------------------------------------


class CrawlResultSummary(BaseModel):
    """Compact summary of a Crawl4AI result attached to COMPLETED status."""

    url: Optional[str] = None
    success: bool = True
    status_code: Optional[int] = None
    extracted_content: Optional[str] = None
    media_count: int = 0
    link_count: int = 0
    duration_seconds: Optional[float] = None

    model_config = ConfigDict(extra="allow")  # tolerant to extra metadata fields


class StatusPayload(BaseModel):
    status: str
    scraper_configuration_id: int
    session_id: Optional[str] = None
    items_scraped: int = 0
    error_message: Optional[str] = None
    stack_trace: Optional[str] = None
    error_code: Optional[ScraperErrorCode] = None
    details: Dict[str, Any] = Field(default_factory=dict)
    results: Optional[CrawlResultSummary] = None

    model_config = ConfigDict(extra="forbid")


# ---------------------------------------------------------------------------
# scraper:progress
# ---------------------------------------------------------------------------


class ProgressPayload(BaseModel):
    """Detailed progress event (phase / subphase / metrics)."""

    phase: Optional[str] = None
    subphase: Optional[str] = None
    percent: Optional[float] = None
    message: Optional[str] = None
    items_found: int = 0
    items_processed: int = 0
    items_added: int = 0
    items_updated: int = 0
    items_skipped: int = 0
    items_errored: int = 0
    urls_visited: int = 0
    urls_pending: int = 0
    current_url: Optional[str] = None
    metadata: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


# ---------------------------------------------------------------------------
# scraper:listings (multiplexed by `kind`)
# ---------------------------------------------------------------------------


class ExtractedListing(BaseModel):
    """One row inside a ListingsPayload."""

    url: str
    title: Optional[str] = None
    price: Optional[float] = None
    currency: Optional[str] = None
    year: Optional[int] = None
    make: Optional[str] = None
    model: Optional[str] = None
    length_ft: Optional[float] = None
    location: Optional[str] = None
    description: Optional[str] = None
    image_urls: List[str] = Field(default_factory=list)
    raw_fields: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="allow")


class ListingsPayload(BaseModel):
    """kind=boat — a batch of scraped boat listings."""

    listings: List[ExtractedListing]
    count: int
    dom_capture: Optional[Dict[str, Any]] = None
    metadata: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


class DiscoveredBoat(BaseModel):
    url: str
    title: Optional[str] = None
    snippet: Optional[str] = None
    quality_score: Optional[float] = None

    model_config = ConfigDict(extra="allow")


class DiscoveryPayload(BaseModel):
    """kind=discovery — URLs found during discovery crawl."""

    scraper_id: int
    discovered_boats: List[DiscoveredBoat]
    source_url: Optional[str] = None
    metadata: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


# ---------------------------------------------------------------------------
# scraper:semantic (multiplexed by `kind`)
# ---------------------------------------------------------------------------


class SemanticAnalysisPayload(BaseModel):
    """kind=semantic_analysis — clustering + insights output."""

    scraper_id: int
    analysis_id: str
    clusters: List[Dict[str, Any]] = Field(default_factory=list)
    insights: Dict[str, Any] = Field(default_factory=dict)
    metrics: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


class MarketIntelligencePayload(BaseModel):
    """kind=market_intelligence — market-level analytics."""

    scraper_id: int
    analysis_id: str
    segments: List[Dict[str, Any]] = Field(default_factory=list)
    trends: Dict[str, Any] = Field(default_factory=dict)
    price_distribution: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


class RecommendationsPayload(BaseModel):
    """kind=recommendations — bulk recommendations."""

    scraper_id: int
    analysis_id: str
    recommendations: List[Dict[str, Any]] = Field(default_factory=list)
    metadata: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


class LearningFeedbackPayload(BaseModel):
    """kind=learning_feedback — learning adaptation signals."""

    scraper_id: int
    domain: Optional[str] = None
    event_type: str
    impact_score: Optional[float] = None
    details: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


# AdaptiveLearningPayload (kind=adaptive_learning on scraper:semantic) was
# removed during the Adaptive Learning rebuild. All rule traffic is on
# scraper:learning_rules with LearningRule* payload variants below.


class AnalysisProgressPayload(BaseModel):
    """kind=analysis_progress — semantic analysis progress ping."""

    analysis_id: str
    stage: str
    percent: float
    message: Optional[str] = None

    model_config = ConfigDict(extra="forbid")


class AnalysisCompletePayload(BaseModel):
    """kind=analysis_complete — semantic analysis finished."""

    analysis_id: str
    success: bool
    result_summary: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


class MarketUpdatePayload(BaseModel):
    """kind=market_update — market-level broadcast event."""

    update_type: str
    segments: List[str] = Field(default_factory=list)
    metadata: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


class RecommendationGeneratedPayload(BaseModel):
    """kind=recommendation_generated — a user's recommendation set has changed."""

    user_id: str
    recommendation_count: int
    recommendation_types: List[str] = Field(default_factory=list)

    model_config = ConfigDict(extra="forbid")


class LearningEventPayload(BaseModel):
    """kind=learning_event — adaptive-learning broadcast."""

    event_type: str
    domain: Optional[str] = None
    impact: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


class QualityPredictionPayload(BaseModel):
    """kind=quality_prediction — quality-predictor output."""

    url: str
    quality_score: float
    confidence: float
    features: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


# ---------------------------------------------------------------------------
# scraper:heartbeat / scraper:errors
# ---------------------------------------------------------------------------


class HeartbeatPayload(BaseModel):
    scraper_id: Optional[int] = None
    status: Optional[str] = None
    item_count: int = 0

    model_config = ConfigDict(extra="forbid")


class ScraperErrorType(str, Enum):
    """Coarse classification of scraper errors for the structured envelope.

    Mirrors `ScraperErrorType` in DTOs/Scrapers/Streams/ErrorPayload.cs.
    """

    HTTP = "HTTP"
    TIMEOUT = "TIMEOUT"
    ANTI_BOT = "ANTI_BOT"
    EXTRACTION = "EXTRACTION"
    VALIDATION = "VALIDATION"
    UNKNOWN = "UNKNOWN"


# Map fine-grained ScraperErrorCode → coarse ScraperErrorType.
_ERROR_CODE_TO_TYPE: Dict[ScraperErrorCode, ScraperErrorType] = {
    ScraperErrorCode.Unknown: ScraperErrorType.UNKNOWN,
    ScraperErrorCode.NetworkError: ScraperErrorType.HTTP,
    ScraperErrorCode.ConnectionRefused: ScraperErrorType.HTTP,
    ScraperErrorCode.DnsResolutionFailed: ScraperErrorType.HTTP,
    ScraperErrorCode.TimeoutError: ScraperErrorType.TIMEOUT,
    ScraperErrorCode.PageLoadTimeout: ScraperErrorType.TIMEOUT,
    ScraperErrorCode.ExtractionTimeout: ScraperErrorType.TIMEOUT,
    ScraperErrorCode.BotDetection: ScraperErrorType.ANTI_BOT,
    ScraperErrorCode.CloudflareBlock: ScraperErrorType.ANTI_BOT,
    ScraperErrorCode.CaptchaRequired: ScraperErrorType.ANTI_BOT,
    ScraperErrorCode.RateLimit: ScraperErrorType.ANTI_BOT,
    ScraperErrorCode.Http429: ScraperErrorType.HTTP,
    ScraperErrorCode.Http403: ScraperErrorType.HTTP,
    ScraperErrorCode.ProcessCrash: ScraperErrorType.UNKNOWN,
    ScraperErrorCode.BrowserCrash: ScraperErrorType.UNKNOWN,
    ScraperErrorCode.LlmError: ScraperErrorType.EXTRACTION,
    ScraperErrorCode.LlmTimeout: ScraperErrorType.TIMEOUT,
    ScraperErrorCode.LlmMalformedResponse: ScraperErrorType.EXTRACTION,
    ScraperErrorCode.ExtractionError: ScraperErrorType.EXTRACTION,
    ScraperErrorCode.JsonParseError: ScraperErrorType.EXTRACTION,
    ScraperErrorCode.SchemaValidationError: ScraperErrorType.VALIDATION,
    ScraperErrorCode.HeartbeatTimeout: ScraperErrorType.TIMEOUT,
    ScraperErrorCode.RunOrphaned: ScraperErrorType.UNKNOWN,
}


def classify_error_code(code: ScraperErrorCode) -> ScraperErrorType:
    """Return the coarse :class:`ScraperErrorType` for a fine-grained code."""

    return _ERROR_CODE_TO_TYPE.get(code, ScraperErrorType.UNKNOWN)


# Hard cap for the `stack` field — avoids unbounded payloads on Redis.
_STACK_MAX_BYTES = 4096


class ErrorPayload(BaseModel):
    """Structured error envelope on the `scraper:errors` stream.

    The fine-grained :attr:`error_code` is preserved for the existing
    `.NET ScraperErrorCode` mapping; the new :attr:`error_type` provides
    a coarse, stable classification for dashboards and alerting.
    """

    # Coarse classification (new, required).
    error_type: ScraperErrorType = ScraperErrorType.UNKNOWN

    # Fine-grained code (kept — drives existing .NET handling).
    error_code: ScraperErrorCode = ScraperErrorCode.Unknown

    message: str
    url: Optional[str] = None
    run_id: Optional[str] = None
    scraper_id: Optional[int] = None
    worker_id: Optional[str] = None

    # Renamed wire field: `stack` (was `stack_trace`). Capped to 4 KB.
    stack: Optional[str] = Field(default=None, alias="stack")

    # Server-suggested retry delay in seconds (e.g. honoring Retry-After
    # on HTTP 429 / 503 or anti-bot rate-limit cooldowns).
    retry_after: Optional[int] = None

    # ISO-8601 UTC timestamp.
    ts_utc: datetime = Field(default_factory=_now_utc)

    # Free-form structured context (kept for backward-compat callers).
    details: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid", populate_by_name=True)

    @classmethod
    def build(
        cls,
        *,
        message: str,
        error_code: ScraperErrorCode = ScraperErrorCode.Unknown,
        error_type: Optional[ScraperErrorType] = None,
        url: Optional[str] = None,
        run_id: Optional[str] = None,
        scraper_id: Optional[int] = None,
        worker_id: Optional[str] = None,
        stack: Optional[str] = None,
        retry_after: Optional[int] = None,
        details: Optional[Dict[str, Any]] = None,
    ) -> "ErrorPayload":
        """Construct an :class:`ErrorPayload`, classifying + truncating safely."""

        resolved_type = error_type or classify_error_code(error_code)
        truncated_stack: Optional[str] = None
        if stack:
            encoded = stack.encode("utf-8", errors="replace")
            if len(encoded) > _STACK_MAX_BYTES:
                encoded = encoded[:_STACK_MAX_BYTES]
                # Re-decode safely after a hard byte-cut.
                truncated_stack = encoded.decode("utf-8", errors="ignore")
            else:
                truncated_stack = stack
        return cls(
            error_type=resolved_type,
            error_code=error_code,
            message=message[:2000],
            url=url,
            run_id=run_id,
            scraper_id=scraper_id,
            worker_id=worker_id,
            stack=truncated_stack,
            retry_after=retry_after,
            details=details or {},
        )


# ---------------------------------------------------------------------------
# scraper:enrichment (multiplexed by `kind`)
# ---------------------------------------------------------------------------


class DomCapturePayload(BaseModel):
    """kind=dom_capture — raw DOM capture attached to an enrichment run."""

    scraper_id: int
    url: str
    capture_id: str
    full_html_base64: Optional[str] = None
    screenshot_base64: Optional[str] = None
    metadata: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


# ---------------------------------------------------------------------------
# scraper:fixture (multiplexed by `kind`)
# ---------------------------------------------------------------------------


class FixturePipelinePayload(BaseModel):
    """kind=pipeline_completed — full fixture pipeline finished."""

    pipeline_id: str
    scraper_id: Optional[int] = None
    status: str
    results: Dict[str, Any] = Field(default_factory=dict)
    metadata: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


class FixtureSeedItemPayload(BaseModel):
    """kind=seed_item — one seeded fixture item."""

    seed_id: str
    item_data: Dict[str, Any] = Field(default_factory=dict)

    model_config = ConfigDict(extra="forbid")


# ---------------------------------------------------------------------------
# scraper:worker
# ---------------------------------------------------------------------------


class WorkerFailedPayload(BaseModel):
    """kind=failed — worker-level failure (distinct from run-level errors)."""

    worker_id: str
    scraper_id: Optional[int] = None
    error_message: str
    error_code: Optional[ScraperErrorCode] = None
    stack_trace: Optional[str] = None

    model_config = ConfigDict(extra="forbid")


# ---------------------------------------------------------------------------
# scraper:learning_rules (multiplexed by `kind`)
#
# Mirrors DTOs/Scrapers/Streams/LearningRulePayload.cs. The .NET
# AdaptiveLearningEventConsumer materializes these into the
# AdaptiveLearningRule / AdaptiveLearningRuleApplication tables.
# ---------------------------------------------------------------------------


class LearningRuleProposedPayload(BaseModel):
    """kind=rule_proposed — Python derived a candidate rule from rejection
    patterns. .NET materializes it as an AdaptiveLearningRule row."""

    scraper_id: int
    domain: Optional[str] = None
    field_name: Optional[str] = None
    rule_name: str
    rule_description: Optional[str] = None
    rule_type: str
    rule_category: Optional[str] = None
    source_rule_id: Optional[str] = None
    conditions: Optional[Dict[str, Any]] = None
    actions: Optional[Dict[str, Any]] = None
    priority: int = 0
    confidence_score: Decimal = Decimal("0")
    impact_score: Decimal = Decimal("0")
    metadata: Optional[Dict[str, Any]] = None

    model_config = ConfigDict(extra="forbid")


class LearningRuleAppliedPayload(BaseModel):
    """kind=rule_applied — a single application of a rule during
    extraction or moderation. .NET persists one
    AdaptiveLearningRuleApplication row and increments aggregate
    counters."""

    source_rule_id: str
    scraper_run_id: Optional[int] = None
    boat_listing_id: Optional[int] = None
    domain: Optional[str] = None
    field_name: Optional[str] = None
    outcome: str  # "succeeded" | "failed" | "skipped"
    before_value: Optional[str] = None
    after_value: Optional[str] = None
    failure_reason: Optional[str] = None
    duration_ms: int = 0
    context: Optional[Dict[str, Any]] = None

    model_config = ConfigDict(extra="forbid")


class LearningRuleDeactivatedPayload(BaseModel):
    """kind=rule_deactivated — Python's local optimizer (or operator action
    on the Python side) decided to deactivate a rule. .NET mirrors the
    IsActive=false transition and stamps DeactivatedAt/DeactivationReason."""

    source_rule_id: str
    reason: str

    model_config = ConfigDict(extra="forbid")


class LearningRuleMetricUpdatedPayload(BaseModel):
    """kind=rule_metric_updated — periodic confidence/impact re-estimate
    from Python. .NET applies the EMA update without recomputing
    success rates from individual applications."""

    source_rule_id: str
    confidence_score: Optional[Decimal] = None
    impact_score: Optional[Decimal] = None
    performance_score: Optional[Decimal] = None
    priority: Optional[int] = None

    model_config = ConfigDict(extra="forbid")
