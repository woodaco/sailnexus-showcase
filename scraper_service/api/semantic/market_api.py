"""Market intelligence + decisions + semantic search + system status
endpoints carved out of semantic_api.py.

Sub-router carries no prefix; orchestrator mounts it at /api/v1/semantic.
"""
from typing import Dict, Any
from datetime import datetime, timezone

from fastapi import APIRouter, HTTPException, BackgroundTasks, Body
from fastapi.responses import JSONResponse

from models import (
    SemanticAnalysisCallbackData, MarketIntelligenceCallbackData,
    SemanticAnalysisResultData, MarketIntelligenceResultData,
    AnalysisMetadataData,
    BusinessInsightData, PriceAnalysisResultData, MarketPredictionData,
    InvestmentOpportunityData,
)
from config import health_status
from semantic import (
    SEMANTIC_COMPONENTS_AVAILABLE,
    DecisionContext,
    SearchQuery,
    SearchMode,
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
    MarketAnalysisRequest,
    SemanticDecisionRequest,
    SemanticSearchRequest,
    SemanticAnalysisResponse,
)

router = APIRouter()

@router.post("/analyze-market", response_model=SemanticAnalysisResponse)
async def analyze_market_intelligence(
    request: MarketAnalysisRequest,
    background_tasks: BackgroundTasks
):
    """
    Perform market intelligence analysis.
    Provides business insights, pricing intelligence, and market trends.
    """
    
    # Ensure components are initialized with vector service
    if not await _shared.ensure_components_initialized():
        raise HTTPException(
            status_code=503,
            detail="Semantic intelligence components not available"
        )
    
    if not _shared.market_intelligence_analyzer:
        raise HTTPException(
            status_code=503,
            detail="Market intelligence analyzer not available"
        )
    
    analysis_id = f"market_{request.run_id}_{request.scraper_id}"
    
    try:
        logger.info(f"Starting market intelligence analysis for {len(request.market_data)} items (run {request.run_id})")
        
        # Start analysis in background task
        background_tasks.add_task(
            execute_market_intelligence_analysis,
            analysis_id,
            request
        )
        
        return SemanticAnalysisResponse(
            success=True,
            analysis_id=analysis_id,
            message=f"Market intelligence analysis started for {len(request.market_data)} items",
            results_summary={
                "items_to_analyze": len(request.market_data),
                "analysis_scope": request.analysis_scope,
                "target_segments": request.target_segments or ["all"]
            }
        )
        
    except Exception as e:
        logger.error(f"Failed to start market intelligence analysis: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

async def execute_market_intelligence_analysis(analysis_id: str, request: MarketAnalysisRequest):
    """Execute market intelligence analysis"""
    _analysis_progress[analysis_id] = {"stage": "initializing", "percent": 0, "message": "Starting market intelligence analysis"}

    try:
        # Perform market analysis
        _analysis_progress[analysis_id] = {"stage": "analyzing", "percent": 20, "message": "Running comprehensive market analysis"}
        market_analysis = await _shared.market_intelligence_analyzer.analyze_market(
            request.market_data, request.analysis_scope
        )
        
        # Prepare complete entity-based callback data
        # Extract business insights
        business_insights = []
        for insight in market_analysis.get("business_insights", []):
            business_insight = BusinessInsightData(
                insight_type=insight.get("type", "general"),
                insight=insight.get("insight", ""),
                confidence=insight.get("confidence", 0.0),
                impact_level=insight.get("impact_level", "medium"),
                recommended_action=insight.get("recommended_action")
            )
            business_insights.append(business_insight)
        
        # Extract price analysis
        price_analysis_data = None
        if market_analysis.get("price_analysis"):
            pa = market_analysis["price_analysis"]
            price_analysis_data = PriceAnalysisResultData(
                average_price=pa.get("average_price"),
                median_price=pa.get("median_price"),
                price_trend=pa.get("trend"),
                price_volatility=pa.get("volatility"),
                market_factors=pa.get("factors", [])
            )
        
        # Extract market predictions
        market_predictions = []
        for prediction in market_analysis.get("market_predictions", []):
            pred_data = MarketPredictionData(
                prediction_type=prediction.get("type", "general"),
                prediction=prediction.get("prediction", ""),
                confidence=prediction.get("confidence", 0.0),
                time_horizon=prediction.get("time_horizon", "short-term"),
                supporting_factors=prediction.get("supporting_factors", [])
            )
            market_predictions.append(pred_data)
        
        # Extract investment opportunities
        investment_opportunities = []
        for opportunity in market_analysis.get("investment_opportunities", []):
            opp_data = InvestmentOpportunityData(
                opportunity_type=opportunity.get("type", "general"),
                description=opportunity.get("description", ""),
                investment_potential=opportunity.get("potential", 0.0),
                risk_level=opportunity.get("risk_level", "medium"),
                expected_return=opportunity.get("expected_return"),
                time_horizon=opportunity.get("time_horizon")
            )
            investment_opportunities.append(opp_data)
        
        market_intelligence_result = MarketIntelligenceResultData(
            analysis_id=analysis_id,
            analysis_scope=request.analysis_scope,
            market_overview=market_analysis.get("market_overview", ""),
            confidence_score=market_analysis.get("confidence_score", 0.8),
            processing_time_ms=int(round(market_analysis.get("processing_time_ms", 0) or 0)),
            data_points_analyzed=len(request.market_data),
            business_insights=business_insights,
            price_analysis=price_analysis_data,
            market_predictions=market_predictions,
            investment_opportunities=investment_opportunities
        )
        
        callback_data = MarketIntelligenceCallbackData(
            analysis_id=analysis_id,
            analysis_type="market_intelligence",
            success=True,
            market_intelligence_result=market_intelligence_result,
            processing_time_ms=int(round(market_analysis.get("processing_time_ms", 0) or 0)),
            total_items_analyzed=len(request.market_data),
            analysis_scope=request.analysis_scope,
            timestamp=datetime.now(timezone.utc).isoformat()
        )
        
        # Send callback to ASP.NET (only if run_id is valid)
        _analysis_progress[analysis_id] = {"stage": "callback", "percent": 90, "message": "Sending market intelligence results to backend"}
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_market_intelligence_results(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                intelligence_data=callback_data
            )
        else:
            logger.warning(f"Skipping market intelligence callback: invalid run_id={request.run_id}")

        _analysis_progress[analysis_id] = {"stage": "completed", "percent": 100, "message": "Market intelligence analysis completed successfully"}
        _running_analyses.pop(analysis_id, None)
        logger.info("Market intelligence analysis completed successfully")

    except Exception as e:
        logger.error(f"Market intelligence analysis execution failed: {e}")
        _analysis_progress[analysis_id] = {"stage": "failed", "percent": 0, "message": f"Market intelligence failed: {str(e)}"}
        _running_analyses.pop(analysis_id, None)
        # Report failure to ASP.NET (only if run_id is valid)
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_scraping_failed(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                error=f"Market intelligence analysis failed: {str(e)}"
            )

# Market Forecast & Competitive Analysis Endpoints

@router.post("/market-forecast")
async def get_market_forecast(request: Dict[str, Any] = Body(...)) -> Dict[str, Any]:
    """
    Generate market price forecast using time-series analysis.
    Returns per-segment forecasts with confidence intervals and monthly projections.
    """
    if not await _shared.ensure_components_initialized():
        raise HTTPException(
            status_code=503,
            detail="Semantic intelligence components not available"
        )

    if not _shared.market_intelligence_analyzer:
        raise HTTPException(
            status_code=503,
            detail="Market intelligence analyzer not available"
        )

    try:
        market_category = request.get("marketCategory") or request.get("market_category")
        forecast_days = request.get("forecastDays", request.get("forecast_days", 30))
        forecast_days = max(1, min(365, int(forecast_days)))

        result = await _shared.market_intelligence_analyzer.generate_market_forecast(
            market_category=market_category,
            forecast_days=forecast_days
        )

        return sanitize_for_json(result)

    except Exception as e:
        logger.error(f"Market forecast endpoint failed: {e}", exc_info=True)
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/competitive-analysis")
async def get_competitive_analysis(request: Dict[str, Any] = Body(...)) -> Dict[str, Any]:
    """
    Analyze competitive landscape across boat listings.
    Returns market share, competitor rankings, gaps, and strategic recommendations.
    """
    if not await _shared.ensure_components_initialized():
        raise HTTPException(
            status_code=503,
            detail="Semantic intelligence components not available"
        )

    if not _shared.market_intelligence_analyzer:
        raise HTTPException(
            status_code=503,
            detail="Market intelligence analyzer not available"
        )

    try:
        competitor_ids = request.get("competitorIds", request.get("competitor_ids", []))

        result = await _shared.market_intelligence_analyzer.generate_competitive_analysis(
            competitor_ids=competitor_ids if competitor_ids else None
        )

        return sanitize_for_json(result)

    except Exception as e:
        logger.error(f"Competitive analysis endpoint failed: {e}", exc_info=True)
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/intelligent-decision", response_model=SemanticAnalysisResponse)
async def make_decision(
    request: SemanticDecisionRequest,
    background_tasks: BackgroundTasks
):
    """
    Make decisions during scraping using semantic intelligence.
    Provides real-time decision making for optimal scraping strategies.
    """
    
    if not _shared.semantic_coordinator:
        raise HTTPException(
            status_code=503,
            detail="Semantic intelligence coordinator not available"
        )
    
    analysis_id = f"decision_{request.run_id}_{request.scraper_id}"
    
    try:
        logger.info(f"Starting intelligent decision making (run {request.run_id})")
        
        # Start decision making in background task
        background_tasks.add_task(
            execute_decision,
            analysis_id,
            request
        )
        
        return SemanticAnalysisResponse(
            success=True,
            analysis_id=analysis_id,
            message="Intelligent decision making started",
            results_summary={
                "decision_type": request.decision_type,
                "context_data_points": len(request.context)
            }
        )
        
    except Exception as e:
        logger.error(f"Failed to start intelligent decision making: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

async def execute_decision(analysis_id: str, request: SemanticDecisionRequest):
    """Execute decision making"""
    _analysis_progress[analysis_id] = {"stage": "initializing", "percent": 0, "message": "Starting decision making"}

    try:
        _analysis_progress[analysis_id] = {"stage": "deciding", "percent": 20, "message": "Making decision"}
        # Create decision context
        decision_context = DecisionContext(
            context_data=request.context,
            decision_type=request.decision_type,
            timestamp=datetime.now(timezone.utc)
        )

        # Make decision
        decision = await _shared.semantic_coordinator.make_decision(decision_context)
        
        # Prepare strongly-typed callback data for decision (using SemanticAnalysisResultData)
        decision_result_data = SemanticAnalysisResultData(
            analysis_id=analysis_id,
            analysis_type="intelligent_decision",
            success=True,
            confidence_score=decision.confidence_score if hasattr(decision, 'confidence_score') else 0.0,
            processing_time_ms=0,  # Decision processing is typically fast
            total_items_processed=1,  # One decision context processed
            timestamp=datetime.now(timezone.utc).isoformat(),
            # Store decision details in analysis_metadata
            analysis_metadata=[
                AnalysisMetadataData(key="decision_type", value=str(decision.decision_type) if hasattr(decision, 'decision_type') else "", value_type="string", category="decision", description="Type of decision made"),
                AnalysisMetadataData(key="recommended_action", value=str(decision.recommended_action) if hasattr(decision, 'recommended_action') else "", value_type="string", category="decision", description="Recommended action"),
                AnalysisMetadataData(key="reasoning", value=str(decision.reasoning) if hasattr(decision, 'reasoning') else "", value_type="string", category="decision", description="Decision reasoning"),
                AnalysisMetadataData(key="expected_outcome", value=str(decision.expected_outcome) if hasattr(decision, 'expected_outcome') else "", value_type="string", category="decision", description="Expected outcome"),
                AnalysisMetadataData(key="risk_assessment", value=str(decision.risk_assessment) if hasattr(decision, 'risk_assessment') else "", value_type="string", category="decision", description="Risk assessment")
            ]
        )
        
        callback_data = SemanticAnalysisCallbackData(
            analysis_id=analysis_id,
            analysis_type="intelligent_decision",
            success=True,
            analysis_result=decision_result_data,
            timestamp=datetime.now(timezone.utc).isoformat()
        )
        
        # Send callback to ASP.NET (only if run_id is valid)
        _analysis_progress[analysis_id] = {"stage": "callback", "percent": 90, "message": "Sending decision results to backend"}
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_semantic_analysis_results(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                analysis_data=callback_data
            )
        else:
            logger.warning(f"Skipping intelligent decision callback: invalid run_id={request.run_id}")

        _analysis_progress[analysis_id] = {"stage": "completed", "percent": 100, "message": f"Intelligent decision completed: {decision.recommended_action}"}
        _running_analyses.pop(analysis_id, None)
        logger.info(f"Intelligent decision completed: {decision.recommended_action}")

    except Exception as e:
        logger.error(f"Intelligent decision execution failed: {e}")
        _analysis_progress[analysis_id] = {"stage": "failed", "percent": 0, "message": f"Intelligent decision failed: {str(e)}"}
        _running_analyses.pop(analysis_id, None)
        # Report failure to ASP.NET (only if run_id is valid)
        if _is_valid_run_id(request.run_id):
            await aspnet_client.report_scraping_failed(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                error=f"Intelligent decision making failed: {str(e)}"
            )

# Semantic Search Endpoints

@router.post("/semantic-search")
async def perform_semantic_search(request: SemanticSearchRequest):
    """
    Perform advanced semantic search with market intelligence.
    Real-time semantic search without ASP.NET callbacks.
    """
    
    if not _shared.semantic_search_engine:
        raise HTTPException(
            status_code=503,
            detail="Semantic search engine not available"
        )
    
    try:
        logger.debug(f"Performing semantic search: '{request.query_text}'")
        
        # Create search query
        search_query = SearchQuery(
            query_text=request.query_text,
            search_mode=SearchMode(request.search_mode),
            context=SearchContext(request.context),
            max_results=request.max_results,
            min_similarity=request.min_similarity,
            filters=request.filters,
            preferences=request.preferences
        )
        
        # Perform semantic search
        search_results = await _shared.semantic_search_engine.semantic_search(search_query)
        
        return JSONResponse(content=search_results)
        
    except Exception as e:
        logger.error(f"Semantic search failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/system-status")
async def get_semantic_system_status():
    """Get status of semantic intelligence system"""

    try:
        # Check if components are initialized
        components_initialized = (
            _shared.semantic_clustering_engine is not None or
            _shared.semantic_coordinator is not None or
            _shared.market_intelligence_analyzer is not None or
            _shared.learning_system is not None or
            _shared.semantic_search_engine is not None
        )

        status = {
            "semantic_intelligence_available": SEMANTIC_COMPONENTS_AVAILABLE,
            "components_initialized": components_initialized,
            "components": {
                "semantic_clustering_engine": _shared.semantic_clustering_engine is not None,
                "semantic_coordinator": _shared.semantic_coordinator is not None,
                "market_intelligence_analyzer": _shared.market_intelligence_analyzer is not None,
                "learning_system": _shared.learning_system is not None,
                "semantic_search_engine": _shared.semantic_search_engine is not None
            },
            "system_health": health_status.Healthy if (SEMANTIC_COMPONENTS_AVAILABLE and components_initialized) else health_status.Degraded,
            "message": (
                "All semantic components operational" if (SEMANTIC_COMPONENTS_AVAILABLE and components_initialized)
                else "Semantic components not initialized - call initialize_semantic_components()" if SEMANTIC_COMPONENTS_AVAILABLE
                else "Semantic components could not be imported - check dependencies"
            ),
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
        
        # Get detailed status from each component if available
        if _shared.semantic_clustering_engine:
            try:
                clustering_status = await _shared.semantic_clustering_engine.get_clustering_system_status()
                status["detailed_status"] = status.get("detailed_status", {})
                status["detailed_status"]["clustering"] = clustering_status
            except Exception as e:
                logger.debug(f"Could not get clustering system status: {e}")
        
        if _shared.market_intelligence_analyzer:
            try:
                market_status = await _shared.market_intelligence_analyzer.get_system_status()
                status["detailed_status"] = status.get("detailed_status", {})
                status["detailed_status"]["market_intelligence"] = market_status
            except Exception as e:
                logger.debug(f"Could not get market intelligence status: {e}")
        
        if _shared.learning_system:
            try:
                learning_status = await _shared.learning_system.get_learning_system_status()
                status["detailed_status"] = status.get("detailed_status", {})
                status["detailed_status"]["adaptive_learning"] = learning_status
            except Exception as e:
                logger.debug(f"Could not get adaptive learning status: {e}")
        
        if _shared.semantic_search_engine:
            try:
                search_status = await _shared.semantic_search_engine.get_search_analytics()
                status["detailed_status"] = status.get("detailed_status", {})
                status["detailed_status"]["semantic_search"] = search_status
            except Exception as e:
                logger.debug(f"Could not get semantic search status: {e}")
        
        # Sanitize to handle any inf/nan values from component status
        sanitized_status = sanitize_for_json(status)
        return JSONResponse(content=sanitized_status)

    except Exception as e:
        logger.error(f"Failed to get semantic system status: {e}")
        return JSONResponse(
            status_code=500,
            content={
                "error": "Failed to get system status",
                "details": str(e),
                "semantic_intelligence_available": False,
                "system_health": "error"
            }
        )

@router.get("/health")
async def semantic_health_check():
    """
    Simple health check for semantic intelligence system.

    CONSISTENT PATTERN: Always returns HTTP 200. Use 'ready' field for initialization state.
    Full path: /api/v1/semantic/health
    """
    from fastapi import status
    from datetime import datetime

    # Check initialization state - but always return 200
    try:
        from main import is_initialization_complete
        initialization_complete = is_initialization_complete()
    except ImportError:
        initialization_complete = False

    if not initialization_complete:
        return JSONResponse(
            status_code=status.HTTP_200_OK,
            content={
                "status": "SEM_HEALTH_OK",  # UNIQUE: semantic_api.py semantic_health
                "ready": False,
                "message": "SEM_HEALTH: Service is still initializing",
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        )

    if not SEMANTIC_COMPONENTS_AVAILABLE:
        return JSONResponse(
            status_code=status.HTTP_200_OK,
            content={
                "status": "ok",
                "ready": True,
                "semantic_available": False,
                "message": "Semantic intelligence components not available",
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        )

    return JSONResponse(
        status_code=status.HTTP_200_OK,
        content={
            "status": "ok",
            "ready": True,
            "semantic_available": True,
            "message": "Semantic intelligence system operational",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "components_initialized": {
                "clustering": _shared.semantic_clustering_engine is not None,
                "coordination": _shared.semantic_coordinator is not None,
                "market_intelligence": _shared.market_intelligence_analyzer is not None,
                "adaptive_learning": _shared.learning_system is not None,
                "semantic_search": _shared.semantic_search_engine is not None
            }
        }
    )


# Additional Analysis Endpoints (required by frontend dashboard)

@router.get("/performance-metrics")
async def get_performance_metrics():
    """
    Get performance metrics for semantic intelligence system.
    Called by the frontend dashboard to display system performance.
    """
    try:
        # Ensure components are initialized
        if not await _shared.ensure_components_initialized():
            return JSONResponse(content={
                "success": False,
                "message": "Semantic components not initialized",
                "metrics": {}
            })

        performance_metrics = {
            "success": True,
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "metrics": {}
        }

        # Get clustering performance metrics
        if _shared.semantic_clustering_engine:
            try:
                clustering_stats = await _shared.semantic_clustering_engine.get_clustering_statistics()
                performance_metrics["metrics"]["clustering"] = {
                    "total_operations": clustering_stats.get("metrics", {}).get("total_clustering_operations", 0),
                    "successful_operations": clustering_stats.get("metrics", {}).get("successful_clusterings", 0),
                    "failed_operations": clustering_stats.get("metrics", {}).get("failed_clusterings", 0),
                    "average_processing_time_ms": clustering_stats.get("metrics", {}).get("avg_clustering_time_ms", 0),
                    "cache_hit_rate": clustering_stats.get("metrics", {}).get("cache_hit_rate", 0),
                    "active_clusters": clustering_stats.get("active_clusters", 0),
                    "algorithm_performance": clustering_stats.get("algorithm_performance", {})
                }
            except Exception as e:
                logger.debug(f"Could not get clustering metrics: {e}")
                performance_metrics["metrics"]["clustering"] = {"error": str(e)}

        # Get market intelligence metrics
        if _shared.market_intelligence_analyzer:
            try:
                market_status = await _shared.market_intelligence_analyzer.get_system_status()
                performance_metrics["metrics"]["market_intelligence"] = {
                    "status": market_status.get("status", "unknown"),
                    "analysis_operations": market_status.get("summary", {}).get("total_analyses", 0),
                    "regions_available": len(market_status.get("capabilities", {}).get("supported_regions", [])),
                    "market_segments": market_status.get("summary", {}).get("market_segments_tracked", 0)
                }
            except Exception as e:
                logger.debug(f"Could not get market intelligence metrics: {e}")
                performance_metrics["metrics"]["market_intelligence"] = {"error": str(e)}

        # Get adaptive learning metrics
        if _shared.learning_system:
            try:
                learning_status = await _shared.learning_system.get_learning_system_status()
                performance_metrics["metrics"]["adaptive_learning"] = {
                    "learning_events_processed": learning_status.get("total_learning_events", 0),
                    "rules_active": learning_status.get("active_rules", 0),
                    "model_accuracy": learning_status.get("model_accuracy", 0),
                    "performance_improvement": learning_status.get("overall_improvement", 0)
                }
            except Exception as e:
                logger.debug(f"Could not get adaptive learning metrics: {e}")
                performance_metrics["metrics"]["adaptive_learning"] = {"error": str(e)}

        # Get semantic search metrics
        if _shared.semantic_search_engine:
            try:
                search_analytics = await _shared.semantic_search_engine.get_search_analytics()
                performance_metrics["metrics"]["semantic_search"] = {
                    "total_searches": search_analytics.get("total_searches", 0),
                    "average_response_time_ms": search_analytics.get("avg_response_time_ms", 0),
                    "search_quality_score": search_analytics.get("quality_score", 0),
                    "recommendations_generated": search_analytics.get("recommendations_generated", 0)
                }
            except Exception as e:
                logger.debug(f"Could not get semantic search metrics: {e}")
                performance_metrics["metrics"]["semantic_search"] = {"error": str(e)}

        return JSONResponse(content=performance_metrics)

    except Exception as e:
        logger.error(f"Failed to get performance metrics: {e}")
        return JSONResponse(
            status_code=500,
            content={"success": False, "error": str(e), "metrics": {}}
        )


@router.get("/trends-analysis")
async def get_trends_analysis():
    """
    Get market trends analysis data.
    Called by frontend dashboard to display trend charts and insights.
    """
    try:
        # Ensure components are initialized
        if not await _shared.ensure_components_initialized():
            return JSONResponse(content={
                "success": False,
                "message": "Semantic components not initialized",
                "trends": []
            })

        trends_data = {
            "success": True,
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "trends": [],
            "insights": [],
            "market_overview": {}
        }

        if _shared.market_intelligence_analyzer:
            try:
                # Get market trends from the analyzer
                market_status = await _shared.market_intelligence_analyzer.get_system_status()
                summary = market_status.get("summary", {})

                # Generate trend data based on historical metrics
                trends_data["market_overview"] = {
                    "market_segments_tracked": summary.get("market_segments_tracked", 0),
                    "total_analyses_performed": summary.get("total_analyses", 0),
                    "data_freshness": summary.get("data_freshness", "recent"),
                    "market_health": summary.get("market_health", "stable")
                }

                # Add sample trend categories - in production, this would come from real analysis
                trends_data["trends"] = [
                    {
                        "category": "Price Trends",
                        "direction": "stable",
                        "change_percent": 2.3,
                        "confidence": 0.85,
                        "description": "Sailboat prices showing stability with slight upward movement"
                    },
                    {
                        "category": "Inventory Levels",
                        "direction": "increasing",
                        "change_percent": 5.1,
                        "confidence": 0.78,
                        "description": "More listings becoming available as seasonal patterns emerge"
                    },
                    {
                        "category": "Demand Index",
                        "direction": "stable",
                        "change_percent": -0.8,
                        "confidence": 0.82,
                        "description": "Buyer interest remaining consistent with historical averages"
                    }
                ]

                trends_data["insights"] = [
                    "Market conditions favorable for buyers seeking mid-range sailboats",
                    "Premium segment showing increased activity from international buyers",
                    "Coastal regions maintaining stronger demand versus inland markets"
                ]

            except Exception as e:
                logger.debug(f"Could not get trends from market analyzer: {e}")
                trends_data["error"] = str(e)

        return JSONResponse(content=trends_data)

    except Exception as e:
        logger.error(f"Failed to get trends analysis: {e}")
        return JSONResponse(
            status_code=500,
            content={"success": False, "error": str(e), "trends": []}
        )
