"""
Tests for the LLM Providers module.

These tests verify LLM provider initialization, request formatting, response parsing,
error handling, and edge cases for all provider implementations:
- LocalLlmProvider (Local)
- OpenAIProvider
- AnthropicProvider
- AzureOpenAIProvider
- Factory functions and ProviderManager
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch, MagicMock
import httpx

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from transport.providers.base import (
    LlmProviderConfig,
    LlmResponse,
    EmbeddingResponse,
)
from transport.providers.local_provider import LocalLlmProvider
from transport.providers.openai_provider import OpenAIProvider
from transport.providers.anthropic_provider import AnthropicProvider
from transport.providers.azure_provider import AzureOpenAIProvider
from transport.providers.factory import (
    create_provider,
    create_provider_from_dict,
    get_provider_for_config,
    ProviderManager,
    PROVIDER_CLASSES,
)


# Fixtures

@pytest.fixture
def local_llm_config():
    """Provide local LLM server provider configuration."""
    return LlmProviderConfig(
        id=1,
        name="Local LLM Server",
        provider_type="Local",
        base_url="http://localhost:1234",
        is_enabled=True,
        is_default=True,
        priority=1,
        default_model_id="llama3.2",
        timeout_seconds=120,
        max_retries=3,
        default_input_cost_per_1k=0.0,
        default_output_cost_per_1k=0.0,
        models=[
            {"model_id": "llama3.2", "input_cost_per_1k": 0.0, "output_cost_per_1k": 0.0},
            {"model_id": "mistral", "input_cost_per_1k": 0.0, "output_cost_per_1k": 0.0},
        ],
    )


@pytest.fixture
def openai_config():
    """Provide OpenAI provider configuration."""
    return LlmProviderConfig(
        id=2,
        name="OpenAI GPT-4",
        provider_type="OpenAI",
        base_url="https://api.openai.com/v1",
        api_key="sk-test-key-12345",
        organization_id="org-test123",
        is_enabled=True,
        is_default=False,
        priority=2,
        default_model_id="gpt-4o",
        timeout_seconds=60,
        max_retries=3,
        rate_limit_rpm=60,
        rate_limit_tpm=150000,
        default_input_cost_per_1k=0.03,
        default_output_cost_per_1k=0.06,
        models=[
            {"model_id": "gpt-4o", "input_cost_per_1k": 0.005, "output_cost_per_1k": 0.015},
            {"model_id": "gpt-4o-mini", "input_cost_per_1k": 0.00015, "output_cost_per_1k": 0.0006},
        ],
    )


@pytest.fixture
def anthropic_config():
    """Provide Anthropic provider configuration."""
    return LlmProviderConfig(
        id=3,
        name="Anthropic Claude",
        provider_type="Anthropic",
        base_url="https://api.anthropic.com",
        api_key="sk-ant-test-key-12345",
        is_enabled=True,
        is_default=False,
        priority=3,
        default_model_id="claude-sonnet-4-20250514",
        timeout_seconds=90,
        max_retries=3,
        rate_limit_rpm=60,
        default_input_cost_per_1k=0.003,
        default_output_cost_per_1k=0.015,
        models=[
            {"model_id": "claude-sonnet-4-20250514", "input_cost_per_1k": 0.003, "output_cost_per_1k": 0.015},
            {"model_id": "claude-3-5-haiku-20241022", "input_cost_per_1k": 0.001, "output_cost_per_1k": 0.005},
        ],
    )


@pytest.fixture
def azure_config():
    """Provide Azure OpenAI provider configuration."""
    return LlmProviderConfig(
        id=4,
        name="Azure OpenAI",
        provider_type="AzureOpenAI",
        base_url="https://my-resource.openai.azure.com",
        api_key="azure-api-key-12345",
        azure_deployment_name="gpt-4-deployment",
        azure_api_version="2024-02-01",
        is_enabled=True,
        is_default=False,
        priority=4,
        default_model_id="gpt-4",
        timeout_seconds=120,
        max_retries=3,
        default_input_cost_per_1k=0.03,
        default_output_cost_per_1k=0.06,
        models=[
            {"model_id": "gpt-4-deployment", "input_cost_per_1k": 0.03, "output_cost_per_1k": 0.06},
        ],
    )


@pytest.fixture
def openai_compatible_config():
    """Provide OpenAI-compatible provider configuration (e.g., Together AI, Groq)."""
    return LlmProviderConfig(
        id=5,
        name="Together AI",
        provider_type="OpenAICompatible",
        base_url="https://api.together.xyz/v1",
        api_key="together-test-key",
        is_enabled=True,
        is_default=False,
        priority=5,
        default_model_id="meta-llama/Meta-Llama-3.1-70B-Instruct-Turbo",
        timeout_seconds=60,
        max_retries=3,
    )


@pytest.fixture
def mock_httpx_success_local_llm():
    """Mock successful local LLM server API response."""
    mock_response = Mock()
    mock_response.status_code = 200
    mock_response.json.return_value = {
        "choices": [{"message": {"content": "This is a test response from local LLM server."}}],
        "usage": {"prompt_tokens": 25, "completion_tokens": 15, "total_tokens": 40},
        "model": "llama3.2",
    }
    return mock_response


@pytest.fixture
def mock_httpx_success_openai():
    """Mock successful OpenAI API response."""
    mock_response = Mock()
    mock_response.status_code = 200
    mock_response.json.return_value = {
        "id": "chatcmpl-123",
        "model": "gpt-4o",
        "choices": [
            {"message": {"content": "This is a test response from OpenAI."}, "finish_reason": "stop"}
        ],
        "usage": {
            "prompt_tokens": 25,
            "completion_tokens": 15,
            "total_tokens": 40,
        },
    }
    return mock_response


@pytest.fixture
def mock_httpx_success_anthropic():
    """Mock successful Anthropic API response."""
    mock_response = Mock()
    mock_response.status_code = 200
    mock_response.json.return_value = {
        "id": "msg_123",
        "model": "claude-sonnet-4-20250514",
        "content": [
            {"type": "text", "text": "This is a test response from Anthropic."}
        ],
        "usage": {
            "input_tokens": 25,
            "output_tokens": 15,
        },
    }
    return mock_response


@pytest.fixture
def mock_httpx_success_azure():
    """Mock successful Azure OpenAI API response."""
    mock_response = Mock()
    mock_response.status_code = 200
    mock_response.json.return_value = {
        "id": "chatcmpl-azure-123",
        "model": "gpt-4",
        "choices": [
            {"message": {"content": "This is a test response from Azure."}, "finish_reason": "stop"}
        ],
        "usage": {
            "prompt_tokens": 25,
            "completion_tokens": 15,
            "total_tokens": 40,
        },
    }
    return mock_response


# LlmProviderConfig Tests

class TestLlmProviderConfig:
    """Tests for LlmProviderConfig dataclass."""

    def test_default_initialization(self):
        """Test LlmProviderConfig initializes with required fields."""
        config = LlmProviderConfig(
            id=1,
            name="Test Provider",
            provider_type="Local",
        )
        assert config.id == 1
        assert config.name == "Test Provider"
        assert config.provider_type == "Local"
        assert config.base_url is None
        assert config.api_key is None
        assert config.is_enabled is True
        assert config.is_default is False
        assert config.max_retries == 3
        assert config.timeout_seconds == 120
        assert config.models == []

    def test_from_dict_snake_case(self):
        """Test LlmProviderConfig.from_dict with snake_case keys."""
        data = {
            "id": 1,
            "name": "Test Provider",
            "provider_type": "OpenAI",
            "base_url": "https://api.openai.com/v1",
            "api_key": "test-key",
            "is_enabled": True,
            "is_default": False,
            "priority": 5,
            "default_model_id": "gpt-4o",
            "organization_id": "org-123",
            "rate_limit_requests_per_minute": 60,
            "rate_limit_tokens_per_minute": 150000,
        }
        config = LlmProviderConfig.from_dict(data)

        assert config.id == 1
        assert config.name == "Test Provider"
        assert config.provider_type == "OpenAI"
        assert config.base_url == "https://api.openai.com/v1"
        assert config.api_key == "test-key"
        assert config.is_enabled is True
        assert config.is_default is False
        assert config.priority == 5
        assert config.default_model_id == "gpt-4o"
        assert config.organization_id == "org-123"
        assert config.rate_limit_rpm == 60
        assert config.rate_limit_tpm == 150000

    def test_from_dict_camel_case(self):
        """Test LlmProviderConfig.from_dict with camelCase keys."""
        data = {
            "id": 2,
            "name": "Test Provider",
            "providerType": "Anthropic",
            "baseUrl": "https://api.anthropic.com",
            "apiKey": "test-key",
            "isEnabled": True,
            "isDefault": True,
            "defaultModelId": "claude-sonnet-4-20250514",
            "organizationId": "org-456",
            "azureDeploymentName": "test-deployment",
            "azureApiVersion": "2024-02-01",
            "rateLimitRequestsPerMinute": 100,
            "rateLimitTokensPerMinute": 200000,
            "defaultInputCostPer1k": 0.003,
            "defaultOutputCostPer1k": 0.015,
            "maxRetries": 5,
            "timeoutSeconds": 90,
        }
        config = LlmProviderConfig.from_dict(data)

        assert config.provider_type == "Anthropic"
        assert config.base_url == "https://api.anthropic.com"
        assert config.api_key == "test-key"
        assert config.is_default is True
        assert config.azure_deployment_name == "test-deployment"
        assert config.azure_api_version == "2024-02-01"
        assert config.rate_limit_rpm == 100
        assert config.rate_limit_tpm == 200000
        assert config.default_input_cost_per_1k == 0.003
        assert config.default_output_cost_per_1k == 0.015
        assert config.max_retries == 5
        assert config.timeout_seconds == 90

    def test_from_dict_missing_optional_fields(self):
        """Test LlmProviderConfig.from_dict handles missing optional fields."""
        data = {"id": 1, "name": "Minimal"}
        config = LlmProviderConfig.from_dict(data)

        assert config.id == 1
        assert config.name == "Minimal"
        assert config.provider_type == "Local"  # Default
        assert config.base_url is None
        assert config.api_key is None


# LlmResponse Tests

class TestLlmResponse:
    """Tests for LlmResponse dataclass."""

    def test_success_response(self):
        """Test LlmResponse for successful request."""
        response = LlmResponse(
            success=True,
            response="Test response content",
            model="gpt-4o",
            prompt_tokens=25,
            completion_tokens=15,
            total_tokens=40,
            duration_ms=1500.5,
            provider_type="OpenAI",
            provider_id=1,
        )

        assert response.success is True
        assert response.response == "Test response content"
        assert response.model == "gpt-4o"
        assert response.prompt_tokens == 25
        assert response.completion_tokens == 15
        assert response.total_tokens == 40
        assert response.duration_ms == 1500.5
        assert response.error is None
        assert response.error_code is None

    def test_error_response(self):
        """Test LlmResponse for failed request."""
        response = LlmResponse(
            success=False,
            error="API rate limit exceeded",
            error_code="RATE_LIMIT",
            duration_ms=50.0,
            provider_type="OpenAI",
            provider_id=1,
        )

        assert response.success is False
        assert response.response == ""
        assert response.error == "API rate limit exceeded"
        assert response.error_code == "RATE_LIMIT"

    def test_token_usage_property(self):
        """Test LlmResponse.token_usage property."""
        response = LlmResponse(
            success=True,
            prompt_tokens=100,
            completion_tokens=50,
            total_tokens=0,  # Not provided
        )

        usage = response.token_usage
        assert usage["prompt_tokens"] == 100
        assert usage["completion_tokens"] == 50
        assert usage["total_tokens"] == 150  # Calculated

    def test_to_dict_method(self):
        """Test LlmResponse.to_dict method."""
        response = LlmResponse(
            success=True,
            response="A" * 600,  # Long response
            model="test-model",
            prompt_tokens=25,
            completion_tokens=15,
            total_tokens=40,
            error="",
            error_code=None,
            duration_ms=100.0,
            provider_type="Local",
            provider_id=1,
        )

        result = response.to_dict()
        assert result["success"] is True
        assert len(result["response"]) == 500  # Truncated
        assert result["model"] == "test-model"
        assert result["total_tokens"] == 40


# LocalLlmProvider Tests

class TestLocalLlmProvider:
    """Tests for LocalLlmProvider implementation."""

    @pytest.fixture(autouse=True)
    def mock_llm_config(self):
        """Mock the canonical get_config() in local_provider so generate() doesn't
        hit the global singleton. The provider reads ``get_config().llm``."""
        mock_cfg = Mock()
        mock_cfg.get_server_type_for_url = Mock(return_value=None)
        bootstrap = MagicMock()
        bootstrap.llm = mock_cfg
        with patch('transport.providers.local_provider.get_config', return_value=bootstrap):
            yield mock_cfg

    def test_initialization(self, local_llm_config):
        """Test LocalLlmProvider initialization."""
        provider = LocalLlmProvider(local_llm_config)

        assert provider.provider_type == "Local"
        assert provider.name == "Local LLM Server"
        assert provider.base_url == "http://localhost:1234"
        assert provider.is_enabled is True
        assert provider.get_default_model() == "llama3.2"

    def test_initialization_with_trailing_slash(self):
        """Test LocalLlmProvider strips trailing slash from base URL."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="Local",
            base_url="http://localhost:1234/",
        )
        provider = LocalLlmProvider(config)
        assert provider.base_url == "http://localhost:1234"

    def test_initialization_default_base_url(self):
        """Test LocalLlmProvider uses default base URL when not provided."""
        config = LlmProviderConfig(id=1, name="Test", provider_type="Local")
        provider = LocalLlmProvider(config)
        assert provider.base_url == "http://localhost:1234"

    @pytest.mark.asyncio
    async def test_generate_success(self, local_llm_config, mock_httpx_success_local_llm):
        """Test successful text generation with local LLM server."""
        provider = LocalLlmProvider(local_llm_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_httpx_success_local_llm)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(
                prompt="Hello, world!",
                system_prompt="You are a helpful assistant.",
                model="llama3.2",
                temperature=0.7,
                max_tokens=100,
            )

            assert response.success is True
            assert response.response == "This is a test response from local LLM server."
            assert response.model == "llama3.2"
            assert response.prompt_tokens == 25
            assert response.completion_tokens == 15
            assert response.provider_type == "Local"

    @pytest.mark.asyncio
    async def test_generate_no_model_specified(self, local_llm_config):
        """Test generation fails gracefully when no model specified."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="Local",
            default_model_id=None,  # No default
        )
        provider = LocalLlmProvider(config)

        response = await provider.generate(prompt="Test")

        assert response.success is False
        assert response.error_code == "NO_MODEL"
        assert "No model specified" in response.error

    @pytest.mark.asyncio
    async def test_generate_http_error(self, local_llm_config):
        """Test generation handles HTTP errors."""
        provider = LocalLlmProvider(local_llm_config)

        mock_response = Mock()
        mock_response.status_code = 500
        mock_response.text = "Internal Server Error"

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(prompt="Test")

            assert response.success is False
            assert response.error_code == "HTTP_500"
            assert "500" in response.error

    @pytest.mark.asyncio
    async def test_generate_timeout_error(self, local_llm_config):
        """Test generation handles timeout errors."""
        provider = LocalLlmProvider(local_llm_config)

        # Create a mock that simulates the async context manager
        async def mock_post(*args, **kwargs):
            raise httpx.TimeoutException("Request timed out")

        mock_client = MagicMock()
        mock_client.__aenter__ = AsyncMock(return_value=mock_client)
        mock_client.__aexit__ = AsyncMock(return_value=None)
        mock_client.post = mock_post

        with patch('httpx.AsyncClient', return_value=mock_client):
            response = await provider.generate(prompt="Test", timeout=5)

            assert response.success is False
            assert response.error_code == "TIMEOUT"
            assert "timed out" in response.error

    @pytest.mark.asyncio
    async def test_generate_connection_error(self, local_llm_config):
        """Test generation handles connection errors."""
        provider = LocalLlmProvider(local_llm_config)

        # Create a mock that simulates connection error
        async def mock_post(*args, **kwargs):
            raise httpx.ConnectError("Connection refused")

        mock_client = MagicMock()
        mock_client.__aenter__ = AsyncMock(return_value=mock_client)
        mock_client.__aexit__ = AsyncMock(return_value=None)
        mock_client.post = mock_post

        with patch('httpx.AsyncClient', return_value=mock_client):
            response = await provider.generate(prompt="Test")

            assert response.success is False
            assert response.error_code == "CONNECTION_ERROR"

    @pytest.mark.asyncio
    async def test_health_check_success(self, local_llm_config):
        """Test successful health check."""
        provider = LocalLlmProvider(local_llm_config)

        mock_response = Mock()
        mock_response.status_code = 200

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            result = await provider.health_check()
            assert result is True

    @pytest.mark.asyncio
    async def test_health_check_failure(self, local_llm_config):
        """Test failed health check."""
        provider = LocalLlmProvider(local_llm_config)

        # Create a mock that simulates connection failure
        async def mock_get(*args, **kwargs):
            raise Exception("Connection failed")

        mock_client = MagicMock()
        mock_client.__aenter__ = AsyncMock(return_value=mock_client)
        mock_client.__aexit__ = AsyncMock(return_value=None)
        mock_client.get = mock_get

        with patch('httpx.AsyncClient', return_value=mock_client):
            result = await provider.health_check()
            assert result is False

    @pytest.mark.asyncio
    async def test_list_models_from_server(self, local_llm_config):
        """Test listing models from local LLM server."""
        provider = LocalLlmProvider(local_llm_config)

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "data": [
                {"id": "llama3.2"},
                {"id": "mistral"},
                {"id": "codellama"},
            ]
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            models = await provider.list_models()
            assert "llama3.2" in models
            assert "mistral" in models
            assert "codellama" in models

    @pytest.mark.asyncio
    async def test_list_models_fallback_to_config(self, local_llm_config):
        """Test listing models falls back to config when server unavailable."""
        provider = LocalLlmProvider(local_llm_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=Exception("Failed"))
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            models = await provider.list_models()
            assert "llama3.2" in models
            assert "mistral" in models


# OpenAIProvider Tests

class TestOpenAIProvider:
    """Tests for OpenAIProvider implementation."""

    def test_initialization(self, openai_config):
        """Test OpenAIProvider initialization."""
        provider = OpenAIProvider(openai_config)

        assert provider.provider_type == "OpenAI"
        assert provider.name == "OpenAI GPT-4"
        assert provider.base_url == "https://api.openai.com/v1"
        assert provider.api_key == "sk-test-key-12345"
        assert provider.organization_id == "org-test123"
        assert provider.get_default_model() == "gpt-4o"

    def test_get_headers(self, openai_config):
        """Test OpenAIProvider header generation."""
        provider = OpenAIProvider(openai_config)
        headers = provider._get_headers()

        assert headers["Content-Type"] == "application/json"
        assert headers["Authorization"] == "Bearer sk-test-key-12345"
        assert headers["OpenAI-Organization"] == "org-test123"

    def test_get_headers_without_organization(self):
        """Test OpenAIProvider headers without organization ID."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="OpenAI",
            api_key="test-key",
            organization_id=None,
        )
        provider = OpenAIProvider(config)
        headers = provider._get_headers()

        assert "OpenAI-Organization" not in headers

    @pytest.mark.asyncio
    async def test_generate_success(self, openai_config, mock_httpx_success_openai):
        """Test successful text generation with OpenAI."""
        provider = OpenAIProvider(openai_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_httpx_success_openai)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(
                prompt="Hello, world!",
                system_prompt="You are a helpful assistant.",
                temperature=0.7,
                max_tokens=100,
            )

            assert response.success is True
            assert response.response == "This is a test response from OpenAI."
            assert response.model == "gpt-4o"
            assert response.prompt_tokens == 25
            assert response.completion_tokens == 15
            assert response.total_tokens == 40

    @pytest.mark.asyncio
    async def test_generate_no_api_key(self):
        """Test generation fails when API key missing."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="OpenAI",
            api_key=None,
        )
        provider = OpenAIProvider(config)

        response = await provider.generate(prompt="Test")

        assert response.success is False
        assert response.error_code == "NO_API_KEY"
        assert "API key is required" in response.error

    @pytest.mark.asyncio
    async def test_generate_with_json_mode(self, openai_config, mock_httpx_success_openai):
        """Test generation with JSON mode enabled."""
        provider = OpenAIProvider(openai_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_httpx_success_openai)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            await provider.generate(prompt="Generate JSON", json_mode=True)

            # Verify the request included response_format
            call_args = mock_client.post.call_args
            payload = call_args.kwargs.get("json", {})
            assert payload.get("response_format") == {"type": "json_object"}

    @pytest.mark.asyncio
    async def test_generate_rate_limit_error(self, openai_config):
        """Test generation handles rate limit errors."""
        provider = OpenAIProvider(openai_config)

        mock_response = Mock()
        mock_response.status_code = 429
        mock_response.text = '{"error": {"message": "Rate limit exceeded", "type": "rate_limit_error"}}'
        mock_response.json.return_value = {
            "error": {"message": "Rate limit exceeded", "type": "rate_limit_error"}
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(prompt="Test")

            assert response.success is False
            assert "rate_limit" in response.error_code.lower() or "429" in response.error_code

    @pytest.mark.asyncio
    async def test_health_check_success(self, openai_config):
        """Test successful OpenAI health check."""
        provider = OpenAIProvider(openai_config)

        mock_response = Mock()
        mock_response.status_code = 200

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            result = await provider.health_check()
            assert result is True

    @pytest.mark.asyncio
    async def test_health_check_no_api_key(self):
        """Test health check fails without API key."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="OpenAI",
            api_key=None,
        )
        provider = OpenAIProvider(config)

        result = await provider.health_check()
        assert result is False


# EmbeddingResponse and Provider Embedding Tests

class TestEmbeddingResponse:
    """Tests for EmbeddingResponse dataclass."""

    def test_successful_response(self):
        """Test creating a successful embedding response."""
        resp = EmbeddingResponse(
            success=True,
            embedding=[0.1, 0.2, 0.3],
            model="text-embedding-3-small",
            prompt_tokens=5,
            total_tokens=5,
            dimensions=3,
            duration_ms=50.0,
            provider_type="OpenAI",
            provider_id=2,
        )
        assert resp.success is True
        assert resp.embedding == [0.1, 0.2, 0.3]
        assert resp.dimensions == 3
        assert resp.model == "text-embedding-3-small"

    def test_error_response(self):
        """Test creating an error embedding response."""
        resp = EmbeddingResponse(
            success=False,
            error="No API key",
            error_code="NO_API_KEY",
        )
        assert resp.success is False
        assert resp.embedding is None
        assert resp.error == "No API key"

    def test_to_dict(self):
        """Test serialization to dictionary."""
        resp = EmbeddingResponse(
            success=True,
            embedding=[0.1],
            dimensions=1,
            model="test-model",
            prompt_tokens=10,
            total_tokens=10,
            duration_ms=25.0,
            provider_type="OpenAI",
            provider_id=1,
        )
        d = resp.to_dict()
        assert d["success"] is True
        assert d["dimensions"] == 1
        assert d["model"] == "test-model"
        assert d["prompt_tokens"] == 10
        assert "embedding" not in d  # Not included in to_dict (too large)


class TestBaseProviderEmbeddings:
    """Tests for base class embedding support."""

    def test_supports_embeddings_default_false(self, local_llm_config):
        """Test that base providers don't support embeddings by default."""
        provider = LocalLlmProvider(local_llm_config)
        assert provider.supports_embeddings is False

    def test_supports_embeddings_openai_true(self, openai_config):
        """Test that OpenAI provider supports embeddings."""
        provider = OpenAIProvider(openai_config)
        assert provider.supports_embeddings is True

    def test_supports_embeddings_anthropic_false(self, anthropic_config):
        """Test that Anthropic provider does NOT support embeddings."""
        provider = AnthropicProvider(anthropic_config)
        assert provider.supports_embeddings is False

    @pytest.mark.asyncio
    async def test_get_embedding_unsupported_provider(self, anthropic_config):
        """Test get_embedding returns error for unsupported provider."""
        provider = AnthropicProvider(anthropic_config)
        resp = await provider.get_embedding("test text")
        assert resp.success is False
        assert resp.error_code == "UNSUPPORTED"
        assert "does not support embeddings" in resp.error


class TestOpenAIProviderEmbeddings:
    """Tests for OpenAI embedding implementation."""

    @pytest.mark.asyncio
    async def test_get_embedding_success(self, openai_config):
        """Test successful embedding generation."""
        provider = OpenAIProvider(openai_config)
        embedding_vector = [0.1] * 768

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "object": "list",
            "data": [{"object": "embedding", "index": 0, "embedding": embedding_vector}],
            "model": "text-embedding-3-small",
            "usage": {"prompt_tokens": 5, "total_tokens": 5},
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            resp = await provider.get_embedding("test text", model="text-embedding-3-small")

            assert resp.success is True
            assert resp.embedding == embedding_vector
            assert resp.dimensions == 768
            assert resp.model == "text-embedding-3-small"
            assert resp.prompt_tokens == 5
            assert resp.provider_type == "OpenAI"

    @pytest.mark.asyncio
    async def test_get_embedding_with_dimensions(self, openai_config):
        """Test embedding request passes dimensions parameter."""
        provider = OpenAIProvider(openai_config)

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "data": [{"embedding": [0.1] * 768}],
            "model": "text-embedding-3-small",
            "usage": {"prompt_tokens": 5, "total_tokens": 5},
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            await provider.get_embedding("test", dimensions=768)

            # Verify dimensions was passed in the payload
            call_args = mock_client.post.call_args
            payload = call_args.kwargs.get("json", {})
            assert payload["dimensions"] == 768

    @pytest.mark.asyncio
    async def test_get_embedding_no_api_key(self):
        """Test embedding fails without API key."""
        config = LlmProviderConfig(
            id=1, name="Test", provider_type="OpenAI", api_key=None,
        )
        provider = OpenAIProvider(config)

        resp = await provider.get_embedding("test")
        assert resp.success is False
        assert resp.error_code == "NO_API_KEY"

    @pytest.mark.asyncio
    async def test_get_embedding_api_error(self, openai_config):
        """Test embedding handles API errors."""
        provider = OpenAIProvider(openai_config)

        mock_response = Mock()
        mock_response.status_code = 400
        mock_response.text = '{"error": {"message": "Invalid model", "type": "invalid_request_error"}}'
        mock_response.json.return_value = {
            "error": {"message": "Invalid model", "type": "invalid_request_error"}
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            resp = await provider.get_embedding("test")
            assert resp.success is False
            assert "Invalid model" in resp.error

    @pytest.mark.asyncio
    async def test_get_embedding_timeout(self, openai_config):
        """Test embedding handles timeout."""
        provider = OpenAIProvider(openai_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(side_effect=httpx.ReadTimeout("Timed out"))
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=False)
            mock_client_class.return_value = mock_client

            resp = await provider.get_embedding("test", timeout=5)
            assert resp.success is False
            assert resp.error_code == "TIMEOUT"

    @pytest.mark.asyncio
    async def test_get_embedding_connection_error(self, openai_config):
        """Test embedding handles connection errors."""
        provider = OpenAIProvider(openai_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(
                side_effect=httpx.ConnectError("Connection refused")
            )
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock(return_value=False)
            mock_client_class.return_value = mock_client

            resp = await provider.get_embedding("test")
            assert resp.success is False
            assert resp.error_code == "CONNECTION_ERROR"

    @pytest.mark.asyncio
    async def test_get_embedding_calls_correct_endpoint(self, openai_config):
        """Test embedding calls /v1/embeddings endpoint."""
        provider = OpenAIProvider(openai_config)

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "data": [{"embedding": [0.1, 0.2]}],
            "model": "text-embedding-3-small",
            "usage": {"prompt_tokens": 1, "total_tokens": 1},
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            await provider.get_embedding("test")

            call_args = mock_client.post.call_args
            url = call_args.args[0] if call_args.args else call_args.kwargs.get("url", "")
            assert url == "https://api.openai.com/v1/embeddings"

    @pytest.mark.asyncio
    async def test_get_embedding_default_model_selection(self):
        """Test embedding selects model via get_model_for_operation."""
        config = LlmProviderConfig(
            id=2,
            name="Test OpenAI",
            provider_type="OpenAI",
            api_key="test-key",
            models=[
                {"modelId": "gpt-4o", "isEnabled": True, "isDefaultText": True, "priority": 1},
                {"modelId": "text-embedding-3-small", "isEnabled": True, "isDefaultEmbedding": True, "priority": 2},
            ],
        )
        provider = OpenAIProvider(config)

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "data": [{"embedding": [0.1]}],
            "model": "text-embedding-3-small",
            "usage": {"prompt_tokens": 1, "total_tokens": 1},
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            await provider.get_embedding("test")

            # Should use the embedding-default model, not the text-default model
            payload = mock_client.post.call_args.kwargs.get("json", {})
            assert payload["model"] == "text-embedding-3-small"


# AnthropicProvider Tests

class TestAnthropicProvider:
    """Tests for AnthropicProvider implementation."""

    def test_initialization(self, anthropic_config):
        """Test AnthropicProvider initialization."""
        provider = AnthropicProvider(anthropic_config)

        assert provider.provider_type == "Anthropic"
        assert provider.name == "Anthropic Claude"
        assert provider.base_url == "https://api.anthropic.com"
        assert provider.api_key == "sk-ant-test-key-12345"
        assert provider.api_version == "2023-06-01"

    def test_get_headers(self, anthropic_config):
        """Test AnthropicProvider header generation."""
        provider = AnthropicProvider(anthropic_config)
        headers = provider._get_headers()

        assert headers["Content-Type"] == "application/json"
        assert headers["x-api-key"] == "sk-ant-test-key-12345"
        assert headers["anthropic-version"] == "2023-06-01"

    def test_available_models_list(self):
        """Test that available models list contains expected models."""
        assert "claude-opus-4-20250514" in AnthropicProvider.AVAILABLE_MODELS
        assert "claude-sonnet-4-20250514" in AnthropicProvider.AVAILABLE_MODELS
        assert "claude-3-5-sonnet-20241022" in AnthropicProvider.AVAILABLE_MODELS

    @pytest.mark.asyncio
    async def test_generate_success(self, anthropic_config, mock_httpx_success_anthropic):
        """Test successful text generation with Anthropic."""
        provider = AnthropicProvider(anthropic_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_httpx_success_anthropic)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(
                prompt="Hello, world!",
                system_prompt="You are a helpful assistant.",
                temperature=0.7,
                max_tokens=100,
            )

            assert response.success is True
            assert response.response == "This is a test response from Anthropic."
            assert response.model == "claude-sonnet-4-20250514"
            assert response.prompt_tokens == 25
            assert response.completion_tokens == 15

    @pytest.mark.asyncio
    async def test_generate_no_api_key(self):
        """Test generation fails when API key missing."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="Anthropic",
            api_key=None,
        )
        provider = AnthropicProvider(config)

        response = await provider.generate(prompt="Test")

        assert response.success is False
        assert response.error_code == "NO_API_KEY"

    @pytest.mark.asyncio
    async def test_generate_system_prompt_placement(self, anthropic_config, mock_httpx_success_anthropic):
        """Test that system prompt is placed correctly in payload."""
        provider = AnthropicProvider(anthropic_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_httpx_success_anthropic)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            await provider.generate(
                prompt="User message",
                system_prompt="System instruction",
            )

            call_args = mock_client.post.call_args
            payload = call_args.kwargs.get("json", {})
            # Anthropic uses top-level "system" parameter
            assert payload.get("system") == "System instruction"

    @pytest.mark.asyncio
    async def test_generate_invalid_api_key_error(self, anthropic_config):
        """Test generation handles invalid API key errors."""
        provider = AnthropicProvider(anthropic_config)

        mock_response = Mock()
        mock_response.status_code = 401
        mock_response.text = '{"error": {"type": "authentication_error", "message": "Invalid API key"}}'
        mock_response.json.return_value = {
            "error": {"type": "authentication_error", "message": "Invalid API key"}
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(prompt="Test")

            assert response.success is False
            assert "authentication" in response.error_code.lower() or "401" in response.error_code

    @pytest.mark.asyncio
    async def test_list_models_returns_available_models(self, anthropic_config):
        """Test list_models returns available Claude models."""
        provider = AnthropicProvider(anthropic_config)

        models = await provider.list_models()

        # Should return config models first
        assert "claude-sonnet-4-20250514" in models or len(models) > 0


# AzureOpenAIProvider Tests

class TestAzureOpenAIProvider:
    """Tests for AzureOpenAIProvider implementation."""

    def test_initialization(self, azure_config):
        """Test AzureOpenAIProvider initialization."""
        provider = AzureOpenAIProvider(azure_config)

        assert provider.provider_type == "AzureOpenAI"
        assert provider.name == "Azure OpenAI"
        assert provider.base_url == "https://my-resource.openai.azure.com"
        assert provider.api_key == "azure-api-key-12345"
        assert provider.deployment_name == "gpt-4-deployment"
        assert provider.api_version == "2024-02-01"

    def test_get_headers(self, azure_config):
        """Test AzureOpenAIProvider header generation."""
        provider = AzureOpenAIProvider(azure_config)
        headers = provider._get_headers()

        assert headers["Content-Type"] == "application/json"
        assert headers["api-key"] == "azure-api-key-12345"
        # Note: Azure uses "api-key" not "Authorization: Bearer"

    def test_get_endpoint_url(self, azure_config):
        """Test Azure endpoint URL construction."""
        provider = AzureOpenAIProvider(azure_config)
        url = provider._get_endpoint_url()

        expected = "https://my-resource.openai.azure.com/openai/deployments/gpt-4-deployment/chat/completions?api-version=2024-02-01"
        assert url == expected

    def test_get_endpoint_url_custom_deployment(self, azure_config):
        """Test Azure endpoint URL with custom deployment."""
        provider = AzureOpenAIProvider(azure_config)
        url = provider._get_endpoint_url("custom-deployment")

        assert "custom-deployment" in url
        assert "gpt-4-deployment" not in url

    @pytest.mark.asyncio
    async def test_generate_success(self, azure_config, mock_httpx_success_azure):
        """Test successful text generation with Azure OpenAI."""
        provider = AzureOpenAIProvider(azure_config)

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_httpx_success_azure)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(
                prompt="Hello, world!",
                system_prompt="You are a helpful assistant.",
            )

            assert response.success is True
            assert response.response == "This is a test response from Azure."
            assert response.model == "gpt-4-deployment"

    @pytest.mark.asyncio
    async def test_generate_no_api_key(self):
        """Test generation fails when API key missing."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="AzureOpenAI",
            base_url="https://test.openai.azure.com",
            azure_deployment_name="test-deployment",
            api_key=None,
        )
        provider = AzureOpenAIProvider(config)

        response = await provider.generate(prompt="Test")

        assert response.success is False
        assert response.error_code == "NO_API_KEY"

    @pytest.mark.asyncio
    async def test_generate_no_base_url(self):
        """Test generation fails when base URL missing."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="AzureOpenAI",
            base_url="",
            api_key="test-key",
            azure_deployment_name="test-deployment",
        )
        provider = AzureOpenAIProvider(config)

        response = await provider.generate(prompt="Test")

        assert response.success is False
        assert response.error_code == "NO_BASE_URL"

    @pytest.mark.asyncio
    async def test_generate_no_deployment(self):
        """Test generation fails when deployment name missing."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="AzureOpenAI",
            base_url="https://test.openai.azure.com",
            api_key="test-key",
            azure_deployment_name=None,
            default_model_id=None,
        )
        provider = AzureOpenAIProvider(config)

        response = await provider.generate(prompt="Test")

        assert response.success is False
        assert response.error_code == "NO_DEPLOYMENT"

    @pytest.mark.asyncio
    async def test_health_check_success(self, azure_config):
        """Test successful Azure health check."""
        provider = AzureOpenAIProvider(azure_config)

        mock_response = Mock()
        mock_response.status_code = 200

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            result = await provider.health_check()
            assert result is True

    @pytest.mark.asyncio
    async def test_health_check_no_credentials(self):
        """Test health check fails without credentials."""
        config = LlmProviderConfig(
            id=1,
            name="Test",
            provider_type="AzureOpenAI",
            api_key=None,
            base_url=None,
        )
        provider = AzureOpenAIProvider(config)

        result = await provider.health_check()
        assert result is False


# Factory Functions Tests

class TestFactory:
    """Tests for provider factory functions."""

    def test_provider_classes_mapping(self):
        """Test PROVIDER_CLASSES contains all expected mappings."""
        assert "local" in PROVIDER_CLASSES
        assert "openai" in PROVIDER_CLASSES
        assert "anthropic" in PROVIDER_CLASSES
        assert "azureopenai" in PROVIDER_CLASSES
        assert "openaicompatible" in PROVIDER_CLASSES

        assert PROVIDER_CLASSES["local"] == LocalLlmProvider
        assert PROVIDER_CLASSES["openai"] == OpenAIProvider
        assert PROVIDER_CLASSES["anthropic"] == AnthropicProvider
        assert PROVIDER_CLASSES["azureopenai"] == AzureOpenAIProvider
        assert PROVIDER_CLASSES["openaicompatible"] == OpenAIProvider

    def test_create_provider_local_llm(self, local_llm_config):
        """Test create_provider creates LocalLlmProvider."""
        provider = create_provider(local_llm_config)

        assert isinstance(provider, LocalLlmProvider)
        assert provider.name == "Local LLM Server"

    def test_create_provider_openai(self, openai_config):
        """Test create_provider creates OpenAIProvider."""
        provider = create_provider(openai_config)

        assert isinstance(provider, OpenAIProvider)
        assert provider.name == "OpenAI GPT-4"

    def test_create_provider_anthropic(self, anthropic_config):
        """Test create_provider creates AnthropicProvider."""
        provider = create_provider(anthropic_config)

        assert isinstance(provider, AnthropicProvider)
        assert provider.name == "Anthropic Claude"

    def test_create_provider_azure(self, azure_config):
        """Test create_provider creates AzureOpenAIProvider."""
        provider = create_provider(azure_config)

        assert isinstance(provider, AzureOpenAIProvider)
        assert provider.name == "Azure OpenAI"

    def test_create_provider_openai_compatible(self, openai_compatible_config):
        """Test create_provider creates OpenAIProvider for OpenAICompatible."""
        provider = create_provider(openai_compatible_config)

        assert isinstance(provider, OpenAIProvider)
        assert provider.provider_type == "OpenAICompatible"

    def test_create_provider_unknown_type(self):
        """Test create_provider raises error for unknown provider type."""
        config = LlmProviderConfig(
            id=1,
            name="Unknown",
            provider_type="UnknownProvider",
        )

        with pytest.raises(ValueError) as exc_info:
            create_provider(config)

        assert "Unknown provider type" in str(exc_info.value)

    def test_create_provider_from_dict(self):
        """Test create_provider_from_dict creates provider from dictionary."""
        data = {
            "id": 1,
            "name": "Test OpenAI",
            "provider_type": "OpenAI",
            "api_key": "test-key",
            "default_model_id": "gpt-4o",
        }

        provider = create_provider_from_dict(data)

        assert isinstance(provider, OpenAIProvider)
        assert provider.name == "Test OpenAI"
        assert provider.api_key == "test-key"

    def test_get_provider_for_config_empty_list(self):
        """Test get_provider_for_config returns None for empty list."""
        result = get_provider_for_config([])
        assert result is None

    def test_get_provider_for_config_preferred_type(self, local_llm_config, openai_config):
        """Test get_provider_for_config returns preferred type."""
        result = get_provider_for_config(
            [local_llm_config, openai_config],
            preferred_type="OpenAI"
        )

        assert isinstance(result, OpenAIProvider)

    def test_get_provider_for_config_default(self, local_llm_config, openai_config):
        """Test get_provider_for_config returns default provider."""
        local_llm_config.is_default = True
        openai_config.is_default = False

        result = get_provider_for_config([openai_config, local_llm_config])

        assert isinstance(result, LocalLlmProvider)

    def test_get_provider_for_config_disabled_filtered(self, local_llm_config):
        """Test get_provider_for_config filters disabled providers."""
        local_llm_config.is_enabled = False

        result = get_provider_for_config([local_llm_config])
        assert result is None


# ProviderManager Tests

class TestProviderManager:
    """Tests for ProviderManager class."""

    def test_initialization_empty(self):
        """Test ProviderManager initialization without providers."""
        manager = ProviderManager()

        assert len(manager.providers) == 0
        assert manager.get_default_provider() is None

    def test_initialization_with_providers(self, local_llm_config, openai_config):
        """Test ProviderManager initialization with providers."""
        manager = ProviderManager([local_llm_config, openai_config])

        assert len(manager.providers) == 2

    def test_load_providers(self, local_llm_config, openai_config, anthropic_config):
        """Test ProviderManager.load_providers."""
        manager = ProviderManager()
        manager.load_providers([local_llm_config, openai_config, anthropic_config])

        assert len(manager.providers) == 3

    def test_load_providers_disabled_excluded(self, local_llm_config, openai_config):
        """Test disabled providers are excluded when loading."""
        openai_config.is_enabled = False

        manager = ProviderManager()
        manager.load_providers([local_llm_config, openai_config])

        assert len(manager.providers) == 1
        assert manager.providers[0].name == "Local LLM Server"

    def test_load_providers_sorted_by_priority(self, local_llm_config, openai_config, anthropic_config):
        """Test providers are sorted by priority."""
        local_llm_config.priority = 3
        openai_config.priority = 1
        anthropic_config.priority = 2

        manager = ProviderManager([local_llm_config, openai_config, anthropic_config])

        assert manager.providers[0].name == "OpenAI GPT-4"  # priority 1
        assert manager.providers[1].name == "Anthropic Claude"  # priority 2
        assert manager.providers[2].name == "Local LLM Server"  # priority 3

    def test_get_default_provider_explicit(self, local_llm_config, openai_config):
        """Test get_default_provider returns explicitly set default."""
        local_llm_config.is_default = False
        openai_config.is_default = True

        manager = ProviderManager([local_llm_config, openai_config])

        default = manager.get_default_provider()
        assert default.name == "OpenAI GPT-4"

    def test_get_default_provider_fallback(self, local_llm_config, openai_config):
        """Test get_default_provider falls back to first by priority."""
        local_llm_config.is_default = False
        local_llm_config.priority = 2
        openai_config.is_default = False
        openai_config.priority = 1

        manager = ProviderManager([local_llm_config, openai_config])

        default = manager.get_default_provider()
        assert default.name == "OpenAI GPT-4"

    def test_get_provider_by_type(self, local_llm_config, openai_config, anthropic_config):
        """Test get_provider_by_type."""
        manager = ProviderManager([local_llm_config, openai_config, anthropic_config])

        result = manager.get_provider_by_type("Anthropic")
        assert result.name == "Anthropic Claude"

    def test_get_provider_by_type_not_found(self, local_llm_config):
        """Test get_provider_by_type returns None when not found."""
        manager = ProviderManager([local_llm_config])

        result = manager.get_provider_by_type("OpenAI")
        assert result is None

    def test_get_provider_by_name(self, local_llm_config, openai_config):
        """Test get_provider_by_name."""
        manager = ProviderManager([local_llm_config, openai_config])

        result = manager.get_provider_by_name("OpenAI GPT-4")
        assert isinstance(result, OpenAIProvider)

    def test_get_provider_by_name_not_found(self, local_llm_config):
        """Test get_provider_by_name returns None when not found."""
        manager = ProviderManager([local_llm_config])

        result = manager.get_provider_by_name("Nonexistent Provider")
        assert result is None

    def test_get_providers_by_type(self, local_llm_config, openai_config, openai_compatible_config):
        """Test get_providers_by_type returns all matching providers."""
        # Both OpenAI and OpenAICompatible use OpenAIProvider
        manager = ProviderManager([local_llm_config, openai_config, openai_compatible_config])

        # OpenAI type
        openai_providers = manager.get_providers_by_type("OpenAI")
        assert len(openai_providers) == 1

        # Local type
        local_providers = manager.get_providers_by_type("Local")
        assert len(local_providers) == 1

    def test_get_local_providers(self, local_llm_config, openai_config):
        """Test get_local_providers returns only local providers."""
        manager = ProviderManager([local_llm_config, openai_config])

        local = manager.get_local_providers()
        assert len(local) == 1
        assert local[0].provider_type == "Local"

    def test_get_cloud_providers(self, local_llm_config, openai_config, anthropic_config):
        """Test get_cloud_providers returns only cloud providers."""
        manager = ProviderManager([local_llm_config, openai_config, anthropic_config])

        cloud = manager.get_cloud_providers()
        assert len(cloud) == 2
        assert all(p.provider_type != "Local" for p in cloud)

    @pytest.mark.asyncio
    async def test_health_check_all(self, local_llm_config, openai_config):
        """Test health_check_all runs health checks on all providers."""
        manager = ProviderManager([local_llm_config, openai_config])

        with patch.object(LocalLlmProvider, 'health_check', new_callable=AsyncMock, return_value=True):
            with patch.object(OpenAIProvider, 'health_check', new_callable=AsyncMock, return_value=False):
                results = await manager.health_check_all()

                assert results["Local LLM Server"] is True
                assert results["OpenAI GPT-4"] is False

    def test_iterator(self, local_llm_config, openai_config):
        """Test ProviderManager supports iteration."""
        manager = ProviderManager([local_llm_config, openai_config])

        names = [p.name for p in manager]
        assert len(names) == 2

    def test_len(self, local_llm_config, openai_config, anthropic_config):
        """Test ProviderManager supports len()."""
        manager = ProviderManager([local_llm_config, openai_config, anthropic_config])

        assert len(manager) == 3


# Cost Calculation Tests

class TestCostCalculation:
    """Tests for cost calculation methods."""

    def test_get_input_cost_for_specific_model(self, openai_config):
        """Test getting input cost for specific model."""
        provider = OpenAIProvider(openai_config)

        cost = provider.get_input_cost_per_1k("gpt-4o")
        assert cost == 0.005

    def test_get_input_cost_fallback_to_default(self, openai_config):
        """Test getting input cost falls back to default."""
        provider = OpenAIProvider(openai_config)

        cost = provider.get_input_cost_per_1k("unknown-model")
        assert cost == 0.03  # default_input_cost_per_1k

    def test_get_output_cost_for_specific_model(self, openai_config):
        """Test getting output cost for specific model."""
        provider = OpenAIProvider(openai_config)

        cost = provider.get_output_cost_per_1k("gpt-4o-mini")
        assert cost == 0.0006

    def test_get_output_cost_fallback_to_default(self, openai_config):
        """Test getting output cost falls back to default."""
        provider = OpenAIProvider(openai_config)

        cost = provider.get_output_cost_per_1k("unknown-model")
        assert cost == 0.06  # default_output_cost_per_1k

    def test_get_cost_no_default(self, local_llm_config):
        """Test getting cost returns 0 when no default set."""
        provider = LocalLlmProvider(local_llm_config)

        cost = provider.get_input_cost_per_1k("unknown")
        assert cost == 0.0


# Edge Cases Tests

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.mark.asyncio
    async def test_malformed_response_handling(self, openai_config):
        """Test handling of malformed API responses."""
        provider = OpenAIProvider(openai_config)

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "id": "test",
            # Missing 'choices' key
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(prompt="Test")

            # Should handle gracefully, not crash
            assert response.success is True
            assert response.response == ""  # Empty since no choices

    @pytest.mark.asyncio
    async def test_empty_content_blocks_anthropic(self, anthropic_config):
        """Test handling empty content blocks from Anthropic."""
        provider = AnthropicProvider(anthropic_config)

        mock_response = Mock()
        mock_response.status_code = 200
        mock_response.json.return_value = {
            "id": "msg_123",
            "model": "claude-sonnet-4-20250514",
            "content": [],  # Empty content blocks
            "usage": {"input_tokens": 10, "output_tokens": 0},
        }

        with patch('httpx.AsyncClient') as mock_client_class:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_client.__aenter__ = AsyncMock(return_value=mock_client)
            mock_client.__aexit__ = AsyncMock()
            mock_client_class.return_value = mock_client

            response = await provider.generate(prompt="Test")

            assert response.success is True
            assert response.response == ""

    @pytest.mark.asyncio
    async def test_generic_exception_handling(self, local_llm_config):
        """Test handling of unexpected exceptions."""
        provider = LocalLlmProvider(local_llm_config)

        # Create a mock that simulates unexpected exception
        async def mock_post(*args, **kwargs):
            raise RuntimeError("Unexpected error")

        mock_client = MagicMock()
        mock_client.__aenter__ = AsyncMock(return_value=mock_client)
        mock_client.__aexit__ = AsyncMock(return_value=None)
        mock_client.post = mock_post

        mock_cfg = Mock()
        mock_cfg.get_server_type_for_url = Mock(return_value=None)
        bootstrap = MagicMock()
        bootstrap.llm = mock_cfg
        with patch('httpx.AsyncClient', return_value=mock_client), \
             patch('transport.providers.local_provider.get_config', return_value=bootstrap):
            response = await provider.generate(prompt="Test")

            assert response.success is False
            assert response.error_code == "UNKNOWN_ERROR"
            assert "Unexpected error" in response.error

    def test_config_from_dict_with_models(self):
        """Test LlmProviderConfig.from_dict with models list."""
        data = {
            "id": 1,
            "name": "Test",
            "provider_type": "OpenAI",
            "models": [
                {"modelId": "gpt-4o", "inputCostPer1k": 0.005},
                {"modelId": "gpt-4o-mini", "inputCostPer1k": 0.00015},
            ],
        }

        config = LlmProviderConfig.from_dict(data)

        assert len(config.models) == 2
        assert config.models[0]["modelId"] == "gpt-4o"


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
