"""
Local LLM provider for OpenAI-compatible servers.
Uses OpenAI-compatible /v1/chat/completions and /v1/models endpoints.
"""

import time
from typing import Optional, List, Dict, Any
import httpx
from transport.http_pool import HttpClientKind, get_client

from defaults import DEFAULT_LLM_URL
from .base import LlmProviderBase, LlmProviderConfig, LlmResponse
from integrations.llm_endpoint_utils import get_chat_urls
from config import get_config


class LocalLlmProvider(LlmProviderBase):
    """
    Provider for any OpenAI-compatible local LLM server.
    Uses /v1/chat/completions endpoint for chat completions.
    """

    def __init__(self, config: LlmProviderConfig):
        super().__init__(config)
        self.base_url = (config.base_url or DEFAULT_LLM_URL).rstrip("/")

    @property
    def provider_type(self) -> str:
        return "Local"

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
        Generate completion using the OpenAI-compatible /v1/chat/completions endpoint.
        """
        start_time = time.time()
        model_name = model or self.get_default_model()
        timeout_seconds = timeout or self.config.timeout_seconds

        if not model_name:
            return self._create_error_response(
                "No model specified and no default model configured",
                error_code="NO_MODEL"
            )

        try:
            # Build messages array
            messages = []
            if system_prompt:
                messages.append({"role": "system", "content": system_prompt})
            messages.append({"role": "user", "content": prompt})

            # Build request payload (OpenAI-compatible format)
            payload: Dict[str, Any] = {
                "model": model_name,
                "messages": messages,
                "stream": False,
                "temperature": temperature,
            }

            # Only set max_tokens if explicitly provided
            if max_tokens is not None:
                payload["max_tokens"] = max_tokens

            # Add optional parameters
            if "top_p" in kwargs and kwargs["top_p"] is not None:
                payload["top_p"] = kwargs["top_p"]
            if kwargs.get("json_mode"):
                payload["response_format"] = {"type": "json_object"}

            # Make request
            request_timeout = httpx.Timeout(
                connect=10.0,
                read=float(timeout_seconds),
                write=30.0,
                pool=10.0
            )

            client = get_client(HttpClientKind.Llm)
            server_type = get_config().llm.get_server_type_for_url(self.base_url)
            response = None
            for chat_url in get_chat_urls(self.base_url, server_type):
                response = await client.post(
                    chat_url,
                    json=payload, timeout=request_timeout)
                if response.status_code != 404:
                    break
                self.logger.warning(f"Got 404 from {chat_url}, trying fallback endpoint")

            duration_ms = (time.time() - start_time) * 1000

            if response.status_code == 200:
                data = response.json()
                choices = data.get("choices", [])
                content = choices[0].get("message", {}).get("content", "") if choices else ""

                usage = data.get("usage", {})
                prompt_tokens = usage.get("prompt_tokens", 0)
                completion_tokens = usage.get("completion_tokens", 0)

                return LlmResponse(
                    success=True,
                    response=content,
                    model=data.get("model", model_name),
                    prompt_tokens=prompt_tokens,
                    completion_tokens=completion_tokens,
                    total_tokens=usage.get("total_tokens", prompt_tokens + completion_tokens),
                    duration_ms=duration_ms,
                    provider_type=self.provider_type,
                    provider_id=self.config.id,
                    raw_response=data,
                )
            else:
                error_text = response.text
                self.logger.error(f"Local LLM error {response.status_code}: {error_text}")
                return self._create_error_response(
                    f"HTTP {response.status_code}: {error_text}",
                    error_code=f"HTTP_{response.status_code}",
                    duration_ms=duration_ms
                )

        except httpx.TimeoutException as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Local LLM request timeout: {e}")
            return self._create_error_response(
                f"Request timed out after {timeout_seconds}s",
                error_code="TIMEOUT",
                duration_ms=duration_ms
            )
        except httpx.RequestError as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Local LLM request error: {e}")
            return self._create_error_response(
                str(e),
                error_code="CONNECTION_ERROR",
                duration_ms=duration_ms
            )
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Local LLM unexpected error: {e}")
            return self._create_error_response(
                str(e),
                error_code="UNKNOWN_ERROR",
                duration_ms=duration_ms
            )

    async def health_check(self) -> bool:
        """Check if the local LLM server is available."""
        try:
            timeout = httpx.Timeout(connect=5.0, read=10.0, write=5.0, pool=5.0)
            client = get_client(HttpClientKind.Llm)
            response = await client.get(f"{self.base_url}/v1/models", timeout=timeout)
            return response.status_code == 200
        except Exception as e:
            self.logger.debug(f"Local LLM health check failed: {e}")
            return False

    async def list_models(self) -> List[str]:
        """Fetch available models from the local LLM server."""
        try:
            timeout = httpx.Timeout(connect=5.0, read=10.0, write=5.0, pool=5.0)
            client = get_client(HttpClientKind.Llm)
            response = await client.get(f"{self.base_url}/v1/models", timeout=timeout)
            if response.status_code == 200:
                data = response.json()
                models = data.get("data", [])
                return [m.get("id", "") for m in models if m.get("id")]
        except Exception as e:
            self.logger.warning(f"Failed to list local LLM models: {e}")

        # Fall back to config
        return await super().list_models()
