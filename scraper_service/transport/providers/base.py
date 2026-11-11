"""
Base classes and interfaces for LLM providers.
"""

from abc import ABC, abstractmethod
from dataclasses import dataclass, field
from typing import Dict, Any, List, Optional
from enum import Enum
import logging

logger = logging.getLogger(__name__)


class LlmProviderType(str, Enum):
    """Enum matching the C# LlmProviderType"""
    LOCAL = "Local"
    OPENAI = "OpenAI"
    ANTHROPIC = "Anthropic"
    AZURE_OPENAI = "AzureOpenAI"
    OPENAI_COMPATIBLE = "OpenAICompatible"


@dataclass
class LlmProviderConfig:
    """Configuration for an LLM provider, typically loaded from the backend API."""
    id: int
    name: str
    provider_type: str  # "Local", "OpenAI", "Anthropic", "AzureOpenAI", "OpenAICompatible"
    base_url: Optional[str] = None
    api_key: Optional[str] = None
    is_enabled: bool = True
    is_default: bool = False
    priority: int = 10
    default_model_id: Optional[str] = None
    organization_id: Optional[str] = None  # For OpenAI
    azure_deployment_name: Optional[str] = None  # For Azure OpenAI
    azure_api_version: Optional[str] = None  # For Azure OpenAI
    rate_limit_rpm: Optional[int] = None  # Requests per minute
    rate_limit_tpm: Optional[int] = None  # Tokens per minute
    # Hard instantaneous concurrency ceiling for this provider (distinct from
    # the per-minute rate limits). None → derive a ceiling from rate_limit_rpm.
    max_concurrent_requests: Optional[int] = None
    default_input_cost_per_1k: Optional[float] = None
    default_output_cost_per_1k: Optional[float] = None
    max_retries: int = 3
    timeout_seconds: int = 120
    models: List[Dict[str, Any]] = field(default_factory=list)

    @classmethod
    def from_dict(cls, data: Dict[str, Any]) -> "LlmProviderConfig":
        """Create config from API response dictionary (snake_case or camelCase)."""
        return cls(
            id=data.get("id", 0),
            name=data.get("name", ""),
            provider_type=data.get("provider_type") or data.get("providerType", "Local"),
            base_url=data.get("base_url") or data.get("baseUrl"),
            api_key=data.get("api_key") or data.get("apiKey"),
            is_enabled=data.get("is_enabled", data.get("isEnabled", True)),
            is_default=data.get("is_default", data.get("isDefault", False)),
            priority=data.get("priority", 10),
            default_model_id=data.get("default_model_id") or data.get("defaultModelId"),
            organization_id=data.get("organization_id") or data.get("organizationId"),
            azure_deployment_name=data.get("azure_deployment_name") or data.get("azureDeploymentName"),
            azure_api_version=data.get("azure_api_version") or data.get("azureApiVersion"),
            rate_limit_rpm=data.get("rate_limit_requests_per_minute") or data.get("rateLimitRequestsPerMinute"),
            rate_limit_tpm=data.get("rate_limit_tokens_per_minute") or data.get("rateLimitTokensPerMinute"),
            max_concurrent_requests=data.get("max_concurrent_requests") or data.get("maxConcurrentRequests"),
            default_input_cost_per_1k=data.get("default_input_cost_per_1k") or data.get("defaultInputCostPer1k"),
            default_output_cost_per_1k=data.get("default_output_cost_per_1k") or data.get("defaultOutputCostPer1k"),
            max_retries=data.get("max_retries", data.get("maxRetries", 3)),
            timeout_seconds=data.get("timeout_seconds", data.get("timeoutSeconds", 120)),
            models=data.get("models", []),
        )


@dataclass
class LlmResponse:
    """Standard response from an LLM provider."""
    success: bool
    response: str = ""
    model: Optional[str] = None
    prompt_tokens: int = 0
    completion_tokens: int = 0
    total_tokens: int = 0
    error: Optional[str] = None
    error_code: Optional[str] = None
    # Populated on a non-2xx response so the retry policy can honor server
    # backoff hints instead of guessing.
    http_status: Optional[int] = None
    retry_after_seconds: Optional[float] = None
    duration_ms: float = 0.0
    provider_type: Optional[str] = None
    provider_id: Optional[int] = None
    raw_response: Optional[Dict[str, Any]] = None

    @property
    def token_usage(self) -> Dict[str, int]:
        """Get token usage as a dictionary."""
        return {
            "prompt_tokens": self.prompt_tokens,
            "completion_tokens": self.completion_tokens,
            "total_tokens": self.total_tokens or (self.prompt_tokens + self.completion_tokens),
        }

    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for logging/serialization."""
        return {
            "success": self.success,
            "response": self.response[:500] if self.response else "",  # Truncate for logging
            "model": self.model,
            "prompt_tokens": self.prompt_tokens,
            "completion_tokens": self.completion_tokens,
            "total_tokens": self.total_tokens,
            "error": self.error,
            "error_code": self.error_code,
            "duration_ms": self.duration_ms,
            "provider_type": self.provider_type,
            "provider_id": self.provider_id,
        }


@dataclass
class EmbeddingResponse:
    """Standard response from an embedding provider."""
    success: bool
    embedding: Optional[List[float]] = None
    model: Optional[str] = None
    prompt_tokens: int = 0
    total_tokens: int = 0
    dimensions: int = 0
    error: Optional[str] = None
    error_code: Optional[str] = None
    http_status: Optional[int] = None
    retry_after_seconds: Optional[float] = None
    duration_ms: float = 0.0
    provider_type: Optional[str] = None
    provider_id: Optional[int] = None

    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for logging/serialization."""
        return {
            "success": self.success,
            "dimensions": self.dimensions,
            "model": self.model,
            "prompt_tokens": self.prompt_tokens,
            "total_tokens": self.total_tokens,
            "error": self.error,
            "error_code": self.error_code,
            "duration_ms": self.duration_ms,
            "provider_type": self.provider_type,
            "provider_id": self.provider_id,
        }


class LlmProviderBase(ABC):
    """
    Abstract base class for LLM providers.
    All providers must implement generate() and health_check() methods.
    """

    def __init__(self, config: LlmProviderConfig):
        self.config = config
        self.logger = logging.getLogger(f"{__name__}.{self.__class__.__name__}")

    @property
    @abstractmethod
    def provider_type(self) -> str:
        """Return the provider type identifier."""
        pass

    @property
    def name(self) -> str:
        """Return the provider name."""
        return self.config.name

    @property
    def is_enabled(self) -> bool:
        """Whether this provider is enabled."""
        return self.config.is_enabled

    @abstractmethod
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
        Generate text completion.

        Args:
        prompt: The user prompt/message
        system_prompt: Optional system prompt to set context
        model: Model to use (defaults to provider's default_model_id)
        temperature: Temperature for randomness (0.0-1.0)
        max_tokens: Maximum tokens to generate (None = use provider config default)
        timeout: Request timeout in seconds
        **kwargs: Additional provider-specific parameters

        Returns:
        LlmResponse with success status, response text, and token usage
        """
        pass

    @abstractmethod
    async def health_check(self) -> bool:
        """
        Check if the provider is available and responding.

        Returns:
        True if the provider is healthy, False otherwise
        """
        pass

    @property
    def supports_embeddings(self) -> bool:
        """Whether this provider supports embedding generation.
        Override in subclasses that implement get_embedding().
        """
        return False

    async def get_embedding(
        self,
        text: str,
        model: Optional[str] = None,
        dimensions: Optional[int] = None,
        timeout: Optional[int] = None,
    ) -> "EmbeddingResponse":
        """Generate an embedding vector for the given text.

        Override in subclasses that support embeddings (OpenAI, Azure, etc.).
        The default implementation returns an unsupported error.

        Args:
        text: The text to embed
        model: Model to use (defaults to provider's default embedding model)
        dimensions: Desired output dimensions (for models that support it, e.g. text-embedding-3-*)
        timeout: Request timeout in seconds

        Returns:
        EmbeddingResponse with embedding vector or error
        """
        return EmbeddingResponse(
            success=False,
            error=f"Provider {self.config.name} ({self.provider_type}) does not support embeddings",
            error_code="UNSUPPORTED",
            provider_type=self.provider_type,
            provider_id=self.config.id,
        )

    async def list_models(self) -> List[str]:
        """
        List available models from this provider.
        Override in subclasses that support model listing.

        Returns:
        List of model IDs/names
        """
        # Default: return models from config
        return [m.get("model_id") or m.get("modelId", "") for m in self.config.models if m]

    def get_default_model(self) -> str:
        """Get the default model for this provider."""
        return self.config.default_model_id or ""

    def get_model_for_operation(self, operation_type: str) -> str:
        """Select the best model for the given operation type.

        Uses isDefaultText/isDefaultVision/isDefaultEmbedding flags from backend.
        Falls back to default_model_id if no role-specific default is set.
        """
        if not self.config.models:
            return self.config.default_model_id or ""

        # Filter to enabled models only, sorted by priority (lower = higher priority)
        enabled = [m for m in self.config.models
                   if m.get("isEnabled", m.get("is_enabled", True))]
        enabled.sort(key=lambda m: m.get("priority", 10))

        # Map operation types to role flag keys
        if operation_type in ("embedding", "embed", "semantic_search",
                              "semantic_recommendations", "semantic_tracking"):
            role_key = "isDefaultEmbedding"
        elif operation_type in ("vision", "image_analysis"):
            role_key = "isDefaultVision"
        else:
            # "generate", "analyze", "extract", "summarize", "classify", etc.
            role_key = "isDefaultText"

        # Find first enabled model flagged for this role (respects priority sort)
        for m in enabled:
            if m.get(role_key, False):
                return m.get("modelId") or m.get("model_id", "")

        # Fallback: first enabled model with matching capability
        capability_map = {
            "isDefaultText": "Text",
            "isDefaultEmbedding": "Embeddings",
            "isDefaultVision": "Vision",
        }
        target_cap = capability_map.get(role_key, "Text")
        for m in enabled:
            caps = m.get("capabilities", "")
            if target_cap.lower() in caps.lower():
                return m.get("modelId") or m.get("model_id", "")

        # Last resort: provider-level default
        return self.config.default_model_id or ""

    def get_input_cost_per_1k(self, model: Optional[str] = None) -> float:
        """Get input cost per 1k tokens for the given model."""
        if model:
            for m in self.config.models:
                model_id = m.get("model_id") or m.get("modelId", "")
                if model_id == model:
                    cost = m.get("input_cost_per_1k") or m.get("inputCostPer1k")
                    if cost is not None:
                        return float(cost)
        return float(self.config.default_input_cost_per_1k or 0)

    def get_output_cost_per_1k(self, model: Optional[str] = None) -> float:
        """Get output cost per 1k tokens for the given model."""
        if model:
            for m in self.config.models:
                model_id = m.get("model_id") or m.get("modelId", "")
                if model_id == model:
                    cost = m.get("output_cost_per_1k") or m.get("outputCostPer1k")
                    if cost is not None:
                        return float(cost)
        return float(self.config.default_output_cost_per_1k or 0)

    def _create_error_response(
        self,
        error: str,
        error_code: Optional[str] = None,
        duration_ms: float = 0.0,
        http_status: Optional[int] = None,
        retry_after_seconds: Optional[float] = None,
    ) -> LlmResponse:
        """Create a standardized error response."""
        return LlmResponse(
            success=False,
            error=error,
            error_code=error_code,
            http_status=http_status,
            retry_after_seconds=retry_after_seconds,
            duration_ms=duration_ms,
            provider_type=self.provider_type,
            provider_id=self.config.id,
        )

    @staticmethod
    def parse_retry_after(headers: Any) -> Optional[float]:
        """Parse the ``Retry-After`` header (delta-seconds or HTTP-date) to a
        non-negative float of seconds, or ``None`` when absent/unparseable."""
        try:
            raw = headers.get("Retry-After") or headers.get("retry-after")
        except Exception:
            return None
        if not raw:
            return None
        raw = str(raw).strip()
        try:
            return max(0.0, float(raw))
        except ValueError:
            pass
        try:
            from email.utils import parsedate_to_datetime
            from datetime import datetime, timezone
            when = parsedate_to_datetime(raw)
            if when is None:
                return None
            if when.tzinfo is None:
                when = when.replace(tzinfo=timezone.utc)
            delta = (when - datetime.now(timezone.utc)).total_seconds()
            return max(0.0, delta)
        except Exception:
            return None
