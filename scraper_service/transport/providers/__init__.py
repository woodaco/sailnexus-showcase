"""
LLM Provider Abstraction Layer

This package provides a shared interface for different LLM providers:
- Local providers (any OpenAI-compatible server)
- OpenAI and OpenAI-compatible endpoints
- Anthropic Claude API
- Azure OpenAI Service

All providers implement the same interface for interoperability.
"""

from .base import LlmProviderBase, LlmProviderConfig, LlmResponse, LlmProviderType, EmbeddingResponse
from .factory import create_provider, create_provider_from_dict, get_provider_for_config, ProviderManager
from .local_provider import LocalLlmProvider
from .openai_provider import OpenAIProvider
from .anthropic_provider import AnthropicProvider
from .azure_provider import AzureOpenAIProvider

__all__ = [
    "LlmProviderBase",
    "LlmProviderConfig",
    "LlmResponse",
    "LlmProviderType",
    "EmbeddingResponse",
    "create_provider",
    "create_provider_from_dict",
    "get_provider_for_config",
    "ProviderManager",
    "LocalLlmProvider",
    "OpenAIProvider",
    "AnthropicProvider",
    "AzureOpenAIProvider",
]
