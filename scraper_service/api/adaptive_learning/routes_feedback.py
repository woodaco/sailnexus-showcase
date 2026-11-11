"""Rejection-feedback intake endpoints (POST /rejection-feedback)."""

from fastapi import APIRouter, BackgroundTasks, HTTPException

from .models import RejectionFeedbackRequest, RejectionFeedbackResponse
from .store import feedback_store, _feedback_lock

import structlog

logger = structlog.get_logger(__name__)
router = APIRouter()


@router.post("/rejection-feedback", response_model=RejectionFeedbackResponse)
async def receive_rejection_feedback(
    feedback: RejectionFeedbackRequest,
    background_tasks: BackgroundTasks,
):
    """
    Receive rejection feedback from the ASP.NET backend.

    This endpoint is called by the ExtractionFeedbackLearningJob whenever
    a moderator rejects an extraction. The feedback is processed to:

    1. Update domain-specific rejection statistics
    2. Identify recurring rejection patterns
    3. Generate learning events when patterns emerge
    4. Trigger adaptation rules updates

    The learning happens asynchronously to avoid blocking the API response.
    """
    try:
        logger.info(
            "Received rejection feedback",
            review_id=feedback.review_id,
            domain=feedback.domain,
            category=feedback.rejection_category
        )

        # Store feedback and get ID (protected by lock for concurrent safety)
        async with _feedback_lock:
            feedback_id = feedback_store.add_feedback(feedback)

            # Check if we have enough data to trigger learning
            patterns_count = len(feedback_store.patterns.get(
                f"{feedback.domain}:{feedback.rejection_category}", []
            ))

        # Trigger background learning if we have enough patterns
        learning_triggered = patterns_count >= 3

        if learning_triggered:
            from .background import process_learning_for_domain
            background_tasks.add_task(
                process_learning_for_domain,
                feedback.domain,
                feedback.rejection_category
            )

        return RejectionFeedbackResponse(
            success=True,
            message="Rejection feedback received and stored",
            feedback_id=feedback_id,
            learning_triggered=learning_triggered,
            patterns_identified=patterns_count,
            rules_updated=0  # Will be updated by background task
        )

    except Exception as e:
        logger.error(f"Error processing rejection feedback: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")
