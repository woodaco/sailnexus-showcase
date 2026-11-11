"""LLM server management endpoints (models/health/router/load-balancer/
discovery/website-analysis) carved out of llm_endpoints.py.

Sub-router carries no prefix; the orchestrator includes it under the
original LLM router, preserving every URL verbatim.

(Plan suggested name `token_calculator.py`, but this file has no token-
calculator code; the LLM-server administrative endpoints are what live
here, so the name reflects reality per the task's
"verify against real file structure" guidance.)
"""
import logging
from typing import Dict, Any
from datetime import datetime, timezone

import httpx
from fastapi import APIRouter, HTTPException

from config import get_config
from config import health_status
from extraction.json_repair import parse_llm_json
from api.api_utils import _is_initialization_complete
from transport import get_transport
from transport.http_pool import HttpClientKind, get_client

from .prompt_templates import (
    validate_url_for_fetch,
    _chat_simple,
    DiscoverServersRequest,
    DiscoveredServerResponse,
    DiscoverServersResponse,
)

logger = logging.getLogger(__name__)
router = APIRouter()

@router.get("/models")
async def list_available_models():
    """List available LLM models"""
    try:
        models = await get_transport().list_models()
        return {"models": models}
    except Exception as e:
        logger.error(f"Failed to list models: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/health")
async def llm_health_check():
    """
    Fast LLM health check. Always returns 200 if FastAPI is running.

    CRITICAL: This endpoint is called frequently by .NET ServiceDiscoveryService.
    It must respond quickly (<500ms) and NOT wait for background health monitors.
    """
    from fastapi import status
    from fastapi.responses import JSONResponse

    if not _is_initialization_complete():
        return JSONResponse(
            content={
                "status": "LLM_HEALTH_OK",
                "ready": False,
                "llm_available": False,
                "model_loaded": False,
                "message": "LLM_HEALTH: Service is still initializing",
                "timestamp": datetime.now(timezone.utc).isoformat()
            },
            status_code=status.HTTP_200_OK
        )

    try:
        transport = get_transport()
        llm_reachable = await transport.health_check(quick=True)

        # Model-loaded and cloud-available are internal details the middleware
        # doesn't surface directly; check via health monitor / providers list.
        try:
            from transport.server_health_monitor import get_llm_health_monitor
            monitor = get_llm_health_monitor()
            model_loaded = bool(monitor and getattr(monitor, "any_model_loaded", False))
        except Exception:
            model_loaded = False

        cloud_available = False
        try:
            llm_cfg = get_config().llm
            providers = llm_cfg.providers or []
            cloud_available = any(
                p.get("is_enabled", True) and
                (p.get("provider_type") or p.get("providerType", "")).lower() != "local"
                for p in providers
            )
        except Exception as exc:
            logger.warning("health check: config unavailable: %s", exc)

        is_ready = llm_reachable or cloud_available

        return JSONResponse(
            content={
                "status": "ok" if is_ready else health_status.Degraded,
                "ready": is_ready,
                "llm_available": llm_reachable,
                "cloud_available": cloud_available,
                "model_loaded": model_loaded,
                "message": "LLM service ready (lazy model loading)" if is_ready else "LLM server not reachable",
                "timestamp": datetime.now(timezone.utc).isoformat()
            },
            status_code=status.HTTP_200_OK
        )
    except Exception as e:
        logger.error(f"LLM health check error: {e}")
        return JSONResponse(
            content={
                "status": "ok",
                "ready": False,
                "llm_available": False,
                "model_loaded": False,
                "error": str(e),
                "timestamp": datetime.now(timezone.utc).isoformat()
            },
            status_code=status.HTTP_200_OK
        )

@router.post("/analyze-website")
async def analyze_website_structure(request: Dict[str, Any]):
    """Analyze website HTML structure for scraping template generation"""
    try:
        html_content = request.get("html_content", "")
        url = request.get("url", "")
        domain = request.get("domain", "")

        prompt = f"""You are an expert marine vessel data extraction specialist. Analyze this sailboat/yacht listing website and create a extraction schema.

        URL: {url}
        Domain: {domain}
        Target: Marine vessel listings (sailboats, yachts, powerboats)

        HTML Sample (first 8000 chars):
        ```html
        {html_content[:8000]}
        ```

        Extract complete vessel data schema in JSON format with these exact fields:
        {{
        "layoutType": "grid|list|cards|table",
        "containerSelector": "main listing container CSS selector",
        "detectedFields": [
        {{
        "name": "title|price|location|year|make|model|length|beam|draft|displacement|hull_material|engine|fuel_capacity|water_capacity|berths|heads|description|condition|asking_price",
        "selector": "CSS selector",
        "dataType": "text|price|number|url|date|dimension|weight|volume",
        "confidence": 0.0-1.0,
        "sampleValue": "actual extracted value",
        "isRequired": true/false,
        "alternativeSelectors": ["fallback selectors"]
        }}
        ],
        "specifications": {{
        "dimensions": {{
        "lengthOverall": "selector for LOA",
        "beam": "selector for beam/width",
        "draft": "selector for draft depth",
        "displacement": "selector for weight"
        }},
        "propulsion": {{
        "engineType": "inboard|outboard|saildrive|electric",
        "engineMake": "selector for engine manufacturer",
        "horsepower": "selector for HP rating",
        "fuelType": "gasoline|diesel|electric"
        }},
        "accommodation": {{
        "berths": "selector for sleeping capacity",
        "heads": "selector for number of bathrooms",
        "cabins": "selector for cabin count"
        }}
        }},
        "imageGallery": {{
        "primaryImage": "main photo selector",
        "galleryImages": "additional photos selector",
        "imageAttribute": "src|data-src|style background",
        "thumbnailSelector": "thumbnail navigation"
        }},
        "contactInfo": {{
        "broker": "broker/dealer name selector",
        "phone": "phone number selector",
        "email": "email selector",
        "location": "marina/city location selector"
        }},
        "pagination": {{
        "hasPagination": true/false,
        "nextSelector": "next page button selector",
        "prevSelector": "previous page selector",
        "pageNumbers": "page number links selector",
        "type": "numbered|infinite|loadMore|button"
        }},
        "qualityIndicators": {{
        "hasPrice": true/false,
        "hasImages": true/false,
        "hasSpecs": true/false,
        "isCurrentListing": true/false,
        "dataCompleteness": 0.0-1.0
        }},
        "antiDetection": {{
        "requiresJS": true/false,
        "hasLazyLoading": true/false,
        "usesCaptcha": true/false,
        "hasRateLimit": true/false,
        "detectionLevel": "none|basic|moderate|aggressive"
        }},
        "estimatedItemCount": number,
        "framework": "React|Vue|Angular|vanilla|Drupal|WordPress",
        "patterns": ["specific patterns detected"],
        "recommendations": ["extraction optimization suggestions"]
        }}

        Marine Vessel Priority Fields:
        1. Essential: title, price, year, make, model, length, location, images, contact
        2. Important: beam, draft, engine, fuel_type, hull_material, condition
        3. Valuable: berths, heads, displacement, sail_area, mast_height
        4. Additional: equipment_list, recent_updates, survey_date, asking_history

        Focus on sailboat-specific terminology and measurement units (feet, meters, HP, displacement tons).
        Identify pricing patterns (asking vs listing price, price reductions, "make offer").
        Detect vessel condition indicators (new, used, excellent, fair, project).
        Look for broker vs private seller indicators.
        Note geographic pricing arbitrage opportunities (international listings).

        Provide confidence scores based on selector reliability and sample data quality."""

        llm_cfg = get_config().llm
        resp = await _chat_simple(
            prompt=prompt,
            max_tokens=llm_cfg.num_predict,
            temperature=0.1,
            operation_type="analyze_website",
            response_format="json",
        )

        analysis_text = resp.content or "{}"
        analysis_result = parse_llm_json(analysis_text)
        if analysis_result.success:
            analysis = analysis_result.data
        else:
            analysis = {
                "layoutType": "unknown",
                "containerSelector": "",
                "detectedFields": [],
                "estimatedItemCount": 0,
                "framework": "unknown",
                "patterns": [],
                "recommendations": ["Failed to parse LLM response - manual configuration required"]
            }

        tokens_used = (resp.prompt_tokens or 0) + (resp.completion_tokens or 0)
        return {
            "success": True,
            "analysis": analysis,
            "tokens_used": tokens_used,
            "model_used": resp.model or llm_cfg.model_name
        }

    except Exception as e:
        logger.error(f"Website analysis failed: {e}")
        return {
            "success": False,
            "error": str(e),
            "analysis": {}
        }

@router.post("/fetch-html")
async def fetch_html_content(request: Dict[str, Any]):
    """Fetch HTML content from a URL using appropriate scraping engine."""
    url = request.get("url", "")

    # SSRF Protection: Validate URL before any fetch operation
    await validate_url_for_fetch(url)

    try:
        from engine.playwright_scraper import PlaywrightScraper

        scraper_type = request.get("scraper_type", "playwright")
        options = request.get("options", {})

        if scraper_type == "playwright":
            scraper = PlaywrightScraper({})
            await scraper.initialize()

            try:
                page = await scraper.browser.new_page()

                if "viewport" in options:
                    await page.set_viewport_size(options["viewport"])

                if "user_agent" in options:
                    await page.set_extra_http_headers({
                        "User-Agent": options["user_agent"]
                    })

                await page.goto(url, wait_until="networkidle", timeout=30000)

                if "wait_for_selector" in options:
                    try:
                        await page.wait_for_selector(options["wait_for_selector"], timeout=options.get("wait_timeout", 10000))
                    except (TimeoutError, Exception) as e:
                        logger.warning(f"Selector {options['wait_for_selector']} not found, continuing anyway: {e}")

                html = await page.content()

                return {
                    "success": True,
                    "html": html,
                    "url": url,
                    "content_length": len(html)
                }

            finally:
                await scraper.close()

        else:
            client = get_client(HttpClientKind.Internal)
            headers = {
                "User-Agent": options.get("user_agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36")
            }

            response = await client.get(
                url,
                headers=headers,
                timeout=httpx.Timeout(connect=5.0, read=30.0, write=10.0, pool=5.0),
            )
            response.raise_for_status()

            return {
                "success": True,
                "html": response.text,
                "url": url,
                "content_length": len(response.text)
            }

    except Exception as e:
        logger.error(f"Failed to fetch HTML from {url}: {e}")
        return {
            "success": False,
            "error": str(e),
            "html": "",
            "url": url
        }


@router.get("/router/status")
async def get_router_status():
    """Per-server LLM router status: workers, queues, circuit breakers, strategy."""
    try:
        from transport.transport_lifecycle import get_active_router
        active_router = get_active_router()
        if active_router is None:
            return {"success": False, "error": "router not initialized"}
        return {"success": True, **active_router.snapshot()}
    except Exception as e:
        logger.error(f"Failed to get router status: {e}")
        return {"success": False, "error": str(e)}


@router.get("/router/health")
async def get_router_health():
    """Aggregate health probe: any worker admitting traffic counts as healthy."""
    try:
        from transport.transport_lifecycle import get_active_router
        active_router = get_active_router()
        if active_router is None:
            return {"success": False, "healthy": False, "reason": "router not initialized"}
        snapshot = active_router.snapshot()
        workers = snapshot.get("workers", [])
        admitting = sum(
            1 for w in workers
            if w.get("circuit_state") in ("closed", "half_open")
        )
        return {
            "success": True,
            "healthy": admitting > 0,
            "admitting_workers": admitting,
            "total_workers": len(workers),
            "strategy": snapshot.get("strategy"),
        }
    except Exception as e:
        logger.error(f"Failed to get router health: {e}")
        return {"success": False, "healthy": False, "error": str(e)}


@router.get("/router/metrics")
async def get_router_metrics():
    """Aggregate + per-server LLM router metrics for admin observability.

    Combines the router's per-worker queue/circuit/duration data with the
    health monitor's per-server CPU/memory/GPU metrics so callers receive
    a single, real-data view. No invented numbers — every aggregate is a
    direct sum or weighted average of the underlying snapshot."""
    try:
        from datetime import datetime, timezone

        from transport.transport_lifecycle import get_active_router

        active_router = get_active_router()
        if active_router is None:
            return {"success": False, "error": "router not initialized"}

        snapshot = active_router.snapshot()
        workers = snapshot.get("workers", []) or []

        # Health-monitor metrics (CPU/memory/GPU) are optional — present
        # when the monitor has run a probe cycle and the LLM server
        # exposed resource counters.
        server_health: dict[int, dict] = {}
        try:
            from monitoring import get_health_monitor

            hm = get_health_monitor()
            if hm is not None and hasattr(hm, "get_all_metrics"):
                all_metrics = hm.get_all_metrics() or {}
                for sid, m in all_metrics.items():
                    if hasattr(m, "to_dict"):
                        server_health[int(sid)] = m.to_dict()
        except Exception as health_exc:  # noqa: BLE001
            logger.debug("Health-monitor metrics unavailable: %s", health_exc)

        active_workers = sum(
            1 for w in workers
            if w.get("circuit_state") in ("closed", "half_open")
        )
        total_workers = len(workers)
        queue_depth = sum(int(w.get("queue_depth", 0) or 0) for w in workers)
        active_requests = sum(int(w.get("active", 0) or 0) for w in workers)

        # Weighted by total_requests so noisy idle workers don't drown
        # out a busy worker's real signal. Falls back to simple mean
        # when no worker has handled any requests yet.
        weight_total = sum(int(w.get("total_requests", 0) or 0) for w in workers)
        if weight_total > 0:
            avg_duration_ms = sum(
                float(w.get("avg_duration_ms", 0) or 0)
                * int(w.get("total_requests", 0) or 0)
                for w in workers
            ) / weight_total
            success_rate = sum(
                float(w.get("success_rate", 0) or 0)
                * int(w.get("total_requests", 0) or 0)
                for w in workers
            ) / weight_total
        else:
            avg_duration_ms = (
                sum(float(w.get("avg_duration_ms", 0) or 0) for w in workers) / total_workers
                if total_workers else 0.0
            )
            success_rate = 1.0 if total_workers else 0.0

        memory_samples = [
            float(server_health[int(w.get("server_id"))].get("memory_percent"))
            for w in workers
            if int(w.get("server_id", -1)) in server_health
            and server_health[int(w.get("server_id"))].get("memory_percent") is not None
        ]
        memory_percent = (
            sum(memory_samples) / len(memory_samples) if memory_samples else None
        )

        servers_out = []
        for w in workers:
            sid = int(w.get("server_id", 0) or 0)
            sh = server_health.get(sid, {})
            servers_out.append({
                "server_id": sid,
                "name": w.get("name", ""),
                "url": w.get("url", ""),
                "queue_depth": int(w.get("queue_depth", 0) or 0),
                "active": int(w.get("active", 0) or 0),
                "avg_duration_ms": float(w.get("avg_duration_ms", 0) or 0),
                "success_rate": float(w.get("success_rate", 0) or 0),
                "circuit_state": w.get("circuit_state", "unknown"),
                "is_healthy": w.get("circuit_state") in ("closed", "half_open"),
                "cpu_percent": sh.get("cpu_percent"),
                "memory_percent": sh.get("memory_percent"),
                "gpu_memory_percent": sh.get("gpu_memory_percent"),
            })

        return {
            "success": True,
            "as_of_utc": datetime.now(timezone.utc).isoformat(),
            "active_workers": active_workers,
            "total_workers": total_workers,
            "queue_depth": queue_depth,
            "active_requests": active_requests,
            "avg_duration_ms": round(avg_duration_ms, 2),
            "success_rate": round(success_rate, 4),
            "memory_percent": (
                round(memory_percent, 2) if memory_percent is not None else None
            ),
            "strategy": snapshot.get("strategy", ""),
            "servers": servers_out,
        }
    except Exception as e:
        logger.error(f"Failed to get router metrics: {e}")
        return {"success": False, "error": str(e)}


@router.post("/router/reset/{server_id}")
async def reset_router_circuit(server_id: int):
    """Operator-initiated circuit-breaker reset for a single worker."""
    try:
        from transport.transport_lifecycle import get_active_router
        active_router = get_active_router()
        if active_router is None:
            return {"success": False, "error": "router not initialized"}
        ok = active_router.reset_circuit(server_id)
        return {"success": ok, "server_id": server_id}
    except Exception as e:
        logger.error(f"Failed to reset router circuit: {e}")
        return {"success": False, "error": str(e)}


@router.post("/router/reset-all")
async def reset_all_router_circuits():
    """Reset every worker's circuit breaker to closed."""
    try:
        from transport.transport_lifecycle import get_active_router
        active_router = get_active_router()
        if active_router is None:
            return {"success": False, "error": "router not initialized"}
        count = active_router.reset_all_circuits()
        return {"success": True, "reset_count": count}
    except Exception as e:
        logger.error(f"Failed to reset router circuits: {e}")
        return {"success": False, "error": str(e)}


@router.get("/load-balancer/metrics")
async def get_load_balancer_metrics():
    """Generic (non-LLM) load balancer metrics: scraping/image ops."""
    try:
        from integrations.load_balancer import get_load_balancer
        lb = get_load_balancer()
        return {
            "success": True,
            "metrics": lb.get_metrics(),
            "status": lb.get_status(),
        }
    except Exception as e:
        logger.error(f"Failed to get load balancer metrics: {e}")
        return {"success": False, "error": str(e), "metrics": {}}


@router.get("/load-balancer/status")
async def get_load_balancer_status():
    """Generic (non-LLM) load balancer status."""
    try:
        from integrations.load_balancer import get_load_balancer
        lb = get_load_balancer()
        return {"success": True, "status": lb.get_status()}
    except Exception as e:
        logger.error(f"Failed to get load balancer status: {e}")
        return {"success": False, "error": str(e)}


@router.post("/load-balancer/reload-config")
async def reload_load_balancer_config():
    """Reload generic load balancer configuration from database."""
    try:
        from integrations.load_balancer import get_load_balancer
        lb = get_load_balancer()
        await lb.reload_config()
        return {
            "success": True,
            "message": "Load balancer configuration reloaded",
            "metrics": lb.get_metrics(),
            "status": lb.get_status(),
        }
    except Exception as e:
        logger.error(f"Failed to reload load balancer config: {e}")
        return {"success": False, "error": str(e)}




@router.post("/discover-servers", response_model=DiscoverServersResponse)
async def discover_llm_servers_endpoint(request: DiscoverServersRequest):
    """Discover LLM servers on the local network."""
    import time
    start_time = time.time()

    try:
        from integrations.llm_discovery import get_llm_discovery, discover_llm_servers

        logger.info(f"Starting LLM server discovery (networks={request.networks}, include_localhost={request.include_localhost})")

        discovery = get_llm_discovery()
        networks_to_scan = request.networks or discovery.get_local_networks()

        server_configs = await discover_llm_servers(
            networks=request.networks,
            include_localhost=request.include_localhost
        )

        servers = []
        for server_config in server_configs:
            servers.append(DiscoveredServerResponse(
                name=server_config.get("name", "Unknown"),
                url=server_config.get("url", ""),
                ip=server_config.get("url", "").replace("http://", "").replace(":1234", ""),
                hostname=server_config.get("hostname"),
                server_version=server_config.get("serverVersion"),
                available_models=server_config.get("availableModels", []),
                response_time_ms=server_config.get("responseTimeMs", 0.0),
                priority=server_config.get("priority", 10),
                weight=server_config.get("weight", 100),
                tags=server_config.get("tags", "discovered,auto")
            ))

        scan_duration = (time.time() - start_time) * 1000

        logger.info(f"Discovery complete: found {len(servers)} servers in {scan_duration:.0f}ms")

        return DiscoverServersResponse(
            success=True,
            servers=servers,
            networks_scanned=networks_to_scan,
            scan_duration_ms=scan_duration
        )

    except Exception as e:
        logger.error(f"Server discovery failed: {e}", exc_info=True)
        return DiscoverServersResponse(
            success=False,
            error=str(e),
            scan_duration_ms=(time.time() - start_time) * 1000
        )


# ============== Boat Research with Tool Calling ==============
