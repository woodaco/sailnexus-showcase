"""Adaptive Learning routes split package.

The legacy ``routes_insights`` sub-router has been removed — insights
are now served from the .NET side directly via the
``/api/SemanticIntelligence/learning/...`` endpoints. The package still
exposes the feedback intake + URL/cache-invalidation routers, plus the
shared models + ``feedback_store`` singleton.

Composition of the top-level ``/api/v1/adaptive-learning`` router lives
in :mod:`scraper_service.api.adaptive_learning.router`.
"""

from fastapi import APIRouter

from .models import (
    DomainLearningStatus,
    ExtractedElementFeedback,
    LearningInsightResponse,
    RejectionFeedbackRequest,
    RejectionFeedbackResponse,
)
from .store import (
    RejectionFeedbackStore,
    _feedback_lock,
    _queue_lock,
    feedback_store,
)
from .routes_feedback import receive_rejection_feedback, router as feedback_router
from .routes_url import router as url_router
from .background import (
    _MAX_RETRIES,
    _MAX_RETRY_QUEUE_SIZE,
    _calculate_category_distribution,
    _calculate_performance_metrics,
    _estimate_success_rate_before,
    _extract_features_from_patterns,
    _failed_callback_queue,
    _find_affected_fields,
    _find_common_reasons,
    _notify_backend_of_learning,
    _process_retry_queue,
    _queue_failed_callback,
    _send_learning_callback_with_retry,
    process_learning_for_domain,
)


# Top-level router previously lived in ``api/adaptive_learning_routes.py``;
# that module has been removed, so we compose the surviving sub-routers
# here and re-export the combined ``router`` for ``main.py`` to mount.
router = APIRouter(prefix="/api/v1/adaptive-learning", tags=["Adaptive Learning"])
router.include_router(feedback_router)
router.include_router(url_router)


def get_router() -> APIRouter:
    """Get the adaptive learning router."""
    return router


__all__ = [
    "ExtractedElementFeedback",
    "RejectionFeedbackRequest",
    "RejectionFeedbackResponse",
    "LearningInsightResponse",
    "DomainLearningStatus",
    "RejectionFeedbackStore",
    "feedback_store",
    "_feedback_lock",
    "_queue_lock",
    "feedback_router",
    "url_router",
    "router",
    "get_router",
    "receive_rejection_feedback",
    "process_learning_for_domain",
    "_extract_features_from_patterns",
    "_calculate_performance_metrics",
    "_find_common_reasons",
    "_find_affected_fields",
    "_calculate_category_distribution",
    "_estimate_success_rate_before",
    "_notify_backend_of_learning",
    "_send_learning_callback_with_retry",
    "_queue_failed_callback",
    "_process_retry_queue",
    "_failed_callback_queue",
    "_MAX_RETRY_QUEUE_SIZE",
    "_MAX_RETRIES",
]
