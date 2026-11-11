"""Enums + request/result dataclasses for the semantic orchestrator."""

from dataclasses import dataclass, field
from enum import Enum
from typing import Any, Dict, List, Optional


class OrchestrationMode(Enum):
    SEQUENTIAL = "sequential"      # Process operations one after another
    PARALLEL = "parallel"          # Process operations in parallel where possible
    ADAPTIVE = "adaptive"          # Dynamically choose based on context
    PIPELINE = "pipeline"          # Create processing pipeline


class OperationType(Enum):
    CLUSTERING = "clustering"
    MARKET_ANALYSIS = "market_analysis"
    RECOMMENDATIONS = "recommendations"
    ADAPTIVE_LEARNING = "adaptive_learning"
    INTELLIGENT_DECISION = "intelligent_decision"
    COMPREHENSIVE_ANALYSIS = "comprehensive_analysis"


@dataclass
class OrchestrationRequest:
    """Request for semantic intelligence orchestration"""
    operation_type: OperationType
    data: Dict[str, Any]
    config: Dict[str, Any] = field(default_factory=dict)
    run_id: int = 0
    scraper_id: int = 0
    orchestration_mode: OrchestrationMode = OrchestrationMode.SEQUENTIAL
    callback_url: Optional[str] = None


@dataclass
class OrchestrationResult:
    """Result from semantic intelligence orchestration"""
    success: bool
    operation_type: OperationType
    results: Dict[str, Any]
    processing_time_ms: float
    components_used: List[str]
    error_message: Optional[str] = None
    metadata: Dict[str, Any] = field(default_factory=dict)
