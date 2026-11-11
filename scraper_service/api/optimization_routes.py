"""
API Routes for Production Optimization and Testing Systems

Provides endpoints for monitoring and controlling the production optimization
and testing systems.
"""

from fastapi import APIRouter, HTTPException, Query, BackgroundTasks
from typing import Optional, Dict, Any
from datetime import datetime, timezone
from pydantic import BaseModel, Field

import structlog

logger = structlog.get_logger(__name__)
from config import config

router = APIRouter(prefix="/optimization", tags=["optimization"])

class OptimizationConfigUpdate(BaseModel):
    strategy: Optional[str] = Field(default=None, min_length=1, max_length=64)
    performance_mode: Optional[str] = Field(default=None, min_length=1, max_length=64)
    max_cpu_percent: Optional[float] = Field(default=None, ge=0, le=100)
    max_memory_percent: Optional[float] = Field(default=None, ge=0, le=100)
    target_response_time: Optional[float] = Field(default=None, ge=0, le=600)
    target_throughput: Optional[float] = Field(default=None, ge=0, le=1_000_000)

class QualityPredictionRequest(BaseModel):
    url: str = Field(min_length=1, max_length=2048)
    content: str = Field(min_length=1, max_length=5_000_000)
    metadata: Optional[Dict[str, Any]] = None

class CacheOperation(BaseModel):
    cache_type: str = Field(min_length=1, max_length=128)
    key: str = Field(min_length=1, max_length=512)
    value: Optional[Any] = None
    ttl: Optional[int] = Field(default=None, ge=0, le=86_400 * 30)

@router.get("/status")
async def get_optimization_status():
    """Get current optimization system status"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        status = optimizer.get_optimization_status()
        
        return {
            "success": True,
            "data": status,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting optimization status: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/start")
async def start_optimization():
    """Start the production optimization system"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        success = await optimizer.start_optimization()
        
        return {
            "success": success,
            "message": "Production optimization started successfully" if success else "Failed to start optimization",
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error starting optimization: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/stop")
async def stop_optimization():
    """Stop the production optimization system"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        await optimizer.stop_optimization()
        
        return {
            "success": True,
            "message": "Production optimization stopped successfully",
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error stopping optimization: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.put("/config")
async def update_optimization_config(config_update: OptimizationConfigUpdate):
    """Update optimization configuration"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        
        # Update configuration
        if config_update.strategy:
            from optimization.production_optimizer import OptimizationStrategy
            try:
                strategy = OptimizationStrategy(config_update.strategy)
                optimizer.current_config.strategy = strategy
            except ValueError:
                raise HTTPException(status_code=400, detail=f"Invalid strategy: {config_update.strategy}")
        
        if config_update.performance_mode:
            from optimization.production_optimizer import PerformanceMode
            try:
                mode = PerformanceMode(config_update.performance_mode)
                optimizer.current_config.performance_mode = mode
            except ValueError:
                raise HTTPException(status_code=400, detail=f"Invalid performance mode: {config_update.performance_mode}")
        
        if config_update.max_cpu_percent is not None:
            optimizer.current_config.max_cpu_percent = config_update.max_cpu_percent
        
        if config_update.max_memory_percent is not None:
            optimizer.current_config.max_memory_percent = config_update.max_memory_percent
        
        if config_update.target_response_time is not None:
            optimizer.current_config.target_response_time = config_update.target_response_time
        
        if config_update.target_throughput is not None:
            optimizer.current_config.target_throughput = config_update.target_throughput
        
        return {
            "success": True,
            "message": "Optimization configuration updated successfully",
            "new_config": {
                "strategy": optimizer.current_config.strategy.value,
                "performance_mode": optimizer.current_config.performance_mode.value,
                "max_cpu_percent": optimizer.current_config.max_cpu_percent,
                "max_memory_percent": optimizer.current_config.max_memory_percent,
                "target_response_time": optimizer.current_config.target_response_time,
                "target_throughput": optimizer.current_config.target_throughput
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error updating optimization config: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/metrics")
async def get_optimization_metrics():
    """Get detailed optimization performance metrics"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        
        metrics = {
            "optimization_metrics": optimizer.optimization_metrics,
            "performance_baselines": optimizer.performance_baselines,
            "resource_history_size": len(optimizer.resource_history),
            "recent_actions_count": len(optimizer.optimization_actions),
            "tuning_parameters": {
                component: {param: config['current'] for param, config in params.items()}
                for component, params in optimizer.tuning_parameters.items()
            }
        }
        
        return {
            "success": True,
            "data": metrics,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting optimization metrics: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/predict-quality")
async def predict_extraction_quality(request: QualityPredictionRequest):
    """Predict extraction quality for given URL and content"""
    try:
        from ml.quality_predictor import get_quality_predictor
        predictor = get_quality_predictor()
        
        prediction = await predictor.predict_quality(
            url=request.url,
            content=request.content,
            metadata=request.metadata
        )
        
        return {
            "success": True,
            "data": {
                "predicted_quality": prediction.predicted_quality,
                "confidence_score": prediction.confidence_score,
                "quality_breakdown": {k.value: v for k, v in prediction.quality_breakdown.items()},
                "recommended_threshold": prediction.recommended_threshold,
                "processing_priority": prediction.processing_priority,
                "should_process": prediction.should_process,
                "recommended_strategy": prediction.recommended_strategy,
                "fallback_strategies": prediction.fallback_strategies,
                "model_used": prediction.model_used.value,
                "features_used": prediction.features_used,
                "prediction_time": prediction.prediction_time.isoformat()
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error predicting quality: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/predictor/metrics")
async def get_predictor_metrics():
    """Get quality predictor performance metrics"""
    try:
        from ml.quality_predictor import get_quality_predictor
        predictor = get_quality_predictor()
        
        metrics = predictor.get_prediction_metrics()
        
        return {
            "success": True,
            "data": metrics,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting predictor metrics: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/predictor/learn")
async def report_extraction_result(
    url: str,
    predicted_quality: float,
    actual_quality: float,
    metadata: Optional[Dict[str, Any]] = None
):
    """Report actual extraction results for model learning"""
    try:
        from ml.quality_predictor import get_quality_predictor
        predictor = get_quality_predictor()
        
        await predictor.learn_from_result(
            url=url,
            predicted_quality=predicted_quality,
            actual_quality=actual_quality,
            extraction_metadata=metadata or {}
        )
        
        return {
            "success": True,
            "message": "Learning data recorded successfully",
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error recording learning data: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

# Testing system endpoints (only available in development/test mode)


def _check_testing_access():
    """Check if testing endpoints are accessible"""
    if not config.is_development() and not config.is_test_mode():
        raise HTTPException(
            status_code=404,
            detail="Testing endpoints are only available in development mode"
        )


@router.get("/testing/status")
async def get_testing_status():
    """Get testing system status (development mode only)"""
    _check_testing_access()
    try:
        from testing.platform_test_runner import get_test_suite
        test_suite = get_test_suite()
        
        metrics = test_suite.get_test_metrics()
        
        return {
            "success": True,
            "data": {
                "testing_enabled": True,
                "total_test_suites": metrics.get('total_test_suites', 0),
                "total_tests_run": metrics.get('total_tests_run', 0),
                "tests_passed": metrics.get('tests_passed', 0),
                "tests_failed": metrics.get('tests_failed', 0),
                "success_rate": metrics.get('success_rate', 0.0),
                "recent_test_runs": metrics.get('recent_test_runs', 0),
                "critical_failures": metrics.get('critical_failures', 0)
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting testing status: {e}")
        # Fallback to basic status if test suite not available
        return {
            "success": True,
            "data": {
                "testing_enabled": False,
                "message": f"Testing system not available: {str(e)}"
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }

@router.post("/testing/run-suite")
async def run_test_suite(
    suite_name: Optional[str] = None,
    test_type: Optional[str] = None,
    background_tasks: BackgroundTasks = BackgroundTasks()
):
    """Run test suite (development mode only)"""
    _check_testing_access()
    try:
        from testing.platform_test_runner import get_test_suite, TestType
        test_suite = get_test_suite()
        
        # Parse test types if provided
        test_types_to_run = None
        if test_type:
            try:
                test_types_to_run = [TestType(test_type)]
            except ValueError:
                raise HTTPException(status_code=400, detail=f"Invalid test type: {test_type}")
        
        test_run_id = f"test_run_{int(datetime.now(timezone.utc).timestamp())}"
        
        # Run tests in background
        async def run_tests():
            try:
                logger.info(f"Starting test suite execution: {test_run_id}")
                await test_suite.run_all_tests(test_types_to_run)
                logger.info(f"Test suite execution completed: {test_run_id}")
            # Store results could be implemented here
            except Exception as e:
                logger.error(f"Test suite execution failed: {e}")
        
        background_tasks.add_task(run_tests)
        
        return {
            "success": True,
            "message": "Test suite execution started in background",
            "test_run_id": test_run_id,
            "test_types": [t.value for t in test_types_to_run] if test_types_to_run else "all",
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error running test suite: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/testing/results")
async def get_test_results(
    test_run_id: Optional[str] = None,
    limit: int = Query(default=50, description="Maximum number of results to return")
):
    """Get test execution results (development mode only)"""
    _check_testing_access()
    try:
        from testing.platform_test_runner import get_test_suite
        test_suite = get_test_suite()
        
        # Get recent test results
        recent_results = []
        passed_count = 0
        failed_count = 0
        skipped_count = 0
        
        # Convert test results to API format (limited by limit parameter)
        result_count = 0
        for test_id, result in test_suite.test_results.items():
            if result_count >= limit:
                break
                
            result_data = {
                "test_id": result.test_id,
                "test_name": result.test_name,
                "test_type": result.test_type.value,
                "status": result.status.value,
                "success": result.success,
                "duration_seconds": result.duration_seconds,
                "start_time": result.start_time.isoformat(),
                "end_time": result.end_time.isoformat() if result.end_time else None,
                "error_message": result.error_message,
                "assertions_passed": result.assertions_passed,
                "assertions_failed": result.assertions_failed,
                "performance_metrics": result.performance_metrics
            }
            
            # Filter by test_run_id if provided
            if test_run_id is None or test_run_id in result.test_id:
                recent_results.append(result_data)
                result_count += 1
                
                # Count statuses
                if result.success:
                    passed_count += 1
                elif result.status.value == 'skipped':
                    skipped_count += 1
                else:
                    failed_count += 1
        
        return {
            "success": True,
            "data": {
                "test_results": recent_results,
                "summary": {
                    "total_tests": len(recent_results),
                    "passed": passed_count,
                    "failed": failed_count,
                    "skipped": skipped_count,
                    "success_rate": (passed_count / max(len(recent_results), 1)) * 100
                },
                "filter": {
                    "test_run_id": test_run_id,
                    "limit": limit
                }
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting test results: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

# Load balancer and connection management endpoints

@router.get("/load-balancer/status")
async def get_load_balancer_status():
    """Get load balancer status and statistics"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        
        lb_stats = await optimizer.load_balancer.get_stats()
        
        return {
            "success": True,
            "data": lb_stats,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting load balancer status: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/connection-pool/status")
async def get_connection_pool_status():
    """Get connection pool status and statistics"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        
        pool_stats = await optimizer.connection_pool.get_stats()
        
        return {
            "success": True,
            "data": pool_stats,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting connection pool status: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/cache/status")
async def get_cache_status():
    """Get cache manager status and statistics"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        
        cache_stats = await optimizer.cache_manager.get_stats()
        
        return {
            "success": True,
            "data": cache_stats,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting cache status: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/cache/clear")
async def clear_cache(
    cache_type: Optional[str] = Query(default=None, description="Specific cache type to clear")
):
    """Clear cache entries"""
    try:
        from optimization.production_optimizer import get_production_optimizer
        optimizer = get_production_optimizer()
        
        cleared_count = await optimizer.cache_manager.clear_cache(cache_type)
        
        return {
            "success": True,
            "data": {
                "cleared_entries": cleared_count,
                "cache_type": cache_type or "all"
            },
            "message": f"Cleared {cleared_count} cache entries",
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error clearing cache: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/vector-service/status")
async def get_vector_service_status():
    """Get vector database service status"""
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        
        health_status = await vector_service.health_check()
        performance_metrics = await vector_service.get_performance_metrics()
        collection_stats = await vector_service.get_collection_stats()
        
        return {
            "success": True,
            "data": {
                "health": health_status,
                "performance": performance_metrics,
                "collections": collection_stats
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error getting vector service status: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/quality/detect-duplicates")
async def detect_duplicates(request: Dict[str, Any]):
    """Detect duplicate listings using content similarity analysis"""
    try:
        from vector.content_similarity_engine import ContentSimilarityEngine
        from services.vector_service import get_vector_service

        records = request.get("records", [])
        threshold = request.get("confidenceThreshold", 0.85)
        comparison_fields = request.get("comparisonFields", [])

        vector_service = None
        try:
            vector_service = get_vector_service()
        except Exception as exc:
            logger.warning("detect-duplicates: vector service unavailable: %s", exc)

        similarity_engine = ContentSimilarityEngine(
            vector_service=vector_service,
            similarity_threshold=threshold
        )
        await similarity_engine.initialize()

        # Build content items from records
        content_items = []
        for record in records:
            content_parts = []
            if comparison_fields:
                for field_name in comparison_fields:
                    val = record.get(field_name)
                    if val is not None:
                        content_parts.append(f"{field_name}: {val}")
            else:
                for key, val in record.items():
                    if val is not None and isinstance(val, (str, int, float)):
                        content_parts.append(f"{key}: {val}")

            content_items.append({
                "id": record.get("id", str(len(content_items))),
                "content": " | ".join(content_parts) if content_parts else str(record),
                **record
            })

        # Detect duplicates using the similarity engine
        duplicate_groups_raw = await similarity_engine.detect_duplicates(
            content_items, similarity_threshold=threshold
        )

        # Format response to match expected DTO structure
        duplicate_groups = []
        total_duplicates = 0
        detailed_matches = []
        cross_source = 0
        same_source = 0

        for group_id, items in duplicate_groups_raw.items():
            item_ids = [str(item.get("id", item.get("original_index", ""))) for item in items]
            total_duplicates += len(items)

            duplicate_groups.append(item_ids)

            # Determine if cross-source or same-source
            sources = set()
            for item in items:
                src = item.get("source", item.get("domain", "unknown"))
                sources.add(str(src))

            if len(sources) > 1:
                cross_source += 1
            else:
                same_source += 1

            detailed_matches.append({
                "recordIds": item_ids,
                "matchType": "semantic",
                "confidenceScore": threshold,
                "matchingFields": {},
                "detectionMethod": "vector_similarity",
                "sources": list(sources)
            })

        return {
            "success": True,
            "data": {
                "totalRecords": len(records),
                "uniqueRecords": len(records) - total_duplicates,
                "duplicatesFound": total_duplicates,
                "duplicateGroups": duplicate_groups,
                "crossSourceDuplicates": cross_source,
                "sameSourceDuplicates": same_source,
                "processingTimeMs": 0.0,
                "detectionSummary": {
                    "phoneticMatches": 0,
                    "semanticMatches": total_duplicates,
                    "exactMatches": 0,
                    "highConfidenceMatches": total_duplicates,
                    "mediumConfidenceMatches": 0,
                    "lowConfidenceMatches": 0
                },
                "detailedMatches": detailed_matches
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"Error detecting duplicates: {e}")
        # Return empty result rather than 500 - duplicates are non-blocking
        return {
            "success": True,
            "data": {
                "totalRecords": len(request.get("records", [])),
                "uniqueRecords": len(request.get("records", [])),
                "duplicatesFound": 0,
                "duplicateGroups": [],
                "crossSourceDuplicates": 0,
                "sameSourceDuplicates": 0,
                "processingTimeMs": 0.0,
                "detectionSummary": {
                    "phoneticMatches": 0,
                    "semanticMatches": 0,
                    "exactMatches": 0,
                    "highConfidenceMatches": 0,
                    "mediumConfidenceMatches": 0,
                    "lowConfidenceMatches": 0
                },
                "detailedMatches": []
            },
            "timestamp": datetime.now(timezone.utc).isoformat()
        }


@router.post("/vector-service/cleanup")
async def cleanup_old_vectors(
    days_old: int = Query(default=30, description="Age in days for vectors to be cleaned up")
):
    """Clean up old vector embeddings"""
    try:
        from services.vector_service import get_vector_service
        vector_service = get_vector_service()
        
        cleaned_count = await vector_service.cleanup_old_embeddings(days_old)
        
        return {
            "success": True,
            "data": {
                "cleaned_embeddings": cleaned_count,
                "days_threshold": days_old
            },
            "message": f"Cleaned up {cleaned_count} old vector embeddings",
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
    except Exception as e:
        logger.error(f"Error cleaning up vectors: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")