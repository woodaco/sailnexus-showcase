"""Quality thresholds + tool-calling limits."""
from __future__ import annotations

from .helpers import StrictCamelModel


class QualityThresholdsConfigSchema(StrictCamelModel):
    """Quality floors for extracted content across content types."""

    sailboat_quality_threshold: float
    general_quality_threshold: float
    boat_listing_threshold: float
    yacht_listing_threshold: float
    min_confidence_score: float
    confidence_validity_threshold: float
    success_rate_threshold: float
    field_success_rate_threshold: float

    extraction_auto_approval_threshold: float
    extraction_review_threshold: float
    extraction_rejection_threshold: float

    minimum_year: int
    maximum_year: int
    min_price: float
    max_price: float
    min_length: float
    max_length: float
    required_fields: str


class ToolCallingConfigSchema(StrictCamelModel):
    """Tool-calling loop limits and vision settings."""

    is_enabled: bool
    max_iterations: int
    max_tool_calls_per_iteration: int
    max_tool_result_length: int
    """Character cap on a single tool's result content. Above this the result
    is truncated in the iteration loop before the next chat round-trip."""
    vision_max_tokens: int
    """Max response tokens for vision model calls (analyze_image, describe_image)."""
    tool_timeout_seconds: int
    rate_limit_delay_ms: int
    max_results_per_tool: int
