"""ExtractionResult dataclass + pipeline-level exceptions.

Split out of :mod:`extraction_pipeline.pipeline`. Re-exported by the
pipeline module so existing
``from extraction_pipeline.pipeline import ExtractionResult`` imports
keep working.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Optional


@dataclass
class ExtractionResult:
    """Outcome of a single ``ExtractionPipeline.extract`` call.

    Fields are deliberately flat — the orchestrator and downstream
    persistence layer (.NET ``BoatListing`` writer) read this dataclass
    directly. Replaces the old ``ExtractionResult`` from
    ``extraction/llm_processor.py:163``, with the metrics blob folded
    into top-level fields.

    Telemetry fields (``model_used`` through ``budget_snapshot``) are
    populated by the transport layer and are consumed by the Model
    Comparison Lab — legacy callers can ignore them.
    """

    success: bool
    extracted_data: Optional[dict[str, Any]]
    quality_score: float
    template_key: str
    content_was_truncated: bool
    validation_errors: list[str] = field(default_factory=list)
    pre_hook_data: Optional[dict[str, Any]] = None
    tokens_used: Optional[int] = None
    error: Optional[str] = None

    # ── telemetry (Phase 2) ──────────────────────────────────────
    model_used: Optional[str] = None
    server_url: Optional[str] = None
    provider_id: Optional[int] = None
    prompt_tokens: Optional[int] = None
    completion_tokens: Optional[int] = None
    latency_ms: Optional[int] = None
    llm_latency_ms: Optional[int] = None
    queue_wait_ms: Optional[int] = None
    estimated_cost_usd: Optional[float] = None
    raw_llm_response: Optional[dict[str, Any]] = None
    budget_snapshot: Optional[dict[str, Any]] = None
    error_kind: Optional[str] = None


class ExtractionPipelineError(RuntimeError):
    """Raised when the pipeline cannot start (config missing, template
    not found, token budget unsatisfiable, etc.). Distinct from a
    per-request failure (which is reported via
    ``ExtractionResult.success == False``).
    """
