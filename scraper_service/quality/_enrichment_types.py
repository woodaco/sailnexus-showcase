"""Shared enums + dataclasses for the DataEnrichmentPipeline subsystem.

Extracted from spec_normalization.py to break the orchestrator ↔ mixin
circular import. The orchestrator and the enrichment_stages mixins both
import from this module; nothing here imports either of them.
"""

from __future__ import annotations

from dataclasses import dataclass
from dataclasses import field as dataclass_field
from datetime import datetime
from enum import Enum
from typing import Any, Dict, List, Optional


class EnrichmentStage(Enum):
    CLEANING = "cleaning"
    EXTRACTION = "extraction"
    STANDARDIZATION = "standardization"
    VALIDATION = "validation"
    ENHANCEMENT = "enhancement"
    COMPLETION = "completion"
    QUALITY_SCORING = "quality_scoring"


class EnrichmentStatus(Enum):
    SUCCESS = "success"
    WARNING = "warning"
    ERROR = "error"
    SKIPPED = "skipped"


@dataclass
class EnrichmentAction:
    """Individual enrichment action result"""
    stage: EnrichmentStage
    action: str
    status: EnrichmentStatus
    message: str
    field: Optional[str] = None
    original_value: Any = None
    new_value: Any = None
    confidence: float = 1.0
    metadata: Dict[str, Any] = dataclass_field(default_factory=dict)


@dataclass
class EnrichmentResult:
    """Complete enrichment result"""
    original_data: Dict[str, Any]
    enriched_data: Dict[str, Any]
    actions_performed: List[EnrichmentAction]
    quality_score: float
    is_valid: bool
    warnings: List[str]
    errors: List[str]
    processing_time_ms: float
    stages_completed: List[EnrichmentStage]
    timestamp: datetime = dataclass_field(default_factory=datetime.utcnow)
