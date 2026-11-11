"""
Factory functions for creating LLM providers.
"""

import logging
from typing import Dict, Any, Optional, List

from .base import LlmProviderBase, LlmProviderConfig
from .local_provider import LocalLlmProvider
from .openai_provider import OpenAIProvider
from .anthropic_provider import AnthropicProvider
from .azure_provider import AzureOpenAIProvider

logger = logging.getLogger(__name__)

# Provider type to class mapping
PROVIDER_CLASSES = {
    "local": LocalLlmProvider,  # any OpenAI-compatible server
    "openai": OpenAIProvider,
    "anthropic": AnthropicProvider,
    "azureopenai": AzureOpenAIProvider,
    "openaicompatible": OpenAIProvider,  # Uses same class as OpenAI
}


def create_provider(config: LlmProviderConfig) -> LlmProviderBase:
    """
    Create an LLM provider instance from configuration.

    Args:
    config: Provider configuration

    Returns:
    An instance of the appropriate provider class

    Raises:
    ValueError: If the provider type is unknown
    """
    provider_type = config.provider_type.lower()
    provider_class = PROVIDER_CLASSES.get(provider_type)

    if not provider_class:
        raise ValueError(f"Unknown provider type: {config.provider_type}")

    logger.debug(f"Creating provider: {config.name} ({config.provider_type})")
    return provider_class(config)


def create_provider_from_dict(data: Dict[str, Any]) -> LlmProviderBase:
    """
    Create an LLM provider instance from a dictionary (e.g., API response).

    Args:
    data: Provider data dictionary

    Returns:
    An instance of the appropriate provider class
    """
    config = LlmProviderConfig.from_dict(data)
    return create_provider(config)


def get_provider_for_config(
    providers: List[LlmProviderConfig],
    preferred_type: Optional[str] = None,
    fallback_to_default: bool = True
) -> Optional[LlmProviderBase]:
    """
    Get the most appropriate provider from a list of configurations.

    Priority order:
    1. Provider matching preferred_type (if specified)
    2. Default provider (IsDefault=True)
    3. First enabled provider by priority

    Args:
    providers: List of provider configurations
    preferred_type: Optional preferred provider type
    fallback_to_default: Whether to fall back to default/first provider

    Returns:
    Provider instance, or None if no suitable provider found
    """
    if not providers:
        return None

    # Filter to enabled providers only
    enabled = [p for p in providers if p.is_enabled]
    if not enabled:
        logger.warning("No enabled providers available")
        return None

    # Try preferred type first
    if preferred_type:
        preferred = [p for p in enabled if p.provider_type.lower() == preferred_type.lower()]
        if preferred:
            return create_provider(preferred[0])

    # Try default provider
    defaults = [p for p in enabled if p.is_default]
    if defaults:
        return create_provider(defaults[0])

    # Fall back to first by priority
    if fallback_to_default:
        sorted_providers = sorted(enabled, key=lambda p: p.priority)
        return create_provider(sorted_providers[0])

    return None


class ProviderManager:
    """
    Manages multiple LLM providers with failover support.
    """

    def __init__(self, providers: Optional[List[LlmProviderConfig]] = None):
        self.providers: List[LlmProviderBase] = []
        self._default_provider: Optional[LlmProviderBase] = None

        if providers:
            self.load_providers(providers)

    def load_providers(self, configs: List[LlmProviderConfig]) -> None:
        """Load providers from configurations."""
        self.providers = []
        self._default_provider = None

        for config in configs:
            if not config.is_enabled:
                continue

            try:
                provider = create_provider(config)
                self.providers.append(provider)

                if config.is_default and not self._default_provider:
                    self._default_provider = provider

            except Exception as e:
                logger.error(f"Failed to create provider {config.name}: {e}")

        # Sort by priority
        self.providers.sort(key=lambda p: p.config.priority)

        # Set default if not explicitly set
        if not self._default_provider and self.providers:
            self._default_provider = self.providers[0]

        logger.info(f"Loaded {len(self.providers)} providers, default: {self._default_provider.name if self._default_provider else 'None'}")

    def get_default_provider(self) -> Optional[LlmProviderBase]:
        """Get the default provider."""
        return self._default_provider

    def get_provider_by_type(self, provider_type: str) -> Optional[LlmProviderBase]:
        """Get a provider by type."""
        provider_type_lower = provider_type.lower()
        for provider in self.providers:
            if provider.provider_type.lower() == provider_type_lower:
                return provider
        return None

    def get_provider_by_name(self, name: str) -> Optional[LlmProviderBase]:
        """Get a provider by name."""
        for provider in self.providers:
            if provider.name == name:
                return provider
        return None

    def get_provider_by_id(self, provider_id: int) -> Optional[LlmProviderBase]:
        """Get a provider by its database ID."""
        for provider in self.providers:
            if provider.config.id == provider_id:
                return provider
        return None

    def get_providers_by_type(self, provider_type: str) -> List[LlmProviderBase]:
        """Get all providers of a specific type."""
        provider_type_lower = provider_type.lower()
        return [p for p in self.providers if p.provider_type.lower() == provider_type_lower]

    def get_local_providers(self) -> List[LlmProviderBase]:
        """Get all local providers (any OpenAI-compatible server)."""
        return self.get_providers_by_type("local")

    def get_cloud_providers(self) -> List[LlmProviderBase]:
        """Get all cloud providers (OpenAI, Anthropic, etc.)."""
        return [
            p for p in self.providers
            if p.provider_type.lower() not in ("local",)
        ]

    async def health_check_all(self) -> Dict[str, bool]:
        """Run health checks on all providers."""
        results = {}
        for provider in self.providers:
            try:
                results[provider.name] = await provider.health_check()
            except Exception as e:
                logger.error(f"Health check failed for {provider.name}: {e}")
                results[provider.name] = False
        return results

    def __iter__(self):
        return iter(self.providers)

    def __len__(self):
        return len(self.providers)
