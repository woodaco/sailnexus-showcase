"""
Anthropic Claude API provider implementation.
"""

import time
from typing import Optional, List, Dict, Any
import httpx
from transport.http_pool import HttpClientKind, get_client

from .base import LlmProviderBase, LlmProviderConfig, LlmResponse


class AnthropicProvider(LlmProviderBase):
    """
    Provider for Anthropic Claude API.
    Uses the /v1/messages endpoint.
    """

    # Current available Claude models
    AVAILABLE_MODELS = [
        "claude-opus-4-20250514",
        "claude-sonnet-4-20250514",
        "claude-3-5-sonnet-20241022",
        "claude-3-5-haiku-20241022",
        "claude-3-opus-20240229",
        "claude-3-haiku-20240307",
    ]

    def __init__(self, config: LlmProviderConfig):
        super().__init__(config)
        self.base_url = (config.base_url or "https://api.anthropic.com").rstrip("/")
        self.api_key = config.api_key
        self.api_version = "2023-06-01"

    @property
    def provider_type(self) -> str:
        return "Anthropic"

    def _get_headers(self) -> Dict[str, str]:
        """Get authorization headers."""
        return {
            "Content-Type": "application/json",
            "x-api-key": self.api_key or "",
            "anthropic-version": self.api_version,
        }

    async def generate(
        self,
        prompt: str,
        system_prompt: Optional[str] = None,
        model: Optional[str] = None,
        temperature: float = 0.0,
        max_tokens: Optional[int] = None,
        timeout: Optional[int] = None,
        **kwargs
    ) -> LlmResponse:
        """
        Generate completion using Anthropic's /v1/messages endpoint.
        """
        start_time = time.time()
        model_name = model or self.get_default_model() or "claude-sonnet-4-20250514"
        timeout_seconds = timeout or self.config.timeout_seconds

        if not self.api_key:
            return self._create_error_response(
                "API key is required for Anthropic",
                error_code="NO_API_KEY"
            )

        try:
            # Build messages array (Anthropic format)
            messages = [{"role": "user", "content": prompt}]

            # Build request payload (Anthropic format)
            resolved_max_tokens = max_tokens if max_tokens is not None else 4096
            payload: Dict[str, Any] = {
                "model": model_name,
                "messages": messages,
                "max_tokens": resolved_max_tokens,
            }

            # Anthropic uses top-level "system" parameter
            if system_prompt:
                payload["system"] = system_prompt

            # Temperature is optional in Anthropic API
            if temperature > 0:
                payload["temperature"] = temperature

            # Add optional parameters
            if kwargs.get("top_p") is not None:
                payload["top_p"] = kwargs["top_p"]
            if kwargs.get("top_k") is not None:
                payload["top_k"] = kwargs["top_k"]

            # Make request
            request_timeout = httpx.Timeout(
                connect=10.0,
                read=float(timeout_seconds),
                write=30.0,
                pool=10.0
            )

            client = get_client(HttpClientKind.Provider)
            response = await client.post(
                f"{self.base_url}/v1/messages",
                headers=self._get_headers(),
                json=payload, timeout=request_timeout)

            duration_ms = (time.time() - start_time) * 1000

            if response.status_code == 200:
                data = response.json()

                # Extract text from content blocks
                content_blocks = data.get("content", [])
                content = ""
                for block in content_blocks:
                    if block.get("type") == "text":
                        content += block.get("text", "")

                usage = data.get("usage", {})
                prompt_tokens = usage.get("input_tokens", 0)
                completion_tokens = usage.get("output_tokens", 0)

                return LlmResponse(
                    success=True,
                    response=content,
                    model=data.get("model", model_name),
                    prompt_tokens=prompt_tokens,
                    completion_tokens=completion_tokens,
                    total_tokens=prompt_tokens + completion_tokens,
                    duration_ms=duration_ms,
                    provider_type=self.provider_type,
                    provider_id=self.config.id,
                    raw_response=data,
                )
            else:
                error_text = response.text
                try:
                    error_data = response.json()
                    error_message = error_data.get("error", {}).get("message", error_text)
                    error_type = error_data.get("error", {}).get("type", "")
                except Exception:
                    error_message = error_text
                    error_type = ""

                self.logger.error(f"Anthropic error {response.status_code}: {error_message}")
                return self._create_error_response(
                    error_message,
                    error_code=error_type or f"HTTP_{response.status_code}",
                    duration_ms=duration_ms,
                    http_status=response.status_code,
                    retry_after_seconds=self.parse_retry_after(response.headers),
                )

        except httpx.TimeoutException as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Anthropic request timeout: {e}")
            return self._create_error_response(
                f"Request timed out after {timeout_seconds}s",
                error_code="TIMEOUT",
                duration_ms=duration_ms
            )
        except httpx.RequestError as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Anthropic request error: {e}")
            return self._create_error_response(
                str(e),
                error_code="CONNECTION_ERROR",
                duration_ms=duration_ms
            )
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Anthropic unexpected error: {e}")
            return self._create_error_response(
                str(e),
                error_code="UNKNOWN_ERROR",
                duration_ms=duration_ms
            )

    async def health_check(self) -> bool:
        """
        Check if Anthropic API is accessible.
        Anthropic doesn't have a simple health endpoint, so we make a minimal request.
        """
        if not self.api_key:
            return False

        try:
            # Make a minimal request to verify credentials
            timeout = httpx.Timeout(connect=5.0, read=15.0, write=5.0, pool=5.0)
            client = get_client(HttpClientKind.Provider)
            response = await client.post(
                f"{self.base_url}/v1/messages",
                headers=self._get_headers(),
                json={
                    "model": self.get_default_model() or "claude-3-haiku-20240307",
                    "max_tokens": 1,
                    "messages": [{"role": "user", "content": "Hi"}]
                }, timeout=timeout)
            # 200 means success, 400 might mean invalid request but API is reachable
            return response.status_code in (200, 400)
        except Exception as e:
            self.logger.debug(f"Anthropic health check failed: {e}")
            return False

    async def list_models(self) -> List[str]:
        """
        List available Claude models.
        Anthropic doesn't have a models endpoint, so we return the known models.
        """
        # Return from config first, then fall back to known models
        config_models = await super().list_models()
        if config_models:
            return config_models
        return self.AVAILABLE_MODELS.copy()
