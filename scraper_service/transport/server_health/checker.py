"""LlmServerHealthChecker — read-only health checks for an individual server."""

import logging
import time
from typing import Dict, List, Optional

import httpx

from transport.http_pool import HttpClientKind, get_client
from integrations.llm_model_utils import models_match

from .metrics import (
    ServerHealthStatus,
    ServerMetrics,
    _store_context_window,
    DEFAULT_DEGRADED_RESPONSE_MS,
    DEFAULT_UNHEALTHY_RESPONSE_MS,
    DEFAULT_UNHEALTHY_FAILURE_THRESHOLD,
    SUCCESS_RATE_DEGRADED,
    SUCCESS_RATE_UNHEALTHY,
    LOAD_SCORE_DEGRADED,
    ASSUMED_VRAM_BYTES,
)

logger = logging.getLogger(__name__)


class LlmServerHealthChecker:
    """
    Performs health checks on individual LLM servers.
    Uses a multi-level approach to assess server health and capabilities.
    """

    # Cache Ollama detection results per URL to avoid repeated /api/version calls
    _ollama_cache: Dict[str, bool] = {}

    def __init__(
        self,
        connect_timeout: float = 5.0,
        read_timeout: float = 30.0
    ):
        """
        Initialize the health checker.

        Args:
        connect_timeout: Timeout for initial connection
        read_timeout: Timeout for API responses
        """
        self.connect_timeout = connect_timeout
        self.read_timeout = read_timeout

        # Thresholds for health status determination
        # These are for API response times, not LLM generation times
        self.degraded_response_time_ms = DEFAULT_DEGRADED_RESPONSE_MS
        self.unhealthy_response_time_ms = DEFAULT_UNHEALTHY_RESPONSE_MS
        self.unhealthy_failure_threshold = DEFAULT_UNHEALTHY_FAILURE_THRESHOLD

    async def check_server_health(
        self,
        server_id: int,
        url: str,
        expected_model: Optional[str] = None,
        server_name: Optional[str] = None,
        tags: Optional[List[str]] = None
    ) -> ServerMetrics:
        """
        Perform a health check on an LLM server using read-only API endpoints.

        Only uses GET requests — never sends inference/chat requests, because
        those trigger model loading on llama-server and Ollama, wasting GPU
        memory when no real work is pending.

        Checks:
        1. Level 1: Connectivity (GET /v1/models)
        2. Level 2: Model availability (GET /v1/models — checks expected model is known)
        3. Level 3: Running models (GET /api/ps or /v1/models — checks if model is loaded in memory)

        Args:
        server_id: Unique identifier for the server
        url: Base URL of the LLM server (e.g., http://localhost:1234)
        expected_model: Model that should be available/loaded
        server_name: Human-readable server name
        tags: Optional tags for the server

        Returns:
        ServerMetrics with health information
        """
        url = url.rstrip('/')
        metrics = ServerMetrics(
            server_id=server_id,
            url=url,
            server_name=server_name,
            tags=tags or []
        )

        start_time = time.time()

        try:
            client = get_client(HttpClientKind.Llm)
            # Level 1: Connectivity check (GET /v1/models)
            level1_success = await self._check_connectivity(client, url, metrics)
            if not level1_success:
                metrics.record_failure()
                metrics.health_status = ServerHealthStatus.OFFLINE
                return metrics

            # Level 2: Model availability check (GET /v1/models)
            await self._check_models(client, url, metrics, expected_model)

            api_time = (time.time() - start_time) * 1000
            metrics.response_time_ms = api_time

            # Level 3: Running models check (GET-only) - shows if model is loaded in memory
            await self._check_running_models(client, url, metrics)

            # Level 4: If /v1/models didn't carry status.args for the
            # configured model (common in single-model llama-server
            # launches), read the launch ctx from /props. Strictly
            # read-only — no model-specific probes, nothing that can
            # trigger a load.
            if metrics.detected_context_window is None:
                await self._probe_llama_props(client, url, metrics)

            # Record success
            metrics.record_success(metrics.response_time_ms)

            # Determine health status
            metrics.health_status = self._determine_health_status(metrics)

        except httpx.ConnectError:
            # Connection failures are tracked in metrics
            metrics.record_failure()
            metrics.health_status = ServerHealthStatus.OFFLINE

        except httpx.TimeoutException:
            metrics.record_failure()
            metrics.health_status = ServerHealthStatus.OFFLINE

        except Exception as e:
            logger.warning(f"Unexpected error during health check for {url}: {e}")
            metrics.record_failure()
            metrics.health_status = ServerHealthStatus.UNHEALTHY

        return metrics

    async def _check_connectivity(
        self,
        client: httpx.AsyncClient,
        url: str,
        metrics: ServerMetrics
    ) -> bool:
        """Level 1: Check basic connectivity via /v1/models"""
        try:
            response = await client.get(f"{url}/v1/models")
            if response.status_code == 200:
                try:
                    response.json()
                    # Use /v1/models as connectivity check (OpenAI-compatible)
                    metrics.llm_version = "local"
                except (ValueError, KeyError):
                    pass  # Version parsing not critical
                return True
            else:
                return False
        except (httpx.HTTPError, httpx.TimeoutException):
            return False

    async def _check_models(
        self,
        client: httpx.AsyncClient,
        url: str,
        metrics: ServerMetrics,
        expected_model: Optional[str]
    ):
        """Level 2: Check available models and detect context window via /v1/models"""
        try:
            response = await client.get(f"{url}/v1/models")
            if response.status_code == 200:
                data = response.json()
                models = data.get('data', [])
                metrics.loaded_models = [m.get('id', '') for m in models]

                # Check if expected model is available and store in metrics.
                # Model names differ between server types and config formats:
                # - Config: "Qwen3.5-9B-Q4_K_M", Ollama: "qwen3.5:9b"
                # - Config: "nomic-embed-text", Ollama: "nomic-embed-text:latest"
                # Use the central models_match() for reliable cross-format comparison.
                if expected_model:
                    model_available = any(
                        models_match(expected_model, model_name)
                        for model_name in metrics.loaded_models
                    )
                    metrics.expected_model_available = model_available

                # NOTE: we deliberately do not read ``status.args`` with
                # ``--ctx-size`` out of ``/v1/models`` here. In
                # llama-server multi-model / llama-swap / router mode
                # those args describe the **per-model config template**
                # (what the server would pass if it relaunched for that
                # model), NOT the currently loaded n_ctx. We've seen
                # routers advertise ``--ctx-size 2048`` as a template
                # default while the live process was launched with
                # ``--ctx-size 131072``; trusting that field clamped
                # real extractions to 2k context.
                #
                # ``/props`` is the authoritative source for
                # llama-server's live n_ctx (see ``_probe_llama_props``
                # below) and runs right after this method. Use it.
                else:
                    # No expected model specified, consider it available
                    metrics.expected_model_available = True
        except (httpx.HTTPError, httpx.TimeoutException, ValueError, KeyError):
            # On error, assume model may not be available
            metrics.expected_model_available = False

    async def _is_ollama_server(self, client: httpx.AsyncClient, url: str) -> bool:
        """Check if a server is Ollama (vs LM Studio/vLLM) by probing /api/version."""
        if url in self._ollama_cache:
            return self._ollama_cache[url]
        try:
            resp = await client.get(f"{url}/api/version")
            if resp.status_code == 200:
                data = resp.json()
                is_ollama = bool(data.get("version"))
            else:
                is_ollama = False
        except Exception:
            is_ollama = False
        self._ollama_cache[url] = is_ollama
        return is_ollama

    async def _check_running_models(
        self,
        client: httpx.AsyncClient,
        url: str,
        metrics: ServerMetrics
    ):
        """Level 3: Check running models via /api/ps (Ollama-only endpoint)"""
        # /api/ps is Ollama-specific; skip for non-Ollama servers (LM Studio, vLLM)
        if not await self._is_ollama_server(client, url):
            return
        try:
            response = await client.get(f"{url}/api/ps")
            if response.status_code == 200:
                data = response.json()
                running_models = data.get('models', [])

                # Extract model names from running models
                for model in running_models:
                    model_name = model.get('name', '')
                    if model_name and model_name not in metrics.loaded_models:
                        metrics.loaded_models.append(model_name)

                    # Check if model is currently loading
                    status = model.get('status', '')
                    if 'loading' in status.lower():
                        metrics.model_loading = True

                    # Extract resource metrics if available
                    if 'size_vram' in model:
                        # Estimate GPU memory usage (rough approximation)
                        vram_bytes = model.get('size_vram', 0)
                        if vram_bytes > 0:
                            # Assume 24GB VRAM as reference (adjust as needed)
                            metrics.gpu_memory_percent = min(
                                100.0,
                                (vram_bytes / ASSUMED_VRAM_BYTES) * 100
                            )

        except (httpx.HTTPError, httpx.TimeoutException, ValueError, KeyError):
            pass  # Running models check failures don't need logging

    async def _probe_llama_props(
        self,
        client: httpx.AsyncClient,
        url: str,
        metrics: ServerMetrics,
    ):
        """Read ``default_generation_settings.n_ctx`` from llama-server ``/props``.

        ``/props`` is a read-only endpoint that describes how the server
        was launched (``--ctx-size`` among other things). It does **not**
        take a model parameter, does **not** trigger a load, and does
        **not** involve any currently-loaded or unloaded model — so it's
        safe to call every health cycle regardless of what model we've
        configured.

        We deliberately do NOT probe ``/slots?model=X`` here, even as a
        fallback: on llama-server multi-model/router builds that endpoint
        lazily loads ``X`` as a side effect, which caused unrelated
        models (Devstral, etc.) to get loaded on every health cycle.
        One read-only endpoint is enough; if ``/props`` doesn't respond
        we leave ``detected_context_window`` unset and let the DB
        ``ContextWindowOverride`` govern the budget (which is exactly
        the override column's purpose — admin intent beats detection).

        Ollama has no equivalent and is intentionally skipped. Its
        effective context is determined per-request via ``num_ctx``;
        ``/api/ps`` and ``/api/show`` both return numbers that don't
        reflect what will actually be allocated on the next call.
        """
        try:
            resp = await client.get(f"{url}/props")
            if resp.status_code == 200:
                data = resp.json()
                n_ctx = (data.get("default_generation_settings") or {}).get("n_ctx")
                if isinstance(n_ctx, int) and n_ctx > 0:
                    _store_context_window(metrics, n_ctx, "llama_props")
        except (httpx.HTTPError, httpx.TimeoutException, ValueError, KeyError):
            pass

    def _determine_health_status(self, metrics: ServerMetrics) -> ServerHealthStatus:
        """Determine overall health status based on collected metrics"""
        # Check for offline (not reachable)
        if not metrics.is_reachable:
            return ServerHealthStatus.OFFLINE

        # Check for consecutive failures - this is a real problem
        if metrics.consecutive_failures >= self.unhealthy_failure_threshold:
            return ServerHealthStatus.UNHEALTHY

        # Check success rate - low success rate indicates real problems
        if metrics.success_rate < SUCCESS_RATE_UNHEALTHY:
            return ServerHealthStatus.UNHEALTHY

        if metrics.success_rate < SUCCESS_RATE_DEGRADED:
            return ServerHealthStatus.DEGRADED

        # Check if expected model is available - if not, server is DEGRADED
        # This is critical: a server running the wrong model can't serve requests
        if not metrics.expected_model_available:
            logger.debug(
                f"Server {metrics.server_id} marked DEGRADED: expected model not available "
                f"(loaded_models={metrics.loaded_models})"
            )
            return ServerHealthStatus.DEGRADED

        # Check if model is currently loading - server is DEGRADED until loaded
        if metrics.model_loading:
            logger.debug(
                f"Server {metrics.server_id} marked DEGRADED: model is currently loading"
            )
            return ServerHealthStatus.DEGRADED

        # If API response time is slow, mark as degraded (but not unhealthy)
        if metrics.response_time_ms >= self.degraded_response_time_ms:
            return ServerHealthStatus.DEGRADED

        # Check load score - high load = degraded performance
        if metrics.load_score > LOAD_SCORE_DEGRADED:
            return ServerHealthStatus.DEGRADED

        return ServerHealthStatus.HEALTHY
