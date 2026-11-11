"""Shared dataclasses + enums for the SemanticClusteringEngine subsystem.

Extracted from semantic_clustering_engine.py to break the orchestrator ↔
mixin circular import. The orchestrator and the clustering mixins both
import from this module.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime
from enum import Enum
from typing import Any, Dict, List, Optional

try:
    import numpy as np
except ImportError:  # numpy is a hard dep at runtime; the guard mirrors the engine.
    np = None  # type: ignore


class ClusteringAlgorithm(Enum):
    KMEANS = "kmeans"
    DBSCAN = "dbscan"
    HIERARCHICAL = "hierarchical"
    SEMANTIC_HYBRID = "semantic_hybrid"
    MARKET_BASED = "market_based"


class ClusterQuality(Enum):
    EXCELLENT = "excellent"      # >0.8 silhouette score
    GOOD = "good"               # >0.6 silhouette score  
    FAIR = "fair"               # >0.4 silhouette score
    POOR = "poor"               # <0.4 silhouette score


@dataclass
class ClusteringConfig:
    """Configuration for clustering operations.

    All fields are honored end-to-end: the .NET ReclusterRequest -> Python
    SemanticClusteringRequest.config -> this dataclass -> the chosen algorithm.
    The 'lying UI' defect (audit D1) is fixed at the boundaries that read this.
    """
    algorithm: ClusteringAlgorithm = ClusteringAlgorithm.SEMANTIC_HYBRID
    min_cluster_size: int = 3
    max_clusters: int = 50
    similarity_threshold: float = 0.75
    market_weight: float = 0.3
    semantic_weight: float = 0.7
    enable_outlier_detection: bool = True
    enable_quality_assessment: bool = True
    enable_real_time_updates: bool = True

    # Deterministic seed threaded into KMeans random_state, DBSCAN ordering,
    # hybrid tie-breaker, and market-based bucket iteration. Same seed + same
    # inputs <=> byte-equal cluster assignments (audit D4).
    random_seed: int = 42

    # When True, _select_optimal_algorithm picks from data characteristics.
    # When False, the engine MUST use exactly config.algorithm. The default is
    # False so admin choices in the Market Map advanced drawer aren't silently
    # overridden by heuristic selection.
    auto_select_algorithm: bool = False


@dataclass
class SemanticCluster:
    """Represents a semantic cluster of content"""
    cluster_id: str
    label: str
    algorithm_used: ClusteringAlgorithm
    member_count: int
    coherence_score: float
    centroid_embedding: List[float]
    cluster_characteristics: Dict[str, Any]
    market_indicators: Dict[str, Any]
    quality_metrics: Dict[str, float]
    created_at: datetime
    last_updated: datetime
    cluster_tags: List[str] = field(default_factory=list)
    representative_items: List[Dict[str, Any]] = field(default_factory=list)
    items: List[Dict[str, Any]] = field(default_factory=list)
    key_themes: List[str] = field(default_factory=list)
    market_category: str = ""
    average_price: float = 0.0
    average_length: float = 0.0  
    average_year: float = 0.0


@dataclass
class ClusteringResult:
    """Result of a clustering operation.

    `algorithm_used` is the requested algorithm; `algorithm_actually_used` is
    what ran (e.g. when SEMANTIC_HYBRID picks KMeans internally). Both are
    surfaced so the .NET SemanticCluster.AlgorithmUsed column records the
    actually-run sub-algorithm.
    """
    clusters: List[SemanticCluster]
    algorithm_used: str
    success: bool
    confidence_score: float
    silhouette_score: Optional[float]
    quality_score: float
    quality_grade: ClusterQuality
    outliers: List[str]
    processing_time_ms: float
    total_items_clustered: int
    cluster_distribution: Dict[str, int]
    insights: str
    algorithm_actually_used: Optional[str] = None
    preflight_metrics: Optional[Dict[str, Any]] = None


