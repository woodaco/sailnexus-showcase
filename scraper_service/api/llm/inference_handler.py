"""Inference route handlers carved out of llm_endpoints.py.

Sub-router carries no prefix; the orchestrator (api/llm_endpoints.py)
includes it under the original LLM router (no prefix), preserving every
URL verbatim.
"""
import json
import logging
from typing import Dict, Any, List
from datetime import datetime, timezone

from fastapi import APIRouter, HTTPException

from config import get_config
from extraction.json_repair import parse_llm_json
from transport import (
    ToolRequest,
    get_transport,
)

from .prompt_templates import (
    # Helpers
    _build_budget_for_call,
    _build_messages,
    _chat_simple,
    _generate_structured_with_tools,
    _validate_or_422,
    _build_boat_research_prompts,
    # System prompts
    _SYSTEM_PROMPT_CONDITION,
    _SYSTEM_PROMPT_MARKET_PREDICTION,
    _SYSTEM_PROMPT_ESTIMATE_VALUE,
    _SYSTEM_PROMPT_MARKET_CONTEXT,
    _SYSTEM_PROMPT_NEGOTIATION,
    _SYSTEM_PROMPT_AUTHENTICITY,
    # Request models
    GenerateTextRequest,
    GenerateTextResponse,
    ExtractDataRequest,
    ExtractDataResponse,
    AnalyzeBoatConditionRequest,
    MarketPredictionRequest,
    EstimateMarketValueRequest,
    NegotiationStrategyRequest,
    ListingAuthenticityRequest,
    NaturalLanguageSearchRequest,
    MarketContextNarrativeRequest,
    # Response models
    BoatConditionAnalysisResponse,
    MarketPredictionResponse,
    NegotiationStrategyResponse,
    ListingAuthenticityResponse,
    # Boat-research/tool models
    BoatResearchRequest,
    BoatResearchResponse,
    GenerateWithToolsRequest,
    GenerateWithToolsResponse,
    AvailableToolsResponse,
    ToolCallInfo,
    ToolResultInfo,
    # Constants
    MAX_PROMPT_LENGTH,
)

logger = logging.getLogger(__name__)
router = APIRouter()

@router.post("/generate-text", response_model=GenerateTextResponse)
async def generate_text(request: GenerateTextRequest):
    """Generate text using local LLM"""
    # Input validation: prevent DoS via excessively large prompts
    prompt_length = len(request.prompt)
    if prompt_length > MAX_PROMPT_LENGTH:
        logger.warning(f"Rejected oversized prompt: {prompt_length} characters (max: {MAX_PROMPT_LENGTH})")
        raise HTTPException(
            status_code=400,
            detail=f"Prompt exceeds maximum length of {MAX_PROMPT_LENGTH:,} characters. Received: {prompt_length:,} characters."
        )

    logger.info(f"Generate text request received: prompt_length={prompt_length}, max_tokens={request.max_tokens}")
    try:
        resp = await _chat_simple(
            prompt=request.prompt,
            max_tokens=request.max_tokens,
            temperature=request.temperature,
            model=request.model,
            operation_type="generate_text",
        )

        response_text = resp.content or ""
        tokens_used = (resp.prompt_tokens or 0) + (resp.completion_tokens or 0)
        logger.info(f"Generate text completed: response_length={len(response_text)}, tokens_used={tokens_used}")

        if resp.error:
            logger.warning(f"LLM returned error: {resp.error}")

        # Reasoning-model guardrail: Qwen3 / QwQ / DeepSeek-R1 etc. emit
        # a ``<think>…</think>`` block before the final answer. If the
        # completion-token budget is too small, the model hits the limit
        # mid-reasoning and there is nothing after ``</think>`` —
        # parse_chat_response strips it, leaving the caller with an
        # empty string. Surface the root cause instead of a generic
        # "empty response" error so operators know to raise max_tokens
        # or disable thinking for this prompt.
        if not response_text and (resp.completion_tokens or 0) > 0:
            logger.warning(
                "Generate text produced zero text after reasoning-tag strip: "
                "model=%s completion_tokens=%d finish_reason=%s — likely "
                "exhausted max_tokens inside <think>…</think>. Raise "
                "max_tokens or disable thinking for this prompt.",
                resp.model, resp.completion_tokens, resp.finish_reason,
            )

        return GenerateTextResponse(
            text=response_text,
            tokens_used=tokens_used,
            llm_model_used=resp.model or get_config().llm.model_name or "unknown"
        )

    except Exception as e:
        logger.error(f"Text generation failed: {e}", exc_info=True)
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/extract-data", response_model=ExtractDataResponse)
async def extract_data(request: ExtractDataRequest):
    """Extract structured data from HTML using LLM"""
    try:
        # Parse the extraction template if it's a string
        template = request.extraction_template
        if isinstance(template, str):
            template_result = parse_llm_json(template)
            if template_result.success:
                template = template_result.data

        truncated_html = request.html_content[:5000]
        prompt = f"""
        Extract structured data from the following HTML according to this template:

        Template: {json.dumps(template, indent=2)}

        HTML Content:
        {truncated_html}

        Return the extracted data as a JSON object matching the template structure.
        """

        llm_cfg = get_config().llm
        resp = await _chat_simple(
            prompt=prompt,
            max_tokens=llm_cfg.num_predict,
            temperature=0.3,
            operation_type="extract_data",
            response_format="json",
        )

        extracted_text = resp.content or "{}"

        validate_result = parse_llm_json(extracted_text)
        if validate_result.success:
            extracted_text = json.dumps(validate_result.data)
        else:
            extracted_text = "{}"

        return ExtractDataResponse(
            extracted_data=extracted_text,
            success=True
        )

    except Exception as e:
        logger.error(f"Data extraction failed: {e}")
        return ExtractDataResponse(
            extracted_data="{}",
            success=False,
            error_message=str(e)
        )



@router.post("/analyze-boat-condition")
async def analyze_boat_condition(request: AnalyzeBoatConditionRequest):
    """Analyze boat condition using tool-enabled LLM research."""
    try:
        user_prompt = (
            f"Analyze the condition of this sailboat using the available research tools.\n\n"
            f"Listing description:\n{request.description}\n\n"
            f"Number of images attached: {len(request.image_urls)}\n\n"
            f"Extract the make, model, and year from the description, then search "
            f"forums and reviews for known issues with that specific boat before scoring. "
            f"Return the JSON object described in your instructions."
        )

        llm_cfg = get_config().llm
        analysis = await _generate_structured_with_tools(
            system_prompt=_SYSTEM_PROMPT_CONDITION,
            user_prompt=user_prompt,
            timeout_seconds=float(llm_cfg.condition_analysis_timeout_seconds),
            operation_label="analyze-boat-condition",
            operation_type="analysis_condition",
        )

        analysis.setdefault("analysisDate", datetime.now(timezone.utc).isoformat())
        return _validate_or_422(BoatConditionAnalysisResponse, analysis, "analyze-boat-condition")

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Boat condition analysis failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")



@router.post("/market-prediction")
async def generate_market_prediction(request: MarketPredictionRequest):
    """Generate market prediction using tool-enabled LLM research."""
    try:
        comparables_hint = (
            f"The caller also provided {len(request.comparables)} comparable listings you can reference."
            if request.comparables else
            "No comparable listings were provided by the caller — rely on search_market_data."
        )

        user_prompt = (
            f"Predict how this sailboat's value will evolve using the research tools.\n\n"
            f"Boat:\n"
            f"  Make: {request.make}\n"
            f"  Model: {request.model}\n"
            f"  Year: {request.year}\n"
            f"  Listed Price: ${request.price:,.2f}\n\n"
            f"{comparables_hint}\n\n"
            f"First call search_market_data for current listings of this make/model. "
            f"Then call web_search for broader used-boat market trends. "
            f"Then return the JSON object described in your instructions."
        )

        llm_cfg = get_config().llm
        prediction = await _generate_structured_with_tools(
            system_prompt=_SYSTEM_PROMPT_MARKET_PREDICTION,
            user_prompt=user_prompt,
            timeout_seconds=float(llm_cfg.market_prediction_timeout_seconds),
            operation_label="market-prediction",
            operation_type="analysis_market_prediction",
        )

        prediction.setdefault("currentMarketValue", float(request.price))
        prediction.setdefault("predictionDate", datetime.now(timezone.utc).isoformat())
        return _validate_or_422(MarketPredictionResponse, prediction, "market-prediction")

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Market prediction failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")



@router.post("/estimate-market-value")
async def estimate_market_value(request: EstimateMarketValueRequest):
    """Estimate fair market value using tool-enabled LLM research."""
    try:
        boat_info = request.boat
        comparables = request.comparables

        comparables_json = json.dumps(comparables[:5], indent=2)

        user_prompt = (
            f"Estimate the fair market value for this sailboat.\n\n"
            f"Target Boat:\n"
            f"  Make: {boat_info.get('make', 'Unknown')}\n"
            f"  Model: {boat_info.get('model', 'Unknown')}\n"
            f"  Year: {boat_info.get('year', 'Unknown')}\n"
            f"  Listed Price: ${boat_info.get('price', 0):,.2f}\n\n"
            f"Caller-provided comparables ({len(comparables)} listings):\n"
            f"{comparables_json}\n\n"
            f"First call search_market_data for additional comparables, then "
            f"weigh all evidence and return the JSON object: "
            f'{{"estimated_value": <number>}}'
        )

        result = await _generate_structured_with_tools(
            system_prompt=_SYSTEM_PROMPT_ESTIMATE_VALUE,
            user_prompt=user_prompt,
            timeout_seconds=float(get_config().llm.market_prediction_timeout_seconds),
            operation_label="estimate-market-value",
            operation_type="analysis_market_value",
        )

        value = result.get("estimated_value")
        if isinstance(value, (int, float)) and value > 0:
            return {"estimated_value": float(value)}

        return {"estimated_value": float(boat_info.get("price", 0) or 0)}

    except Exception as e:
        logger.error(f"Market value estimation failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")



@router.post("/market-context-narrative")
async def generate_market_context_narrative(request: MarketContextNarrativeRequest):
    """Produce a grounded market-context narrative for a set of filters.

    The caller supplies pre-computed statistics from the operator's
    database. This endpoint interprets them and optionally enriches with
    external tool evidence.
    """
    stats = request.statistics or {}
    filters = request.filters or {}
    recent = request.recent_top_listings or []

    data_points = int(stats.get("data_point_count", 0) or 0)

    # Short-circuit — no LLM call for empty segments. Saves tokens and
    # removes the "LLM hallucinates from null data" failure mode.
    if data_points < 5:
        return {
            "verdict": "insufficient_data",
            "hotness_score": None,
            "headline": "Not enough active listings in this segment to analyse.",
            "summary": None,
            "insights": [],
            "buying_tips": [],
            "red_flags": [],
            "best_buying_window": None,
            "seasonal_factors": None,
            "inventory_level_label": None,
            "demand_indicators_label": None,
            "price_trend_label": None,
            "caveats": ["Fewer than 5 active listings matched these filters."],
            "confidence": 0,
            "sources": [],
        }

    try:
        stats_json = json.dumps(stats, indent=2, default=str)
        filters_json = json.dumps(filters, indent=2, default=str)
        recent_json = json.dumps(recent[:10], indent=2, default=str) if recent else "[]"

        user_prompt = (
            "Produce a market-context briefing for a sailboat buyer using the "
            "research tools where they add value.\n\n"
            f"Caller filters:\n{filters_json}\n\n"
            f"Pre-computed statistics (ground truth — do not contradict):\n{stats_json}\n\n"
            f"Up to 10 anchor listings from the same segment:\n{recent_json}\n\n"
            "Interpret the data. Call search_market_data to sanity-check the "
            "top make/model picks against the broader public market. Call "
            "web_search for interest-rate climate, seasonal or regional market "
            "color. Then return the JSON object described in your instructions."
        )

        llm_cfg = get_config().llm
        timeout = float(getattr(llm_cfg, "market_context_timeout_seconds", 45))

        narrative = await _generate_structured_with_tools(
            system_prompt=_SYSTEM_PROMPT_MARKET_CONTEXT,
            user_prompt=user_prompt,
            timeout_seconds=timeout,
            operation_label="market-context-narrative",
            operation_type="analysis_market_context",
        )

        return narrative

    except Exception as e:
        logger.error(f"Market context narrative failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")




@router.post("/negotiation-strategy")
async def generate_negotiation_strategy(request: NegotiationStrategyRequest):
    """Generate a negotiation strategy using tool-enabled LLM research."""
    try:
        boat = request.boat
        market_value = request.market_value
        listed_price = boat.get("price", 0) or 0
        price_diff = listed_price - market_value
        price_diff_pct = (price_diff / market_value * 100) if market_value else 0.0

        user_prompt = (
            f"Build a negotiation strategy for this sailboat purchase using the research tools.\n\n"
            f"Boat:\n"
            f"  Make/Model: {boat.get('make', 'Unknown')} {boat.get('model', 'Unknown')}\n"
            f"  Year: {boat.get('year', 'Unknown')}\n"
            f"  Listed Price: ${listed_price:,.2f}\n"
            f"  Estimated Market Value: ${market_value:,.2f}\n"
            f"  Price Difference: ${abs(price_diff):,.2f} "
            f"({'above' if price_diff > 0 else 'below'} market, {price_diff_pct:+.1f}%)\n\n"
            f"First call search_sailing_forums for known issues with this make/model/year — "
            f"those become your leverage points. Then call search_market_data to verify "
            f"the listed price against real comparables. Then return the JSON object "
            f"described in your instructions."
        )

        llm_cfg = get_config().llm
        strategy = await _generate_structured_with_tools(
            system_prompt=_SYSTEM_PROMPT_NEGOTIATION,
            user_prompt=user_prompt,
            timeout_seconds=float(llm_cfg.negotiation_strategy_timeout_seconds),
            operation_label="negotiation-strategy",
            operation_type="analysis_negotiation",
        )

        strategy.setdefault("strategyDate", datetime.now(timezone.utc).isoformat())
        return _validate_or_422(NegotiationStrategyResponse, strategy, "negotiation-strategy")

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Negotiation strategy generation failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")



@router.post("/verify-listing-authenticity")
async def verify_listing_authenticity(request: ListingAuthenticityRequest):
    """Verify listing authenticity using tool-enabled LLM research."""
    try:
        boat = request.boat

        user_prompt = (
            f"Analyze this boat listing for authenticity using the research tools.\n\n"
            f"Listing Details:\n"
            f"  Title: {boat.get('title', 'No title')}\n"
            f"  Price: ${boat.get('price', 0) or 0:,.2f}\n"
            f"  Description: {(boat.get('description') or 'No description')[:500]}\n"
            f"  Location: {boat.get('location', 'Unknown')}\n"
            f"  Seller: {boat.get('seller', 'Unknown')}\n"
            f"  Listing Date: {boat.get('listingDate', 'Unknown')}\n\n"
            f"First web_search for the seller name and any contact info in the description. "
            f"Then search_market_data for the make/model to check whether the listed price "
            f"is plausible. Then return the JSON object described in your instructions."
        )

        llm_cfg = get_config().llm
        analysis = await _generate_structured_with_tools(
            system_prompt=_SYSTEM_PROMPT_AUTHENTICITY,
            user_prompt=user_prompt,
            timeout_seconds=float(llm_cfg.authenticity_check_timeout_seconds),
            operation_label="verify-listing-authenticity",
            operation_type="analysis_authenticity",
        )

        analysis.setdefault("overallAssessment", "Requires further verification")
        analysis.setdefault("riskLevel", "Medium")
        analysis.setdefault("verificationResults", {})
        analysis.setdefault("analysisDate", datetime.now(timezone.utc).isoformat())
        return _validate_or_422(ListingAuthenticityResponse, analysis, "verify-listing-authenticity")

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Listing authenticity verification failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/natural-language-search")
async def process_natural_language_search(request: NaturalLanguageSearchRequest):
    """Process natural language search query"""
    try:
        prompt = f"""
        Convert this natural language boat search query into structured search criteria:

        Query: "{request.query}"

        Extract and structure:
        - Boat type/category
        - Make/manufacturer
        - Model
        - Year range
        - Price range
        - Size/length range
        - Location preferences
        - Specific features
        - Condition requirements

        Return as JSON with search parameters.
        """

        # max_tokens=500 intentionally small — output is a compact search parameter JSON
        resp = await _chat_simple(
            prompt=prompt,
            max_tokens=500,
            temperature=0.3,
            operation_type="natural_language_search",
            response_format="json",
        )

        search_result = parse_llm_json(resp.content or "{}")
        search_params = search_result.data if search_result.success else {}

        return {
            "original_query": request.query,
            "user_id": request.user_id,
            "search_parameters": search_params,
            "interpretation_confidence": 0.8
        }

    except Exception as e:
        logger.error(f"Natural language search processing failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")



@router.post("/research-boat", response_model=BoatResearchResponse)
async def research_boat(request: BoatResearchRequest):
    """Research a boat using AI with tool calling."""
    import time
    start_time = time.time()

    try:
        logger.info(f"Starting boat research for {request.boat_make} {request.boat_model}")

        system_prompt, user_prompt = _build_boat_research_prompts(request)

        cfg = get_config().tool_calling
        llm_model = get_config().llm.model_name or ""

        try:
            from tools.definitions import get_tool_definitions
            tools = get_tool_definitions(enabled_only=True)
        except Exception:
            tools = []

        tool_req = ToolRequest(
            messages=_build_messages(user_prompt, system_prompt),
            tools=tools,
            model=llm_model,
            budget=_build_budget_for_call(),
            max_iterations=request.max_iterations,
            max_tool_calls_per_iteration=cfg.max_tool_calls_per_iteration,
            max_tool_result_length=cfg.max_tool_result_length,
            tool_timeout_seconds=30,
            operation_type="research_boat",
        )

        resp = await get_transport().generate_with_tools(tool_req)

        elapsed = time.time() - start_time
        iterations = 0
        tool_calls_raw: List[Dict[str, Any]] = []
        tool_results_raw: List[Dict[str, Any]] = []
        sources_searched: List[str] = []
        if resp.raw and isinstance(resp.raw, dict):
            iterations = resp.raw.get("iterations", 0) or 0
            tool_calls_raw = resp.raw.get("tool_calls", []) or resp.raw.get("tool_calls_made", []) or []
            tool_results_raw = resp.raw.get("tool_results", []) or []
            sources_searched = resp.raw.get("sources_searched", []) or []

        total_tokens = (resp.prompt_tokens or 0) + (resp.completion_tokens or 0)

        logger.info(
            f"Boat research completed in {elapsed:.1f}s: "
            f"{iterations} iterations, {len(tool_calls_raw)} tool calls"
        )

        tool_calls = [
            ToolCallInfo(
                iteration=tc.get("iteration", 0),
                tool_name=tc.get("tool_name", ""),
                arguments=tc.get("arguments", {})
            )
            for tc in tool_calls_raw
        ]

        tool_results = [
            ToolResultInfo(
                iteration=tr.get("iteration", 0),
                tool_name=tr.get("tool_name", ""),
                success=tr.get("success", False),
                result=tr.get("result") if tr.get("success") else None,
                error=tr.get("error") if not tr.get("success") else None
            )
            for tr in tool_results_raw
        ]

        return BoatResearchResponse(
            success=not resp.error,
            boat_make=request.boat_make,
            boat_model=request.boat_model,
            year=request.year,
            research_question=request.research_question,
            summary=resp.content or "",
            sources_searched=sources_searched,
            tool_calls=tool_calls,
            tool_results=tool_results,
            iterations=iterations,
            total_tokens=total_tokens,
            error=resp.error,
            warning=None,
        )

    except Exception as e:
        logger.error(f"Boat research failed: {e}", exc_info=True)
        return BoatResearchResponse(
            success=False,
            boat_make=request.boat_make,
            boat_model=request.boat_model,
            summary="",
            error=str(e)
        )


@router.post("/generate-with-tools", response_model=GenerateWithToolsResponse)
async def generate_with_tools(request: GenerateWithToolsRequest):
    """Generate a response using tool calling."""
    try:
        logger.info(f"Starting tool-enabled generation, prompt length={len(request.prompt)}")

        cfg = get_config().tool_calling
        llm_model = request.model or get_config().llm.model_name or ""

        try:
            from tools.definitions import get_tool_definitions
            tools = get_tool_definitions(enabled_only=True)
        except Exception:
            tools = []

        tool_req = ToolRequest(
            messages=_build_messages(request.prompt, request.system_prompt),
            tools=tools,
            model=llm_model,
            budget=_build_budget_for_call(),
            max_iterations=request.max_iterations,
            max_tool_calls_per_iteration=cfg.max_tool_calls_per_iteration,
            max_tool_result_length=cfg.max_tool_result_length,
            tool_timeout_seconds=int(request.tool_timeout),
            operation_type="generate_with_tools",
        )

        resp = await get_transport().generate_with_tools(tool_req)

        iterations = 0
        tool_calls_raw: List[Dict[str, Any]] = []
        tool_results_raw: List[Dict[str, Any]] = []
        if resp.raw and isinstance(resp.raw, dict):
            iterations = resp.raw.get("iterations", 0) or 0
            tool_calls_raw = resp.raw.get("tool_calls_made", []) or resp.raw.get("tool_calls", []) or []
            tool_results_raw = resp.raw.get("tool_results", []) or []

        total_tokens = (resp.prompt_tokens or 0) + (resp.completion_tokens or 0)

        tool_calls = [
            ToolCallInfo(
                iteration=tc.get("iteration", 0),
                tool_name=tc.get("tool_name", ""),
                arguments=tc.get("arguments", {})
            )
            for tc in tool_calls_raw
        ]

        tool_results = [
            ToolResultInfo(
                iteration=tr.get("iteration", 0),
                tool_name=tr.get("tool_name", ""),
                success=tr.get("success", False),
                result=tr.get("result") if tr.get("success") else None,
                error=tr.get("error") if not tr.get("success") else None
            )
            for tr in tool_results_raw
        ]

        return GenerateWithToolsResponse(
            success=not resp.error,
            response=resp.content or "",
            tool_calls_made=tool_calls,
            tool_results=tool_results,
            iterations=iterations,
            total_tokens=total_tokens,
            error=resp.error,
            warning=None,
        )

    except Exception as e:
        logger.error(f"Tool-enabled generation failed: {e}", exc_info=True)
        return GenerateWithToolsResponse(
            success=False,
            response="",
            error=str(e)
        )


@router.get("/tools", response_model=AvailableToolsResponse)
async def list_available_tools():
    """List all available research tools."""
    try:
        from tools.definitions import get_tool_definitions

        tools = get_tool_definitions(enabled_only=True)

        return AvailableToolsResponse(
            success=True,
            tools=tools,
            tool_count=len(tools)
        )

    except ImportError as e:
        logger.error(f"Failed to import tool definitions: {e}")
        return AvailableToolsResponse(
            success=False,
            error=f"Tool support not available: {e}"
        )
    except Exception as e:
        logger.error(f"Failed to list tools: {e}")
        return AvailableToolsResponse(
            success=False,
            error=str(e)
        )


@router.post("/tools/{tool_name}/execute")
async def execute_tool_directly(tool_name: str, parameters: Dict[str, Any]):
    """Execute a single tool directly without LLM involvement."""
    try:
        from tools.tool_executor import get_tool_executor, ToolCallStatus

        executor = get_tool_executor()
        result = await executor.execute_tool(tool_name, parameters)

        return {
            "success": result.status == ToolCallStatus.SUCCESS,
            "tool_name": result.tool_name,
            "status": result.status.value,
            "result": result.result,
            "error": result.error_message,
            "execution_time_ms": result.execution_time_ms
        }

    except ImportError as e:
        logger.error(f"Failed to import tool executor: {e}")
        return {
            "success": False,
            "tool_name": tool_name,
            "error": f"Tool support not available: {e}"
        }
    except Exception as e:
        logger.error(f"Tool execution failed: {e}", exc_info=True)
        return {
            "success": False,
            "tool_name": tool_name,
            "error": str(e)
        }


@router.get("/tools/config")
async def get_tool_calling_config():
    """Get the current tool calling configuration."""
    try:
        from tools.definitions import get_tool_config
        from tools.web_search import get_web_search_tool

        tool_config = get_tool_config()
        summary = tool_config.get_config_summary()

        search_tool = get_web_search_tool()
        searxng_healthy = await search_tool.health_check()
        summary["searxng_status"] = "healthy" if searxng_healthy else "unreachable"
        summary["searxng_url"] = search_tool.searxng_base_url

        return {
            "success": True,
            "config": summary
        }

    except ImportError as e:
        logger.error(f"Failed to import tool config: {e}")
        return {
            "success": False,
            "error": f"Tool support not available: {e}"
        }
    except Exception as e:
        logger.error(f"Failed to get tool config: {e}")
        return {
            "success": False,
            "error": str(e)
        }


@router.get("/tools/models")
async def get_tool_calling_compatible_models():
    """Get list of models known to support tool calling."""
    compatible_models = [
        {"name": "llama3.1", "variants": ["llama3.1:8b", "llama3.1:70b", "llama3.1:405b"], "notes": "Excellent tool calling support, recommended"},
        {"name": "llama3.2", "variants": ["llama3.2:1b", "llama3.2:3b"], "notes": "Good for lighter workloads"},
        {"name": "mistral", "variants": ["mistral:7b", "mistral:latest"], "notes": "Good tool calling support"},
        {"name": "mixtral", "variants": ["mixtral:8x7b", "mixtral:8x22b"], "notes": "Strong tool calling capabilities"},
        {"name": "qwen2.5", "variants": ["qwen2.5:7b", "qwen2.5:14b", "qwen2.5:32b", "qwen2.5:72b"], "notes": "Excellent tool calling, good for complex queries"},
        {"name": "qwen3", "variants": ["qwen3:8b", "qwen3:14b"], "notes": "Latest Qwen with improved tool support"},
        {"name": "command-r", "variants": ["command-r:35b", "command-r-plus:104b"], "notes": "Cohere's model with strong tool use"},
        {"name": "firefunction-v2", "variants": ["firefunction-v2:70b"], "notes": "Specialized for function calling"}
    ]

    return {
        "success": True,
        "models": compatible_models,
        "notes": "These models are known to work well with tool calling. "
                 "Smaller models (< 8B parameters) may have inconsistent tool calling behavior."
    }
