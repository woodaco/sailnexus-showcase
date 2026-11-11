"""
Azure OpenAI Service provider implementation.
"""

import time
from typing import Optional, List, Dict, Any
import httpx
from transport.http_pool import HttpClientKind, get_client

from .base import LlmProviderBase, LlmProviderConfig, LlmResponse


class AzureOpenAIProvider(LlmProviderBase):
    """
    Provider for Azure OpenAI Service.
    Uses deployment-based routing with Azure-specific endpoints.
    """

    def __init__(self, config: LlmProviderConfig):
        super().__init__(config)
        # Azure endpoint format: https://<resource-name>.openai.azure.com
        self.base_url = (config.base_url or "").rstrip("/")
        self.api_key = config.api_key
        self.deployment_name = config.azure_deployment_name
        self.api_version = config.azure_api_version or "2024-02-01"

    @property
    def provider_type(self) -> str:
        return "AzureOpenAI"

    def _get_headers(self) -> Dict[str, str]:
        """Get authorization headers."""
        return {
            "Content-Type": "application/json",
            "api-key": self.api_key or "",
        }

    def _get_endpoint_url(self, deployment: Optional[str] = None) -> str:
        """Build the Azure OpenAI endpoint URL."""
        deploy = deployment or self.deployment_name or "gpt-4"
        return f"{self.base_url}/openai/deployments/{deploy}/chat/completions?api-version={self.api_version}"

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
        Generate completion using Azure OpenAI Service.
        """
        start_time = time.time()
        # In Azure, "model" typically refers to the deployment name
        deployment = model or self.deployment_name or self.get_default_model()
        timeout_seconds = timeout or self.config.timeout_seconds

        if not self.api_key:
            return self._create_error_response(
                "API key is required for Azure OpenAI",
                error_code="NO_API_KEY"
            )

        if not self.base_url:
            return self._create_error_response(
                "Base URL (Azure endpoint) is required",
                error_code="NO_BASE_URL"
            )

        if not deployment:
            return self._create_error_response(
                "Deployment name is required for Azure OpenAI",
                error_code="NO_DEPLOYMENT"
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

            # Make request
            request_timeout = httpx.Timeout(
                connect=10.0,
                read=float(timeout_seconds),
                write=30.0,
                pool=10.0
            )

            endpoint_url = self._get_endpoint_url(deployment)

            client = get_client(HttpClientKind.Provider)
            response = await client.post(
                endpoint_url,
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
                    model=deployment,  # Azure uses deployment name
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
                    error_code = error_data.get("error", {}).get("code", "")
                except Exception:
                    error_message = error_text
                    error_code = ""

                self.logger.error(f"Azure OpenAI error {response.status_code}: {error_message}")
                return self._create_error_response(
                    error_message,
                    error_code=error_code or f"HTTP_{response.status_code}",
                    duration_ms=duration_ms,
                    http_status=response.status_code,
                    retry_after_seconds=self.parse_retry_after(response.headers),
                )

        except httpx.TimeoutException as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Azure OpenAI request timeout: {e}")
            return self._create_error_response(
                f"Request timed out after {timeout_seconds}s",
                error_code="TIMEOUT",
                duration_ms=duration_ms
            )
        except httpx.RequestError as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Azure OpenAI request error: {e}")
            return self._create_error_response(
                str(e),
                error_code="CONNECTION_ERROR",
                duration_ms=duration_ms
            )
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            self.logger.error(f"Azure OpenAI unexpected error: {e}")
            return self._create_error_response(
                str(e),
                error_code="UNKNOWN_ERROR",
                duration_ms=duration_ms
            )

    async def health_check(self) -> bool:
        """Check if Azure OpenAI Service is accessible."""
        if not self.api_key or not self.base_url:
            return False

        try:
            timeout = httpx.Timeout(connect=5.0, read=10.0, write=5.0, pool=5.0)
            client = get_client(HttpClientKind.Provider)
            # List deployments endpoint
            response = await client.get(
                f"{self.base_url}/openai/deployments?api-version={self.api_version}",
                headers=self._get_headers(), timeout=timeout)
            return response.status_code == 200
        except Exception as e:
            self.logger.debug(f"Azure OpenAI health check failed: {e}")
            return False

    async def list_models(self) -> List[str]:
        """
        List available deployments from Azure OpenAI.
        Returns deployment names, not model names.
        """
        if not self.api_key or not self.base_url:
            return await super().list_models()

        try:
            timeout = httpx.Timeout(connect=5.0, read=15.0, write=5.0, pool=5.0)
            client = get_client(HttpClientKind.Provider)
            response = await client.get(
                f"{self.base_url}/openai/deployments?api-version={self.api_version}",
                headers=self._get_headers(), timeout=timeout)
            if response.status_code == 200:
                data = response.json()
                deployments = data.get("data", [])
                return [d.get("id", "") for d in deployments if d.get("id")]
        except Exception as e:
            self.logger.warning(f"Failed to list Azure deployments: {e}")

        return await super().list_models()
