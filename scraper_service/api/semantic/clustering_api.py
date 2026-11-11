"""Clustering endpoints carved out of semantic_api.py.

Sub-router carries no prefix; orchestrator mounts it at /api/v1/semantic.
"""
from datetime import datetime, timezone
from decimal import Decimal

from fastapi import APIRouter, HTTPException, BackgroundTasks

from models import (
    SemanticAnalysisCallbackRequest,
    RepresentativeItemDto, ClusterResultDto, ClusterItemDto, ClusteringResultsDto,
    AnalysisExecutionMetadataDto, AnalysisResultsDto,
)
from semantic import ClusteringConfig
from semantic._clustering_types import ClusteringAlgorithm
from semantic.clustering.preflight import run_preflight

from . import _shared
from ._shared import (
    logger,
    _is_valid_run_id,
    _analysis_progress,
    _running_analyses,
    aspnet_client,
    SemanticClusteringRequest,
    SemanticAnalysisResponse,
    BoatClusteringRequest,
    prepare_boat_data_for_clustering,
)

router = APIRouter()

@router.post("/cluster-boats", response_model=SemanticAnalysisResponse)
async def cluster_boat_listings(
    request: BoatClusteringRequest,
    background_tasks: BackgroundTasks
):
    """
    Cluster actual scraped boat listings using semantic analysis.
    This endpoint receives REAL boat data and clusters it.
    """
    
    # Ensure components are initialized
    if not await _shared.ensure_components_initialized():
        raise HTTPException(
            status_code=503,
            detail="Semantic intelligence components not available"
        )
    
    # Convert scraped boats to content items format
    content_items = prepare_boat_data_for_clustering(request.scraped_boats)
    
    if not content_items:
        raise HTTPException(
            status_code=400,
            detail="No valid boat data provided for clustering"
        )
    
    logger.info(f"Clustering {len(content_items)} actual boat listings (run {request.run_id})")
    
    # Create request for clustering
    clustering_request = SemanticClusteringRequest(
        run_id=request.run_id,
        scraper_id=request.scraper_id,
        content_items=content_items,
        config={
            'min_cluster_size': 3,
            'max_clusters': 20,
            'similarity_threshold': 0.7
        }
    )
    
    analysis_id = f"boats_{request.run_id}_{request.scraper_id}"
    
    # Start clustering in background
    background_tasks.add_task(
        execute_semantic_clustering,
        analysis_id,
        clustering_request
    )
    
    return SemanticAnalysisResponse(
        success=True,
        analysis_id=analysis_id,
        message=f"Started clustering {len(content_items)} boat listings",
        results_summary={
            "total_boats": len(request.scraped_boats),
            "valid_boats": len(content_items),
            "data_fields": list(content_items[0].keys()) if content_items else []
        }
    )

@router.post("/cluster-content", response_model=SemanticAnalysisResponse)
async def cluster_content_semantically(
    request: SemanticClusteringRequest,
    background_tasks: BackgroundTasks
):
    """
    Perform semantic content clustering using advanced ML algorithms.
    Clusters content items by semantic similarity and market patterns.
    """
    
    # Ensure components are initialized with vector service
    if not await _shared.ensure_components_initialized():
        raise HTTPException(
            status_code=503,
            detail="Semantic intelligence components not available"
        )
    
    if not _shared.semantic_clustering_engine:
        raise HTTPException(
            status_code=503,
            detail="Semantic clustering engine not available"
        )
    
    analysis_id = f"cluster_{request.run_id}_{request.scraper_id}"
    
    try:
        logger.info(f"Starting semantic clustering for {len(request.content_items)} items (run {request.run_id})")
        
        # Start clustering in background task
        background_tasks.add_task(
            execute_semantic_clustering,
            analysis_id,
            request
        )
        
        return SemanticAnalysisResponse(
            success=True,
            analysis_id=analysis_id,
            message=f"Semantic clustering started for {len(request.content_items)} items",
            results_summary={
                "items_to_cluster": len(request.content_items),
                "clustering_algorithms": ["kmeans", "dbscan", "hierarchical", "semantic_hybrid"]
            }
        )
        
    except Exception as e:
        logger.error(f"Failed to start semantic clustering: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

def _parse_algorithm(value, default):
    """Parse the wire-string algorithm name into the ClusteringAlgorithm enum.

    Returns `default` when value is None, empty, or unrecognized. Used to
    distinguish "caller didn't specify" (let the engine pick) from "caller
    explicitly named an algorithm" (honor it exactly — audit D1).
    """
    if value is None or value == "":
        return default
    if isinstance(value, ClusteringAlgorithm):
        return value
    try:
        return ClusteringAlgorithm(str(value).strip().lower())
    except ValueError:
        logger.warning("Unrecognized clustering algorithm %r, falling back to %s", value, default)
        return default


async def execute_semantic_clustering(analysis_id: str, request: SemanticClusteringRequest):
    """Execute semantic clustering analysis"""
    _analysis_progress[analysis_id] = {"stage": "initializing", "percent": 0, "message": "Preparing clustering configuration"}

    try:
        _analysis_progress[analysis_id] = {"stage": "configuring", "percent": 10, "message": "Initializing clustering configuration"}
        # Initialize clustering configuration from the request.
        # Every field on ClusteringConfig is read from request.config when
        # provided — silent defaults are the audit-D1 bug ("the UI lies").
        # Fields the admin advanced drawer doesn't expose still get sensible
        # defaults from the dataclass.
        cfg = request.config or {}
        clustering_config = ClusteringConfig(
            algorithm=_parse_algorithm(cfg.get('algorithm'), default=ClusteringAlgorithm.SEMANTIC_HYBRID),
            min_cluster_size=int(cfg.get('min_cluster_size', 3)),
            max_clusters=int(cfg.get('max_clusters', 50)),
            similarity_threshold=float(cfg.get('similarity_threshold', 0.75)),
            semantic_weight=float(cfg.get('semantic_weight', 0.7)),
            market_weight=float(cfg.get('market_weight', 0.3)),
            enable_outlier_detection=bool(cfg.get('enable_outlier_detection', True)),
            enable_quality_assessment=bool(cfg.get('enable_quality_assessment', True)),
            enable_real_time_updates=bool(cfg.get('enable_real_time_updates', True)),
            random_seed=int(cfg.get('random_seed', 42)),
            # When the caller explicitly named an algorithm, do NOT let the engine
            # heuristic override it. SEMANTIC_HYBRID is the "let the engine pick"
            # signal.
            auto_select_algorithm=(_parse_algorithm(cfg.get('algorithm'), default=None) is None),
        )
        logger.info(
            "Clustering config resolved: algorithm=%s min=%d max=%d threshold=%.2f sem_w=%.2f mkt_w=%.2f seed=%d auto=%s",
            clustering_config.algorithm.value,
            clustering_config.min_cluster_size,
            clustering_config.max_clusters,
            clustering_config.similarity_threshold,
            clustering_config.semantic_weight,
            clustering_config.market_weight,
            clustering_config.random_seed,
            clustering_config.auto_select_algorithm,
        )

        # Data-quality preflight (audit D6/D7): drop zero-price/zero-length
        # poisoning rows, cap absurd outliers at the 99.5th percentile, dedup
        # repeats. Metrics ride along in the result envelope so admins can see
        # exactly what was filtered.
        _analysis_progress[analysis_id] = {"stage": "preflight", "percent": 20, "message": "Validating input data"}
        filtered_items, preflight_metrics = run_preflight(request.content_items)
        logger.info(
            "Preflight: %d -> %d items (dropped_price=%d dropped_length=%d dedup=%d cap=$%.0f capped=%d)",
            preflight_metrics.input_count, preflight_metrics.output_count,
            preflight_metrics.dropped_missing_price, preflight_metrics.dropped_missing_length,
            preflight_metrics.dropped_dedup, preflight_metrics.price_cap_used,
            preflight_metrics.price_cap_applied_count,
        )

        # Perform clustering on the filtered set
        _analysis_progress[analysis_id] = {"stage": "clustering", "percent": 30, "message": "Running semantic clustering algorithm"}
        clustering_result = await _shared.semantic_clustering_engine.cluster_content_semantically(
            filtered_items, clustering_config
        )
        # Attach preflight metrics so they surface in the result envelope.
        if hasattr(clustering_result, 'preflight_metrics'):
            clustering_result.preflight_metrics = preflight_metrics.to_dict()

        _analysis_progress[analysis_id] = {"stage": "building_results", "percent": 70, "message": "Building result DTOs"}
        # Create DTO structures that EXACTLY match what backend expects
        cluster_dtos = []
        for cluster in clustering_result.clusters:
            # Representative items (legacy v1 path — kept for backwards compat)
            rep_items_dto = []
            for item in (cluster.representative_items or [])[:3]:
                rep_item_dto = RepresentativeItemDto(
                    item_id=str(item.get('id', '')),
                    title=item.get('title', ''),
                    similarity_score=Decimal(str(item.get('score', 0.0))),
                    properties={
                        "make": str(item.get('make', '')),
                        "model": str(item.get('model', '')),
                        "year": str(item.get('year', '')),
                        "price": str(item.get('price', ''))
                    }
                )
                rep_items_dto.append(rep_item_dto)

            # Full cluster membership (v2). Includes every item with its id,
            # similarity, price (so .NET can compute PriceResidual without a
            # join), and an is_representative flag flipped on the top-N picks.
            cluster_items_dto = []
            representative_ids = {str(it.get('id', '')) for it in (cluster.representative_items or [])}
            cluster_prices = []
            for item in (cluster.items or []):
                item_id = str(item.get('id', ''))
                price_val = item.get('price') or item.get('asking_price')
                price_dec = None
                if price_val not in (None, ''):
                    try:
                        price_dec = Decimal(str(price_val))
                        cluster_prices.append(float(price_val))
                    except (ValueError, TypeError):
                        price_dec = None
                cluster_items_dto.append(ClusterItemDto(
                    item_id=item_id,
                    title=str(item.get('title') or ''),
                    similarity_score=Decimal(str(item.get('similarity_score', item.get('score', 0.0)))),
                    price=price_dec,
                    is_representative=(item_id in representative_ids),
                ))

            # Per-cluster price percentiles (cached so the Market Map renders
            # the price-distribution histogram without an EF aggregation).
            cluster_prices.sort()
            def _pct(p: float) -> Decimal | None:
                if not cluster_prices:
                    return None
                rank = (p / 100.0) * (len(cluster_prices) - 1)
                lo = int(rank)
                hi = min(lo + 1, len(cluster_prices) - 1)
                frac = rank - lo
                return Decimal(str(cluster_prices[lo] * (1 - frac) + cluster_prices[hi] * frac))

            cluster_dto = ClusterResultDto(
                cluster_id=cluster.cluster_id,
                label=cluster.label,
                size=len(cluster.items) if hasattr(cluster, 'items') else len(cluster_items_dto),
                centroid_features={
                    "average_price": Decimal(str(getattr(cluster, 'average_price', 0.0))),
                    "average_length": Decimal(str(getattr(cluster, 'average_length', 0.0))),
                    "average_year": Decimal(str(getattr(cluster, 'average_year', 0.0)))
                },
                coherence_score=Decimal(str(cluster.coherence_score)),
                representative_items=rep_items_dto,
                items=cluster_items_dto,
                key_themes=getattr(cluster, 'key_themes', []),
                market_category=getattr(cluster, 'market_category', ""),
                silhouette_score=(
                    Decimal(str(clustering_result.silhouette_score))
                    if clustering_result.silhouette_score is not None else None
                ),
                algorithm_used=(
                    getattr(clustering_result, 'algorithm_actually_used', None)
                    or clustering_result.algorithm_used
                ),
                centroid_price_p10=_pct(10),
                centroid_price_p50=_pct(50),
                centroid_price_p90=_pct(90),
            )
            cluster_dtos.append(cluster_dto)
        
        # Create clustering results DTO
        clustering_results_dto = ClusteringResultsDto(
            success=clustering_result.success,
            clusters_found=len(clustering_result.clusters),
            algorithm_used=clustering_result.algorithm_used,
            silhouette_score=Decimal(str(clustering_result.silhouette_score or 0.0)),
            clusters=cluster_dtos,
            insights=(
                [clustering_result.insights]
                if isinstance(clustering_result.insights, str) and clustering_result.insights
                else (clustering_result.insights or [])
            ),
            confidence_score=Decimal(str(clustering_result.confidence_score)),
            processing_time_ms=int(round(clustering_result.processing_time_ms or 0))
        )
        
        # Create execution metadata
        start_time = datetime.now(timezone.utc)
        metadata_dto = AnalysisExecutionMetadataDto(
            start_time=start_time.isoformat(),
            end_time=datetime.now(timezone.utc).isoformat(),
            execution_environment="python_semantic_service",
            version="1.0.0",
            system_info={
                "python_version": "3.8+",
                "service": "semantic_clustering_engine"
            },
            processing_steps=["clustering", "analysis", "callback"],
            performance_metrics={
                "confidence_score": Decimal(str(clustering_result.confidence_score)),
                "silhouette_score": Decimal(str(clustering_result.silhouette_score or 0.0))
            }
        )

        # Create analysis results DTO
        analysis_results_dto = AnalysisResultsDto(
            analysis_id=analysis_id,
            analysis_type="clustering",
            success=True,
            confidence_score=Decimal(str(clustering_result.confidence_score)),
            processing_time_ms=int(round(clustering_result.processing_time_ms or 0)),
            components_used=["semantic_clustering_engine"],
            # ClusteringResult.insights is already a human-readable string
            # (_clustering_types.ClusteringResult.insights: str). Joining it
            # treated the string as an iterable of chars and exploded it into
            # "I; d; e; n; ..." in the Analytics "Market Analysis" cards.
            insights_summary=clustering_result.insights or "",
            clustering_results=clustering_results_dto,
            metadata=metadata_dto
        )
        
        # Create callback request that matches backend DTO
        callback_request = SemanticAnalysisCallbackRequest(
            run_id=request.run_id,
            scraper_id=request.scraper_id,
            analysis_results=analysis_results_dto,
            timestamp=datetime.now(timezone.utc).isoformat(),
            success=True
        )
        
        # Send callback to ASP.NET (only if run_id is valid)
        _analysis_progress[analysis_id] = {"stage": "callback", "percent": 90, "message": "Sending results to backend"}
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_semantic_analysis_results(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                analysis_data=callback_request
            )
        else:
            logger.warning(f"Skipping semantic clustering callback: invalid run_id={request.run_id}")

        _analysis_progress[analysis_id] = {"stage": "completed", "percent": 100, "message": f"Clustering completed: {len(clustering_result.clusters)} clusters found"}
        _running_analyses.pop(analysis_id, None)
        logger.info(f"Semantic clustering completed: {len(clustering_result.clusters)} clusters found")

    except Exception as e:
        logger.error(f"Semantic clustering execution failed: {e}")
        _analysis_progress[analysis_id] = {"stage": "failed", "percent": 0, "message": f"Clustering failed: {str(e)}"}
        _running_analyses.pop(analysis_id, None)
        # Report failure to ASP.NET (only if run_id is valid)
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_scraping_failed(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                error=f"Semantic clustering failed: {str(e)}"
            )
