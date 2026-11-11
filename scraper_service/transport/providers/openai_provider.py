"""
OpenAI provider implementation.
Supports OpenAI API and OpenAI-compatible endpoints (Together AI, Groq, etc.)
"""

import time
from typing import Optional, List, Dict, Any
import httpx
from transport.http_pool import HttpClientKind, get_client

from .base import LlmProviderBase, LlmProviderConfig, LlmResponse, EmbeddingResponse


class OpenAIProvider(LlmProviderBase):
    """
    Provider for OpenAI API and OpenAI-compatible endpoints.
    Uses the /v1/chat/completions endpoint.
    """

    def __init__(self, config: LlmProviderConfig):
        super().__init__(config)
        self.base_url = (config.base_url or "https://api.openai.com/v1").rstrip("/")
        self.api_key = config.api_key
        self.organization_id = config.organization_id

    @property
    def provider_type(self) -> str:
        return self.config.provider_type  # "OpenAI" or "OpenAICompatible"

    def _get_headers(self) -> Dict[str, str]:
        """Get authorization headers."""
        headers = {
            "Content-Type": "application/json",
            "Authorization": f"Bearer {self.api_key}",
        }
        if self.organization_id:
            headers["OpenAI-Organization"] = self.organization_id
        return headers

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
        Generate completion using OpenAI's /v1/chat/completions endpoint.
        """
        start_time = time.time()
        model_name = model or self.get_default_model() or "gpt-4o"
        timeout_seconds = timeout or self.config.timeout_seconds

        if not self.api_key:
            return self._create_error_response(
                "API key is required for OpenAI",
                error_code="NO_API_KEY"
            )

        try:
            # Build messages array
            messages = []
            if system_prompt:
                messages.append({"role": "system", "content": system_prompt})
            messages.append({"role": "user", "content": prompt})

            # Build request payload (OpenAI format)
            resolved_max_tokens = max_tokens if max_tokens is not None else 4096
            payload: Dict[str, Any] = {
                "model": model_name,
                "messages": messages,
                "temperature": temperature,
                "max_tokens": resolved_max_tokens,
            }

            # Add optional parameters
            if kwargs.get("top_p") is not None:
                payload["top_p"] = kwargs["top_p"]
            if kwargs.get("presence_penalty") is not None:
                payload["presence_penalty"] = kwargs["presence_penalty"]
            if kwargs.get("frequency_penalty") is not None:
                payload["frequency_penalty"] = kwargs["frequency_penalty"]
            if kwargs.get("json_mode"):
                payload["response_format"] = {"type": "json_object"}

            # Make request
            request_timeout = httpx.Timeout(
                connect=10.0,
                read=float(timeout_seconds),
                write=30.0,
                pool=10.0
            )

            client = get_client(HttpClientKind.Provider)
            response = await client.post(
                f"{self.base_url}/chat/completions",
                headers=self._get_headers(),
                json=payload, timeout=request_timeout)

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
                try:
                    error_data = response.json()
                    error_message = error_data.get("error", {}).get("message", error_text)
                    error_type = error_data.get("error", {}).get("type", "")
                except Exception:
                    error_message = error_text
                    error_type = ""

                self.logger.error(f"OpenAI error {response.status_code}: {error_message}")
                return self._create_error_response(
                    error_message,
                    error_code=error_type or f"HTTP_{response.status_code}",
                    duration_ms=duration_ms,
                    http_status=response.status_code,
                    retry_after_seconds=self.parse_retry_after(response.headers),
                )

        except httpx.TimeoutException as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"OpenAI request timeout: {e}")
            return self._create_error_response(
                f"Request timed out after {timeout_seconds}s",
                error_code="TIMEOUT",
                duration_ms=duration_ms
            )
        except httpx.RequestError as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"OpenAI request error: {e}")
            return self._create_error_response(
                str(e),
                error_code="CONNECTION_ERROR",
                duration_ms=duration_ms
            )
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"OpenAI unexpected error: {e}")
            return self._create_error_response(
                str(e),
                error_code="UNKNOWN_ERROR",
                duration_ms=duration_ms
            )

    @property
    def supports_embeddings(self) -> bool:
        return True

    async def get_embedding(
        self,
        text: str,
        model: Optional[str] = None,
        dimensions: Optional[int] = None,
        timeout: Optional[int] = None,
    ) -> EmbeddingResponse:
        """Generate an embedding using OpenAI's /v1/embeddings endpoint.

        Args:
        text: The text to embed
        model: Model to use (defaults to provider's default embedding model)
        dimensions: Desired output dimensions (for text-embedding-3-* models).
        Pass this to match existing Qdrant collection dimensions (e.g. 768).
        timeout: Request timeout in seconds (default 30s - cloud embeddings are fast)
        """
        start_time = time.time()
        model_name = model or self.get_model_for_operation("embedding") or "text-embedding-3-small"
        timeout_seconds = timeout or 30

        if not self.api_key:
            return EmbeddingResponse(
                success=False,
                error="API key is required for OpenAI embeddings",
                error_code="NO_API_KEY",
                provider_type=self.provider_type,
                provider_id=self.config.id,
            )

        try:
            payload: Dict[str, Any] = {
                "model": model_name,
                "input": text,
            }
            if dimensions is not None:
                payload["dimensions"] = dimensions

            request_timeout = httpx.Timeout(
                connect=10.0,
                read=float(timeout_seconds),
                write=10.0,
                pool=10.0,
            )

            client = get_client(HttpClientKind.Provider)
            response = await client.post(
                f"{self.base_url}/embeddings",
                headers=self._get_headers(),
                json=payload, timeout=request_timeout)

            duration_ms = (time.time() - start_time) * 1000

            if response.status_code == 200:
                data = response.json()
                embedding_data = data.get("data", [])
                embedding = embedding_data[0].get("embedding", []) if embedding_data else []
                usage = data.get("usage", {})

                return EmbeddingResponse(
                    success=True,
                    embedding=embedding,
                    model=data.get("model", model_name),
                    prompt_tokens=usage.get("prompt_tokens", 0),
                    total_tokens=usage.get("total_tokens", 0),
                    dimensions=len(embedding),
                    duration_ms=duration_ms,
                    provider_type=self.provider_type,
                    provider_id=self.config.id,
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

                self.logger.error(f"OpenAI embedding error {response.status_code}: {error_message}")
                return EmbeddingResponse(
                    success=False,
                    error=error_message,
                    error_code=error_type or f"HTTP_{response.status_code}",
                    http_status=response.status_code,
                    retry_after_seconds=self.parse_retry_after(response.headers),
                    duration_ms=duration_ms,
                    provider_type=self.provider_type,
                    provider_id=self.config.id,
                )

        except httpx.TimeoutException as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"OpenAI embedding timeout: {e}")
            return EmbeddingResponse(
                success=False,
                error=f"Embedding request timed out after {timeout_seconds}s",
                error_code="TIMEOUT",
                duration_ms=duration_ms,
                provider_type=self.provider_type,
                provider_id=self.config.id,
            )
        except httpx.RequestError as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"OpenAI embedding request error: {e}")
            return EmbeddingResponse(
                success=False,
                error=str(e),
                error_code="CONNECTION_ERROR",
                duration_ms=duration_ms,
                provider_type=self.provider_type,
                provider_id=self.config.id,
            )
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"OpenAI embedding unexpected error: {e}")
            return EmbeddingResponse(
                success=False,
                error=str(e),
                error_code="UNKNOWN_ERROR",
                duration_ms=duration_ms,
                provider_type=self.provider_type,
                provider_id=self.config.id,
            )

    async def health_check(self) -> bool:
        """Check if OpenAI API is accessible."""
        if not self.api_key:
            return False

        try:
            timeout = httpx.Timeout(connect=5.0, read=10.0, write=5.0, pool=5.0)
            client = get_client(HttpClientKind.Provider)
            response = await client.get(
                f"{self.base_url}/models",
                headers=self._get_headers(), timeout=timeout)
            return response.status_code == 200
        except Exception as e:
            self.logger.debug(f"OpenAI health check failed: {e}")
            return False

    async def list_models(self) -> List[str]:
        """Fetch available models from OpenAI API."""
        if not self.api_key:
            return await super().list_models()

        try:
            timeout = httpx.Timeout(connect=5.0, read=15.0, write=5.0, pool=5.0)
            client = get_client(HttpClientKind.Provider)
            response = await client.get(
                f"{self.base_url}/models",
                headers=self._get_headers(), timeout=timeout)
            if response.status_code == 200:
                data = response.json()
                models = data.get("data", [])
                # Filter to relevant models
                relevant_models = [
                    m.get("id", "") for m in models
                    if m.get("id", "").startswith(("gpt-", "text-embedding-", "o1"))
                ]
                return sorted(relevant_models)
        except Exception as e:
            self.logger.warning(f"Failed to list OpenAI models: {e}")

        return await super().list_models()
