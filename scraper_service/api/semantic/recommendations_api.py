"""Recommendations, adaptive learning, personalization, data export/backup/
restore, and batch-analysis endpoints carved out of semantic_api.py.

Sub-router carries no prefix; orchestrator mounts it at /api/v1/semantic.
"""
import json
from pathlib import Path
from typing import Dict, Any, List, Optional
from datetime import datetime, timezone
import uuid

from fastapi import APIRouter, HTTPException, BackgroundTasks
from fastapi.responses import JSONResponse
from pydantic import BaseModel, Field

from models import (
    RecommendationCallbackData, LearningCallbackData,
    SemanticRecommendationResultData, AdaptiveLearningResultData,
    SemanticRecommendationItemData, LearningRecommendationData,
)
from semantic import (
    RecommendationRequest as EngineRecommendationRequest,
    RecommendationType,
    SearchContext,
)

from . import _shared
from ._shared import (
    logger,
    sanitize_for_json,
    _is_valid_run_id,
    _analysis_progress,
    _running_analyses,
    aspnet_client,
    RecommendationRequest,
    AdaptiveLearningRequest,
    SemanticAnalysisResponse,
    SemanticClusteringRequest,
    MarketAnalysisRequest,
)
from .clustering_api import execute_semantic_clustering
from .market_api import execute_market_intelligence_analysis

router = APIRouter()

@router.post("/generate-recommendations", response_model=SemanticAnalysisResponse)
async def generate_recommendations(
    request: RecommendationRequest,
    background_tasks: BackgroundTasks
):
    """
    Generate intelligent boat recommendations using semantic analysis.
    Provides personalized recommendations based on user preferences and market intelligence.
    """
    
    if not _shared.semantic_search_engine:
        raise HTTPException(
            status_code=503,
            detail="Semantic search & recommendation engine not available"
        )
    
    analysis_id = f"recommendations_{request.run_id}_{request.scraper_id}"
    
    try:
        logger.info(f"Starting recommendation generation (run {request.run_id})")
        
        # Start recommendation generation in background task
        background_tasks.add_task(
            execute_recommendation_generation,
            analysis_id,
            request
        )
        
        return SemanticAnalysisResponse(
            success=True,
            analysis_id=analysis_id,
            message="Recommendation generation started",
            results_summary={
                "recommendation_type": request.recommendation_type,
                "max_recommendations": request.max_recommendations,
                "context": request.context
            }
        )
        
    except Exception as e:
        logger.error(f"Failed to start recommendation generation: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

async def execute_recommendation_generation(analysis_id: str, request: RecommendationRequest):
    """Execute recommendation generation"""
    _analysis_progress[analysis_id] = {"stage": "initializing", "percent": 0, "message": "Starting recommendation generation"}

    try:
        _analysis_progress[analysis_id] = {"stage": "preparing", "percent": 10, "message": "Preparing recommendation request"}
        # Create engine recommendation request (engine dataclass, not the API Pydantic model)
        rec_request = EngineRecommendationRequest(
            user_preferences=request.user_preferences,
            recommendation_type=RecommendationType(request.recommendation_type),
            context=SearchContext(request.context),
            max_recommendations=request.max_recommendations
        )
        
        # Generate recommendations
        _analysis_progress[analysis_id] = {"stage": "generating", "percent": 30, "message": "Generating AI recommendations"}
        recommendations = await _shared.semantic_search_engine.get_recommendations(rec_request)
        
        # Prepare strongly-typed callback data using correct model classes
        recommendations_data = [
            SemanticRecommendationItemData(
                item_id=rec.item_id,
                boat_data_json=json.dumps(rec.boat_data) if hasattr(rec, 'boat_data') else None,
                similarity_score=rec.similarity_score if hasattr(rec, 'similarity_score') else 0.0,
                relevance_score=rec.relevance_score if hasattr(rec, 'relevance_score') else 0.0,
                investment_score=rec.investment_score if hasattr(rec, 'investment_score') else None,
                recommendation_reasons=rec.recommendation_reasons if hasattr(rec, 'recommendation_reasons') else []
            )
            for rec in recommendations.recommendations
        ]

        recommendation_result_data = SemanticRecommendationResultData(
            recommendation_type=recommendations.recommendation_type.value if hasattr(recommendations.recommendation_type, 'value') else str(recommendations.recommendation_type),
            confidence_score=recommendations.confidence_score if hasattr(recommendations, 'confidence_score') else 0.0,
            total_recommendations=len(recommendations.recommendations),
            explanation=recommendations.explanation if hasattr(recommendations, 'explanation') else "",
            recommendation_items=recommendations_data,
            personalization_factors=recommendations.personalization_factors if hasattr(recommendations, 'personalization_factors') else None,
            market_context=recommendations.market_context if hasattr(recommendations, 'market_context') else None
        )
        
        callback_data = RecommendationCallbackData(
            analysis_id=analysis_id,
            analysis_type="recommendations",
            success=True,
            recommendation_result=recommendation_result_data,
            timestamp=datetime.now(timezone.utc).isoformat()
        )
        
        # Send callback to ASP.NET (only if run_id is valid)
        _analysis_progress[analysis_id] = {"stage": "callback", "percent": 90, "message": "Sending recommendation results to backend"}
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_recommendation_results(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                recommendation_data=callback_data
            )
        else:
            logger.warning(f"Skipping recommendation callback: invalid run_id={request.run_id}")

        _analysis_progress[analysis_id] = {"stage": "completed", "percent": 100, "message": f"Recommendation generation completed: {len(recommendations.recommendations)} recommendations"}
        _running_analyses.pop(analysis_id, None)
        logger.info(f"Recommendation generation completed: {len(recommendations.recommendations)} recommendations")

    except Exception as e:
        logger.error(f"Recommendation generation execution failed: {e}")
        _analysis_progress[analysis_id] = {"stage": "failed", "percent": 0, "message": f"Recommendation generation failed: {str(e)}"}
        _running_analyses.pop(analysis_id, None)
        # Report failure to ASP.NET (only if run_id is valid)
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_scraping_failed(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                error=f"Recommendation generation failed: {str(e)}"
            )

# Adaptive Learning Endpoints

@router.post("/adaptive-learning", response_model=SemanticAnalysisResponse)
async def perform_adaptive_learning(
    request: AdaptiveLearningRequest,
    background_tasks: BackgroundTasks
):
    """
    Perform adaptive learning to improve scraping performance.
    Learn from session data and outcomes to enhance future operations.
    """
    
    if not _shared.learning_system:
        raise HTTPException(
            status_code=503,
            detail="Adaptive learning system not available"
        )
    
    analysis_id = f"learning_{request.run_id}_{request.scraper_id}"
    
    try:
        logger.info(f"Starting adaptive learning analysis (run {request.run_id})")
        
        # Start learning in background task
        background_tasks.add_task(
            execute_adaptive_learning,
            analysis_id,
            request
        )
        
        return SemanticAnalysisResponse(
            success=True,
            analysis_id=analysis_id,
            message="Adaptive learning started",
            results_summary={
                "session_data_points": len(request.session_data),
                "performance_metrics": list(request.performance_metrics.keys())
            }
        )
        
    except Exception as e:
        logger.error(f"Failed to start adaptive learning: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

async def execute_adaptive_learning(analysis_id: str, request: AdaptiveLearningRequest):
    """Execute adaptive learning"""
    _analysis_progress[analysis_id] = {"stage": "initializing", "percent": 0, "message": "Starting adaptive learning"}

    try:
        # Perform learning from scraping session
        _analysis_progress[analysis_id] = {"stage": "learning", "percent": 25, "message": "Learning from scraping session"}
        learning_results = await _shared.learning_system.learn_from_scraping_session(
            request.session_data,
            request.outcomes,
            request.performance_metrics
        )
        
        # Prepare strongly-typed callback data using correct model class
        learning_result_data = AdaptiveLearningResultData(
            learning_event_id=learning_results.get("learning_event_id", f"learning_{analysis_id}"),
            learning_value=learning_results.get("learning_value", 0.0),
            new_rules_created=learning_results.get("new_rules_created", 0),
            adaptations_applied=learning_results.get("adaptations_applied", 0),
            performance_improvement=learning_results.get("performance_improvement", 0.0),
            patterns_discovered=learning_results.get("patterns_discovered", 0),
            model_updates=learning_results.get("model_updates", 0),
            confidence_score=learning_results.get("confidence_score", 0.0),
            adaptations=[],  # Will be populated from learning_results if available
            outcomes=[],
            performance_metrics=None,
            recommendations=[
                LearningRecommendationData(
                    recommendation_type="optimization",
                    recommendation=rec if isinstance(rec, str) else rec.get("recommendation", ""),
                    priority="medium",
                    expected_benefit=None
                )
                for rec in learning_results.get("recommendations", [])
            ]
        )
        
        callback_data = LearningCallbackData(
            analysis_id=analysis_id,
            analysis_type="adaptive_learning",
            success=True,
            learning_result=learning_result_data,
            timestamp=datetime.now(timezone.utc).isoformat()
        )
        
        # Send callback to ASP.NET (only if run_id is valid)
        _analysis_progress[analysis_id] = {"stage": "callback", "percent": 90, "message": "Sending learning results to backend"}
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_learning_adaptation_results(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                learning_data=callback_data
            )
        else:
            logger.warning(f"Skipping adaptive learning callback: invalid run_id={request.run_id}")

        _analysis_progress[analysis_id] = {"stage": "completed", "percent": 100, "message": f"Adaptive learning completed: value={learning_results.get('learning_value', 0.0):.3f}"}
        _running_analyses.pop(analysis_id, None)
        logger.info(f"Adaptive learning completed: value={learning_results.get('learning_value', 0.0):.3f}")

    except Exception as e:
        logger.error(f"Adaptive learning execution failed: {e}")
        _analysis_progress[analysis_id] = {"stage": "failed", "percent": 0, "message": f"Adaptive learning failed: {str(e)}"}
        _running_analyses.pop(analysis_id, None)
        # Report failure to ASP.NET (only if run_id is valid)
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_scraping_failed(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                error=f"Adaptive learning failed: {str(e)}"
            )


class PersonalizedRecommendationRequest(BaseModel):
    """Request for personalized recommendations - matches C# client POST body"""
    user_id: Optional[str] = Field(None, min_length=1, max_length=128, description="User ID for personalization")
    context: str = Field("buyer", min_length=1, max_length=32, description="User context (buyer, seller, investor)")
    max_results: int = Field(10, ge=1, le=200, description="Maximum recommendations to return")
    filters: Optional[Dict[str, Any]] = Field(None, description="Filter criteria")


@router.post("/personalized-recommendations")
async def get_personalized_recommendations(request: PersonalizedRecommendationRequest):
    """
    Get personalized boat recommendations for a user.
    Called by C# client (POST) to display personalized suggestion cards.
    """
    # Extract values from request body
    user_id = request.user_id
    context = request.context
    max_results = request.max_results
    filter_criteria = request.filters or {}
    try:
        # Ensure components are initialized
        if not await _shared.ensure_components_initialized():
            return JSONResponse(content={
                "success": False,
                "message": "Semantic components not initialized",
                "recommendations": []
            })

        recommendations_response = {
            "success": True,
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "user_id": user_id,
            "context": context,
            "recommendations": [],
            "personalization_applied": user_id is not None,
            "total_available": 0
        }

        if _shared.semantic_search_engine:
            try:
                # filter_criteria is already parsed from request body (no JSON string parsing needed)

                # Create a recommendation request
                from semantic import RecommendationRequest as SemanticRecRequest, RecommendationType, SearchContext

                rec_request = SemanticRecRequest(
                    user_preferences=filter_criteria,
                    recommendation_type=RecommendationType.PERSONALIZED if user_id else RecommendationType.GENERAL,
                    context=SearchContext(context),
                    max_recommendations=max_results
                )

                # Get recommendations from the engine
                recommendations = await _shared.semantic_search_engine.get_recommendations(rec_request)

                # Format recommendations for frontend
                for i, rec in enumerate(recommendations.recommendations if hasattr(recommendations, 'recommendations') else []):
                    rec_item = {
                        "rank": i + 1,
                        "item_id": rec.item_id if hasattr(rec, 'item_id') else str(i),
                        "similarity_score": rec.similarity_score if hasattr(rec, 'similarity_score') else 0.0,
                        "relevance_score": rec.relevance_score if hasattr(rec, 'relevance_score') else 0.0,
                        "investment_score": rec.investment_score if hasattr(rec, 'investment_score') else None,
                        "recommendation_reasons": rec.recommendation_reasons if hasattr(rec, 'recommendation_reasons') else [],
                        "boat_data": rec.boat_data if hasattr(rec, 'boat_data') else {}
                    }
                    recommendations_response["recommendations"].append(rec_item)

                recommendations_response["total_available"] = len(recommendations_response["recommendations"])
                recommendations_response["confidence_score"] = recommendations.confidence_score if hasattr(recommendations, 'confidence_score') else 0.0

            except Exception as e:
                logger.debug(f"Could not get personalized recommendations: {e}")
                recommendations_response["error"] = str(e)
                # Return empty recommendations on error
                recommendations_response["recommendations"] = []

        return JSONResponse(content=recommendations_response)

    except Exception as e:
        logger.error(f"Failed to get personalized recommendations: {e}")
        return JSONResponse(
            status_code=500,
            content={"success": False, "error": str(e), "recommendations": []}
        )


# User Interaction Tracking Endpoint (CRITICAL - Closes the feedback loop)

class TrackInteractionRequest(BaseModel):
    """Request for tracking user interactions with recommendations"""
    user_id: str = Field(min_length=1, max_length=128, description="User ID (ASP.NET Identity ID)")
    interaction_type: str = Field(min_length=1, max_length=64, description="Type: recommendation_click, recommendation_like, etc.")
    interaction_data: Dict[str, Any] = Field(default_factory=dict)
    timestamp: Optional[str] = Field(default=None, max_length=64)


@router.post("/track-interaction")
async def track_user_interaction(request: TrackInteractionRequest):
    """
    Track user interaction for recommendation learning.
    Called by ASP.NET FeedbackLearningJob to send feedback to Python.

    This endpoint is CRITICAL for closing the adaptive learning feedback loop.
    Without it, the system cannot learn from user interactions with recommendations.

    Supported interaction types:
    - recommendation_click: User clicked on a recommendation
    - recommendation_like: User liked a recommendation
    - recommendation_view: User viewed a recommendation
    - recommendation_impression: Recommendation was shown
    - recommendation_positive_feedback: Explicit positive feedback
    - recommendation_negative_feedback: Explicit negative feedback
    - recommendation_neutral_feedback: Neutral feedback
    - feedback_pattern_analysis: System-generated pattern analysis
    """
    try:
        # Ensure components are initialized
        if not await _shared.ensure_components_initialized():
            raise HTTPException(
                status_code=503,
                detail="Semantic intelligence components not available"
            )

        if not _shared.semantic_search_engine:
            raise HTTPException(
                status_code=503,
                detail="Semantic search engine not available"
            )

        logger.info(
            f"Tracking interaction for user {request.user_id}: {request.interaction_type}"
        )

        # Process the interaction through the search engine's learning system
        await _shared.semantic_search_engine.track_user_interaction(
            user_id=request.user_id,
            interaction_type=request.interaction_type,
            interaction_data=request.interaction_data
        )

        # Also send to adaptive learning system if available
        learning_applied = False
        if _shared.learning_system:
            try:
                await _shared.learning_system.record_interaction(
                    user_id=request.user_id,
                    interaction_type=request.interaction_type,
                    interaction_data=request.interaction_data
                )
                learning_applied = True
            except Exception as e:
                logger.debug(f"Adaptive learning system recording failed (non-critical): {e}")

        return JSONResponse(content={
            "success": True,
            "message": "Interaction tracked successfully",
            "learning_applied": learning_applied,
            "user_id": request.user_id,
            "interaction_type": request.interaction_type,
            "timestamp": datetime.now(timezone.utc).isoformat()
        })

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Failed to track interaction: {e}", exc_info=True)
        raise HTTPException(status_code=500, detail="Internal server error")


# Data Export, Backup, and Restore Endpoints

class ExportDataRequest(BaseModel):
    """Request model for exporting semantic analysis data"""
    fromDate: Optional[str] = Field(default=None, max_length=64, description="ISO date string - start of export range")
    toDate: Optional[str] = Field(default=None, max_length=64, description="ISO date string - end of export range")
    analysisTypes: Optional[List[str]] = Field(default=None, max_length=50, description="Filter by analysis types")
    format: str = Field(default="json", pattern=r"^(json|csv)$", description="Export format: json or csv")


class BackupDataRequest(BaseModel):
    """Request model for creating a full semantic data backup"""
    backupLocation: str = Field(default="./backups", min_length=1, max_length=1024, description="Directory to store the backup")


class RestoreDataRequest(BaseModel):
    """Request model for restoring from a semantic data backup"""
    backupLocation: str = Field(min_length=1, max_length=1024, description="Path to the backup directory to restore from")


@router.post("/export-data")
async def export_semantic_data(request: ExportDataRequest):
    """
    Export semantic analysis data for a date range.

    Exports vector collection data and analysis metadata. When fromDate/toDate
    are provided, only points whose payload contains a created_at or timestamp
    within the range are included.

    Returns a JSON payload containing collection exports and metadata.
    """
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if not vector_service or not vector_service.is_initialized:
            raise HTTPException(status_code=503, detail="Vector service not initialized")

        from_dt = None
        to_dt = None
        if request.fromDate:
            try:
                from_dt = datetime.fromisoformat(request.fromDate.replace("Z", "+00:00"))
            except ValueError:
                raise HTTPException(status_code=400, detail=f"Invalid fromDate format: {request.fromDate}")
        if request.toDate:
            try:
                to_dt = datetime.fromisoformat(request.toDate.replace("Z", "+00:00"))
            except ValueError:
                raise HTTPException(status_code=400, detail=f"Invalid toDate format: {request.toDate}")

        # Determine which collections to export
        collections_to_export = list(vector_service.collections.values())
        if request.analysisTypes:
            # Filter to collections matching requested analysis types
            type_to_collection = {
                "clustering": "sailboat_listings_embeddings",
                "embeddings": "sailboat_listings_embeddings",
                "specifications": "boat_specs_embeddings",
                "content": "website_content_embeddings",
                "patterns": "url_patterns_embeddings",
                "extraction": "extraction_patterns_embeddings",
            }
            filtered = set()
            for analysis_type in request.analysisTypes:
                key = analysis_type.lower().replace("-", "_").replace(" ", "_")
                if key in type_to_collection:
                    filtered.add(type_to_collection[key])
                else:
                    # Include all if unknown type requested
                    filtered.update(vector_service.collections.values())
                    break
            collections_to_export = list(filtered)

        # Export each collection
        exported_collections = {}
        total_points = 0

        for collection_name in collections_to_export:
            try:
                collection_data = await vector_service.export_collection(collection_name, request.format)

                # Apply date range filter if specified
                if (from_dt or to_dt) and collection_data.get("points"):
                    filtered_points = []
                    for point in collection_data["points"]:
                        payload = point.get("payload", {})
                        # Check common timestamp fields
                        timestamp_str = (
                            payload.get("created_at")
                            or payload.get("timestamp")
                            or payload.get("updated_at")
                            or ""
                        )
                        if timestamp_str:
                            try:
                                point_dt = datetime.fromisoformat(
                                    timestamp_str.replace("Z", "+00:00")
                                )
                                # Make naive datetime aware for comparison if needed
                                if point_dt.tzinfo is None and (
                                    (from_dt and from_dt.tzinfo) or (to_dt and to_dt.tzinfo)
                                ):
                                    from datetime import timezone
                                    point_dt = point_dt.replace(tzinfo=timezone.utc)
                                if from_dt and point_dt < from_dt:
                                    continue
                                if to_dt and point_dt > to_dt:
                                    continue
                            except (ValueError, TypeError):
                                pass  # Keep points with unparseable dates
                        filtered_points.append(point)
                    collection_data["points"] = filtered_points
                    collection_data["point_count"] = len(filtered_points)

                exported_collections[collection_name] = collection_data
                total_points += collection_data.get("point_count", 0)

            except Exception as e:
                logger.warning(f"Failed to export collection {collection_name}: {e}")
                exported_collections[collection_name] = {"error": str(e), "point_count": 0}

        # Gather analysis metadata from semantic components
        analysis_metadata = {}
        if _shared.learning_system:
            try:
                analysis_metadata["learning_stats"] = await _shared.learning_system.get_statistics()
            except Exception as e:
                analysis_metadata["learning_stats"] = {"error": str(e)}

        if _shared.semantic_clustering_engine:
            try:
                analysis_metadata["clustering_state"] = {
                    "has_model": _shared.semantic_clustering_engine is not None,
                    "timestamp": datetime.now(timezone.utc).isoformat()
                }
            except Exception as e:
                analysis_metadata["clustering_state"] = {"error": str(e)}

        export_result = {
            "success": True,
            "data": {
                "collections": exported_collections,
                "analysis_metadata": analysis_metadata,
                "total_points": total_points,
                "collection_count": len(exported_collections),
                "format": request.format,
                "date_range": {
                    "from": request.fromDate,
                    "to": request.toDate,
                },
                "analysis_types": request.analysisTypes,
            },
            "exported_at": datetime.now(timezone.utc).isoformat(),
            "timestamp": datetime.now(timezone.utc).isoformat()
        }

        return JSONResponse(content=sanitize_for_json(export_result))

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Failed to export semantic data: {e}", exc_info=True)
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/backup-data")
async def backup_semantic_data(request: BackupDataRequest):
    """
    Create a full backup of semantic intelligence data.

    Creates a timestamped backup directory containing:
    - All vector collection data (JSON files per collection)
    - Analysis metadata and learning system state
    - Config state snapshot
    - Backup manifest with integrity checksums

    Returns backup metadata including path, size, and file list.
    """
    import hashlib

    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if not vector_service or not vector_service.is_initialized:
            raise HTTPException(status_code=503, detail="Vector service not initialized")

        # Create timestamped backup directory
        timestamp = datetime.now(timezone.utc).strftime("%Y%m%d_%H%M%S")
        backup_dir = Path(request.backupLocation) / f"semantic_backup_{timestamp}"
        backup_dir.mkdir(parents=True, exist_ok=True)
        collections_dir = backup_dir / "collections"
        collections_dir.mkdir(parents=True, exist_ok=True)

        backup_files: List[Dict[str, Any]] = []
        total_size = 0

        # Export all vector collections
        all_collection_names = await vector_service.list_collections()
        for collection_name in all_collection_names:
            try:
                collection_data = await vector_service.export_collection(collection_name)
                file_path = collections_dir / f"{collection_name}.json"
                content = json.dumps(collection_data, default=str)
                file_path.write_text(content, encoding="utf-8")

                file_size = file_path.stat().st_size
                total_size += file_size
                file_hash = hashlib.sha256(content.encode("utf-8")).hexdigest()

                backup_files.append({
                    "file": f"collections/{collection_name}.json",
                    "size": file_size,
                    "sha256": file_hash,
                    "point_count": collection_data.get("point_count", 0)
                })

                logger.info(
                    f"Backed up collection {collection_name}: "
                    f"{collection_data.get('point_count', 0)} points, {file_size} bytes"
                )
            except Exception as e:
                logger.error(f"Failed to backup collection {collection_name}: {e}")
                backup_files.append({
                    "file": f"collections/{collection_name}.json",
                    "error": str(e)
                })

        # Export learning system state
        if _shared.learning_system:
            try:
                learning_data = await _shared.learning_system.get_statistics()
                learning_file = backup_dir / "learning_state.json"
                content = json.dumps(sanitize_for_json(learning_data), default=str)
                learning_file.write_text(content, encoding="utf-8")
                file_size = learning_file.stat().st_size
                total_size += file_size
                backup_files.append({
                    "file": "learning_state.json",
                    "size": file_size,
                    "sha256": hashlib.sha256(content.encode("utf-8")).hexdigest()
                })
            except Exception as e:
                logger.warning(f"Failed to backup learning state: {e}")

        # Export config snapshot
        try:
            config_data = {
                "vector_mode": vector_service.mode,
                "embedding_model": vector_service.embedding_model,
                "embedding_dimension": vector_service.embedding_dimension,
                "collections_mapping": vector_service.collections,
                "backed_up_at": datetime.now(timezone.utc).isoformat()
            }
            config_file = backup_dir / "config_snapshot.json"
            content = json.dumps(config_data, default=str)
            config_file.write_text(content, encoding="utf-8")
            file_size = config_file.stat().st_size
            total_size += file_size
            backup_files.append({
                "file": "config_snapshot.json",
                "size": file_size,
                "sha256": hashlib.sha256(content.encode("utf-8")).hexdigest()
            })
        except Exception as e:
            logger.warning(f"Failed to backup config snapshot: {e}")

        # Write backup manifest
        manifest = {
            "backup_version": "1.0",
            "created_at": datetime.now(timezone.utc).isoformat(),
            "vector_mode": vector_service.mode,
            "embedding_model": vector_service.embedding_model,
            "embedding_dimension": vector_service.embedding_dimension,
            "total_files": len(backup_files),
            "total_size_bytes": total_size,
            "files": backup_files
        }
        manifest_file = backup_dir / "manifest.json"
        manifest_content = json.dumps(manifest, indent=2, default=str)
        manifest_file.write_text(manifest_content, encoding="utf-8")

        backup_path = str(backup_dir.resolve())
        logger.info(
            f"Semantic backup completed: {len(backup_files)} files, "
            f"{total_size} bytes at {backup_path}"
        )

        return JSONResponse(content={
            "success": True,
            "data": {
                "backup_path": backup_path,
                "total_files": len(backup_files),
                "total_size_bytes": total_size,
                "collections_backed_up": len(all_collection_names),
                "manifest": manifest,
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        })

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Failed to create semantic backup: {e}", exc_info=True)
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/restore-data")
async def restore_semantic_data(request: RestoreDataRequest):
    """
    Restore semantic intelligence data from a backup.

    Validates the backup manifest and integrity checksums before restoring.
    Restores all vector collections from the backup directory.

    Returns restore status with per-collection results.
    """
    import hashlib

    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        if not vector_service or not vector_service.is_initialized:
            raise HTTPException(status_code=503, detail="Vector service not initialized")

        backup_dir = Path(request.backupLocation)
        if not backup_dir.exists():
            raise HTTPException(status_code=404, detail=f"Backup directory not found: {request.backupLocation}")

        # Read and validate manifest
        manifest_file = backup_dir / "manifest.json"
        if not manifest_file.exists():
            raise HTTPException(
                status_code=400,
                detail=f"Invalid backup: manifest.json not found in {request.backupLocation}"
            )

        try:
            manifest = json.loads(manifest_file.read_text(encoding="utf-8"))
        except (json.JSONDecodeError, OSError) as e:
            raise HTTPException(
                status_code=400,
                detail=f"Invalid backup manifest: {e}"
            )

        backup_version = manifest.get("backup_version", "unknown")
        if backup_version != "1.0":
            raise HTTPException(
                status_code=400,
                detail=f"Unsupported backup version: {backup_version}. Expected 1.0"
            )

        # Validate file integrity before restoring
        files_info = manifest.get("files", [])
        integrity_errors = []
        for file_info in files_info:
            file_rel_path = file_info.get("file", "")
            expected_hash = file_info.get("sha256")
            if not expected_hash:
                continue  # Skip files without hashes (error entries)

            file_path = backup_dir / file_rel_path
            if not file_path.exists():
                integrity_errors.append(f"Missing file: {file_rel_path}")
                continue

            actual_hash = hashlib.sha256(
                file_path.read_text(encoding="utf-8").encode("utf-8")
            ).hexdigest()
            if actual_hash != expected_hash:
                integrity_errors.append(
                    f"Checksum mismatch for {file_rel_path}: "
                    f"expected {expected_hash[:12]}..., got {actual_hash[:12]}..."
                )

        if integrity_errors:
            raise HTTPException(
                status_code=400,
                detail=f"Backup integrity validation failed: {'; '.join(integrity_errors)}"
            )

        # Restore vector collections
        collections_dir = backup_dir / "collections"
        restore_results: Dict[str, Any] = {}
        restored_count = 0
        failed_count = 0

        if collections_dir.exists():
            for collection_file in collections_dir.glob("*.json"):
                collection_name = collection_file.stem
                try:
                    collection_data = json.loads(
                        collection_file.read_text(encoding="utf-8")
                    )

                    if collection_data.get("error"):
                        restore_results[collection_name] = {
                            "success": False,
                            "error": f"Backup file contained error: {collection_data['error']}"
                        }
                        failed_count += 1
                        continue

                    success = await vector_service.import_collection(
                        collection_name, collection_data
                    )

                    if success:
                        restore_results[collection_name] = {
                            "success": True,
                            "points_restored": collection_data.get("point_count", 0)
                        }
                        restored_count += 1
                    else:
                        restore_results[collection_name] = {
                            "success": False,
                            "error": "import_collection returned False"
                        }
                        failed_count += 1

                except (json.JSONDecodeError, OSError) as e:
                    restore_results[collection_name] = {
                        "success": False,
                        "error": str(e)
                    }
                    failed_count += 1
                    logger.error(f"Failed to restore collection {collection_name}: {e}")

        overall_success = failed_count == 0 and restored_count > 0
        logger.info(
            f"Semantic restore completed: {restored_count} restored, "
            f"{failed_count} failed from {request.backupLocation}"
        )

        return JSONResponse(content={
            "success": overall_success,
            "data": {
                "backup_path": str(backup_dir.resolve()),
                "backup_version": backup_version,
                "backup_created_at": manifest.get("created_at"),
                "collections_restored": restored_count,
                "collections_failed": failed_count,
                "restore_results": restore_results,
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        })
    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Failed to restore semantic data: {e}", exc_info=True)
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/batch-analysis")
async def run_batch_analysis(request: dict, background_tasks: BackgroundTasks):
    """Run analyses across multiple scraper runs"""
    scraper_run_ids = request.get("scraperRunIds", [])
    analysis_types = request.get("analysisTypes", [])
    configuration = request.get("configuration", {})

    if not scraper_run_ids:
        raise HTTPException(status_code=400, detail="scraperRunIds is required and must not be empty")

    if not analysis_types:
        analysis_types = ["clustering"]

    # Ensure components are initialized
    if not await _shared.ensure_components_initialized():
        raise HTTPException(
            status_code=503,
            detail="Semantic intelligence components not available"
        )

    batch_id = str(uuid.uuid4())
    results = {}

    for run_id in scraper_run_ids:
        analysis_id = f"batch_{batch_id}_{run_id}"
        _analysis_progress[analysis_id] = {"stage": "queued", "percent": 0, "message": "Queued for batch processing"}

        for analysis_type in analysis_types:
            type_analysis_id = f"{analysis_id}_{analysis_type}"
            _analysis_progress[type_analysis_id] = {"stage": "queued", "percent": 0, "message": f"Queued {analysis_type} for run {run_id}"}

            if analysis_type == "clustering":
                clustering_request = SemanticClusteringRequest(
                    run_id=run_id,
                    scraper_id=0,
                    content_items=[],
                    config=configuration
                )
                background_tasks.add_task(execute_semantic_clustering, type_analysis_id, clustering_request)
            elif analysis_type == "market-analysis":
                market_request = MarketAnalysisRequest(
                    run_id=run_id,
                    scraper_id=0,
                    market_data=[],
                    analysis_scope=configuration.get("analysis_scope", "comprehensive")
                )
                background_tasks.add_task(execute_market_intelligence_analysis, type_analysis_id, market_request)
            elif analysis_type == "recommendations":
                rec_request_model = RecommendationRequest(
                    run_id=run_id,
                    scraper_id=0,
                    user_preferences=configuration.get("user_preferences", {}),
                    recommendation_type=configuration.get("recommendation_type", "personalized"),
                    max_recommendations=configuration.get("max_recommendations", 10)
                )
                background_tasks.add_task(execute_recommendation_generation, type_analysis_id, rec_request_model)
            elif analysis_type == "adaptive-learning":
                learning_request = AdaptiveLearningRequest(
                    run_id=run_id,
                    scraper_id=0,
                    session_data=configuration.get("session_data", {}),
                    outcomes=configuration.get("outcomes", {}),
                    performance_metrics=configuration.get("performance_metrics", {})
                )
                background_tasks.add_task(execute_adaptive_learning, type_analysis_id, learning_request)

        results[str(run_id)] = {"analysisId": analysis_id, "status": "started", "analysisTypes": analysis_types}

    logger.info(f"Batch analysis started: batch_id={batch_id}, runs={len(scraper_run_ids)}, types={analysis_types}")

    return {
        "batchId": batch_id,
        "analyses": results,
        "totalCount": len(scraper_run_ids),
        "analysisTypes": analysis_types
    }
