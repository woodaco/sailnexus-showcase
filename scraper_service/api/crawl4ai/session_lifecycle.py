"""Session lifecycle, health, and scraper-metadata endpoints carved out
of crawl4ai_api.py.

This sub-router carries no prefix; it is included into the parent router
(`/api/v1`) by the orchestrator, preserving every URL verbatim.
"""
import asyncio
from typing import Dict, Any, Optional
from datetime import datetime, timezone

from fastapi import APIRouter, HTTPException, Query, Body

from models import (
    ScrapingRequest,
    CrawlerRunConfig,
)
from constants.session_status import SessionStatus
from extraction.json_repair import parse_llm_json

from . import _shared
from ._shared import (
    logger,
    active_sessions,
    scraping_tasks,
    aspnet_client,
)

router = APIRouter()  # mounted at /api/v1 by parent

@router.post("/analyze")
async def analyze_website(
    url: str = Body(...),
    config: Optional[CrawlerRunConfig] = Body(None),
    scraper_id: int = Body(0)
):
    """
    Analyze website structure and recommend scraping strategy
    """
    
    try:
        # Execute website analysis
        analysis = await _shared.adaptive_orchestrator.analyze_website(url, config, scraper_id)
        
        return {
            "success": True,
            "analysis": analysis
        }
        
    except Exception as e:
        logger.error(f"Website analysis failed: {str(e)}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/session/{session_id}")
async def get_session_status(session_id: str):
    """Get status and results of a scraping session"""
    
    if session_id not in active_sessions:
        raise HTTPException(status_code=404, detail="Session not found")
    
    return active_sessions[session_id]


@router.post("/session/{session_id}/stop")
async def stop_session(session_id: str):
    """Stop an active scraping session"""
    
    if session_id not in active_sessions:
        raise HTTPException(status_code=404, detail="Session not found")
    
    # Cancel the task if running
    if session_id in scraping_tasks:
        task = scraping_tasks[session_id]
        if not task.done():
            task.cancel()
    
    # Update session status
    active_sessions[session_id]["status"] = SessionStatus.CANCELLED
    active_sessions[session_id]["cancelled_at"] = datetime.now(timezone.utc)
    
    return {
        "success": True,
        "session_id": session_id,
        "message": "Session cancelled"
    }


@router.post("/scraper/{scraper_id}/stop")
async def stop_scraper(scraper_id: int):
    """
    Stop all active scraping sessions for a specific scraper.
    This is the primary endpoint for stopping a scraper from ASP.NET.

    It will:
    1. Cancel all running asyncio tasks for this scraper
    2. Update session statuses to 'cancelled'
    3. Clean up any pending work
    4. Notify ASP.NET via callback if available
    """

    stopped_sessions = []
    failed_sessions = []

    # Find all sessions for this scraper
    sessions_to_stop = []
    for session_id, session in active_sessions.items():
        sid = session.get("scraper_id", 0)
        # Handle both int and string scraper_id
        if isinstance(sid, str):
            try:
                sid = int(sid)
            except (ValueError, TypeError):
                sid = 0

        if sid == scraper_id:
            sessions_to_stop.append(session_id)

    if not sessions_to_stop:
        logger.info(f"No active sessions found for scraper {scraper_id}")
        return {
            "success": True,
            "scraper_id": scraper_id,
            "sessions_stopped": 0,
            "message": "No active sessions found for this scraper"
        }

    logger.info(f"Stopping {len(sessions_to_stop)} sessions for scraper {scraper_id}")

    # Stop each session
    for session_id in sessions_to_stop:
        try:
            # Cancel the asyncio task if running
            if session_id in scraping_tasks:
                task = scraping_tasks[session_id]
                if not task.done():
                    task.cancel()
                    try:
                        # Give task a moment to cancel
                        await asyncio.wait_for(asyncio.shield(task), timeout=2.0)
                    except (asyncio.CancelledError, asyncio.TimeoutError):
                        pass  # Expected
                    except Exception as e:
                        logger.warning(f"Error waiting for task cancellation: {e}")
                del scraping_tasks[session_id]

            # Update session status
            if session_id in active_sessions:
                active_sessions[session_id]["status"] = SessionStatus.CANCELLED
                active_sessions[session_id]["cancelled_at"] = datetime.now(timezone.utc).isoformat()
                active_sessions[session_id]["cancelled_reason"] = "Stopped via admin request"

            stopped_sessions.append(session_id)
            logger.info(f"Successfully stopped session {session_id}")

        except Exception as e:
            logger.error(f"Failed to stop session {session_id}: {e}")
            failed_sessions.append({"session_id": session_id, "error": str(e)})

    # Notify ASP.NET that scraper has been stopped
    try:
        if aspnet_client:
            # Get run_id from the first stopped session
            run_id = 0
            for sid in stopped_sessions:
                if sid in active_sessions:
                    run_id = active_sessions[sid].get("run_id", 0)
                    if run_id:
                        break
            await aspnet_client.report_scraper_stopped(
                scraper_id=scraper_id,
                run_id=run_id,
                sessions_stopped=len(stopped_sessions),
                reason="Admin stop request"
            )
    except Exception as e:
        logger.warning(f"Failed to notify ASP.NET of scraper stop: {e}")

    success = len(failed_sessions) == 0

    return {
        "success": success,
        "scraper_id": scraper_id,
        "sessions_stopped": len(stopped_sessions),
        "sessions_failed": len(failed_sessions),
        "stopped_session_ids": stopped_sessions,
        "failed_sessions": failed_sessions if failed_sessions else None,
        "message": f"Stopped {len(stopped_sessions)} sessions" + (f" ({len(failed_sessions)} failed)" if failed_sessions else "")
    }


@router.get("/sessions")
async def list_active_sessions(include_all: bool = Query(False, description="Include completed/failed sessions")):
    """List active scraping sessions (filters out stale/completed by default)"""

    now = datetime.now(timezone.utc)
    # Sessions older than 2 hours without completion are considered stale
    stale_threshold_seconds = 7200  # 2 hours

    # Terminal statuses that indicate a session is done
    terminal_statuses = {SessionStatus.COMPLETED, SessionStatus.FAILED, SessionStatus.CANCELLED, SessionStatus.ERROR}

    sessions = []
    stale_session_ids = []

    for session_id, session in active_sessions.items():
        # Safe handling of started_at field
        started_at = session.get("started_at")
        if started_at:
            if isinstance(started_at, datetime):
                started_at_dt = started_at
                started_at_str = started_at.isoformat()
            else:
                started_at_str = str(started_at)
                try:
                    started_at_dt = datetime.fromisoformat(started_at_str.replace('Z', '+00:00'))
                except (ValueError, TypeError):
                    started_at_dt = now
        else:
            started_at_dt = now
            started_at_str = now.isoformat()

        status = session.get("status", "unknown").lower()
        age_seconds = (now - started_at_dt).total_seconds()

        # Mark stale sessions for cleanup (running too long without updates)
        if age_seconds > stale_threshold_seconds and status not in terminal_statuses:
            stale_session_ids.append(session_id)
            if not include_all:
                continue  # Skip stale sessions unless include_all is True

        # Skip terminal sessions unless include_all is True
        if status in terminal_statuses and not include_all:
            continue

        sessions.append({
            "session_id": session_id,
            "status": session.get("status", "unknown"),
            "started_at": started_at_str,
            "url": session.get("url") or session.get("start_url", ""),
            "scraper_id": session.get("scraper_id", 0),
            "session_type": session.get("session_type", "crawl4ai"),
            "completed": session.get("completed", 0),
            "error_count": session.get("error_count", 0),
            "items_extracted": session.get("completed", 0),
            "pages_scraped": 1 if session.get("status") == "completed" else 0,
            "age_seconds": int(age_seconds),
            "is_stale": session_id in stale_session_ids
        })

    return {
        "sessions": sessions,
        "total_tracked": len(active_sessions),
        "stale_count": len(stale_session_ids)
    }


@router.post("/session")
async def create_session(
    session_id: str = Body(...),
    config: Dict[str, Any] = Body(...)
):
    """Create a new scraping session with specific configuration"""
    
    try:
        success = await _shared.adaptive_orchestrator.create_session(session_id, config)
        
        if success:
            active_sessions[session_id] = {
                "status": SessionStatus.READY,
                "created_at": datetime.now(timezone.utc),
                "config": config,
                "scraper_id": config.get("scraper_id", 0),
                "url": config.get("target_url", ""),
                "session_type": "crawl4ai"
            }
            
            return {
                "success": True,
                "session_id": session_id,
                "message": "Session created"
            }
        else:
            raise HTTPException(status_code=500, detail="Failed to create session")
            
    except Exception as e:
        logger.error(f"Failed to create session: {str(e)}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.delete("/session/{session_id}")
async def destroy_session(session_id: str):
    """Destroy a scraping session and clean up resources"""
    
    try:
        success = await _shared.adaptive_orchestrator.destroy_session(session_id)
        
        if session_id in active_sessions:
            del active_sessions[session_id]
            
        if session_id in scraping_tasks:
            del scraping_tasks[session_id]
            
        return {
            "success": success,
            "session_id": session_id,
            "message": "Session destroyed"
        }
        
    except Exception as e:
        logger.error(f"Failed to destroy session: {str(e)}")
        raise HTTPException(status_code=500, detail="Internal server error")


async def cleanup_session(session_id: str):
    """Cleanup session after completion"""
    
    # Wait for a delay before cleanup
    await asyncio.sleep(300)  # 5 minutes
    
    # Remove from active sessions
    if session_id in active_sessions:
        try:
            del active_sessions[session_id]
            logger.debug(f"Cleaned up session {session_id}")
        except KeyError:
            pass  # Already cleaned up
    
    # Remove task reference
    if session_id in scraping_tasks:
        try:
            del scraping_tasks[session_id]
        except KeyError:
            pass  # Already cleaned up


@router.post("/sessions/cleanup")
async def cleanup_stale_sessions(
    max_age_hours: float = Query(2.0, description="Max age in hours before a session is considered stale"),
    include_terminal: bool = Query(True, description="Also clean up completed/failed sessions")
):
    """Clean up stale and orphaned sessions"""

    now = datetime.now(timezone.utc)
    stale_threshold_seconds = max_age_hours * 3600
    terminal_statuses = {SessionStatus.COMPLETED, SessionStatus.FAILED, SessionStatus.CANCELLED, SessionStatus.ERROR}

    sessions_to_remove = []
    for session_id, session in active_sessions.items():
        started_at = session.get("started_at")
        if started_at:
            if isinstance(started_at, datetime):
                started_at_dt = started_at
            else:
                try:
                    started_at_dt = datetime.fromisoformat(str(started_at).replace('Z', '+00:00'))
                except (ValueError, TypeError):
                    started_at_dt = now
        else:
            started_at_dt = now

        status = session.get("status", "unknown").lower()
        age_seconds = (now - started_at_dt).total_seconds()

        # Mark for removal if:
        # 1. Session is stale (too old and not terminal)
        # 2. Session is terminal and include_terminal is True
        if age_seconds > stale_threshold_seconds:
            sessions_to_remove.append(session_id)
        elif status in terminal_statuses and include_terminal:
            sessions_to_remove.append(session_id)

    # Remove marked sessions
    removed_count = 0
    for session_id in sessions_to_remove:
        if session_id in active_sessions:
            del active_sessions[session_id]
            removed_count += 1
        if session_id in scraping_tasks:
            del scraping_tasks[session_id]

    logger.info(f"Cleaned up {removed_count} stale/completed sessions")

    return {
        "success": True,
        "removed_count": removed_count,
        "remaining_sessions": len(active_sessions),
        "removed_session_ids": sessions_to_remove
    }


@router.delete("/sessions/all")
async def clear_all_sessions():
    """Clear ALL sessions (use with caution - for debugging/admin only)"""

    count = len(active_sessions)
    active_sessions.clear()
    scraping_tasks.clear()

    logger.warning(f"Cleared all {count} sessions (admin action)")

    return {
        "success": True,
        "cleared_count": count,
        "message": "All sessions cleared"
    }


@router.get("/crawl4ai/health")
async def crawl4ai_health_check():
    """
    Check Crawl4AI scraper health.

    CONSISTENT PATTERN: Always returns HTTP 200. Use 'ready' field for initialization state.
    This endpoint is at /api/v1/crawl4ai/health to avoid conflict with main /api/v1/health.
    """
    from fastapi import status
    from fastapi.responses import JSONResponse
    from datetime import datetime

    # Check initialization state - but always return 200
    try:
        from main import is_initialization_complete
        initialization_complete = is_initialization_complete()
    except ImportError:
        initialization_complete = False

    if not initialization_complete:
        return JSONResponse(
            content={
                "status": "C4AI_HEALTH_OK",  # UNIQUE: crawl4ai_api.py crawl4ai_health
                "ready": False,
                "message": "C4AI_HEALTH: Service is still initializing",
                "timestamp": datetime.now(timezone.utc).isoformat()
            },
            status_code=status.HTTP_200_OK
        )

    return JSONResponse(
        content={
            "status": SessionStatus.OK,
            "ready": True,
            "active_sessions": len(active_sessions),
            "version": "2.0.0",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "features": [
                "single_page_scraping",
                "batch_processing",
                "adaptive_crawling",
                "url_discovery",
                "website_analysis",
                "session_management",
                "llm_extraction",
                "css_extraction",
                "xpath_extraction",
                "regex_extraction",
                "anti_bot",
                "proxy_support",
                "authentication",
                "media_capture"
            ]
        },
        status_code=status.HTTP_200_OK
    )


# All domain-specific processing logic has been moved to ASP.NET backend
# This keeps the Python microservice generic and reusable for any domain


@router.post("/explore")
async def explore_website(
    url: str = Body(...),
    max_pages: int = Body(50),
    analyze_structure: bool = Body(True),
    extract_sample: bool = Body(True),
    timeout: int = Body(60000)
):
    """
    Explore website using Crawl4AI URL Seeding and Deep Crawling for URL discovery
    This endpoint implements the explore functionality using Crawl4AI's advanced discovery features
    """
    
    try:
        from crawl4ai import AsyncUrlSeeder, SeedingConfig
        from crawl4ai.deep_crawling import BFSDeepCrawlStrategy
        from crawl4ai.deep_crawling.filters import FilterChain, DomainFilter
        from urllib.parse import urlparse
        
        logger.debug(f" Starting website exploration for: {url}")
        
        # Parse domain from URL
        parsed_url = urlparse(url)
        domain = parsed_url.netloc
        if not domain:
            raise HTTPException(status_code=400, detail="Invalid URL provided")
        
        discovered_urls = []
        
        # Phase 1: URL Seeding - Discover URLs from sitemaps and common crawl
        logger.debug(f" Phase 1: URL Seeding for domain {domain}")
        try:
            async with AsyncUrlSeeder() as seeder:
                # Try sitemap first (fastest)
                sitemap_config = SeedingConfig(
                    source="sitemap",
                    max_urls=max_pages,
                    extract_head=extract_sample,  # Extract metadata if requested
                    live_check=True,  # Verify URLs are accessible
                    verbose=True,
                    filter_nonsense_urls=True
                )
                
                sitemap_urls = await seeder.urls(domain, sitemap_config)
                logger.debug(f" Found {len(sitemap_urls)} URLs from sitemap")
                
                # If not enough URLs from sitemap, try Common Crawl
                if len(sitemap_urls) < max_pages // 2:
                    cc_config = SeedingConfig(
                        source="cc",
                        max_urls=max_pages - len(sitemap_urls),
                        extract_head=extract_sample,
                        live_check=True,
                        verbose=True,
                        filter_nonsense_urls=True
                    )
                    
                    cc_urls = await seeder.urls(domain, cc_config)
                    logger.debug(f" Found {len(cc_urls)} additional URLs from Common Crawl")
                    sitemap_urls.extend(cc_urls)
                
                # Convert to expected format
                for url_data in sitemap_urls:
                    if url_data.get("status") == "valid":
                        url_entry = {
                            "url": url_data["url"],
                            "title": "",
                            "description": "",
                            "source": "url_seeding"
                        }
                        
                        # Add metadata if available
                        if url_data.get("head_data"):
                            head_data = url_data["head_data"]
                            url_entry["title"] = head_data.get("title", "")
                            url_entry["description"] = head_data.get("meta", {}).get("description", "")
                        
                        discovered_urls.append(url_entry)
                        
        except Exception as e:
            logger.warning(f"URL Seeding failed: {e}, falling back to deep crawling only")
        
        # Phase 2: LLM-Enhanced Discovery - Use LLM to extract boat models from content
        if len(discovered_urls) < max_pages // 3:
            logger.debug(" Phase 2: LLM-Enhanced Discovery using LLM service")
            try:
                # Configure crawler for LLM extraction using dynamic configuration
                # LLM config is now read from environment variables and ASP.NET request config
                from crawl4ai import CacheMode
                from utils.crawl4ai_config_factory import create_crawl4ai_config

                # Build dynamic LLM extraction strategy from config
                # extraction_strategy may have been passed in, or we create one dynamically
                #
                # NOTE(phase-2e): this used to resolve the discovery schema
                # + prompt from ``schemas.boat_extraction_schema`` (deleted
                # in Phase 2e). The DB-driven ExtractionPipeline now owns
                # that content, but Crawl4AI's ``create_llm_extraction_strategy``
                # still takes literal ``schema`` / ``instruction`` kwargs.
                # When no ``extraction_strategy`` is passed in from the
                # caller we fall straight through to the deep-crawl
                # fallback below rather than fabricating a schema here —
                # that path does not depend on the deleted module.
                extraction_strategy = None
                if extraction_strategy is None:
                    raise RuntimeError(
                        "No discovery extraction_strategy provided; falling "
                        "through to deep-crawl path. The LLM discovery "
                        "schema lives in the .NET ExtractionTemplate seed "
                        "data now — pass an extraction_strategy in the "
                        "request or use the /api/v1/boat-extraction/discover-boats "
                        "endpoint which goes through the DB-driven pipeline."
                    )

                crawl_config = create_crawl4ai_config(
                    url=url,
                    extraction_strategy=extraction_strategy,
                    page_timeout=timeout // 5,
                    cache_mode=CacheMode.BYPASS,
                    verbose=True,
                    only_text=False,
                    process_iframes=False
                )
                
                # Scrape the main boat listing page with LLM extraction
                logger.debug(f" Scraping {url} with LLM boat model extraction")
                result = await _shared.adaptive_orchestrator.crawler.arun(url, config=crawl_config)
                
                if result.success and result.extracted_content:
                    # Use JSON parser that handles malformed LLM output
                    parse_result = parse_llm_json(result.extracted_content)
                    if parse_result.success:
                        extracted_data = parse_result.data
                        if parse_result.repair_notes:
                            logger.debug(f"JSON repair notes: {parse_result.repair_notes}")
                        if "boats" in extracted_data:
                            boats = extracted_data["boats"]
                            logger.debug(f" LLM extracted {len(boats)} boat models using method: {parse_result.method_used}")

                            for boat in boats:
                                discovered_urls.append({
                                    "url": boat.get("detail_url", ""),
                                    "title": f"{boat.get('make', '')} {boat.get('model', '')}",
                                    "description": boat.get("brief_description", ""),
                                    "source": "llm_extraction",
                                    "make": boat.get("make", ""),
                                    "model": boat.get("model", ""),
                                    "category": boat.get("category", ""),
                                    "year": boat.get("year"),
                                    "length": boat.get("length"),
                                    "is_discontinued": boat.get("is_discontinued", False),
                                    "thumbnail_url": boat.get("thumbnail_url", "")
                                })
                    else:
                        logger.warning(f"Failed to parse LLM extraction results: {parse_result.original_error}")
                        
                logger.debug(f" LLM extraction added {len(discovered_urls)} total URLs")
                
            except Exception as e:
                logger.warning(f"LLM extraction failed: {e}, falling back to deep crawling")
                
                # Fallback to deep crawling if LLM fails
                try:
                    # Create domain filter to stay within the target domain
                    domain_filter = FilterChain([
                        DomainFilter(allowed_domains=[domain])
                    ])
                    
                    # Configure deep crawling strategy
                    deep_crawl_strategy = BFSDeepCrawlStrategy(
                        max_depth=2,  # Don't go too deep
                        max_pages=max_pages - len(discovered_urls),
                        include_external=False,  # Stay within domain
                        filter_chain=domain_filter
                    )
                    
                    # Use the engine's deep crawling capabilities with universal factory
                    from crawl4ai import CacheMode
                    from utils.crawl4ai_config_factory import create_crawl4ai_config

                    config = create_crawl4ai_config(
                        url=url,
                        page_timeout=timeout // 10,
                        deep_crawl_strategy=deep_crawl_strategy,
                        only_text=True,
                        cache_mode=CacheMode.BYPASS,
                        verbose=True
                    )
                    
                    # Deep crawl starting from the provided URL
                    deep_results = await _shared.adaptive_orchestrator.crawler.arun(url, config=config)
                    
                    if hasattr(deep_results, '__iter__'):
                        # Multiple results from deep crawling
                        for result in deep_results:
                            if result.success:
                                discovered_urls.append({
                                    "url": result.url,
                                    "title": result.metadata.get("title", ""),
                                    "description": result.metadata.get("description", ""),
                                    "source": "deep_crawling"
                                })
                    else:
                        # Single result
                        if deep_results.success:
                            discovered_urls.append({
                                "url": deep_results.url,
                                "title": deep_results.metadata.get("title", ""),
                                "description": deep_results.metadata.get("description", ""),
                                "source": "deep_crawling"
                            })
                    
                    logger.debug(f" Deep crawling fallback added {len(discovered_urls)} total URLs")
                    
                except Exception as fallback_e:
                    logger.warning(f"Deep crawling fallback also failed: {fallback_e}")
        
        # Phase 3: Structure Analysis (if requested)
        structure_analysis = {}
        if analyze_structure and discovered_urls:
            logger.debug(" Phase 3: Analyzing website structure")
            try:
                # Analyze URL patterns
                url_patterns = {}
                for url_entry in discovered_urls:
                    parsed = urlparse(url_entry["url"])
                    path_parts = [part for part in parsed.path.split('/') if part]
                    
                    if path_parts:
                        pattern = '/' + '/'.join(['*' if part.isdigit() or len(part) > 20 else part for part in path_parts])
                        url_patterns[pattern] = url_patterns.get(pattern, 0) + 1
                
                structure_analysis = {
                    "total_urls": len(discovered_urls),
                    "url_patterns": dict(sorted(url_patterns.items(), key=lambda x: x[1], reverse=True)[:10]),
                    "analysis_timestamp": datetime.now(timezone.utc).isoformat()
                }
                
            except Exception as e:
                logger.warning(f"Structure analysis failed: {e}")
                structure_analysis = {"error": str(e)}
        
        # Limit results to max_pages
        if len(discovered_urls) > max_pages:
            discovered_urls = discovered_urls[:max_pages]
        
        logger.debug(f" Website exploration completed: {len(discovered_urls)} URLs discovered")
        
        return {
            "success": True,
            "url": url,
            "discovered_urls": discovered_urls,
            "structure_analysis": structure_analysis,
            "total_discovered": len(discovered_urls),
            "methods_used": ["url_seeding", "deep_crawling"] if len(discovered_urls) > 0 else [],
            "timestamp": datetime.now(timezone.utc).isoformat()
        }
        
    except Exception as e:
        logger.error(f"Website exploration failed for {url}: {str(e)}")
        import traceback
        logger.error(f"Traceback: {traceback.format_exc()}")
        raise HTTPException(status_code=500, detail="Website exploration failed.")


@router.get("/capabilities/{scraper_type}")
async def get_capabilities(scraper_type: str):
    """
    Get capabilities for a specific scraper type.
    Concurrency values are read from config (MAX_CONCURRENT_SCRAPERS),
    not hardcoded. URLs within a single domain are always processed
    sequentially for robots.txt compliance.
    """
    max_sessions = _shared.config.get_int('MAX_CONCURRENT_SCRAPERS', 3)

    capabilities_map = {
        "crawl4ai": {
            "capabilities": [
                "javascript_rendering",
                "css_selectors",
                "xpath_selectors",
                "regex_extraction",
                "llm_extraction",
                "anti_bot",
                "proxy_support",
                "authentication",
                "cookies",
                "headers",
                "wait_for_selector",
                "screenshot",
                "pdf_generation",
                "media_capture"
            ],
            "extraction_strategies": ["css", "xpath", "regex", "llm", "cosine_similarity"],
            "supports_pagination": True,
            "supports_infinite_scroll": True,
            "max_concurrent_sessions": max_sessions,
            "note": "URLs within a single domain are processed sequentially (robots.txt compliance)"
        },
        "adaptive": {
            "capabilities": [
                "adaptive_learning",
                "url_discovery",
                "pattern_recognition",
                "smart_navigation",
                "quality_prediction",
                "llm_extraction",
                "duplicate_detection"
            ],
            "extraction_strategies": ["llm", "adaptive"],
            "supports_pagination": True,
            "supports_infinite_scroll": True,
            "max_concurrent_sessions": max_sessions,
            "note": "URLs within a single domain are processed sequentially (robots.txt compliance)"
        },
        "sailboat_discovery": {
            "capabilities": [
                "sailboat_specific_extraction",
                "model_identification",
                "specification_extraction",
                "price_tracking",
                "image_recognition",
                "llm_extraction",
                "semantic_search"
            ],
            "extraction_strategies": ["llm", "semantic"],
            "supports_pagination": True,
            "supports_infinite_scroll": True,
            "max_concurrent_sessions": max_sessions,
            "note": "URLs within a single domain are processed sequentially (robots.txt compliance)"
        },
        "batch": {
            "capabilities": [
                "concurrent_processing",
                "rate_limiting",
                "batch_operations",
                "progress_tracking"
            ],
            "extraction_strategies": ["css", "xpath", "regex", "llm"],
            "supports_pagination": False,
            "supports_infinite_scroll": False,
            "max_concurrent_sessions": max_sessions,
            "note": "Different domains processed in parallel; same-domain URLs are sequential"
        }
    }

    if scraper_type not in capabilities_map:
        raise HTTPException(status_code=404, detail=f"Scraper type '{scraper_type}' not found")

    return capabilities_map[scraper_type]


@router.post("/test-scraping")
async def test_scraping(request: ScrapingRequest):
    """
    Test a scraper configuration before saving it
    Returns a preview of what would be extracted
    Only available in development/test environments.
    """
    # Guard: Only allow in development/test mode
    if not _shared.config.is_development() and not _shared.config.is_test_mode():
        raise HTTPException(
            status_code=404,
            detail="This endpoint is only available in development mode"
        )

    try:
        logger.info(f"Testing scraper configuration for URL: {request.url}")

        # Execute a quick test scrape with a short timeout
        test_result = await _shared.adaptive_orchestrator.scrape_single(request)

        # Return a preview of the results
        return {
            "success": test_result.success,
            "preview": {
                "url": test_result.url,
                "title": test_result.metadata.get("title", ""),
                "extracted_items_count": len(test_result.extracted_content) if test_result.extracted_content else 0,
                "extracted_content_preview": test_result.extracted_content[:500] if test_result.extracted_content else "",
                "processing_time_ms": test_result.processing_time_ms,
                "links_found": len(test_result.links) if hasattr(test_result, 'links') and test_result.links else 0,
                "images_found": len(test_result.media.images) if hasattr(test_result, 'media') and test_result.media else 0
            },
            "errors": test_result.error_message if not test_result.success else None,
            "warnings": test_result.warnings if hasattr(test_result, 'warnings') else []
        }

    except Exception as e:
        logger.error(f"Test scraping failed: {str(e)}")
        return {
            "success": False,
            "preview": None,
            "errors": str(e),
            "warnings": ["Test scraping encountered an error"]
        }


@router.post("/validate-config")
async def validate_config(request: ScrapingRequest):
    """
    Validate a scraper configuration from ASP.NET
    Checks that all required fields are present and properly formatted
    """
    try:
        validation_results = {
            "valid": True,
            "errors": [],
            "warnings": [],
            "config_summary": {}
        }

        # Validate basic required fields
        if not request.url:
            validation_results["valid"] = False
            validation_results["errors"].append("URL is required")
        else:
            validation_results["config_summary"]["url"] = request.url

        if not request.config:
            validation_results["valid"] = False
            validation_results["errors"].append("Config is required")
        else:
            validation_results["config_summary"]["has_config"] = True

            # Validate extraction strategy
            if hasattr(request.config, 'extraction_strategy') and request.config.extraction_strategy:
                strategy = request.config.extraction_strategy
                validation_results["config_summary"]["extraction_strategy"] = {
                    "provider": strategy.provider if hasattr(strategy, 'provider') else None,
                    "model": strategy.model if hasattr(strategy, 'model') else None,
                    "has_instruction": bool(strategy.instruction) if hasattr(strategy, 'instruction') else False,
                    "has_schema": bool(strategy.extraction_schema) if hasattr(strategy, 'extraction_schema') else False
                }
            else:
                validation_results["warnings"].append("No extraction strategy configured")

        # Validate browser config
        if request.browser_config:
            validation_results["config_summary"]["browser_config"] = {
                "headless": request.browser_config.headless if hasattr(request.browser_config, 'headless') else None,
                "javascript_enabled": request.browser_config.javascript_enabled if hasattr(request.browser_config, 'javascript_enabled') else None,
                "has_user_agent": bool(request.browser_config.user_agent) if hasattr(request.browser_config, 'user_agent') else False
            }
        else:
            validation_results["warnings"].append("No browser config provided - using defaults")

        # Validate discovery config
        if request.use_intelligent_discovery:
            if request.discovery_config:
                validation_results["config_summary"]["discovery_config"] = {
                    "enabled": True,
                    "max_depth": request.discovery_config.max_depth if hasattr(request.discovery_config, 'max_depth') else None,
                    "max_pages": request.discovery_config.max_pages if hasattr(request.discovery_config, 'max_pages') else None,
                    "strategy": request.discovery_config.strategy if hasattr(request.discovery_config, 'strategy') else None
                }

                # Validate discovery settings
                if hasattr(request.discovery_config, 'max_depth') and request.discovery_config.max_depth > 5:
                    validation_results["warnings"].append(f"Discovery max_depth ({request.discovery_config.max_depth}) is very high - this may take a long time")

                if hasattr(request.discovery_config, 'max_pages') and request.discovery_config.max_pages > 100:
                    validation_results["warnings"].append(f"Discovery max_pages ({request.discovery_config.max_pages}) is very high - this may take a long time")
            else:
                validation_results["valid"] = False
                validation_results["errors"].append("use_intelligent_discovery is true but discovery_config is missing")
        else:
            validation_results["config_summary"]["discovery_config"] = {"enabled": False}

        # Validate data type
        if not request.data_type or request.data_type == "generic":
            validation_results["warnings"].append("Using generic data type - consider specifying a more specific type")
        else:
            validation_results["config_summary"]["data_type"] = request.data_type

        # Validate IDs
        validation_results["config_summary"]["run_id"] = request.run_id
        validation_results["config_summary"]["scraper_id"] = request.scraper_id

        # Overall validation
        if not validation_results["errors"]:
            validation_results["message"] = "Configuration is valid"
        else:
            validation_results["message"] = f"Configuration has {len(validation_results['errors'])} errors"

        logger.info(f"Configuration validation result: {validation_results['message']}")
        if validation_results["errors"]:
            logger.error(f"Validation errors: {validation_results['errors']}")
        if validation_results["warnings"]:
            logger.warning(f"Validation warnings: {validation_results['warnings']}")

        return validation_results

    except Exception as e:
        logger.error(f"Configuration validation failed with exception: {str(e)}")
        import traceback
        logger.error(f"Traceback: {traceback.format_exc()}")
        return {
            "valid": False,
            "errors": [f"Validation exception: {str(e)}"],
            "warnings": [],
            "config_summary": {},
            "message": "Configuration validation failed"
        }


@router.on_event("shutdown")
async def shutdown_event():
    """Clean up resources on shutdown"""
    if _shared.adaptive_orchestrator is not None:
        await _shared.adaptive_orchestrator.close()