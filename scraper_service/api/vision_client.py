"""Vision client + singleton accessors.

Split out of ``api/vision_endpoints.py`` to keep the FastAPI router file
focused on the HTTP surface. The class implements the local-LLM vision
flow: prompt assembly, router dispatch, response parsing, and audit
logging.
"""
import base64
import logging
import os
import time
from typing import Any, Dict, Optional

import httpx
from transport.http_pool import HttpClientKind, get_client

from config import config
from constants.config_keys import ConfigKeys
from extraction.json_repair import parse_llm_json
from config import get_config
from integrations.llm_request_logger import LlmRequestLogger, generate_request_id
from transport.capability import LlmCapability
from transport.router_request import (
    RequestPriority,
    RouterRequest,
    deadline_from_timeout_seconds,
)
from transport.transport_lifecycle import get_active_router

logger = logging.getLogger(__name__)


class VisionClient:
    """Client for local LLM vision model (any model with vision capability)"""

    def __init__(self):
        # Get database config - will raise LlmConfigurationError if not loaded
        db_config = get_config().llm

        # Per-server URL selection moved to the router; VisionClient only
        # holds the default vision model name + timeout for request-envelope
        # construction. The actual server a request lands on is picked by
        # the router's capability filter + strategy at dispatch time.
        self.model = db_config.vision_model_name or config.get("IMAGE_ANALYSIS_MODEL", "qwen3.5:9b")
        self.timeout = db_config.timeout_seconds

        # Request logger (set externally via set_vision_request_logger)
        self._request_logger: Optional[LlmRequestLogger] = None

        logger.info("VisionClient initialized: model=%s, timeout=%ss", self.model, self.timeout)

    def _vision_prompts(self) -> tuple[str, str]:
        """Return the (system_prompt, user_prompt) pair for boat-image classification."""
        system_prompt = """You are an expert boat listing image analyzer.
        Analyze the provided image and return a JSON response with these exact fields:

        {
        "image_type": "One of: Exterior, Cockpit, Salon, Cabin, Galley, Head, Engine, Sails, Details",
        "quality_score": <number 0-100 based on lighting, focus, composition, resolution>,
        "description": "<brief alt-text description for accessibility, 10-20 words>",
        "is_primary_candidate": <true if this is a good hero/primary image showing the full boat exterior>,
        "confidence": <0.0-1.0 confidence in your classification>,
        "focal_point": {
        "x": <0.0-1.0 horizontal position of the main subject, 0=left edge, 1=right edge>,
        "y": <0.0-1.0 vertical position of the main subject, 0=top edge, 1=bottom edge>
        },
        "details": {
        "lighting": "<good/fair/poor>",
        "focus": "<sharp/soft/blurry>",
        "composition": "<well-framed/cropped/tilted>",
        "boat_visible": <true/false if a boat is clearly visible>,
        "boat_features": ["list of visible features like hull, mast, deck, cabin, etc."]
        }
        }

        Classification guidelines:
        - Exterior: Shows the boat from outside, full or partial hull visible
        - Cockpit: Helm area, steering wheel, controls, outside seating
        - Salon: Main living area inside, typically largest interior space
        - Cabin: Sleeping quarters, berths, beds
        - Galley: Kitchen area, stove, sink, refrigerator
        - Head: Bathroom, toilet, shower
        - Engine: Engine room, motor, mechanical systems
        - Sails: Sail details, rigging, mast closeups
        - Details: Equipment closeups, instruments, fittings

        Quality scoring:
        - 90-100: Professional quality, perfect lighting and composition
        - 70-89: Good quality, clear and well-composed
        - 50-69: Acceptable quality, some issues with lighting or focus
        - 30-49: Poor quality, significant issues
        - 0-29: Very poor quality, barely usable

        A good primary candidate should:
        - Show the full boat exterior in profile view
        - Have good lighting and clear visibility
        - Be high quality (70+ score)
        - Feature the boat prominently

        Focal point guidelines (where the main subject is in the frame):
        - Full boat exterior: focal point on the hull center
        - Interior shots: focal point on the main area of interest
        - Line drawings/sail plans: focal point on the hull outline center
        - Engine/detail closeups: focal point on the main component
        - Use (0.5, 0.5) only if the subject fills the frame evenly"""

        user_prompt = "Analyze this boat listing image and provide the JSON classification."
        return system_prompt, user_prompt

    async def _analyze_via_router(
        self,
        image_base64: str,
        request_id: str,
        request_start: float,
        prompt_label: str,
    ) -> Optional[Dict[str, Any]]:
        """Analyze image via the router.

        Builds a ``VisionRequest`` and hands it to ``LlmRouter.dispatch``,
        which handles per-server queueing, capability filtering (Vision
        only), and failover automatically. The legacy route-chain
        machinery (``_analyze_via_route_chain``,
        ``_build_dynamic_vision_route_chain``,
        ``_execute_vision_request``) is gone — the router owns all of
        that now.

        Returns:
        Analysis result dict if any worker succeeds, None if all
        fail. Caller falls back to a structured error response.
        """
        from transport import TokenBudget, VisionRequest

        router = get_active_router()
        if router is None:
            logger.warning("Vision analyze: router not initialized")
            return None

        db_config = get_config().llm
        vision_max_tokens = get_config().tool_calling.vision_max_tokens

        # Placeholder budget — vision payloads bypass token-budget validation
        # (image token counting is provider-specific). The per-server
        # resolver does the real work at dispatch time via resolve_context_window;
        # this placeholder just needs a sane concrete number for the
        # TokenBudget invariants to hold. Use the global config value
        # directly — no health-monitor aggregation needed for a value
        # that never hits the wire.
        effective_ctx = int(db_config.context_window_size or 32768)
        placeholder_budget = TokenBudget(
            context_window=effective_ctx,
            response_tokens=vision_max_tokens,
            prompt_overhead=0,
            content_tokens=max(1, effective_ctx - vision_max_tokens),
            safety_margin=0,
        )

        system_prompt, user_prompt = self._vision_prompts()
        vision_req = VisionRequest(
            image_source=image_base64,
            prompt=user_prompt,
            model=self.model,
            budget=placeholder_budget,
            max_tokens=vision_max_tokens,
            system_prompt=system_prompt,
            temperature=0.1,
        )

        router_req = RouterRequest(
            op_name="vision_analysis",
            capability=LlmCapability.VISION,
            priority=RequestPriority.BATCH,
            deadline_monotonic_ns=deadline_from_timeout_seconds(self.timeout),
            payload=vision_req,
            correlation_id=request_id,
            metadata={"prompt_label": prompt_label},
        )

        result = await router.dispatch(router_req)
        if not result.success or result.response is None:
            err_text = result.error.message if result.error else "router returned no response"
            logger.debug("Vision dispatch failed: %s", err_text)
            return None

        response = result.response
        content = response.content
        if not content:
            logger.debug("Vision dispatch returned empty content")
            return None

        parse_result = parse_llm_json(content)
        if not parse_result.success:
            logger.error("Vision response parse failed: %s", parse_result.original_error)
            logger.debug("Raw vision response: %s", content)
            return None

        total_ms = (time.time() - request_start) * 1000
        if self._request_logger:
            # Pin the logged server_id to the last worker the router
            # actually used (chosen_workers[-1]) so per-server analytics
            # attribute the request to the one that answered, not the
            # first one tried.
            final_worker = result.chosen_workers[-1] if result.chosen_workers else None
            await self._request_logger.log_request_simple(
                request_id=request_id,
                server_id=final_worker,
                server_url=response.server_url,
                server_name=None,
                model=response.model or self.model,
                operation_type="vision",
                prompt=prompt_label,
                response=content[:500],
                prompt_tokens=response.prompt_tokens or None,
                completion_tokens=response.completion_tokens or None,
                total_duration_ms=total_ms,
                success=True,
                temperature=0.1,
                max_tokens=vision_max_tokens,
                chosen_workers=result.chosen_workers,
                total_attempts=result.total_attempts,
                failover_count=result.failover_count,
                router_outcome="success",
            )

        return {
            "success": True,
            "analysis": parse_result.data,
            "model": response.model or self.model,
            "processing_time": result.execute_ms,
            "route_target": ",".join(str(s) for s in result.chosen_workers) or "router",
            "router_failover_count": result.failover_count,
        }

    async def analyze_image(self, image_data: bytes, image_url: str = "") -> Dict[str, Any]:
        """
        Analyze a single image using vision model.

        Uses the model-type route chain for Vision to determine which server
        and model to use. Each route entry can specify its own model_id, enabling
        different vision models on different servers. If no explicit routes are
        configured, builds a dynamic chain from available servers.

        Args:
        image_data: Raw image bytes
        image_url: Original URL for logging

        Returns:
        Analysis result dict
        """
        request_id = generate_request_id()
        request_start = time.time()
        prompt_label = f"[image analysis] {image_url}"

        try:
            # Encode image as base64
            image_base64 = base64.b64encode(image_data).decode('utf-8')

            result = await self._analyze_via_router(
                image_base64, request_id, request_start, prompt_label,
            )
            if result is not None:
                return result

            total_ms = (time.time() - request_start) * 1000
            logger.warning(f"Vision dispatch failed for {image_url} ({total_ms:.0f}ms)")
            return {
                "success": False,
                "error": "Router could not satisfy vision request — check Vision capability config and server health.",
                "processing_time": total_ms,
            }

        except httpx.TimeoutException as te:
            total_ms = (time.time() - request_start) * 1000
            logger.error(f"Vision analysis timeout for {image_url}")
            if self._request_logger:
                await self._request_logger.log_request_simple(
                    request_id=request_id,
                    server_id=None,
                    server_url="",
                    server_name=None,
                    model=self.model,
                    operation_type="vision",
                    prompt=prompt_label,
                    total_duration_ms=total_ms,
                    success=False,
                    error_message=f"Vision analysis timeout: {te}",
                    error_code="timeout",
                    configured_timeout_ms=self.timeout * 1000,
                    elapsed_before_timeout_ms=total_ms,
                )
            return {
                "success": False,
                "error": "Analysis timeout"
            }
        except Exception as e:
            total_ms = (time.time() - request_start) * 1000
            logger.error(f"Vision analysis failed: {e}")
            if self._request_logger:
                await self._request_logger.log_request_simple(
                    request_id=request_id,
                    server_id=None,
                    server_url="",
                    server_name=None,
                    model=self.model,
                    operation_type="vision",
                    prompt=prompt_label,
                    total_duration_ms=total_ms,
                    success=False,
                    error_message=str(e),
                    error_code="exception",
                )
            return {
                "success": False,
                "error": str(e)
            }

    @staticmethod
    def _resolve_image_url(url: str) -> str:
        """Resolve a backend-relative image URL to an absolute one.

        Listing images are served by the .NET backend at paths like
        ``/api/images/{hash}``. httpx rejects a relative path ("Request URL is
        missing an 'http://' or 'https://' protocol"), so prefix it with the
        ASP.NET base URL. Already-absolute URLs (external scraped source images)
        pass through unchanged.
        """
        if url.startswith(("http://", "https://")):
            return url
        if url.startswith("/"):
            base = config.get(ConfigKeys.ASPNET_BASE_URL) or os.environ.get(
                ConfigKeys.ASPNET_BASE_URL, ""
            )
            if base:
                return f"{base.rstrip('/')}{url}"
        return url

    async def download_image(self, url: str) -> Optional[bytes]:
        """Download image from URL"""
        try:
            url = self._resolve_image_url(url)
            timeout = httpx.Timeout(connect=10.0, read=30.0, write=10.0, pool=10.0)
            headers = {
                "User-Agent": "SailboatNexus/1.0 Image Analyzer"
            }

            client = get_client(HttpClientKind.Image)
            response = await client.get(url, headers=headers, timeout=timeout, follow_redirects=True)

            if response.status_code == 200:
                content_type = response.headers.get("content-type", "")
                if "image" in content_type or url.lower().endswith(('.jpg', '.jpeg', '.png', '.webp', '.gif')):
                    return response.content
                else:
                    logger.warning(f"Non-image content type: {content_type}")
                    return None
            else:
                logger.error(f"Image download failed: {response.status_code} for {url}")
                return None

        except Exception as e:
            logger.error(f"Image download error for {url}: {e}", exc_info=True)
            return None

    async def health_check(self) -> bool:
        """Check whether the router has at least one vision-capable worker
        admitting traffic.

        Replaces the pre-router direct probe to a fixed base_url — the
        router maintains per-worker health / circuit state and tells us
        whether any eligible worker is up. A "healthy" response here means
        ``describe_image`` calls won't immediately return
        ``NO_ELIGIBLE_SERVERS``.
        """
        try:
            router = get_active_router()
            if router is None:
                return False
            snapshot = router.snapshot()
            for worker in snapshot.get("workers", []):
                capabilities = worker.get("capabilities") or []
                if "VISION" not in capabilities:
                    continue
                circuit = worker.get("circuit_state", "closed")
                if circuit in ("closed", "half_open"):
                    return True
            logger.debug(
                "Vision health: no worker advertises VISION capability in an "
                "admitting circuit state"
            )
            return False
        except Exception as e:
            logger.error("Vision health check failed: %s", e)
            return False


# Global client instance
_vision_client: Optional[VisionClient] = None

# Module-level logger reference - persists across singleton resets
_vision_request_logger: Optional[LlmRequestLogger] = None


def set_vision_request_logger(request_logger: LlmRequestLogger) -> None:
    """Set the shared request logger for vision operations. Persists across singleton resets."""
    global _vision_request_logger
    _vision_request_logger = request_logger
    # Also apply to existing client if already created
    if _vision_client is not None:
        _vision_client._request_logger = request_logger
    logger.info("Vision request logger configured")


def reset_vision_client() -> None:
    """Reset the VisionClient singleton so next call creates a fresh instance with latest config."""
    global _vision_client
    _vision_client = None
    logger.info("VisionClient singleton reset - will reinitialize on next use")


def get_vision_client() -> VisionClient:
    """Get or create vision client singleton"""
    global _vision_client
    if _vision_client is None:
        _vision_client = VisionClient()
        # Auto-apply module-level logger to new instances
        if _vision_request_logger is not None:
            _vision_client._request_logger = _vision_request_logger
    return _vision_client
