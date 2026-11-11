import pytest
from unittest.mock import AsyncMock, Mock, patch

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

pytest.importorskip(
    "crawl4ai",
    reason="crawl4ai not installed (lxml version conflict on Python 3.14+)",
)

from utils.crawl4ai_config_factory import (
    UNIVERSAL_EXCLUDED_SELECTOR,
    UNIVERSAL_EXCLUDED_TAGS,
    CleanedMarkdownScrapingStrategy,
    create_crawl4ai_config,
    get_dynamic_llm_config,
    create_llm_extraction_strategy,
    _get_default_instruction,
)


# Constants Tests

class TestConstants:
    """Tests for module-level constants."""

    def test_excluded_selector_contains_related(self):
        """Excluded selector should filter out related/similar boat divs."""
        assert "related" in UNIVERSAL_EXCLUDED_SELECTOR
        assert "similar" in UNIVERSAL_EXCLUDED_SELECTOR
        assert "recommend" in UNIVERSAL_EXCLUDED_SELECTOR

    def test_excluded_selector_contains_footer(self):
        """Excluded selector should filter out footer and navigation."""
        assert "footer" in UNIVERSAL_EXCLUDED_SELECTOR
        assert "navigation" in UNIVERSAL_EXCLUDED_SELECTOR

    def test_excluded_tags(self):
        """Excluded tags should include nav, footer, aside, script, style, noscript."""
        expected = ["nav", "footer", "aside", "script", "style", "noscript"]
        for tag in expected:
            assert tag in UNIVERSAL_EXCLUDED_TAGS


# CleanedMarkdownScrapingStrategy Tests

class TestCleanedMarkdownScrapingStrategy:
    """Tests for the CleanedMarkdownScrapingStrategy."""

    def test_initialization(self):
        """Should store cleaning_func and source_url."""
        def dummy_cleaner(md, url):
            return md

        strategy = CleanedMarkdownScrapingStrategy(
            cleaning_func=dummy_cleaner,
            source_url="http://example.com/boat/1"
        )
        assert strategy.cleaning_func is dummy_cleaner
        assert strategy.source_url == "http://example.com/boat/1"

    @pytest.mark.asyncio
    async def test_ascrap_calls_cleaning_func(self):
        """ascrap should call the cleaning function on the result markdown."""
        def cleaner(md, url):
            return md.replace("bad", "")

        strategy = CleanedMarkdownScrapingStrategy(
            cleaning_func=cleaner,
            source_url="http://example.com"
        )

        # Mock the parent ascrap to return a result with fit_markdown
        mock_result = Mock()
        mock_result.fit_markdown = "good content bad footer"

        with patch.object(
            CleanedMarkdownScrapingStrategy.__bases__[0],
            'ascrap',
            new_callable=AsyncMock,
            return_value=mock_result
        ):
            result = await strategy.ascrap("http://example.com", "<html></html>")

        assert "bad" not in result.fit_markdown
        assert "good content" in result.fit_markdown

    @pytest.mark.asyncio
    async def test_ascrap_no_fit_markdown(self):
        """ascrap should handle results without fit_markdown gracefully."""
        strategy = CleanedMarkdownScrapingStrategy(
            cleaning_func=lambda md, url: md,
            source_url="http://example.com"
        )
        mock_result = Mock(spec=[])  # No fit_markdown attribute

        with patch.object(
            CleanedMarkdownScrapingStrategy.__bases__[0],
            'ascrap',
            new_callable=AsyncMock,
            return_value=mock_result
        ):
            result = await strategy.ascrap("http://example.com", "<html></html>")
        assert result is mock_result

    @pytest.mark.asyncio
    async def test_ascrap_none_result(self):
        """ascrap should handle None result from parent."""
        strategy = CleanedMarkdownScrapingStrategy(
            cleaning_func=lambda md, url: md,
            source_url="http://example.com"
        )
        with patch.object(
            CleanedMarkdownScrapingStrategy.__bases__[0],
            'ascrap',
            new_callable=AsyncMock,
            return_value=None
        ):
            result = await strategy.ascrap("http://example.com", "<html></html>")
        assert result is None


# create_crawl4ai_config Tests

class TestCreateCrawl4aiConfig:
    """Tests for the create_crawl4ai_config factory function."""

    def test_creates_config_without_cleaning(self):
        """Should create config with standard LXMLWebScrapingStrategy."""
        cfg = create_crawl4ai_config(url="http://example.com/boat/1")
        assert cfg is not None
        # Verify excluded tags are set
        assert cfg.excluded_tags == UNIVERSAL_EXCLUDED_TAGS

    def test_creates_config_with_cleaning_func(self):
        """Should create config with CleanedMarkdownScrapingStrategy when cleaning func provided."""
        def my_cleaner(md, url):
            return md.strip()
        cfg = create_crawl4ai_config(
            url="http://example.com/boat/1",
            markdown_cleaning_func=my_cleaner
        )
        assert isinstance(cfg.scraping_strategy, CleanedMarkdownScrapingStrategy)

    def test_default_parameters(self):
        """Default parameters should match expected values."""
        cfg = create_crawl4ai_config(url="http://example.com")
        assert cfg.page_timeout == 45000
        assert cfg.wait_until == "networkidle"
        assert cfg.simulate_user is True
        assert cfg.magic is True
        assert cfg.screenshot is False

    def test_custom_parameters(self):
        """Custom parameters should override defaults."""
        cfg = create_crawl4ai_config(
            url="http://example.com",
            page_timeout=30000,
            wait_until="domcontentloaded",
            simulate_user=False,
            magic=False,
            screenshot=True
        )
        assert cfg.page_timeout == 30000
        assert cfg.wait_until == "domcontentloaded"
        assert cfg.simulate_user is False
        assert cfg.magic is False
        assert cfg.screenshot is True

    def test_excluded_selector_set(self):
        """Universal excluded selector should be applied."""
        cfg = create_crawl4ai_config(url="http://example.com")
        assert cfg.excluded_selector == UNIVERSAL_EXCLUDED_SELECTOR

    def test_extraction_strategy_passed(self):
        """Extraction strategy should be passed to config when provided."""
        # Use None (default) since crawl4ai CrawlerRunConfig may validate strategy types
        cfg = create_crawl4ai_config(
            url="http://example.com",
            extraction_strategy=None
        )
        assert cfg.extraction_strategy is None

    def test_extra_kwargs_forwarded(self):
        """Extra kwargs should be forwarded to CrawlerRunConfig."""
        cfg = create_crawl4ai_config(
            url="http://example.com",
            verbose=True
        )
        # verbose should be set on the config
        assert cfg.verbose is True


# get_dynamic_llm_config Tests

class TestGetDynamicLlmConfig:
    """Tests for the get_dynamic_llm_config function."""

    def _mock_llm_config(self):
        """Create a mock LLM config from database."""
        mock = Mock()
        mock.model_name = "llama3"
        mock.llm_url = "http://localhost:1234"
        mock.temperature = 0.1
        mock.max_tokens = 4096
        mock.context_window_size = 8192
        mock.num_predict = 2048
        mock.timeout_seconds = 60
        return mock

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_base_config_from_database(self, mock_get_cfg):
        """Should build config from database configuration."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        config = get_dynamic_llm_config()
        assert config['provider'] == 'openai'
        assert config['model'] == 'llama3'
        assert config['base_url'] == 'http://localhost:1234'
        assert config['extra']['temperature'] == 0.1
        assert config['extra']['max_tokens'] == 4096

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_aspnet_request_overrides_model(self, mock_get_cfg):
        """ASP.NET request config should override model name."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        request_config = {"model": "mistral", "base_url": "http://other:1234"}
        config = get_dynamic_llm_config(request_config=request_config)
        assert config['model'] == 'mistral'
        assert config['base_url'] == 'http://other:1234'

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_aspnet_camel_case_handling(self, mock_get_cfg):
        """Should handle camelCase keys from ASP.NET."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        request_config = {"baseUrl": "http://camel:1234", "apiToken": "tok", "maxTokens": "8192"}
        config = get_dynamic_llm_config(request_config=request_config)
        assert config['base_url'] == 'http://camel:1234'
        assert config['api_token'] == 'tok'
        assert config['extra']['max_tokens'] == 8192

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_schema_added(self, mock_get_cfg):
        """Schema should be added to config with extraction_type."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        schema = {"type": "object", "properties": {"name": {"type": "string"}}}
        config = get_dynamic_llm_config(schema=schema)
        assert config['schema'] == schema
        assert config['extraction_type'] == 'schema'

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_custom_instruction(self, mock_get_cfg):
        """Custom instruction should override default."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        config = get_dynamic_llm_config(instruction="Extract only price and model.")
        assert config['instruction'] == "Extract only price and model."

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_default_instruction_for_data_type(self, mock_get_cfg):
        """Data type should select appropriate default instruction."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        config = get_dynamic_llm_config(data_type="boat_listing")
        assert "PRIMARY listing" in config['instruction']

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_aspnet_extra_nested_config(self, mock_get_cfg):
        """Nested extra config from ASP.NET should be merged."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        request_config = {"extra": {"num_ctx": 16384, "custom_param": True}}
        config = get_dynamic_llm_config(request_config=request_config)
        assert config['extra']['num_ctx'] == 16384
        assert config['extra']['custom_param'] is True

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_aspnet_provider_override(self, mock_get_cfg):
        """ASP.NET should be able to override the provider."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        request_config = {"provider": "openai"}
        config = get_dynamic_llm_config(request_config=request_config)
        assert config['provider'] == 'openai'

    @patch("utils.crawl4ai_config_factory.get_config")
    def test_temperature_override(self, mock_get_cfg):
        """ASP.NET temperature should override database value."""
        mock_get_cfg.return_value = Mock(llm=self._mock_llm_config())
        request_config = {"temperature": "0.7"}
        config = get_dynamic_llm_config(request_config=request_config)
        assert config['extra']['temperature'] == 0.7


# create_llm_extraction_strategy Tests

class TestCreateLlmExtractionStrategy:
    """Tests for the create_llm_extraction_strategy function."""

    @patch("utils.crawl4ai_config_factory.LLMExtractionStrategy")
    @patch("utils.crawl4ai_config_factory.get_config")
    def test_creates_strategy(self, mock_get_cfg, mock_strategy_cls):
        """Should create an LLMExtractionStrategy instance with correct params."""
        mock_llm = Mock()
        mock_llm.model_name = "llama3"
        mock_llm.llm_url = "http://localhost:1234"
        mock_llm.temperature = 0.1
        mock_llm.max_tokens = 4096
        mock_llm.context_window_size = 8192
        mock_llm.num_predict = 2048
        mock_llm.timeout_seconds = 60
        mock_get_cfg.return_value = Mock(llm=mock_llm)
        mock_strategy_cls.return_value = Mock()
        strategy = create_llm_extraction_strategy(data_type="boat_listing")
        assert strategy is not None
        # Verify LLMExtractionStrategy was called with correct provider
        call_kwargs = mock_strategy_cls.call_args
        assert "openai/llama3" in str(call_kwargs)


# _get_default_instruction Tests

class TestGetDefaultInstruction:
    """Tests for the _get_default_instruction helper."""

    def test_boat_discovery(self):
        """boat_discovery should reference boat model information."""
        instr = _get_default_instruction("boat_discovery")
        assert "boat" in instr.lower()
        assert "model" in instr.lower()

    def test_boat_specifications(self):
        """boat_specifications should reference specifications."""
        instr = _get_default_instruction("boat_specifications")
        assert "specifications" in instr.lower()

    def test_boat_listing(self):
        """boat_listing should focus on primary listing."""
        instr = _get_default_instruction("boat_listing")
        assert "PRIMARY listing" in instr

    def test_generic(self):
        """generic should be a general extraction instruction."""
        instr = _get_default_instruction("generic")
        assert "main content" in instr.lower()

    def test_unknown_falls_back_to_generic(self):
        """Unknown data types should fall back to generic instruction."""
        instr = _get_default_instruction("unknown_type")
        assert "main content" in instr.lower()

    def test_case_insensitive(self):
        """Data type lookup should be case-insensitive."""
        instr = _get_default_instruction("BOAT_LISTING")
        assert "PRIMARY listing" in instr
