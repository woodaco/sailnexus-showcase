"""
Moderation Webhooks API

Webhook endpoints for receiving moderation results from the C# backend.
This enables the Python service to:
1. Log moderation decisions for analytics and learning
2. Update extraction patterns based on approval/rejection feedback
3. Track correction patterns for continuous improvement
"""

from datetime import datetime, timezone
from typing import Dict, List, Optional, Any
from enum import Enum

from fastapi import APIRouter, HTTPException, BackgroundTasks
from pydantic import BaseModel, ConfigDict, Field

from constants.moderation import ModerationDecision

import structlog

logger = structlog.get_logger(__name__)
# Enums matching C# backend
class ModerationStatus(str, Enum):
    """Moderation decision status"""
    APPROVED = ModerationDecision.APPROVED
    REJECTED = ModerationDecision.REJECTED
    CORRECTED = ModerationDecision.CORRECTED
    SKIPPED = "skipped"


class CorrectionType(str, Enum):
    """Type of correction applied during moderation"""
    FIELD_VALUE = "field_value"
    FIELD_MAPPING = "field_mapping"
    ELEMENT_SELECTION = "element_selection"
    DATA_FORMAT = "data_format"
    MISSING_DATA = "missing_data"


# Pydantic models for request/response

class FieldCorrection(BaseModel):
    """A single field correction made during moderation"""
    model_config = ConfigDict(populate_by_name=True)

    field_name: str = Field(alias="fieldName", min_length=1, max_length=128)
    original_value: Optional[str] = Field(None, alias="originalValue", max_length=10_000)
    corrected_value: Optional[str] = Field(None, alias="correctedValue", max_length=10_000)
    correction_type: CorrectionType = Field(alias="correctionType")
    xpath: Optional[str] = Field(default=None, max_length=2048)
    css_selector: Optional[str] = Field(None, alias="cssSelector", max_length=2048)
    confidence_before: float = Field(0.0, alias="confidenceBefore", ge=0.0, le=1.0)
    confidence_after: float = Field(0.0, alias="confidenceAfter", ge=0.0, le=1.0)
    notes: Optional[str] = Field(default=None, max_length=5_000)


class ModerationResultRequest(BaseModel):
    """
    Request model for moderation result webhook.

    Sent by C# backend when a moderator completes review of an extraction.
    """
    model_config = ConfigDict(populate_by_name=True)

    listing_id: int = Field(alias="listingId", ge=1)
    extraction_capture_id: Optional[int] = Field(None, alias="extractionCaptureId", ge=1)
    review_id: Optional[int] = Field(None, alias="reviewId", ge=1)

    # Moderation decision
    status: ModerationStatus
    approval_status: bool = Field(alias="approvalStatus")

    # Context
    domain: str = Field(min_length=1, max_length=253)
    source_url: str = Field(alias="sourceUrl", min_length=1, max_length=2048)
    scraper_id: Optional[int] = Field(None, alias="scraperId", ge=1)
    run_id: Optional[int] = Field(None, alias="runId", ge=1)

    # Quality metrics
    quality_score: float = Field(0.0, alias="qualityScore", ge=0.0, le=1.0)
    confidence_score: float = Field(0.0, alias="confidenceScore", ge=0.0, le=1.0)

    # Corrections (if any)
    corrections: List[FieldCorrection] = Field(default_factory=list, max_length=500)
    correction_count: int = Field(0, alias="correctionCount", ge=0, le=10_000)

    # Rejection details (if rejected)
    rejection_reason: Optional[str] = Field(None, alias="rejectionReason", max_length=5_000)
    rejection_category: Optional[str] = Field(None, alias="rejectionCategory", max_length=64)

    # Reviewer info
    reviewed_by_user_id: Optional[int] = Field(None, alias="reviewedByUserId", ge=1)
    reviewed_at: datetime = Field(alias="reviewedAt")
    review_duration_ms: Optional[int] = Field(None, alias="reviewDurationMs", ge=0, le=86_400_000)

    # Additional context
    notes: Optional[str] = Field(default=None, max_length=10_000)
    metadata: Optional[Dict[str, Any]] = None


class ModerationResultResponse(BaseModel):
    """Response after processing moderation result"""
    success: bool
    message: str
    result_id: str
    learning_triggered: bool = False
    patterns_updated: int = 0
    analytics_logged: bool = False


class ModerationAnalytics(BaseModel):
    """Analytics summary for moderation results"""
    total_reviews: int
    approved_count: int
    rejected_count: int
    corrected_count: int
    approval_rate: float
    average_quality_score: float
    average_review_duration_ms: float
    top_rejection_reasons: List[Dict[str, Any]]
    top_corrected_fields: List[Dict[str, Any]]
    domain_breakdown: Dict[str, Dict[str, int]]


# In-memory storage for moderation results (analytics purposes)
class ModerationResultStore:
    """Stores moderation results for analytics and learning"""

    def __init__(self, max_results: int = 10000):
        self.results: Dict[str, ModerationResultRequest] = {}
        self.max_results = max_results

        # Analytics counters
        self.domain_stats: Dict[str, Dict[str, int]] = {}
        self.field_corrections: Dict[str, int] = {}
        self.rejection_reasons: Dict[str, int] = {}
        self.quality_scores: List[float] = []
        self.review_durations: List[int] = []

    def add_result(self, result: ModerationResultRequest) -> str:
        """Add a moderation result and update analytics"""
        import hashlib

        # Generate unique result ID
        result_id = hashlib.md5(
            f"{result.listing_id}:{result.reviewed_at.isoformat()}".encode()
        ).hexdigest()[:16]

        # Store result (with size limit)
        if len(self.results) >= self.max_results:
            # Remove oldest result
            oldest_key = next(iter(self.results))
            del self.results[oldest_key]

        self.results[result_id] = result

        # Update domain stats
        if result.domain not in self.domain_stats:
            self.domain_stats[result.domain] = {
                'approved': 0,
                'rejected': 0,
                'corrected': 0,
                'total': 0
            }

        domain_stat = self.domain_stats[result.domain]
        domain_stat['total'] += 1

        if result.status == ModerationStatus.APPROVED:
            domain_stat['approved'] += 1
        elif result.status == ModerationStatus.REJECTED:
            domain_stat['rejected'] += 1
        elif result.status == ModerationStatus.CORRECTED:
            domain_stat['corrected'] += 1

        # Track corrections
        for correction in result.corrections:
            field_key = f"{result.domain}:{correction.field_name}"
            self.field_corrections[field_key] = self.field_corrections.get(field_key, 0) + 1

        # Track rejection reasons
        if result.rejection_reason:
            reason_key = result.rejection_reason
            self.rejection_reasons[reason_key] = self.rejection_reasons.get(reason_key, 0) + 1

        # Track quality metrics
        if result.quality_score > 0:
            self.quality_scores.append(result.quality_score)
            # Keep only last 1000 scores for rolling average
            if len(self.quality_scores) > 1000:
                self.quality_scores = self.quality_scores[-1000:]

        # Track review durations
        if result.review_duration_ms:
            self.review_durations.append(result.review_duration_ms)
            if len(self.review_durations) > 1000:
                self.review_durations = self.review_durations[-1000:]

        return result_id

    def get_analytics(self) -> Dict[str, Any]:
        """Get analytics summary"""
        total = sum(d['total'] for d in self.domain_stats.values())
        approved = sum(d['approved'] for d in self.domain_stats.values())
        rejected = sum(d['rejected'] for d in self.domain_stats.values())
        corrected = sum(d['corrected'] for d in self.domain_stats.values())

        # Top rejection reasons
        top_rejections = sorted(
            [{'reason': k, 'count': v} for k, v in self.rejection_reasons.items()],
            key=lambda x: -x['count']
        )[:10]

        # Top corrected fields
        top_corrections = sorted(
            [{'field': k, 'count': v} for k, v in self.field_corrections.items()],
            key=lambda x: -x['count']
        )[:10]

        return {
            'total_reviews': total,
            'approved_count': approved,
            'rejected_count': rejected,
            'corrected_count': corrected,
            'approval_rate': approved / total if total > 0 else 0,
            'average_quality_score': (
                sum(self.quality_scores) / len(self.quality_scores)
                if self.quality_scores else 0
            ),
            'average_review_duration_ms': (
                sum(self.review_durations) / len(self.review_durations)
                if self.review_durations else 0
            ),
            'top_rejection_reasons': top_rejections,
            'top_corrected_fields': top_corrections,
            'domain_breakdown': self.domain_stats
        }

    def get_domain_stats(self, domain: str) -> Dict[str, Any]:
        """Get stats for a specific domain"""
        return self.domain_stats.get(domain, {
            'approved': 0,
            'rejected': 0,
            'corrected': 0,
            'total': 0
        })


# Global store instance
moderation_store = ModerationResultStore()


# Router setup
router = APIRouter(prefix="/api/v1/webhooks", tags=["moderation-webhooks"])


@router.post("/moderation-result", response_model=ModerationResultResponse)
async def receive_moderation_result(
    result: ModerationResultRequest,
    background_tasks: BackgroundTasks,
):
    """
    Receive moderation result from the C# backend.

    This endpoint is called when a moderator completes review of an extraction.
    The result is logged for analytics and can trigger learning updates.

    Args:
    result: The moderation result data
    background_tasks: FastAPI background tasks for async processing
    x_api_key: API key for authentication

    Returns:
    ModerationResultResponse with processing status
    """
    try:
        logger.info(
            "Received moderation result",
            listing_id=result.listing_id,
            status=result.status.value,
            domain=result.domain,
            corrections=result.correction_count
        )

        # Store result for analytics
        result_id = moderation_store.add_result(result)

        # Log the moderation decision
        _log_moderation_decision(result)

        # Determine if learning should be triggered
        learning_triggered = False
        patterns_updated = 0

        # Trigger learning for rejections and corrections
        if result.status in [ModerationStatus.REJECTED, ModerationStatus.CORRECTED]:
            learning_triggered = True
            background_tasks.add_task(
                _process_moderation_for_learning,
                result
            )

        # If there are corrections, analyze them for pattern updates
        if result.corrections:
            background_tasks.add_task(
                _process_corrections_for_learning,
                result
            )
            patterns_updated = len(result.corrections)

        return ModerationResultResponse(
            success=True,
            message=f"Moderation result processed: {result.status.value}",
            result_id=result_id,
            learning_triggered=learning_triggered,
            patterns_updated=patterns_updated,
            analytics_logged=True
        )

    except Exception as e:
        logger.error(f"Error processing moderation result: {e}", exc_info=True)
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/moderation-analytics")
async def get_moderation_analytics():
    """
    Get moderation analytics summary.

    Returns aggregated statistics about moderation decisions,
    including approval rates, common rejection reasons, and
    frequently corrected fields.
    """
    try:
        analytics = moderation_store.get_analytics()
        analytics['timestamp'] = datetime.now(timezone.utc).isoformat()
        return analytics

    except Exception as e:
        logger.error(f"Error getting moderation analytics: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/moderation-analytics/{domain}")
async def get_domain_moderation_analytics(domain: str):
    """
    Get moderation analytics for a specific domain.

    Args:
    domain: The domain to get analytics for
    """
    try:
        stats = moderation_store.get_domain_stats(domain)

        total = stats.get('total', 0)
        return {
            'domain': domain,
            'total_reviews': total,
            'approved': stats.get('approved', 0),
            'rejected': stats.get('rejected', 0),
            'corrected': stats.get('corrected', 0),
            'approval_rate': stats.get('approved', 0) / total if total > 0 else 0,
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"Error getting domain analytics: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


def _log_moderation_decision(result: ModerationResultRequest):
    """Log moderation decision for observability"""
    log_data = {
        'listing_id': result.listing_id,
        'status': result.status.value,
        'domain': result.domain,
        'quality_score': result.quality_score,
        'confidence_score': result.confidence_score,
        'correction_count': result.correction_count,
        'review_duration_ms': result.review_duration_ms,
        'reviewed_at': result.reviewed_at.isoformat()
    }

    if result.status == ModerationStatus.APPROVED:
        logger.info("Listing approved", **log_data)
    elif result.status == ModerationStatus.REJECTED:
        log_data['rejection_reason'] = result.rejection_reason
        log_data['rejection_category'] = result.rejection_category
        logger.warning("Listing rejected", **log_data)
    elif result.status == ModerationStatus.CORRECTED:
        corrected_fields = [c.field_name for c in result.corrections]
        log_data['corrected_fields'] = corrected_fields
        logger.info("Listing corrected", **log_data)


async def _process_moderation_for_learning(result: ModerationResultRequest):
    """
    Background task to process moderation result for adaptive learning.

    This integrates with the adaptive learning system to:
    1. Record rejection patterns
    2. Update domain-specific learning models
    3. Generate adaptation recommendations
    """
    try:
        logger.debug(
            "Processing moderation for learning",
            listing_id=result.listing_id,
            status=result.status.value
        )

        # Import here to avoid circular dependencies
        from api.adaptive_learning import feedback_store, RejectionFeedbackRequest

        if result.status == ModerationStatus.REJECTED:
            # Convert to rejection feedback format for the learning system
            rejection_feedback = RejectionFeedbackRequest(
                reviewId=result.review_id or 0,
                extractionCaptureId=result.extraction_capture_id or 0,
                domain=result.domain,
                sourceUrl=result.source_url,
                rejectionCategory=result.rejection_category or 'unspecified',
                reviewNotes=result.notes or result.rejection_reason or '',
                affectedFields=[c.field_name for c in result.corrections],
                qualityScore=result.quality_score,
                qualityLevel='low' if result.quality_score < 50 else 'medium',
                rejectedAt=result.reviewed_at,
                reviewedByUserId=result.reviewed_by_user_id
            )

            # Add to the rejection feedback store for pattern analysis
            feedback_store.add_feedback(rejection_feedback)
            logger.info(
                "Added rejection to learning system",
                domain=result.domain,
                category=result.rejection_category
            )

    except ImportError as e:
        logger.warning(f"Adaptive learning not available: {e}")
    except Exception as e:
        logger.error(f"Error processing moderation for learning: {e}", exc_info=True)


async def _process_corrections_for_learning(result: ModerationResultRequest):
    """
    Background task to process corrections for extraction improvement.

    Analyzes corrections to:
    1. Identify selector issues (XPath/CSS)
    2. Detect data format problems
    3. Update extraction patterns
    """
    try:
        logger.debug(
            f"Processing {len(result.corrections)} corrections for learning",
            listing_id=result.listing_id,
            domain=result.domain
        )

        # Analyze correction patterns
        correction_analysis = {
            'domain': result.domain,
            'listing_id': result.listing_id,
            'total_corrections': len(result.corrections),
            'correction_types': {},
            'affected_fields': [],
            'selector_issues': [],
            'format_issues': []
        }

        for correction in result.corrections:
            # Count correction types
            type_key = correction.correction_type.value
            correction_analysis['correction_types'][type_key] = (
                correction_analysis['correction_types'].get(type_key, 0) + 1
            )

            # Track affected fields
            correction_analysis['affected_fields'].append({
                'field': correction.field_name,
                'original': correction.original_value,
                'corrected': correction.corrected_value,
                'confidence_delta': correction.confidence_after - correction.confidence_before
            })

            # Identify selector issues
            if correction.correction_type in [CorrectionType.ELEMENT_SELECTION, CorrectionType.FIELD_MAPPING]:
                correction_analysis['selector_issues'].append({
                    'field': correction.field_name,
                    'xpath': correction.xpath,
                    'css_selector': correction.css_selector
                })

            # Identify format issues
            if correction.correction_type == CorrectionType.DATA_FORMAT:
                correction_analysis['format_issues'].append({
                    'field': correction.field_name,
                    'original': correction.original_value,
                    'corrected': correction.corrected_value
                })

        logger.info(
            "Correction analysis complete",
            domain=result.domain,
            correction_types=correction_analysis['correction_types'],
            selector_issues=len(correction_analysis['selector_issues']),
            format_issues=len(correction_analysis['format_issues'])
        )

        # If significant selector issues, could trigger selector re-learning
        if len(correction_analysis['selector_issues']) >= 2:
            logger.warning(
                f"Multiple selector issues detected for {result.domain}",
                issues=correction_analysis['selector_issues']
            )
    # Could integrate with vector service for selector pattern learning here

    except Exception as e:
        logger.error(f"Error processing corrections for learning: {e}", exc_info=True)


def get_router() -> APIRouter:
    """Get the moderation webhooks router"""
    return router
