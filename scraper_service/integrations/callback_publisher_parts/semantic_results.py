"""Semantic batch results: analysis / market / recommendations / learning."""
from __future__ import annotations

from typing import Any, Dict, Optional

from streams.schemas import (
    LearningFeedbackPayload,
    MarketIntelligencePayload,
    RecommendationsPayload,
    SemanticAnalysisPayload,
)

from ._helpers import PUBLISH_ERRORS, _coerce_run_id, _model_dump, logger


class SemanticResultsMixin:
    """Batch result callbacks for the semantic intelligence pipeline."""

    # ── semantic (batch results) ──────────────────────────────────

    async def report_semantic_analysis_results(
        self, run_id: int, scraper_id: int, analysis_data: Any
    ) -> Optional[str]:
        try:
            d = _model_dump(analysis_data) or {}
            # analysis_data is a SemanticAnalysisCallbackRequest — clusters live
            # under analysis_results.clustering_results.clusters. Older callers
            # may pass a flat dict, so fall back to top-level lookups.
            analysis_results = (
                d.get("analysis_results")
                or d.get("AnalysisResults")
                or {}
            )
            clustering_results = (
                analysis_results.get("clustering_results")
                if isinstance(analysis_results, dict)
                else None
            ) or (
                analysis_results.get("ClusteringResults")
                if isinstance(analysis_results, dict)
                else None
            ) or {}

            clusters = (
                clustering_results.get("clusters")
                if isinstance(clustering_results, dict)
                else None
            ) or (
                clustering_results.get("Clusters")
                if isinstance(clustering_results, dict)
                else None
            ) or d.get("clusters") or d.get("Clusters") or []

            analysis_id = ""
            if isinstance(analysis_results, dict):
                analysis_id = str(
                    analysis_results.get("analysis_id")
                    or analysis_results.get("AnalysisId")
                    or ""
                )
            if not analysis_id:
                analysis_id = str(
                    d.get("analysis_id") or d.get("AnalysisId") or ""
                )

            metrics: Dict[str, Any] = {}
            if isinstance(clustering_results, dict):
                for src_key, dst_key in (
                    ("algorithm_used", "algorithm_used"),
                    ("AlgorithmUsed", "algorithm_used"),
                    ("silhouette_score", "silhouette_score"),
                    ("SilhouetteScore", "silhouette_score"),
                    ("confidence_score", "confidence_score"),
                    ("ConfidenceScore", "confidence_score"),
                    ("processing_time_ms", "processing_time_ms"),
                    ("ProcessingTimeMs", "processing_time_ms"),
                ):
                    if src_key in clustering_results and clustering_results[src_key] is not None:
                        metrics[dst_key] = clustering_results[src_key]

            insights_summary = ""
            if isinstance(analysis_results, dict):
                insights_summary = (
                    analysis_results.get("insights_summary")
                    or analysis_results.get("InsightsSummary")
                    or ""
                )
            insights: Dict[str, Any] = {}
            if insights_summary:
                insights["summary"] = insights_summary

            payload = SemanticAnalysisPayload(
                scraper_id=int(scraper_id),
                analysis_id=analysis_id,
                clusters=clusters,
                insights=insights,
                metrics=metrics,
            )
            return await self._publisher.publish_semantic_analysis(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_semantic_analysis_results failed: %s", e)
            return None

    async def report_market_intelligence_results(
        self, run_id: int, scraper_id: int, intelligence_data: Any
    ) -> Optional[str]:
        try:
            d = _model_dump(intelligence_data) or {}
            payload = MarketIntelligencePayload(
                scraper_id=int(scraper_id),
                analysis_id=str(d.get("analysis_id") or d.get("AnalysisId") or ""),
                segments=d.get("segments") or d.get("Segments") or [],
                trends=d.get("trends") or d.get("Trends") or {},
                price_distribution=(
                    d.get("price_distribution")
                    or d.get("PriceDistribution")
                    or {}
                ),
            )
            return await self._publisher.publish_market_intelligence(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_market_intelligence_results failed: %s", e)
            return None

    async def report_recommendation_results(
        self, run_id: int, scraper_id: int, recommendation_data: Any
    ) -> Optional[str]:
        try:
            d = _model_dump(recommendation_data) or {}
            payload = RecommendationsPayload(
                scraper_id=int(scraper_id),
                analysis_id=str(d.get("analysis_id") or d.get("AnalysisId") or ""),
                recommendations=(
                    d.get("recommendations")
                    or d.get("Recommendations")
                    or []
                ),
                metadata=d.get("metadata") or d.get("Metadata") or {},
            )
            return await self._publisher.publish_recommendations(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_recommendation_results failed: %s", e)
            return None

    async def report_learning_adaptation_results(
        self, run_id: int, scraper_id: int, learning_data: Any
    ) -> Optional[str]:
        try:
            d = _model_dump(learning_data) or {}
            payload = LearningFeedbackPayload(
                scraper_id=int(scraper_id),
                domain=d.get("domain") or d.get("Domain"),
                event_type=str(d.get("event_type") or d.get("EventType") or "adaptation"),
                impact_score=d.get("impact_score") or d.get("ImpactScore"),
                details=d,
            )
            return await self._publisher.publish_learning_feedback(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_learning_adaptation_results failed: %s", e)
            return None
