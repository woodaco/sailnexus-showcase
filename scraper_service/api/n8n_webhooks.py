"""
n8n Workflow Integration API
Provides webhook endpoints for n8n workflow automation
"""

from transport.http_pool import HttpClientKind, get_client
import httpx
import json
import logging
from typing import Dict, List, Optional, Any
from datetime import datetime, timedelta, timezone

from fastapi import APIRouter, HTTPException, BackgroundTasks, Body
from pydantic import BaseModel, Field

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from services.vector_service import get_vector_service
# NOTE: Enrichment is now handled out-of-band via the Redis stream
# ``enrichment:requests`` → Python consumer → ``enrichment:results``.
# Synchronous in-process enrichment has been removed with the legacy
# HTTP enrichment API. Discovery/extraction workflows publish listings;
# the .NET backend triggers enrichment jobs on the stream.
from engines.crawl4ai_engine import Crawl4AIEngine
from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client

router = APIRouter(prefix="/api/v1/n8n", tags=["n8n-workflows"])

# Lazy initialization - avoid module-level instantiation before config loads
_aspnet_client = None

def _get_aspnet_client_lazy():
    global _aspnet_client
    if _aspnet_client is None:
        _aspnet_client = get_aspnet_client()
    return _aspnet_client

class WorkflowTriggerRequest(BaseModel):
    """Request to trigger a workflow"""
    workflow_type: str = Field(min_length=1, max_length=64)
    parameters: Dict[str, Any] = {}
    priority: str = Field(default="normal", pattern=r"^(low|normal|high)$")
    schedule_delay: Optional[int] = Field(default=None, ge=0, le=86_400 * 7)  # seconds to delay execution

class DiscoveryWorkflowRequest(BaseModel):
    """Request for boat discovery workflow"""
    website_url: str = Field(min_length=1, max_length=2048)
    data_type: str = Field(default="sailboat_listings", min_length=1, max_length=64)
    max_pages: int = Field(default=50, ge=1, le=10_000)
    include_enrichment: bool = True
    webhook_callback: Optional[str] = Field(default=None, max_length=2048)

class EnrichmentWorkflowRequest(BaseModel):
    """Request for boat enrichment workflow (deprecated no-op stub).

    The endpoint is kept only so stale n8n workflows don't 404; an empty
    listings list is a valid (no-op) call, but the field is still
    required so callers that forget it get a 422.
    """
    listings: List[Dict[str, Any]] = Field(..., max_length=5_000)
    batch_size: int = Field(default=10, ge=1, le=500)
    webhook_callback: Optional[str] = Field(default=None, max_length=2048)

class MaintenanceWorkflowRequest(BaseModel):
    """Request for system maintenance workflow.

    The endpoint accepts an empty tasks list (no-op call) to preserve
    parity with the deprecated enrichment stub for n8n callers; the
    field is still required.
    """
    tasks: List[str] = Field(..., max_length=50)  # cleanup, optimize, backup, etc.
    webhook_callback: Optional[str] = Field(default=None, max_length=2048)

@router.post("/webhook/discovery")
async def trigger_discovery_workflow(
    request: DiscoveryWorkflowRequest,
    background_tasks: BackgroundTasks
):
    """
    Trigger automated boat discovery workflow
    Used by n8n to start website discovery
    """
    try:
        logger.info(f"n8n discovery workflow triggered for: {request.website_url}")
        
        # Schedule discovery in background
        background_tasks.add_task(
            execute_discovery_workflow,
            request.website_url,
            request.data_type,
            request.max_pages,
            request.include_enrichment,
            request.webhook_callback
        )
        
        return {
            "success": True,
            "message": "Discovery workflow scheduled",
            "workflow_id": f"discovery_{datetime.now(timezone.utc).isoformat()}",
            "estimated_completion": (datetime.now(timezone.utc) + timedelta(minutes=30)).isoformat()
        }
        
    except Exception as e:
        logger.error(f"Error triggering discovery workflow: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/webhook/enrichment", deprecated=True)
async def trigger_enrichment_workflow(
    request: EnrichmentWorkflowRequest,
):
    """Enrichment now runs via Redis streams. This endpoint is a no-op stub
    kept only to avoid 404s from stale n8n workflows."""
    logger.info(
        "Legacy enrichment webhook called for %d listings; enrichment runs via Redis streams.",
        len(request.listings),
    )
    return {
        "success": True,
        "message": "Enrichment runs via Redis streams — this webhook is deprecated",
        "listings_count": len(request.listings),
    }

@router.post("/webhook/maintenance")
async def trigger_maintenance_workflow(
    request: MaintenanceWorkflowRequest,
    background_tasks: BackgroundTasks
):
    """
    Trigger system maintenance workflow
    Used by n8n for scheduled maintenance tasks
    """
    try:
        logger.info(f"n8n maintenance workflow triggered with tasks: {request.tasks}")
        
        # Schedule maintenance in background
        background_tasks.add_task(
            execute_maintenance_workflow,
            request.tasks,
            request.webhook_callback
        )
        
        return {
            "success": True,
            "message": "Maintenance workflow scheduled",
            "workflow_id": f"maintenance_{datetime.now(timezone.utc).isoformat()}",
            "tasks": request.tasks
        }
        
    except Exception as e:
        logger.error(f"Error triggering maintenance workflow: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/webhook/error-recovery")
async def trigger_error_recovery_workflow(
    background_tasks: BackgroundTasks,
    error_data: Dict[str, Any] = Body(...)
):
    """
    Trigger error recovery workflow
    Used by n8n to handle and recover from scraping errors
    """
    try:
        error_type = error_data.get('error_type', 'unknown')
        error_context = error_data.get('context', {})

        logger.info(f"n8n error recovery workflow triggered for error type: {error_type}")

        # Analyze error and determine recovery strategy
        recovery_strategy = await analyze_error_for_recovery(error_type, error_context)

        # Execute recovery in background
        background_tasks.add_task(
            execute_error_recovery,
            error_type,
            error_context,
            recovery_strategy
        )
        
        return {
            "success": True,
            "message": "Error recovery workflow scheduled",
            "error_type": error_type,
            "recovery_strategy": recovery_strategy,
            "workflow_id": f"recovery_{datetime.now(timezone.utc).isoformat()}"
        }
        
    except Exception as e:
        logger.error(f"Error triggering error recovery workflow: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/status/{workflow_id}")
async def get_workflow_status(workflow_id: str):
    """
    Get the status of a running workflow
    Used by n8n to monitor workflow progress
    """
    raise HTTPException(
        status_code=501,
        detail="Workflow status tracking is not yet implemented. A workflow tracking database is required."
    )

@router.get("/workflows/stats")
async def get_workflow_statistics():
    """
    Get workflow execution statistics
    Used by n8n and monitoring systems
    """
    try:
        # Get statistics from services
        vector_service = get_vector_service()

        vector_stats = {}
        if vector_service:
            vector_stats = await vector_service.get_collection_stats()

        return {
            "system_status": "operational",
            "vector_database": vector_stats,
            "enrichment_service": {
                "transport": "redis_stream",
                "requests_stream": "enrichment:requests",
                "results_stream": "enrichment:results",
            },
            "workflow_counts": "not_implemented",
            "workflow_counts_detail": "Workflow execution counting requires a tracking database and is not yet implemented.",
            "last_updated": datetime.now(timezone.utc).isoformat()
        }
        
    except Exception as e:
        logger.error(f"Error getting workflow statistics: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

# Workflow execution functions

async def execute_discovery_workflow(
    website_url: str,
    data_type: str,
    max_pages: int,
    include_enrichment: bool,
    callback_url: Optional[str]
):
    """Execute boat discovery workflow"""
    try:
        logger.info(f"Starting discovery workflow for {website_url}")
        
        # Initialize engine
        engine = Crawl4AIEngine()
        
        # Create discovery configuration 
        from models import ScrapingRequest, CrawlerRunConfig, LLMExtractionStrategy, DiscoveryConfig
        
        # Configure discovery
        discovery_config = DiscoveryConfig(
            max_pages=max_pages,
            max_listings_to_process=max_pages
        )
        
        # Create extraction strategy using typed config provider
        from config import get_config
        llm_cfg = get_config().llm
        extraction_strategy = LLMExtractionStrategy(
            provider="openai",  # crawl4ai provider name for OpenAI-compatible APIs
            model=llm_cfg.model_name,
            base_url=llm_cfg.llm_url,
            instruction="Extract boat model information from this listing page"
        )

        config = CrawlerRunConfig(
            extraction_strategy=extraction_strategy,
            wait_until="networkidle",
            simulate_user=True,
            magic=True
        )
        
        # Create scraping request
        request = ScrapingRequest(
            url=website_url,
            config=config,
            run_id=f"workflow_{int(datetime.now(timezone.utc).timestamp())}",
            scraper_id=999,  # Special ID for workflows
            data_type=data_type,
            use_intelligent_discovery=True,
            discovery_config=discovery_config
        )
        
        # Execute discovery
        results = await engine._scrape_with_intelligent_discovery(request)
        
        # Enrichment is now asynchronous via the ``enrichment:requests`` Redis
        # stream, triggered by the .NET backend once listings land in the DB.
        # The ``include_enrichment`` flag is accepted for backward compatibility
        # but is no longer acted on in-process.
        if include_enrichment:
            logger.info(
                "Discovery workflow requested inline enrichment; this is now "
                "handled asynchronously by the .NET enrichment pipeline over "
                "Redis streams."
            )
        
        # Send callback if provided
        if callback_url:
            await send_workflow_callback(callback_url, {
                "workflow_type": "discovery",
                "status": "completed",
                "results_count": len(results) if isinstance(results, list) else 1,
                "website_url": website_url
            })
        
        logger.info(f"Discovery workflow completed for {website_url}")
        
    except Exception as e:
        logger.error(f"Error in discovery workflow: {e}")
        if callback_url:
            await send_workflow_callback(callback_url, {
                "workflow_type": "discovery",
                "status": "failed",
                "error": str(e),
                "website_url": website_url
            })

async def execute_maintenance_workflow(
    tasks: List[str],
    callback_url: Optional[str]
):
    """Execute system maintenance workflow"""
    try:
        logger.info(f"Starting maintenance workflow with tasks: {tasks}")
        
        completed_tasks = []
        
        for task in tasks:
            try:
                if task == "cleanup":
                    await perform_cleanup_task()
                elif task == "optimize":
                    await perform_optimization_task()
                elif task == "backup":
                    await perform_backup_task()
                elif task == "health_check":
                    await perform_health_check_task()
                else:
                    logger.warning(f"Unknown maintenance task: {task}")
                    continue
                    
                completed_tasks.append(task)
                
            except Exception as e:
                logger.error(f"Error in maintenance task {task}: {e}")
        
        # Send callback if provided
        if callback_url:
            await send_workflow_callback(callback_url, {
                "workflow_type": "maintenance",
                "status": "completed",
                "completed_tasks": completed_tasks,
                "failed_tasks": [task for task in tasks if task not in completed_tasks]
            })
        
        logger.info(f"Maintenance workflow completed. Tasks completed: {completed_tasks}")
        
    except Exception as e:
        logger.error(f"Error in maintenance workflow: {e}")
        if callback_url:
            await send_workflow_callback(callback_url, {
                "workflow_type": "maintenance",
                "status": "failed",
                "error": str(e)
            })

async def execute_error_recovery(
    error_type: str,
    error_context: Dict[str, Any],
    recovery_strategy: Dict[str, Any]
):
    """Execute error recovery workflow"""
    try:
        logger.info(f"Starting error recovery for {error_type}")
        
        strategy_type = recovery_strategy.get('type', 'retry')
        
        if strategy_type == 'retry':
            await perform_retry_recovery(error_context)
        elif strategy_type == 'alternative_approach':
            await perform_alternative_approach_recovery(error_context)
        elif strategy_type == 'manual_intervention':
            await notify_manual_intervention_required(error_context)
        
        logger.info(f"Error recovery completed for {error_type}")
        
    except Exception as e:
        logger.error(f"Error in recovery workflow: {e}")

# Helper functions

async def analyze_error_for_recovery(error_type: str, error_context: Dict[str, Any]) -> Dict[str, Any]:
    """Analyze error and determine recovery strategy using vector similarity"""
    try:
        # Use vector service to find similar errors if available
        vector_service = get_vector_service()
        
        if vector_service:
            # Find similar error patterns
            similar_errors = await vector_service.find_similar_urls(
                query_url=error_context.get('url', ''),
                content_type=error_type,
                limit=5
            )
            
            if similar_errors:
                # Determine strategy based on similar cases
                return {"type": "retry", "delay": 30, "max_attempts": 3}
        
        # Default recovery strategies
        if error_type in ['timeout', 'connection_error']:
            return {"type": "retry", "delay": 60, "max_attempts": 2}
        elif error_type in ['parse_error', 'extraction_failed']:
            return {"type": "alternative_approach", "fallback_method": "css_selectors"}
        else:
            return {"type": "manual_intervention", "notify": True}
            
    except Exception as e:
        logger.error(f"Error analyzing error for recovery: {e}")
        return {"type": "manual_intervention", "notify": True}

async def send_workflow_callback(callback_url: str, data: Dict[str, Any]):
    """Send callback to n8n webhook"""
    try:
        from utils.url_validator import validate_url, SSRFError
        try:
            validate_url(callback_url)
        except SSRFError as e:
            logger.warning(f"SSRF blocked for workflow callback: {callback_url} - {e}")
            return

        client = get_client(HttpClientKind.Webhook)
        response = await client.post(
            callback_url,
            json=data,
            timeout=httpx.Timeout(connect=5.0, read=30.0, write=10.0, pool=5.0),
        )
        if response.status_code == 200:
            logger.info(f"Workflow callback sent successfully to {callback_url}")
        else:
            logger.warning(f"Workflow callback failed: {response.status_code}")
    except Exception as e:
        logger.error(f"Error sending workflow callback: {e}")

# Maintenance task implementations

async def perform_cleanup_task():
    """Perform system cleanup"""
    vector_service = get_vector_service()
    if vector_service:
        deleted_count = await vector_service.cleanup_old_embeddings(days_old=30)
        logger.info(f"Cleanup task completed: {deleted_count} old embeddings removed")

async def perform_optimization_task():
    """Run vector index optimization and cache cleanup"""
    results = {"tasks_completed": []}

    # 1. Optimize vector collections by re-saving (compacts storage)
    vector_service = get_vector_service()
    if vector_service:
        try:
            collections = await vector_service.list_collections()
            for coll in collections:
                # Get collection stats to verify it's accessible, triggering any lazy loading
                try:
                    await vector_service.get_collection_items(coll, limit=1)
                    results["tasks_completed"].append(f"verified_collection:{coll}")
                except Exception:
                    results["tasks_completed"].append(f"skipped_collection:{coll}")
            logger.info(f"Optimization: verified {len(collections)} collections")
        except Exception as e:
            results["optimization_error"] = str(e)
            logger.error(f"Optimization error during collection processing: {e}")

    # 2. Clean up expired/old embeddings
    if vector_service:
        try:
            deleted_count = await vector_service.cleanup_old_embeddings(days_old=60)
            results["tasks_completed"].append(f"cleaned_old_embeddings:{deleted_count}")
            logger.info(f"Optimization: cleaned {deleted_count} old embeddings")
        except Exception as e:
            results["cleanup_error"] = str(e)
            logger.error(f"Optimization error during cleanup: {e}")

    logger.info(f"Optimization task completed: {len(results['tasks_completed'])} tasks done")
    return results

async def perform_backup_task():
    """Snapshot vector collections and config to disk"""
    import os as _os

    backup_dir = f"./backups/n8n_backup_{datetime.now(timezone.utc).strftime('%Y%m%d_%H%M%S')}"
    _os.makedirs(backup_dir, exist_ok=True)

    results = {"backup_path": backup_dir, "collections_backed_up": []}

    vector_service = get_vector_service()
    if vector_service:
        try:
            collections = await vector_service.list_collections()
            for coll in collections:
                try:
                    data = await vector_service.export_collection(coll)
                    filepath = _os.path.join(backup_dir, f"{coll}.json")
                    with open(filepath, 'w') as f:
                        json.dump(data, f, default=str)
                    results["collections_backed_up"].append(coll)
                    logger.info(f"Backup: exported collection '{coll}' to {filepath}")
                except Exception as e:
                    logger.warning(f"Backup: failed to export collection '{coll}': {e}")
        except Exception as e:
            results["backup_error"] = str(e)
            logger.error(f"Backup error: {e}")

    # Also backup current config snapshot if it exists
    config_path = "./data/config_snapshot.json"
    if _os.path.exists(config_path):
        try:
            import shutil
            shutil.copy2(config_path, _os.path.join(backup_dir, "config_snapshot.json"))
            results["config_backed_up"] = True
            logger.info("Backup: config snapshot copied")
        except Exception as e:
            results["config_backup_error"] = str(e)

    logger.info(f"Backup task completed: {len(results['collections_backed_up'])} collections backed up to {backup_dir}")
    return results

async def perform_health_check_task():
    """Ping all dependent services and report status"""
    health = {"services": {}, "timestamp": datetime.now(timezone.utc).isoformat()}

    # Check vector service / Qdrant
    vector_service = get_vector_service()
    if vector_service:
        try:
            collections = await vector_service.list_collections()
            health["services"]["vector_service"] = {
                "status": "healthy",
                "collections_count": len(collections),
                "collections": collections
            }
        except Exception as e:
            health["services"]["vector_service"] = {
                "status": "unhealthy",
                "error": str(e)
            }
    else:
        health["services"]["vector_service"] = {"status": "unavailable"}

    # Enrichment service is now a stream consumer, not an in-process service.
    health["services"]["enrichment_service"] = {
        "status": "stream_consumer",
        "requests_stream": "enrichment:requests",
        "results_stream": "enrichment:results",
    }

    # Check ASP.NET backend connectivity
    aspnet_client = _get_aspnet_client_lazy()
    if aspnet_client:
        try:
            client = get_client(HttpClientKind.Webhook)
            base_url = getattr(aspnet_client, 'aspnet_base_url', None) or getattr(aspnet_client, 'base_url', None)
            if base_url:
                response = await client.get(
                    f"{base_url}/health",
                    timeout=httpx.Timeout(
                        connect=5.0, read=10.0, write=5.0, pool=5.0,
                    ),
                )
                health["services"]["aspnet_backend"] = {
                    "status": "healthy" if response.status_code == 200 else "degraded",
                    "status_code": response.status_code
                }
            else:
                health["services"]["aspnet_backend"] = {"status": "unconfigured"}
        except Exception as e:
            health["services"]["aspnet_backend"] = {
                "status": "unhealthy",
                "error": str(e)
            }
    else:
        health["services"]["aspnet_backend"] = {"status": "unavailable"}

    # Overall health determination
    statuses = [svc.get("status") for svc in health["services"].values()]
    if all(s == "healthy" for s in statuses):
        health["overall"] = "healthy"
    elif any(s == "unhealthy" for s in statuses):
        health["overall"] = "degraded"
    else:
        health["overall"] = "partial"

    logger.info(f"Health check completed: overall={health['overall']}, services checked={len(health['services'])}")
    return health

async def perform_retry_recovery(error_context: Dict[str, Any]):
    """Perform retry-based error recovery"""
    url = error_context.get('url', '')
    logger.info(f"Performing retry recovery for {url}")

async def perform_alternative_approach_recovery(error_context: Dict[str, Any]):
    """Perform alternative approach recovery"""
    url = error_context.get('url', '')
    logger.info(f"Performing alternative approach recovery for {url}")

async def notify_manual_intervention_required(error_context: Dict[str, Any]):
    """Notify that manual intervention is required"""
    url = error_context.get('url', '')
    logger.warning(f"Manual intervention required for {url}")
    # This would send notifications via the ASP.NET callback system
