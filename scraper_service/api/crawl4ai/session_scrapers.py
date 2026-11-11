"""Scraping + URL discovery endpoints carved out of crawl4ai_api.py.

This sub-router carries no prefix; it is included into the parent router
(`/api/v1`) by the orchestrator at scraper_service/api/crawl4ai_api.py,
preserving every URL verbatim.
"""
import asyncio
from typing import Dict, Any, List, Optional
from datetime import datetime, timezone

from fastapi import APIRouter, HTTPException, BackgroundTasks
from pydantic import BaseModel, ConfigDict, Field

from models import (
    ScrapingRequest,
    ScrapingResponse,
    BatchScrapingRequest,
    AdaptiveScrapingRequest,
    ExtractionMode,
)
from extraction.boat_discovery_workflow import (
    process_boat_discovery,
    process_boat_specifications,
)
from constants.session_status import SessionStatus
from extraction.json_repair import parse_llm_json

from . import _shared
from ._shared import (
    logger,
    active_sessions,
    scraping_tasks,
    _evict_old_sessions,
    aspnet_client,
)
from .session_lifecycle import cleanup_session

router = APIRouter()  # mounted at /api/v1 by parent

async def perform_extraction_with_mode(
    result: ScrapingResponse,
    request: ScrapingRequest,
    extraction_mode: ExtractionMode
) -> Dict[str, Any]:
    """
    Perform LLM extraction.

    Args:
    result: The raw scraping result from Crawl4AI
    request: The original scraping request
    extraction_mode: Ignored - always uses LLM

    Returns:
    Dictionary with extracted data and metadata
    """
    url = request.url
    llm_content = getattr(result, 'extracted_content', '') or ''

    extraction_result = {
        "extraction_mode": "llm",
        "llm_data": None,
        "success": False,
    }

    if llm_content:
        # Use JSON parser that handles malformed LLM output
        parse_result = parse_llm_json(llm_content)
        if parse_result.success:
            extraction_result["llm_data"] = parse_result.data
            extraction_result["success"] = True
            logger.info(f"LLM extraction: Got {type(parse_result.data)} using method: {parse_result.method_used}")
            if parse_result.repair_notes:
                logger.debug(f"JSON repair notes: {parse_result.repair_notes}")
        else:
            logger.error(f"LLM extraction JSON parse failed: {parse_result.original_error}")
            extraction_result["llm_data"] = {"_raw": llm_content[:5000]}
            extraction_result["success"] = False
            extraction_result["error"] = f"JSON parse failed: {parse_result.original_error}"
    else:
        logger.error(f"LLM extraction failed: No LLM content available for {url}")
        extraction_result["error"] = "No LLM content available"

    return extraction_result


@router.post("/scrape")
async def scrape_single(
    request: ScrapingRequest,
    background_tasks: BackgroundTasks
):
    """
    Scrape a single URL with full Crawl4AI capabilities
    """

    # Check if engine initialized successfully
    if _shared.adaptive_orchestrator is None:
        raise HTTPException(
            status_code=503,
            detail="Crawl4AI engine failed to initialize. Check server logs for details."
        )

    session_id = f"{request.run_id}_{request.scraper_id}"

    # Evict old terminal sessions if we're at capacity
    _evict_old_sessions()

    # Register session as accepted immediately (before background work starts)
    active_sessions[session_id] = {
        "status": SessionStatus.ACCEPTED,
        "started_at": datetime.now(timezone.utc),
        "url": request.url,
        "scraper_id": getattr(request, 'scraper_id', 0),
        "session_type": "crawl4ai",
        "completed": 0,
        "error_count": 0
    }

    # Launch background work - scraping runs asynchronously
    task = asyncio.create_task(_execute_scrape_background(request, session_id))
    scraping_tasks[session_id] = task

    # Return immediately - all progress/completion reported via ASP.NET callbacks
    return {
        "success": True,
        "session_id": session_id,
        "message": "Scraping accepted and running in background",
        "run_id": request.run_id,
        "url": request.url
    }


async def _execute_scrape_background(request: ScrapingRequest, session_id: str):
    """
    Execute scraping in the background. All results are reported via ASP.NET callbacks.
    No HTTP response is generated - the /scrape endpoint already returned 200.
    """
    try:
        # Report start to ASP.NET - run_id is now handled by the model validator
        await aspnet_client.report_scraping_started(
            request.run_id,  # Model validator ensures this is in the right format
            request.scraper_id,
            {
                "scraper_id": request.scraper_id,
                "target_url": request.url,
                "scraper_type": "crawl4ai"
            }
        )

        # Track session in both API layer and engine layer for consistent cleanup
        session_config = {
            "scraper_id": getattr(request, 'scraper_id', 0),
            "target_url": request.url,
            "run_id": request.run_id
        }
        await _shared.adaptive_orchestrator.create_session(session_id, session_config)

        active_sessions[session_id] = {
            "status": SessionStatus.SCRAPING,
            "started_at": datetime.now(timezone.utc),
            "url": request.url,
            "scraper_id": getattr(request, 'scraper_id', 0),
            "session_type": "crawl4ai",
            "completed": 0,
            "error_count": 0
        }
        
        # Log the request details for debugging
        logger.debug(f" Processing request for URL: {request.url}")
        logger.debug(f" Data type: {request.data_type}")
        logger.debug(f" Run ID: {request.run_id}, Scraper ID: {request.scraper_id}")

        # Log discovery config flow
        if request.use_intelligent_discovery and request.discovery_config:
            logger.debug(f"[CONFIG] Discovery config from ASP.NET: use_intelligent_discovery={request.use_intelligent_discovery}, max_depth={getattr(request.discovery_config, 'max_depth', 'NOT SET')}, max_pages={getattr(request.discovery_config, 'max_pages', 'NOT SET')}, strategy={getattr(request.discovery_config, 'strategy', 'NOT SET')}")
        else:
            logger.warning(f"[PHASE 2 CONFIG] No discovery config - use_intelligent_discovery={request.use_intelligent_discovery if hasattr(request, 'use_intelligent_discovery') else 'NOT SET'}")

        # Check if schema is in the extraction strategy
        if hasattr(request, 'config') and request.config and hasattr(request.config, 'extraction_strategy'):
            extraction_strategy = request.config.extraction_strategy
            if hasattr(extraction_strategy, 'extraction_schema') and extraction_strategy.extraction_schema:
                logger.debug(f" Schema received from ASP.NET: {type(extraction_strategy.extraction_schema)}")
                if isinstance(extraction_strategy.extraction_schema, dict):
                    logger.debug(f" Schema structure: {list(extraction_strategy.extraction_schema.keys())}")
            else:
                logger.warning(" No schema found in extraction strategy")
        else:
            logger.warning(" No extraction strategy found in request config")
        
        # Execute scraping
        result = await _shared.adaptive_orchestrator.scrape_single(request)

        # CRITICAL: Log extraction results for debugging
        logger.debug(f" Scraping completed - Success: {result.success}")
        logger.debug(f" Result URL: {result.url if hasattr(result, 'url') else 'N/A'}")
        logger.debug(f" Has extracted_content: {bool(result.extracted_content) if hasattr(result, 'extracted_content') else False}")
        if hasattr(result, 'extracted_content') and result.extracted_content:
            content_preview = str(result.extracted_content)[:500] if result.extracted_content else 'None'
            logger.debug(f" Extracted content preview (first 500 chars): {content_preview}")
            logger.debug(f" Extracted content length: {len(str(result.extracted_content))}")
        else:
            logger.warning("No extracted content returned from scraper!")

        if hasattr(result, 'error_message') and result.error_message:
            logger.error(f"Scraping error: {result.error_message}")

        # Update session (if it still exists - may have been stopped during scraping)
        if session_id in active_sessions:
            active_sessions[session_id]["status"] = SessionStatus.COMPLETED
            active_sessions[session_id]["result"] = result
        else:
            logger.warning(f"Session {session_id} was removed during scraping (likely stopped by user)")

        # Send results to ASP.NET with both structured data and raw content
        if result.success:
            results_dict = result.dict()

            # Extraction mode is always LLM - no other modes supported
            extraction_mode = ExtractionMode.LLM
            if hasattr(request, 'config') and request.config:
                # from_string always returns LLM regardless of input
                raw_mode = getattr(request.config, 'extraction_mode', ExtractionMode.LLM)
                if isinstance(raw_mode, str):
                    extraction_mode = ExtractionMode.from_string(raw_mode)
                else:
                    extraction_mode = ExtractionMode.LLM

            logger.info(f"[EXTRACTION MODE] Using extraction mode: {extraction_mode.value}")

            # Perform extraction based on mode
            extraction_result = await perform_extraction_with_mode(result, request, extraction_mode)
            logger.info(f"[EXTRACTION MODE] Extraction result: success={extraction_result['success']}, mode={extraction_result['extraction_mode']}")

            # Get LLM extracted data - no fallbacks, no traditional
            parsed_data = extraction_result.get("llm_data")

            # If extraction failed, report failure via callback and stop
            if not extraction_result["success"]:
                error_msg = extraction_result.get("error", "Extraction failed with no data")
                logger.error(f"[EXTRACTION MODE] FAILED: {error_msg}")
                await aspnet_client.report_scraping_failed(
                    run_id=request.run_id,
                    scraper_id=request.scraper_id,
                    error=f"Extraction failed: {error_msg}"
                )
                if session_id in active_sessions:
                    active_sessions[session_id]["status"] = SessionStatus.FAILED
                return

            # Set the extracted data directly - already parsed by extraction mode system
            if isinstance(parsed_data, dict):
                results_dict["data"] = parsed_data
            elif isinstance(parsed_data, list):
                results_dict["data"] = {"items": parsed_data}

            # Add extraction metadata
            results_dict["_extraction_mode"] = extraction_result["extraction_mode"]
            results_dict["_template_used"] = extraction_result.get("template_used")

            # Check if this is boat-specific data and use appropriate callback
            data_type = getattr(request, 'data_type', '').lower()
            is_boat_discovery = data_type == 'boat_discovery' or 'discovery' in data_type
            is_boat_specifications = data_type == 'boat_specifications' or 'specifications' in data_type

            logger.debug(f" Data type classification - data_type: '{data_type}', is_boat_discovery: {is_boat_discovery}, is_boat_specifications: {is_boat_specifications}")
            logger.debug(f" Has parsed_data: {bool(parsed_data)}, Type: {type(parsed_data) if parsed_data else 'None'}")

            if is_boat_discovery and parsed_data:
                # Use the boat discovery workflow for processing
                try:
                    logger.debug(" Processing boat discovery data using workflow orchestrator")
                    logger.debug(f" Sending to boat discovery workflow with {len(parsed_data) if isinstance(parsed_data, list) else 'dict'} data")
                    
                    # Process using the dedicated workflow
                    processing_result = await process_boat_discovery(
                        run_id=request.run_id,
                        scraper_id=request.scraper_id,
                        extracted_data=parsed_data,
                        source_url=request.url
                    )
                    
                    if processing_result["success"]:
                        logger.debug(f" Boat discovery workflow completed: {processing_result['message']}")
                        # Update results with processed boat data
                        results_dict["boat_discovery_result"] = processing_result
                    else:
                        logger.warning(f" Boat discovery workflow failed: {processing_result['message']}")
                        # Continue with standard callback but include error info
                        results_dict["boat_discovery_error"] = processing_result.get("error", "Unknown error")
                        
                except Exception as e:
                    logger.error(f" Failed to process boat discovery with workflow: {e}")
                    # Fall back to standard callback for error visibility
                    await aspnet_client.report_scraping_completed(
                        run_id=request.run_id,
                        scraper_id=request.scraper_id,
                        results={
                            **results_dict,
                            "SessionId": f"{request.run_id}_{request.scraper_id}",
                            "success": True,
                            "error_message": f"Boat discovery workflow failed: {e}"
                        }
                    )
            elif is_boat_specifications and parsed_data:
                # Use the boat specifications workflow for processing
                try:
                    logger.debug(" Processing boat specifications using workflow orchestrator")

                    # Process using the dedicated workflow - pass enrichment context from request
                    processing_result = await process_boat_specifications(
                        run_id=request.run_id,
                        scraper_id=request.scraper_id,
                        extracted_data=parsed_data,
                        source_url=request.url,
                        enrichment_job_id=getattr(request, 'enrichment_job_id', None),
                        make=getattr(request, 'make', None),
                        model=getattr(request, 'model', None)
                    )
                    
                    if processing_result["success"]:
                        logger.debug(f" Boat specifications workflow completed: {processing_result['message']}")
                        # Update results with processed specifications
                        results_dict["boat_specifications_result"] = processing_result
                    else:
                        logger.warning(f" Boat specifications workflow failed: {processing_result['message']}")
                        # Continue with standard callback but include error info
                        results_dict["boat_specifications_error"] = processing_result.get("error", "Unknown error")
                        
                except Exception as e:
                    logger.error(f" Failed to process boat specifications with workflow: {e}")
                    # Fall back to standard callback for error visibility
                    await aspnet_client.report_scraping_completed(
                        run_id=request.run_id,
                        scraper_id=request.scraper_id,
                        results={
                            **results_dict,
                            "SessionId": f"{request.run_id}_{request.scraper_id}",
                            "success": True,
                            "error_message": f"Boat specifications workflow failed: {e}"
                        }
                    )
            else:
                # Use standard scraping callback for non-boat data
                logger.debug(f" Using standard scraping callback for run {request.run_id}")
                logger.debug(f" Preparing standard callback with data keys: {list(results_dict.keys())}")
                logger.debug(f" Has 'data' key: {'data' in results_dict}, Has 'extracted_content': {'extracted_content' in results_dict}")
                await aspnet_client.report_scraping_completed(
                    run_id=request.run_id,
                    scraper_id=request.scraper_id,
                    results={
                        **results_dict,
                        "SessionId": f"{request.run_id}_{request.scraper_id}",  # Add SessionId for validation (PascalCase for ASP.NET)
                        "success": True
                    }
                )
        else:
            # Build a meaningful error message from available result info
            error_msg = result.error_message if hasattr(result, 'error_message') and result.error_message else None
            if not error_msg:
                status_code = getattr(result, 'status_code', None)
                if status_code:
                    error_msg = f"Page returned HTTP {status_code} for {request.url}"
                else:
                    error_msg = f"Scraping failed for {request.url} (no content returned)"
            logger.warning(f"Scraping failed - reporting failure to ASP.NET. Reason: {error_msg}")
            await aspnet_client.report_scraping_failed(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                error=error_msg
            )
        
        # Mark as failed for unsuccessful scraping
        if not result.success:
            if session_id in active_sessions:
                active_sessions[session_id]["status"] = SessionStatus.FAILED

    except asyncio.CancelledError:
        logger.warning(f"Scraping cancelled for session {session_id}")
        if session_id in active_sessions:
            active_sessions[session_id]["status"] = SessionStatus.CANCELLED
        try:
            await aspnet_client.report_scraping_failed(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                error="Scraping was cancelled"
            )
        except Exception:
            logger.error(f"Failed to report cancellation to ASP.NET for session {session_id}")

    except Exception as e:
        logger.error(f"[CRITICAL ERROR] Background scraping failed for {request.url}: {str(e)}")
        import traceback
        logger.error(f"[CRITICAL ERROR] Traceback: {traceback.format_exc()}")

        if session_id in active_sessions:
            active_sessions[session_id]["status"] = SessionStatus.FAILED
            active_sessions[session_id]["error"] = str(e)

        try:
            await aspnet_client.report_scraping_failed(
                run_id=request.run_id,
                scraper_id=request.scraper_id,
                error=str(e)
            )
        except Exception as callback_error:
            logger.error(f"[CRITICAL ERROR] Failed to report error to ASP.NET: {callback_error}")

    finally:
        # Clean up task reference
        scraping_tasks.pop(session_id, None)
        # Schedule delayed session cleanup. Park the task on scraping_tasks
        # under a synthetic key so the event loop's weak-ref doesn't GC it
        # mid-execution — losing a cleanup leaks the FlareSolverr/Chrome
        # session for the full TTL window.
        cleanup_task = asyncio.create_task(cleanup_session(session_id))
        cleanup_key = f"_cleanup:{session_id}"
        scraping_tasks[cleanup_key] = cleanup_task
        cleanup_task.add_done_callback(lambda _t: scraping_tasks.pop(cleanup_key, None))


@router.post("/batch")
async def scrape_batch(
    request: BatchScrapingRequest,
    background_tasks: BackgroundTasks
):
    """
    Scrape multiple URLs with concurrency control
    """
    
    batch_id = f"batch_{request.run_id}"

    try:
        # Evict old terminal sessions if we're at capacity
        _evict_old_sessions()

        # Initialize batch session
        active_sessions[batch_id] = {
            "status": SessionStatus.PROCESSING,
            "started_at": datetime.now(timezone.utc),
            "total_urls": len(request.urls),
            "completed": 0,
            "results": []
        }
        
        # Execute batch scraping
        task = asyncio.create_task(
            execute_batch_scraping(
                batch_id=batch_id,
                request=request
            )
        )
        
        scraping_tasks[batch_id] = task
        
        # Schedule cleanup
        background_tasks.add_task(cleanup_session, batch_id)
        
        return {
            "success": True,
            "batch_id": batch_id,
            "total_urls": len(request.urls),
            "message": f"Batch scraping started for {len(request.urls)} URLs"
        }
        
    except Exception as e:
        logger.error(f"Failed to start batch scraping: {str(e)}")
        raise HTTPException(status_code=500, detail="Internal server error")


async def execute_batch_scraping(
    batch_id: str,
    request: BatchScrapingRequest
) -> List[ScrapingResponse]:
    """Execute batch scraping"""
    
    try:
        # Execute batch
        results = await _shared.adaptive_orchestrator.scrape_batch(request)
        
        # Update session (if it still exists - may have been stopped)
        if batch_id in active_sessions:
            active_sessions[batch_id]["status"] = SessionStatus.COMPLETED
            active_sessions[batch_id]["results"] = [r.dict() for r in results]
            active_sessions[batch_id]["completed_at"] = datetime.now(timezone.utc)
        else:
            logger.warning(f"Batch session {batch_id} was removed during scraping (likely stopped by user)")
        
        # Report results to ASP.NET
        for result in results:
            if result.success:
                await aspnet_client.report_scraping_completed(
                    run_id=request.run_id,
                    scraper_id=getattr(request, 'scraper_id', 0),
                    results=result.dict()
                )
            else:
                # Extract numeric run_id for batch operations
                try:
                    batch_run_id = int(request.run_id)
                except (ValueError, TypeError):
                    batch_run_id = abs(hash(str(request.run_id))) % (10**8)
                    
                await aspnet_client.report_scraping_failed(
                    run_id=batch_run_id,
                    scraper_id=0,  # Use 0 for batch operations since we don't have a specific scraper_id
                    error=result.error_message or "Unknown error"
                )
        
        return results
        
    except Exception as e:
        logger.error(f"Batch scraping failed: {str(e)}")
        if batch_id in active_sessions:
            active_sessions[batch_id]["status"] = SessionStatus.FAILED
            active_sessions[batch_id]["error"] = str(e)
        raise


@router.post("/adaptive")
async def scrape_adaptive(
    request: AdaptiveScrapingRequest,
    background_tasks: BackgroundTasks
):
    """
    Perform adaptive scraping with intelligent crawling
    """
    
    adaptive_id = f"adaptive_{request.run_id}"

    try:
        # Evict old terminal sessions if we're at capacity
        _evict_old_sessions()

        # Initialize session
        active_sessions[adaptive_id] = {
            "status": SessionStatus.DISCOVERING,
            "started_at": datetime.now(timezone.utc),
            "start_url": request.start_url,
            "query": request.query
        }
        
        # Execute adaptive scraping
        task = asyncio.create_task(
            execute_adaptive_scraping(
                adaptive_id=adaptive_id,
                request=request
            )
        )
        
        scraping_tasks[adaptive_id] = task
        
        return {
            "success": True,
            "session_id": adaptive_id,
            "message": "Adaptive scraping started"
        }
        
    except Exception as e:
        logger.error(f"Failed to start adaptive scraping: {str(e)}")
        raise HTTPException(status_code=500, detail="Internal server error")


async def execute_adaptive_scraping(
    adaptive_id: str,
    request: AdaptiveScrapingRequest
) -> Dict[str, Any]:
    """Execute adaptive scraping"""
    
    try:
        # Execute adaptive crawling
        result = await _shared.adaptive_orchestrator.scrape_adaptive(request)
        
        # Update session (if it still exists - may have been stopped)
        if adaptive_id in active_sessions:
            active_sessions[adaptive_id]["status"] = SessionStatus.COMPLETED
            active_sessions[adaptive_id]["result"] = result
            active_sessions[adaptive_id]["completed_at"] = datetime.now(timezone.utc)
        else:
            logger.warning(f"Adaptive session {adaptive_id} was removed during scraping (likely stopped by user)")

        # Report to ASP.NET
        await aspnet_client.report_scraping_completed(
            run_id=request.run_id,
            job_id=adaptive_id,
            results=result
        )
        
        return result
        
    except Exception as e:
        logger.error(f"Adaptive scraping failed: {str(e)}")
        if adaptive_id in active_sessions:
            active_sessions[adaptive_id]["status"] = SessionStatus.FAILED
            active_sessions[adaptive_id]["error"] = str(e)

        # Extract run_id safely from session_id for adaptive operations
        try:
            if hasattr(request, 'session_id') and '_' in request.session_id:
                run_id_for_adaptive = int(request.session_id.split('_')[1])
            elif hasattr(request, 'run_id'):
                run_id_for_adaptive = int(request.run_id) if str(request.run_id).isdigit() else abs(hash(str(request.run_id))) % (10**8)
            else:
                run_id_for_adaptive = 0
        except (ValueError, IndexError):
            run_id_for_adaptive = 0
            
        await aspnet_client.report_scraping_failed(
            run_id=run_id_for_adaptive,
            scraper_id=0,  # Use 0 for adaptive operations since we don't have a specific scraper_id
            error=str(e)
        )
        
        raise


class UrlDiscoveryRequest(BaseModel):
    """
    Canonical URL discovery request model.
    This is the ONE endpoint for all URL discovery operations.
    """
    domain: str = Field(..., min_length=1, max_length=253, description="Domain to discover URLs from (e.g., 'sailboatdata.com')")
    config: Optional[Dict[str, Any]] = Field(default=None, description="Discovery configuration options")

    # Optional: Advanced discovery options for scraping
    discovery_mode: Optional[str] = Field(
        default="basic",
        min_length=1,
        max_length=32,
        description="Discovery mode: 'basic' (sitemap/crawl), 'sailboat' (specialized sailboat discovery), 'comprehensive' (full site analysis)",
    )
    max_pages: Optional[int] = Field(default=50, ge=1, le=100_000, description="Maximum pages to discover (for sailboat/comprehensive modes)")
    max_depth: Optional[int] = Field(default=3, ge=1, le=20, description="Maximum crawl depth (for sailboat/comprehensive modes)")
    quality_threshold: Optional[float] = Field(default=None, ge=0.0, le=1.0, description="Quality threshold for filtering (sailboat mode uses specialized threshold if None)")

    # Optional: ASP.NET integration
    run_id: Optional[int] = Field(default=None, ge=1, description="Scraper run ID for tracking")
    scraper_id: Optional[int] = Field(default=None, ge=1, description="Scraper configuration ID")

    # Execution options
    run_in_background: Optional[bool] = Field(default=False, description="Run discovery in background and return immediately")

    model_config = ConfigDict(
        json_schema_extra={
            "example": {
                "domain": "sailboatdata.com",
                "config": {
                    "source": "sitemap",
                    "pattern": "*/view/*",
                    "max_urls": 500
                },
                "discovery_mode": "basic"
            }
        }
    )


@router.post("/discover", deprecated=True)
async def discover_urls(
    request: UrlDiscoveryRequest,
    background_tasks: BackgroundTasks
):
    """
    CANONICAL URL DISCOVERY ENDPOINT

    Discover URLs from a domain using various strategies. This is the single
    endpoint for all URL discovery operations.

    Discovery Modes:
    - 'basic': Simple sitemap/crawl-based URL discovery (default)
    - 'sailboat': Specialized sailboat listing discovery with quality filtering
    - '': Full site analysis with categorization and deduplication

    For backward compatibility, passing just 'domain' and 'config' performs basic discovery.
    """

    # Check if engine initialized successfully
    if _shared.adaptive_orchestrator is None:
        raise HTTPException(
            status_code=503,
            detail="Crawl4AI engine failed to initialize. Check server logs for details."
        )

    try:
        discovery_mode = request.discovery_mode or "basic"

        # Basic discovery mode - original simple URL discovery
        if discovery_mode == "basic":
            urls = await _shared.adaptive_orchestrator.discover_urls(request.domain, request.config)

            return {
                "success": True,
                "domain": request.domain,
                "discovery_mode": "basic",
                "total_discovered": len(urls),
                "urls": urls
            }

        else:
            raise HTTPException(
                status_code=400,
                detail=(
                    f"Unsupported discovery_mode: {discovery_mode}. "
                    "Only 'basic' is supported on this deprecated endpoint."
                ),
            )

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"URL discovery failed: {str(e)}")
        raise HTTPException(status_code=500, detail="Internal server error")


class BatchUrlDiscoveryRequest(BaseModel):
    """Batch URL discovery request model."""
    domains: List[str] = Field(..., min_length=1, max_length=100, description="Domains to discover URLs from")
    config: Optional[Dict[str, Any]] = Field(default=None)
    discovery_mode: Optional[str] = Field(default="basic", min_length=1, max_length=32)
    max_pages_per_domain: Optional[int] = Field(default=50, ge=1, le=100_000)
    max_depth: Optional[int] = Field(default=3, ge=1, le=20)
    quality_threshold: Optional[float] = Field(default=None, ge=0.0, le=1.0)
    run_id: Optional[int] = Field(default=None, ge=1)
    scraper_id: Optional[int] = Field(default=None, ge=1)
    run_in_background: Optional[bool] = Field(default=True)


@router.post("/discover/batch", deprecated=True)
async def discover_urls_batch(
    request: BatchUrlDiscoveryRequest,
    background_tasks: BackgroundTasks
):
    """
    BATCH URL DISCOVERY ENDPOINT

    Discover URLs from multiple domains in a single request.
    This is the batch version of the canonical /discover endpoint.

    Discovery Modes:
    - 'basic': Simple sitemap/crawl-based URL discovery for each domain
    - 'sailboat': Specialized sailboat listing discovery with quality filtering
    - '': Full site analysis with categorization and deduplication
    """

    if _shared.adaptive_orchestrator is None:
        raise HTTPException(
            status_code=503,
            detail="Crawl4AI engine failed to initialize. Check server logs for details."
        )

    discovery_mode = request.discovery_mode or "basic"
    session_id = f"batch_discovery_{request.run_id}_{request.scraper_id}" if request.run_id and request.scraper_id else f"batch_discovery_{datetime.now(timezone.utc).timestamp()}"

    logger.info(f"Starting batch URL discovery for {len(request.domains)} domains (mode: {discovery_mode})")

    if discovery_mode == "sailboat":
        raise HTTPException(
            status_code=400,
            detail=(
                "discovery_mode='sailboat' is not supported on the batch "
                "discovery endpoint. Use the canonical scrape pipeline."
            ),
        )

    # Basic and modes - process each domain
    try:
        active_sessions[session_id] = {
            "status": SessionStatus.DISCOVERING,
            "started_at": datetime.now(timezone.utc),
            "domains": request.domains,
            "total_domains": len(request.domains),
            "completed_domains": 0,
            "discovery_mode": discovery_mode,
            "type": "batch_discovery"
        }

        all_results = []
        for i, domain in enumerate(request.domains):
            try:
                urls = await _shared.adaptive_orchestrator.discover_urls(domain, request.config)
                all_results.append({
                    "domain": domain,
                    "success": True,
                    "total_discovered": len(urls),
                    "urls": urls
                })
                active_sessions[session_id]["completed_domains"] = i + 1
            except Exception as domain_error:
                all_results.append({
                    "domain": domain,
                    "success": False,
                    "error": str(domain_error),
                    "urls": []
                })

        active_sessions[session_id]["status"] = SessionStatus.COMPLETED

        total_urls = sum(r.get("total_discovered", 0) for r in all_results)
        successful_domains = sum(1 for r in all_results if r.get("success", False))

        return {
            "success": True,
            "session_id": session_id,
            "discovery_mode": discovery_mode,
            "total_domains": len(request.domains),
            "successful_domains": successful_domains,
            "total_urls_discovered": total_urls,
            "results": all_results
        }

    except Exception as e:
        logger.error(f"Batch URL discovery failed: {str(e)}")
        if session_id in active_sessions:
            active_sessions[session_id]["status"] = SessionStatus.FAILED
            active_sessions[session_id]["error"] = str(e)
        raise HTTPException(status_code=500, detail="Internal server error")


