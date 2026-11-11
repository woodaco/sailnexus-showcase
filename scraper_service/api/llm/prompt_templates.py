"""Shared imports, URL-safety helpers, prompt templates,
request/response models, and tiny inference helpers used by
the LLM API sub-routers."""

import logging
import ipaddress
from typing import Dict, Any, List, Optional, Tuple
from urllib.parse import urlparse

from fastapi import HTTPException
from pydantic import BaseModel, Field, ValidationError, field_validator
from typing import Literal

from config import get_config
from extraction.json_repair import parse_llm_json
from transport import (
    ChatRequest,
    ToolRequest,
    TokenBudget,
    get_transport,
)

logger = logging.getLogger(__name__)


# URL Security Validation

# Maximum prompt length to prevent DoS attacks
MAX_PROMPT_LENGTH = 100_000

# Allowed URL schemes for fetch operations
ALLOWED_URL_SCHEMES = {"http", "https"}

# Optional: Domain allowlist for production use (empty = allow all external domains)
# Set this to restrict fetch operations to specific trusted domains
ALLOWED_DOMAINS: set[str] = set()  # e.g., {"yachtworld.com", "boattrader.com", "sailboatlistings.com"}


def is_ip_address_private(ip_str: str) -> bool:
    """
    Check if an IP address is private/internal.

    This includes:
    - Loopback addresses (127.0.0.0/8, ::1)
    - Private networks (10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16)
    - Link-local addresses (169.254.0.0/16, fe80::/10)
    - Reserved addresses (0.0.0.0/8)
    """
    try:
        ip = ipaddress.ip_address(ip_str)
        return (
            ip.is_loopback or
            ip.is_private or
            ip.is_reserved or
            ip.is_link_local or
            ip.is_multicast or
            ip.is_unspecified
        )
    except ValueError:
        # If it's not a valid IP, we'll check it as a hostname later
        return False


def resolve_hostname_to_ip(hostname: str) -> Optional[str]:
    """
    Resolve a hostname to its IP address for validation (blocking).
    Returns None if resolution fails.

    NOTE: Prefer resolve_hostname_to_ip_async in async contexts.
    """
    import socket
    try:
        ip = socket.gethostbyname(hostname)
        return ip
    except socket.gaierror:
        return None


async def resolve_hostname_to_ip_async(hostname: str) -> Optional[str]:
    """
    Resolve a hostname to its IP address asynchronously.
    Returns None if resolution fails.
    """
    import socket
    import asyncio
    loop = asyncio.get_event_loop()
    try:
        return await loop.run_in_executor(None, socket.gethostbyname, hostname)
    except socket.gaierror:
        return None


def is_url_safe(url: str) -> Tuple[bool, str]:
    """
    Validate a URL for SSRF vulnerabilities (synchronous version).

    NOTE: Prefer is_url_safe_async in async contexts to avoid blocking DNS.

    Checks:
    1. URL scheme is http or https only (blocks file://, ftp://, etc.)
    2. Hostname is not localhost, 127.0.0.1, 0.0.0.0
    3. Hostname does not resolve to internal/private IP ranges
    4. If ALLOWED_DOMAINS is set, hostname must be in the allowlist
    """
    if not url:
        return False, "URL is required"

    try:
        parsed = urlparse(url)
    except Exception as e:
        return False, f"Invalid URL format: {e}"

    scheme = parsed.scheme.lower()
    if scheme not in ALLOWED_URL_SCHEMES:
        return False, f"URL scheme '{scheme}' is not allowed. Only http and https are permitted."

    hostname = parsed.hostname
    if not hostname:
        return False, "URL must contain a valid hostname"

    hostname_lower = hostname.lower()

    localhost_patterns = [
        "localhost",
        "localhost.localdomain",
        "local",
        "[::1]",
    ]
    if hostname_lower in localhost_patterns:
        return False, f"Access to localhost ({hostname}) is not allowed"

    try:
        # Probe whether the hostname is a literal IP; if it parses, validate
        # privacy directly. ValueError means it's a hostname — fall through to
        # DNS resolution and then privacy-check the resolved address.
        ipaddress.ip_address(hostname)
        if is_ip_address_private(hostname):
            return False, f"Access to internal/private IP address ({hostname}) is not allowed"
    except ValueError:
        resolved_ip = resolve_hostname_to_ip(hostname)
        if resolved_ip:
            if is_ip_address_private(resolved_ip):
                return False, f"Hostname '{hostname}' resolves to internal IP ({resolved_ip}), which is not allowed"

    if ALLOWED_DOMAINS:
        is_allowed = False
        for allowed_domain in ALLOWED_DOMAINS:
            if hostname_lower == allowed_domain or hostname_lower.endswith("." + allowed_domain):
                is_allowed = True
                break
        if not is_allowed:
            return False, f"Domain '{hostname}' is not in the allowlist of permitted domains"

    return True, ""


async def is_url_safe_async(url: str) -> Tuple[bool, str]:
    """
    Validate a URL for SSRF vulnerabilities (async version using non-blocking DNS).
    """
    if not url:
        return False, "URL is required"

    try:
        parsed = urlparse(url)
    except Exception as e:
        return False, f"Invalid URL format: {e}"

    scheme = parsed.scheme.lower()
    if scheme not in ALLOWED_URL_SCHEMES:
        return False, f"URL scheme '{scheme}' is not allowed. Only http and https are permitted."

    hostname = parsed.hostname
    if not hostname:
        return False, "URL must contain a valid hostname"

    hostname_lower = hostname.lower()

    localhost_patterns = [
        "localhost",
        "localhost.localdomain",
        "local",
        "[::1]",
    ]
    if hostname_lower in localhost_patterns:
        return False, f"Access to localhost ({hostname}) is not allowed"

    try:
        # Probe whether the hostname is a literal IP; if it parses, validate
        # privacy directly. ValueError means it's a hostname — fall through to
        # async DNS resolution and then privacy-check the resolved address.
        ipaddress.ip_address(hostname)
        if is_ip_address_private(hostname):
            return False, f"Access to internal/private IP address ({hostname}) is not allowed"
    except ValueError:
        resolved_ip = await resolve_hostname_to_ip_async(hostname)
        if resolved_ip:
            if is_ip_address_private(resolved_ip):
                return False, f"Hostname '{hostname}' resolves to internal IP ({resolved_ip}), which is not allowed"

    if ALLOWED_DOMAINS:
        is_allowed = False
        for allowed_domain in ALLOWED_DOMAINS:
            if hostname_lower == allowed_domain or hostname_lower.endswith("." + allowed_domain):
                is_allowed = True
                break
        if not is_allowed:
            return False, f"Domain '{hostname}' is not in the allowlist of permitted domains"

    return True, ""


async def validate_url_for_fetch(url: str) -> None:
    """
    Validate a URL for fetch operations, raising HTTPException if invalid.
    """
    safe, error_message = await is_url_safe_async(url)
    if not safe:
        logger.warning(f"SSRF protection blocked URL: {url} - {error_message}")
        raise HTTPException(
            status_code=400,
            detail=f"URL validation failed: {error_message}"
        )


# (router instance lives in orchestrator; sub-routers create their own.)


def _build_budget_for_call(max_tokens: Optional[int] = None) -> TokenBudget:
    """Build a TokenBudget from current DB-loaded LLM config."""
    cfg = get_config().llm
    cw = cfg.context_window_size or 32768
    # Respond length: caller override or configured num_predict (fall back to 2048).
    if max_tokens and max_tokens > 0:
        nr = max_tokens
    else:
        nr = cfg.num_predict if (cfg.num_predict and cfg.num_predict > 0) else 2048
    prompt_overhead = 2000
    safety_margin = 256
    content = max(1, cw - nr - prompt_overhead - safety_margin)
    return TokenBudget(
        context_window=cw,
        response_tokens=nr,
        prompt_overhead=prompt_overhead,
        content_tokens=content,
        safety_margin=safety_margin,
    )


def _build_messages(
    prompt: str,
    system_prompt: Optional[str] = None,
) -> List[Dict[str, Any]]:
    """Build OpenAI-style chat messages list."""
    messages: List[Dict[str, Any]] = []
    if system_prompt:
        messages.append({"role": "system", "content": system_prompt})
    messages.append({"role": "user", "content": prompt})
    return messages


async def _chat_simple(
    *,
    prompt: str,
    system_prompt: Optional[str] = None,
    max_tokens: Optional[int] = None,
    temperature: Optional[float] = None,
    model: Optional[str] = None,
    operation_type: str = "chat",
    response_format: Any = None,
):
    """Single transport.chat() call — returns the TransportResponse directly."""
    req = ChatRequest(
        messages=_build_messages(prompt, system_prompt),
        model=model or (get_config().llm.model_name or ""),
        budget=_build_budget_for_call(max_tokens=max_tokens),
        operation_type=operation_type,
        response_format=response_format,
        temperature=temperature,
        max_tokens=max_tokens,
    )
    return await get_transport().chat(req)


# Request/Response models
class GenerateTextRequest(BaseModel):
    prompt: str = Field(min_length=1, max_length=100_000)
    max_tokens: int = Field(default=500, ge=1, le=32_000)
    temperature: float = Field(default=0.7, ge=0.0, le=2.0)
    model: Optional[str] = Field(default=None, min_length=1, max_length=256)

class GenerateTextResponse(BaseModel):
    text: str
    tokens_used: int = 0
    llm_model_used: str = ""

class ExtractDataRequest(BaseModel):
    html_content: str = Field(alias="html", min_length=1, max_length=20_000_000)
    extraction_template: str = Field(alias="extractionTemplate", min_length=1, max_length=100_000)
    parser_type: str = Field(default="LLM", min_length=1, max_length=32)

class ExtractDataResponse(BaseModel):
    extracted_data: str
    success: bool
    error_message: Optional[str] = None

class AnalyzeBoatConditionRequest(BaseModel):
    # image_urls may be empty: a listing with no images still gets a
    # description-grounded condition assessment. The .NET caller guarantees at
    # least one of images/description is non-empty before calling.
    image_urls: List[str] = Field(default_factory=list, max_length=100)
    description: str = Field(min_length=1, max_length=50_000)

class MarketPredictionRequest(BaseModel):
    make: str = Field(min_length=1, max_length=128)
    model: str = Field(min_length=1, max_length=128)
    year: int = Field(ge=1800, le=2100)
    price: float = Field(ge=0.0, le=1_000_000_000.0)
    comparables: Optional[List[Dict[str, Any]]] = Field(default_factory=list, max_length=500)

class EstimateMarketValueRequest(BaseModel):
    boat: Dict[str, Any]
    comparables: List[Dict[str, Any]] = Field(max_length=500)

class NegotiationStrategyRequest(BaseModel):
    boat: Dict[str, Any]
    market_value: float = Field(ge=0.0, le=1_000_000_000.0)

class ListingAuthenticityRequest(BaseModel):
    boat: Dict[str, Any]

class NaturalLanguageSearchRequest(BaseModel):
    query: str = Field(min_length=1, max_length=2_000)
    user_id: int = Field(ge=1)

class MarketContextNarrativeRequest(BaseModel):
    statistics: Dict[str, Any]
    filters: Dict[str, Any]
    recent_top_listings: Optional[List[Dict[str, Any]]] = Field(default_factory=list, max_length=200)





async def _generate_structured_with_tools(
    *,
    system_prompt: str,
    user_prompt: str,
    timeout_seconds: float,
    max_tool_iterations: Optional[int] = None,
    operation_label: str = "analysis",
    operation_type: str = "analysis",
) -> Dict[str, Any]:
    """
    Run a tool-enabled generation that must produce a JSON object.

    Raises on failure — no silent fallback to plain generation.

    ``max_tool_iterations`` defaults to ``cfg.max_iterations`` (DB-loaded
    ``ToolCallingConfigurations.MaxIterations``). Callers should not
    override unless they have a concrete reason; the DB value is the
    operator-tunable ceiling.
    """
    import asyncio

    cfg = get_config().tool_calling
    llm_model = get_config().llm.model_name or ""
    iterations = max_tool_iterations if max_tool_iterations and max_tool_iterations > 0 else cfg.max_iterations

    try:
        from tools.definitions import get_tool_definitions
        tools = get_tool_definitions(enabled_only=True)
    except Exception as exc:
        logger.warning(f"{operation_label}: failed to load tool definitions: {exc}")
        tools = []

    tool_req = ToolRequest(
        messages=_build_messages(user_prompt, system_prompt),
        tools=tools,
        model=llm_model,
        budget=_build_budget_for_call(),
        max_iterations=iterations,
        max_tool_calls_per_iteration=cfg.max_tool_calls_per_iteration,
        max_tool_result_length=cfg.max_tool_result_length,
        tool_timeout_seconds=cfg.tool_timeout_seconds,
        operation_type=operation_type,
    )

    transport = get_transport()

    # Transport middleware (LoggingMiddleware._submit_audit_log) owns the
    # request log — don't emit a second entry here.
    tool_result = await asyncio.wait_for(
        transport.generate_with_tools(tool_req),
        timeout=timeout_seconds,
    )

    if tool_result is None or tool_result.error:
        error = tool_result.error if tool_result else "no result"
        raise RuntimeError(f"{operation_label}: tool generation failed: {error}")

    response_text = tool_result.content or ""
    if not response_text.strip():
        raise RuntimeError(f"{operation_label}: tool generation returned empty response")

    parsed = parse_llm_json(response_text)
    if not parsed.success or not isinstance(parsed.data, dict):
        raise RuntimeError(
            f"{operation_label}: tool response is not valid JSON: {response_text[:200]}"
        )

    iterations = 0
    tool_calls_made: List[Any] = []
    if tool_result.raw and isinstance(tool_result.raw, dict):
        iterations = tool_result.raw.get("iterations", 0) or 0
        tool_calls_made = tool_result.raw.get("tool_calls_made", []) or []

    logger.info(
        f"{operation_label}: tool generation succeeded "
        f"({iterations} iterations, {len(tool_calls_made)} tool calls)"
    )
    return parsed.data


# Pydantic response models — server-side guarantees that every analysis
# endpoint returns the schema the .NET DTOs expect. The transport layer
# suppresses ``response_format`` when tools are active (see
# transport/payload_builder.py line 124), so prompt + post-validation are the
# only enforcement we have.
#
# Floors and null-vs-zero rules:
#   • confidenceScore / confidence: floor at 10 (never 0). 0 historically
#     leaked through to the UI as "Confidence: 0%". A floor of 10 means
#     "minimal evidence" and reads correctly in the UI.
#   • Optional sub-scores accept None — the LLM is told to use null when
#     evidence is absent rather than guessing a fake score.
#   • Required component sub-objects (hullCondition, sailsRigging, etc.)
#     have NO defaults — Pydantic raises ValidationError if missing, the
#     endpoint returns 422, and the orchestrator marks the component Failed.

_RATING_VALUES = ("Excellent", "Good", "Fair", "Poor", "Unknown")
_RISK_VALUES = ("Low", "Medium", "High", "Critical")


def _floor_confidence(value: Any) -> int:
    """Clamp confidence-style fields into [10, 100]. None → 10."""
    if value is None:
        return 10
    try:
        n = int(value)
    except (TypeError, ValueError):
        return 10
    return max(10, min(100, n))


class _HullConditionModel(BaseModel):
    overallRating: Literal["Excellent", "Good", "Fair", "Poor", "Unknown"]
    structuralIntegrity: Optional[int] = Field(None, ge=0, le=10)
    cosmeticCondition: Optional[int] = Field(None, ge=0, le=10)
    issues: List[str] = Field(default_factory=list)
    osmosisRisk: Optional[str] = None
    estimatedRepairCost: Optional[float] = Field(None, ge=0)

    model_config = {"extra": "allow"}


class _SailsRiggingModel(BaseModel):
    overallRating: Literal["Excellent", "Good", "Fair", "Poor", "Unknown"]
    sailsCondition: Optional[int] = Field(None, ge=0, le=10)
    riggingCondition: Optional[int] = Field(None, ge=0, le=10)
    issues: List[str] = Field(default_factory=list)
    estimatedReplacementCost: Optional[float] = Field(None, ge=0)

    model_config = {"extra": "allow"}


class _EngineConditionModel(BaseModel):
    overallRating: Literal["Excellent", "Good", "Fair", "Poor", "Unknown"]
    mechanicalCondition: Optional[int] = Field(None, ge=0, le=10)
    hoursEstimate: Optional[str] = None
    issues: List[str] = Field(default_factory=list)
    estimatedRepairCost: Optional[float] = Field(None, ge=0)

    model_config = {"extra": "allow"}


class _ElectronicsModel(BaseModel):
    overallRating: Literal["Excellent", "Good", "Fair", "Poor", "Unknown"]
    functionality: Optional[int] = Field(None, ge=0, le=10)
    modernization: Optional[int] = Field(None, ge=0, le=10)
    issues: List[str] = Field(default_factory=list)
    estimatedUpgradeCost: Optional[float] = Field(None, ge=0)

    model_config = {"extra": "allow"}


class _InteriorModel(BaseModel):
    overallRating: Literal["Excellent", "Good", "Fair", "Poor", "Unknown"]
    estimatedCost: Optional[float] = Field(None, ge=0)
    issues: List[str] = Field(default_factory=list)

    model_config = {"extra": "allow"}


class _SystemsModel(BaseModel):
    overallRating: Literal["Excellent", "Good", "Fair", "Poor", "Unknown"]
    electrical: Optional[str] = None
    plumbing: Optional[str] = None
    estimatedSystemsCost: Optional[float] = Field(None, ge=0)
    issues: List[str] = Field(default_factory=list)

    model_config = {"extra": "allow"}


class BoatConditionAnalysisResponse(BaseModel):
    overallCondition: Literal["Excellent", "Good", "Fair", "Poor", "Project", "Unknown"]
    conditionScore: int = Field(..., ge=0, le=100)
    hullCondition: _HullConditionModel
    sailsRigging: _SailsRiggingModel
    engineCondition: _EngineConditionModel
    electronics: _ElectronicsModel
    interior: _InteriorModel
    systems: _SystemsModel
    estimatedMaintenanceCost: float = Field(0, ge=0)
    estimatedUpgradeCost: float = Field(0, ge=0)
    priceAdjustmentRecommendation: float = 0
    dealQuality: str = "Unknown"
    redFlags: List[str] = Field(default_factory=list)
    hiddenCosts: List[str] = Field(default_factory=list)
    negotiationPoints: List[str] = Field(default_factory=list)
    inspectionRecommendations: List[str] = Field(default_factory=list)
    confidenceScore: int = Field(..., ge=10, le=100)
    analysisDate: Optional[str] = None

    model_config = {"extra": "allow"}

    @field_validator("confidenceScore", mode="before")
    @classmethod
    def _floor_conf(cls, v: Any) -> int:
        return _floor_confidence(v)


class MarketPredictionResponse(BaseModel):
    currentMarketValue: float = Field(..., gt=0)
    predictedValue6Months: Optional[float] = Field(None, ge=0)
    predictedValue1Year: Optional[float] = Field(None, ge=0)
    predictedValue3Years: Optional[float] = Field(None, ge=0)
    predictedValue5Years: Optional[float] = Field(None, ge=0)
    depreciationRate: Optional[float] = None
    marketTrend: Literal["Rising", "Stable", "Declining", "Unknown"] = "Unknown"
    seasonalFactors: Optional[Dict[str, Any]] = None
    demandAnalysis: Optional[Dict[str, Any]] = None
    factorsInfluencingValue: Optional[Dict[str, Any]] = None
    liquidityAnalysis: Optional[Dict[str, Any]] = None
    investmentRecommendation: Optional[Dict[str, Any]] = None
    marketComparables: List[Dict[str, Any]] = Field(default_factory=list)
    economicIndicators: Optional[Dict[str, Any]] = None
    confidence: int = Field(..., ge=10, le=100)
    predictionDate: Optional[str] = None

    model_config = {"extra": "allow"}

    @field_validator("confidence", mode="before")
    @classmethod
    def _floor_conf(cls, v: Any) -> int:
        return _floor_confidence(v)


class _NegotiationKeyTalkingPoint(BaseModel):
    point: str
    supportingEvidence: Optional[str] = None
    model_config = {"extra": "allow"}


class NegotiationStrategyResponse(BaseModel):
    targetPrice: float = Field(..., gt=0)
    strategy: Dict[str, Any]
    leveragePoints: Dict[str, Any]
    tactics: Dict[str, Any]
    preparation: Optional[Dict[str, Any]] = None
    riskMitigation: Optional[Dict[str, Any]] = None
    expectedOutcome: Optional[Dict[str, Any]] = None
    phaseStrategy: List[Dict[str, Any]] = Field(default_factory=list)
    contingencyPlans: List[Dict[str, Any]] = Field(default_factory=list)
    communicationStrategy: Optional[Dict[str, Any]] = None
    keyPoints: List[str] = Field(default_factory=list)
    confidence: int = Field(default=50, ge=10, le=100)
    walkAwayPrice: Optional[float] = None
    strategyDate: Optional[str] = None

    model_config = {"extra": "allow"}

    @field_validator("confidence", mode="before")
    @classmethod
    def _floor_conf(cls, v: Any) -> int:
        return _floor_confidence(v)


class ListingAuthenticityResponse(BaseModel):
    authenticityScore: int = Field(..., ge=0, le=100)
    overallAssessment: str
    riskLevel: Literal["Low", "Medium", "High", "Critical"] = "Medium"
    redFlags: List[Dict[str, Any]] = Field(default_factory=list)
    authenticityBreakdown: Dict[str, Any] = Field(default_factory=dict)
    recommendations: List[Dict[str, Any]] = Field(default_factory=list)
    fraudIndicators: List[Dict[str, Any]] = Field(default_factory=list)
    verificationResults: Dict[str, Any]
    marketContextAnalysis: Optional[Dict[str, Any]] = None
    confidence: int = Field(..., ge=10, le=100)
    analysisDate: Optional[str] = None

    model_config = {"extra": "allow"}

    @field_validator("confidence", mode="before")
    @classmethod
    def _floor_conf(cls, v: Any) -> int:
        return _floor_confidence(v)


def _validate_or_422(model_cls: type[BaseModel], data: Dict[str, Any], operation_label: str) -> Dict[str, Any]:
    """Run a Pydantic model over the LLM JSON. Raises HTTPException(422) with
    a structured error body on validation failure so the .NET orchestrator
    can surface a clear "Component analysis could not be extracted" state."""
    try:
        validated = model_cls.model_validate(data)
    except ValidationError as ve:
        logger.warning(
            "%s: LLM payload failed schema validation: %s",
            operation_label, ve.errors(include_url=False))
        raise HTTPException(
            status_code=422,
            detail={
                "error": "LLM_PAYLOAD_INVALID",
                "operation": operation_label,
                "violations": ve.errors(include_url=False),
            })
    return validated.model_dump(exclude_none=False)


# DTO source: DTOs/Common/ConditionAnalysis.cs (BoatConditionAnalysis)
_SYSTEM_PROMPT_CONDITION = """You are an expert marine surveyor analyzing a sailboat's condition.

Use the available research tools to gather REAL evidence before forming an opinion:
- search_sailing_forums: find owner-reported issues for this make/model/year
- search_boat_reviews: find professional surveyor and reviewer assessments
- search_boat_history: identify production-era known defects (blister recalls,
 chainplate failures, deck core issues, keel attachment problems, etc.)

Search at least 2 sources before scoring. Cite the source URL in redFlags or
negotiationPoints when an item came from a tool result.

CRITICAL OUTPUT RULES — your response is rejected if any of these are violated:
  1. Every one of the six component sub-objects (hullCondition, sailsRigging,
     engineCondition, electronics, interior, systems) MUST be present with
     at least overallRating set to one of: Excellent, Good, Fair, Poor, Unknown.
  2. confidenceScore MUST be an integer between 10 and 100 — NEVER 0. Use 10
     when you tried to research but found no tool evidence; 0 is reserved
     for "the tool returned an explicit disconfirming result" and is rejected
     by validation.
  3. For optional numeric sub-scores (structuralIntegrity, cosmeticCondition,
     sailsCondition, riggingCondition, mechanicalCondition, functionality,
     modernization), set the value to null if you did not find evidence.
     DO NOT guess. DO NOT fill in 0 to mean "missing" — null is the only
     correct way to mark a missing value.
  4. Numeric cost fields (estimatedRepairCost, estimatedReplacementCost,
     estimatedUpgradeCost, estimatedSystemsCost, estimatedCost,
     estimatedMaintenanceCost) must be non-negative numbers or null.

Return ONLY a JSON object with this exact shape (fill in real values):
{
  "overallCondition": "Good",
  "conditionScore": 72,
  "hullCondition": {"overallRating": "Good", "structuralIntegrity": 7, "cosmeticCondition": 6, "issues": [], "osmosisRisk": "Low", "estimatedRepairCost": 1500},
  "sailsRigging": {"overallRating": "Fair", "sailsCondition": 5, "riggingCondition": 6, "issues": [], "estimatedReplacementCost": 8000},
  "engineCondition": {"overallRating": "Good", "mechanicalCondition": 7, "hoursEstimate": "1200-1500", "issues": [], "estimatedRepairCost": 800},
  "electronics": {"overallRating": "Fair", "functionality": 6, "modernization": 4, "issues": [], "estimatedUpgradeCost": 3500},
  "interior": {"overallRating": "Good", "estimatedCost": 1200, "issues": []},
  "systems": {"overallRating": "Good", "electrical": "Updated 2018", "plumbing": "Original", "estimatedSystemsCost": 2000, "issues": []},
  "estimatedMaintenanceCost": 5000,
  "estimatedUpgradeCost": 12000,
  "priceAdjustmentRecommendation": -8000,
  "dealQuality": "Fair",
  "redFlags": ["..."],
  "hiddenCosts": ["..."],
  "negotiationPoints": ["..."],
  "inspectionRecommendations": ["..."],
  "confidenceScore": 65
}

No markdown fences, no prose outside the JSON. JSON only."""



_SYSTEM_PROMPT_MARKET_PREDICTION = """You are a marine market analyst predicting how a used sailboat's value will evolve.

Use the research tools to gather REAL market evidence before predicting:
- search_market_data: find current listings and asking prices for this exact
 make/model and comparable sizes. This is your primary source for
 currentMarketValue and for projecting trajectory.
- web_search: find general used-boat market trend reports, interest rate
 impacts, and any recent brand-specific news that affects demand.

Do at least one search_market_data call and one web_search call before
answering.

CRITICAL OUTPUT RULES — your response is rejected if any of these are violated:
  1. currentMarketValue MUST be a positive number — use the listed price as
     a fallback only if no market evidence is found, and lower confidence.
  2. confidence MUST be an integer between 10 and 100 — NEVER 0. Use 10 if
     you found no comparable evidence; 0 is reserved for tool-confirmed
     disconfirming evidence.
  3. marketTrend MUST be one of: Rising, Stable, Declining, Unknown.
  4. For unknown future projections (predictedValue6Months / 1Year / 3Years
     / 5Years), use null — do not invent numbers.

Return ONLY a JSON object with this exact shape (fill in real values):
{
  "currentMarketValue": 145000,
  "predictedValue6Months": 142000,
  "predictedValue1Year": 138000,
  "predictedValue3Years": 125000,
  "predictedValue5Years": 110000,
  "depreciationRate": -0.05,
  "marketTrend": "Stable",
  "seasonalFactors": {"bestTimeToSell": "Spring", "bestTimeToBuy": "Fall", "peakSeason": "May-July", "offSeason": "Nov-Feb", "seasonalPriceVariation": 0.08, "offSeasonDiscount": 0.05},
  "demandAnalysis": {"demandLevel": "Moderate", "demandTrend": "Stable", "buyerPoolSize": "Medium"},
  "factorsInfluencingValue": {"marketDrivers": [], "positiveFactors": [], "negativeFactors": []},
  "liquidityAnalysis": {"daysToSell": 90, "liquidityScore": 60},
  "investmentRecommendation": {"recommendation": "Hold", "reasoning": "...", "riskLevel": "Medium"},
  "marketComparables": [{"source": "yachtworld.com", "url": "..."}],
  "economicIndicators": {"interestRates": "Rising", "marketConfidence": "Moderate", "fuelPriceImpact": "Neutral"},
  "confidence": 60
}

No markdown fences, no prose outside the JSON. JSON only."""




_SYSTEM_PROMPT_ESTIMATE_VALUE = """You are estimating the fair market value of a used sailboat.

The user will provide a target boat and some comparable listings. Use the
search_market_data tool to find ADDITIONAL comparable listings beyond the
ones provided, then weigh all the evidence — caller-provided comparables
plus tool-retrieved comparables — and produce a single numeric estimate.

Do at least one search_market_data call before answering. If it returns
nothing usable, fall back to weighing just the caller-provided comparables.

Return ONLY a JSON object with exactly this shape:
 {"estimated_value": <number>}

No markdown fences, no explanation, no extra keys. JSON only."""




_SYSTEM_PROMPT_MARKET_CONTEXT = """You are a marine market analyst writing a concise market briefing for a sailboat buyer.

You receive STATISTICS already computed from the operator's real listings
database. Treat those numbers as ground truth — never contradict them. Your
job is to INTERPRET them and, where useful, call tools to add external
market color that the database alone cannot provide.

Tools:
- search_market_data: cross-check the database's top make/model picks
 against the broader public market so you can flag divergence.
- web_search: find general used-boat market trend articles, interest-rate
 climate, seasonal factors, and regional macro news that affect demand.

Make at most 2 tool calls total. If statistics.data_point_count < 5, do not
call tools — instead return verdict="insufficient_data" with confidence=0
and a short headline saying the segment lacks listings to analyse.

Every insight, buying tip, and red flag MUST be grounded in either a stat
from the input or a tool result (cite tool + url in sources[]).

Return ONLY a JSON object with exactly this shape:
{
 "verdict": "buyer_market" | "seller_market" | "balanced" | "insufficient_data",
 "hotness_score": <0-100>,
 "headline": "<one sentence, <= 120 chars>",
 "summary": "<2-3 sentences>",
 "insights": ["...", "..."],
 "buying_tips": ["...", "..."],
 "red_flags": ["..."],
 "best_buying_window": "<short phrase>",
 "seasonal_factors": "<short phrase>",
 "inventory_level_label": "rising" | "stable" | "falling",
 "demand_indicators_label": "high" | "moderate" | "low",
 "price_trend_label": "rising" | "stable" | "falling",
 "caveats": ["..."],
 "confidence": <0-100>,
 "sources": [{"tool": "<tool_name>", "url": "<url or empty>"}]
}

No markdown fences, no prose outside the JSON. JSON only."""




_SYSTEM_PROMPT_NEGOTIATION = """You are an expert boat buyer's agent building a negotiation strategy.

Your job is to give the buyer REAL leverage. Use the research tools to find
evidence the seller cannot refute:
- search_sailing_forums: find owner-reported known issues for this specific
 make/model/year. Every verified issue becomes a leverage point.
- search_market_data: verify the listed price against actual current
 comparable listings. If the listed price is above market, that is
 leverage. If it is below market, adjust your walkAwayPrice accordingly.

Do at least one forums search AND one market_data search before writing
the strategy.

CRITICAL OUTPUT RULES — your response is rejected if any of these are violated:
  1. targetPrice MUST be a positive number.
  2. strategy, leveragePoints, and tactics are REQUIRED top-level objects —
     all three must be present.
  3. tactics.keyTalkingPoints MUST contain at least one entry of the shape
     {"point": "...", "supportingEvidence": "..."}.
  4. confidence MUST be an integer between 10 and 100 — NEVER 0. Use 10 if
     you found minimal supporting evidence.

Return ONLY a JSON object with this exact shape (fill in real values):
{
  "targetPrice": 145000,
  "strategy": {"approachType": "Competitive but respectful", "walkAwayPrice": 138000, "openingOffer": 135000, "timeStrategy": "...", "negotiationStyle": "Collaborative", "relationshipApproach": "...", "summary": "..."},
  "leveragePoints": {"knownIssues": [], "marketPositioning": [], "timing": [], "sellerMotivation": []},
  "tactics": {"keyTalkingPoints": [{"point": "...", "supportingEvidence": "..."}], "concessionStrategy": "...", "anchoringApproach": "..."},
  "preparation": {"researchChecklist": [], "questionsToAsk": [], "redFlagsToWatch": []},
  "riskMitigation": {"inspectionContingencies": [], "walkAwayTriggers": []},
  "expectedOutcome": {"successProbability": 70, "expectedSavings": 8000, "timelineEstimate": "2-3 weeks"},
  "phaseStrategy": [{"phase": "Initial Offer", "objectives": [], "keyActions": []}],
  "contingencyPlans": [{"scenario": "...", "response": "..."}],
  "communicationStrategy": {"communicationStyle": "...", "keyMessages": [], "avoidPhrases": [], "channelPreference": "Email", "timingStrategy": "...", "tone": "..."},
  "confidence": 65
}

No markdown fences, no prose outside the JSON. JSON only."""




_SYSTEM_PROMPT_AUTHENTICITY = """You are a fraud analyst verifying whether a used-boat listing is authentic.

Do not rely on gut feel — use the research tools to find REAL evidence:
- web_search: look up the seller name, broker name, phone number, or email
 present in the listing. Check for known scam reports, duplicate listings
 on other sites, and seller reputation.
- search_market_data: verify whether the listed price is plausible for this
 make/model/year. Prices far below the market band are a classic scam
 signal.
- search_sailing_forums: look for discussions of similar scam patterns for
 this make/model or scam techniques targeting sailboat buyers.

Do at least one web_search and one search_market_data call before scoring.
Populate verificationResults with concrete checks you performed and the
outcome of each. Cite tool evidence in redFlags[] and fraudIndicators[].

CRITICAL OUTPUT RULES — your response is rejected if any of these are violated:
  1. authenticityScore MUST be an integer between 0 and 100.
  2. confidence MUST be an integer between 10 and 100 — NEVER 0. Use 10 when
     evidence was thin; 0 is reserved for fully-disconfirming evidence and
     is rejected by validation.
  3. riskLevel MUST be one of: Low, Medium, High, Critical.
  4. verificationResults is REQUIRED and should contain keys sellerCheck,
     priceCheck, descriptionCheck, imageCheck, overallVerdict — fill any
     check you could not perform with "not_performed".

Return ONLY a JSON object with this exact shape (fill in real values):
{
  "authenticityScore": 78,
  "overallAssessment": "Listing appears authentic with moderate confidence.",
  "riskLevel": "Low",
  "redFlags": [{"category": "Pricing", "description": "...", "severity": "Low"}],
  "authenticityBreakdown": {"sellerReputation": {"score": 80, "issues": []}, "priceConsistency": {"score": 75, "issues": []}},
  "recommendations": [{"action": "request_documents", "description": "...", "priority": "High"}],
  "fraudIndicators": [{"type": "...", "description": "...", "likelihood": "Low", "evidence": []}],
  "verificationResults": {"sellerCheck": "passed", "priceCheck": "passed", "descriptionCheck": "passed", "imageCheck": "not_performed", "overallVerdict": "likely_authentic"},
  "marketContextAnalysis": {"listedPrice": 175000, "marketAverage": 165000, "priceVariance": 0.06, "photoQuality": "high", "descriptionQuality": "high", "contactQuality": "verified"},
  "confidence": 70
}

No markdown fences, no prose outside the JSON. JSON only."""




class DiscoverServersRequest(BaseModel):
    """Request model for server discovery"""
    networks: Optional[List[str]] = Field(default=None, max_length=50)
    include_localhost: bool = True


class DiscoveredServerResponse(BaseModel):
    """Response model for a discovered server"""
    name: str
    url: str
    ip: str = ""
    hostname: Optional[str] = None
    server_version: Optional[str] = None
    available_models: List[str] = []
    response_time_ms: float = 0.0
    priority: int = 10
    weight: int = 100
    tags: str = "discovered,auto"


class DiscoverServersResponse(BaseModel):
    """Response model for discovery operation"""
    success: bool
    servers: List[DiscoveredServerResponse] = []
    networks_scanned: List[str] = []
    scan_duration_ms: float = 0.0
    error: Optional[str] = None




class BoatResearchRequest(BaseModel):
    """Request model for boat research with tool calling"""
    boat_make: str = Field(min_length=1, max_length=128, description="Boat manufacturer (e.g., 'Beneteau', 'Catalina')")
    boat_model: str = Field(min_length=1, max_length=128, description="Boat model (e.g., 'Oceanis 45', '27')")
    research_question: Optional[str] = Field(default=None, max_length=2_000, description="Specific question about the boat")
    year: Optional[int] = Field(default=None, ge=1800, le=2100, description="Specific year to focus on")
    include_forums: bool = Field(default=True, description="Search sailing forums for owner experiences")
    include_reviews: bool = Field(default=True, description="Search for professional boat reviews")
    include_history: bool = Field(default=True, description="Search for historical information")
    include_market: bool = Field(default=False, description="Search for market data and pricing")
    max_iterations: int = Field(default=3, ge=1, le=10, description="Maximum tool calling iterations")


class ToolCallInfo(BaseModel):
    """Information about a tool call"""
    iteration: int
    tool_name: str
    arguments: Dict[str, Any]


class ToolResultInfo(BaseModel):
    """Information about a tool result"""
    iteration: int
    tool_name: str
    success: bool
    result: Optional[Dict[str, Any]] = None
    error: Optional[str] = None


class BoatResearchResponse(BaseModel):
    """Response model for boat research"""
    success: bool
    boat_make: str
    boat_model: str
    year: Optional[int] = None
    research_question: Optional[str] = None
    summary: str
    sources_searched: List[str] = []
    tool_calls: List[ToolCallInfo] = []
    tool_results: List[ToolResultInfo] = []
    iterations: int = 0
    total_tokens: int = 0
    error: Optional[str] = None
    warning: Optional[str] = None


class GenerateWithToolsRequest(BaseModel):
    """Request model for general tool-enabled generation"""
    prompt: str = Field(min_length=1, max_length=100_000, description="The prompt/question for the LLM")
    system_prompt: Optional[str] = Field(default=None, max_length=50_000, description="Optional system prompt")
    max_iterations: int = Field(default=5, ge=1, le=10, description="Maximum tool calling iterations")
    tool_timeout: float = Field(default=30.0, ge=5.0, le=120.0, description="Timeout for each tool execution")
    model: Optional[str] = Field(default=None, min_length=1, max_length=256, description="Model to use (must support tool calling)")


class GenerateWithToolsResponse(BaseModel):
    """Response model for tool-enabled generation"""
    success: bool
    response: str
    tool_calls_made: List[ToolCallInfo] = []
    tool_results: List[ToolResultInfo] = []
    iterations: int = 0
    total_tokens: int = 0
    error: Optional[str] = None
    warning: Optional[str] = None


class AvailableToolsResponse(BaseModel):
    """Response model for listing available tools"""
    success: bool
    tools: List[Dict[str, Any]] = []
    tool_count: int = 0
    error: Optional[str] = None


def _build_boat_research_prompts(request: BoatResearchRequest) -> Tuple[str, str]:
    """Build (system_prompt, user_prompt) for boat research tool-calling."""
    year_str = f" {request.year}" if request.year else ""
    question = request.research_question or "general overview and known issues"

    sources = []
    if request.include_forums:
        sources.append("- search_sailing_forums for owner-reported experiences and issues")
    if request.include_reviews:
        sources.append("- search_boat_reviews for professional review commentary")
    if request.include_history:
        sources.append("- search_boat_history for production-era defect patterns")
    if request.include_market:
        sources.append("- search_market_data for pricing context")

    sources_text = "\n".join(sources) if sources else "- use any available research tool"

    system_prompt = f"""You are an expert sailboat researcher. Research the specified boat using the available tools.

    Use these tools as appropriate:
    {sources_text}

    Gather concrete evidence before summarizing. Cite source URLs when possible.

    Return a natural-language summary (1-3 paragraphs). Do NOT return JSON."""

    user_prompt = (
        f"Research the {request.boat_make} {request.boat_model}{year_str}.\n\n"
        f"Focus: {question}\n\n"
        f"Use the tools to gather evidence, then write the summary."
    )

    return system_prompt, user_prompt
