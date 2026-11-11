"""Pydantic models for Adaptive Learning API."""

from datetime import datetime
from typing import Dict, List, Optional, Any

from pydantic import BaseModel, ConfigDict, Field


class ExtractedElementFeedback(BaseModel):
    """Feedback about a specific extracted element"""
    field_name: str = Field(alias="fieldName", min_length=1, max_length=128)
    xpath: Optional[str] = Field(default=None, max_length=2048)
    css_selector: Optional[str] = Field(None, alias="cssSelector", max_length=2048)
    extracted_value: Optional[str] = Field(None, alias="extractedValue", max_length=10_000)
    confidence: float = Field(default=0.0, ge=0.0, le=1.0)
    extraction_stage: Optional[str] = Field(None, alias="extractionStage", max_length=64)
    was_affected: bool = Field(False, alias="wasAffected")

    model_config = ConfigDict(populate_by_name=True)


class RejectionFeedbackRequest(BaseModel):
    """Structured rejection feedback from the ASP.NET backend"""
    review_id: int = Field(alias="reviewId", ge=1)
    extraction_capture_id: int = Field(alias="extractionCaptureId", ge=1)
    domain: str = Field(min_length=1, max_length=253)
    source_url: str = Field(alias="sourceUrl", min_length=1, max_length=2048)
    rejection_category: str = Field(alias="rejectionCategory", min_length=1, max_length=64)
    review_notes: str = Field(alias="reviewNotes", max_length=10_000)
    affected_fields: List[str] = Field(default_factory=list, alias="affectedFields", max_length=200)
    quality_score: float = Field(alias="qualityScore", ge=0.0, le=1.0)
    quality_level: str = Field(alias="qualityLevel", min_length=1, max_length=32)
    rejected_at: datetime = Field(alias="rejectedAt")
    reviewed_by_user_id: Optional[int] = Field(None, alias="reviewedByUserId", ge=1)
    extracted_elements: Optional[List[ExtractedElementFeedback]] = Field(None, alias="extractedElements", max_length=500)

    model_config = ConfigDict(populate_by_name=True)


class RejectionFeedbackResponse(BaseModel):
    """Response after processing rejection feedback"""
    success: bool
    message: str
    feedback_id: str
    learning_triggered: bool = False
    patterns_identified: int = 0
    rules_updated: int = 0


class LearningInsightResponse(BaseModel):
    """Learning insights and statistics"""
    total_rejections_processed: int
    rejection_patterns: Dict[str, Dict[str, int]]
    domain_accuracy_trends: Dict[str, float]
    top_failure_reasons: List[Dict[str, Any]]
    recent_adaptations: List[Dict[str, Any]]
    learning_metrics: Dict[str, float]


class DomainLearningStatus(BaseModel):
    """Learning status for a specific domain"""
    domain: str
    total_extractions: int
    total_rejections: int
    rejection_rate: float
    top_rejection_categories: List[Dict[str, Any]]
    learning_score: float
    last_learning_event: Optional[datetime]
    adaptation_rules_count: int
