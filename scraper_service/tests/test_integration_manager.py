"""
tests for the AdaptiveIntegrationManager module.

Tests cover:
1. Initialization state
2. Component storage and retrieval
3. Initialization flow with mocked dependencies
4. Error handling during initialization
5. Global helper functions
6. Edge cases
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock, Mock, patch, MagicMock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.integration_manager import (
    AdaptiveIntegrationManager,
    get_integration_manager,
    get_adaptive_component,
    get_adaptive_orchestrator,
)


# Fixtures

@pytest.fixture
def manager():
    """Create a fresh AdaptiveIntegrationManager for each test."""
    return AdaptiveIntegrationManager()


# Initialization State Tests

class TestIntegrationManagerInit:
    """Tests for AdaptiveIntegrationManager initial state."""

    def test_init_components_empty(self, manager):
        """Verify components dict starts empty."""
        assert manager.components == {}

    def test_init_not_initialized(self, manager):
        """Verify initialized flag starts False."""
        assert manager.initialized is False

    def test_is_initialized_returns_false_initially(self, manager):
        """Verify is_initialized returns False before initialization."""
        assert manager.is_initialized() is False


# Component Management Tests

class TestComponentManagement:
    """Tests for component storage and retrieval."""

    def test_get_component_returns_none_for_missing(self, manager):
        """Verify get_component returns None for non-existent component."""
        result = manager.get_component('nonexistent')
        assert result is None

    def test_get_component_returns_stored_component(self, manager):
        """Verify get_component returns previously stored component."""
        mock_service = Mock()
        manager.components['test_service'] = mock_service
        assert manager.get_component('test_service') is mock_service

    def test_get_orchestrator_returns_none_initially(self, manager):
        """Verify get_orchestrator returns None before initialization."""
        result = manager.get_orchestrator()
        assert result is None

    def test_get_orchestrator_returns_stored_orchestrator(self, manager):
        """Verify get_orchestrator returns stored orchestrator."""
        mock_orch = Mock()
        manager.components['orchestrator'] = mock_orch
        assert manager.get_orchestrator() is mock_orch

    def test_components_can_be_set_directly(self, manager):
        """Verify components can be stored directly in dict."""
        manager.components['my_comp'] = 'hello'
        assert manager.get_component('my_comp') == 'hello'

    def test_get_component_multiple_components(self, manager):
        """Verify multiple components can be stored and retrieved."""
        mock_a = Mock()
        mock_a.label = 'A'
        mock_b = Mock()
        mock_b.label = 'B'
        manager.components['svc_a'] = mock_a
        manager.components['svc_b'] = mock_b
        assert manager.get_component('svc_a').label == 'A'
        assert manager.get_component('svc_b').label == 'B'


# Core Services Initialization Tests

class TestCoreServicesInit:
    """Tests for _initialize_core_services method."""

    @pytest.mark.asyncio
    async def test_core_services_stores_vector_service(self, manager):
        """Verify vector service is stored in components."""
        mock_vector = Mock()
        mock_scorer = Mock()
        with patch.dict('sys.modules', {
            'services.vector_service': MagicMock(get_vector_service=Mock(return_value=mock_vector)),
            'quality.extraction_quality_scorer': MagicMock(ExtractionQualityScorer=Mock(return_value=mock_scorer)),
        }):
            await manager._initialize_core_services()
        assert manager.components['vector_service'] is mock_vector

    @pytest.mark.asyncio
    async def test_core_services_stores_quality_scorer(self, manager):
        """Verify quality scorer is stored in components."""
        mock_vector = Mock()
        mock_scorer = Mock()
        with patch.dict('sys.modules', {
            'services.vector_service': MagicMock(get_vector_service=Mock(return_value=mock_vector)),
            'quality.extraction_quality_scorer': MagicMock(ExtractionQualityScorer=Mock(return_value=mock_scorer)),
        }):
            await manager._initialize_core_services()
        assert manager.components['quality_scorer'] is mock_scorer

    @pytest.mark.asyncio
    async def test_core_services_raises_on_error(self, manager):
        """Verify errors in core service init propagate up."""
        with patch.dict('sys.modules', {
            'services.vector_service': MagicMock(get_vector_service=Mock(side_effect=RuntimeError("fail"))),
        }):
            with pytest.raises(RuntimeError):
                await manager._initialize_core_services()


# Full Initialization Tests

class TestFullInitialization:
    """Tests for the complete initialization flow."""

    @pytest.mark.asyncio
    async def test_initialize_returns_true_on_success(self, manager):
        """Verify full initialization returns True on success."""
        with patch.object(manager, '_initialize_core_services', new_callable=AsyncMock):
            with patch.object(manager, '_initialize_adaptive_components', new_callable=AsyncMock):
                with patch.object(manager, '_initialize_orchestrator', new_callable=AsyncMock):
                    with patch.object(manager, '_wire_component_references', new_callable=AsyncMock):
                        result = await manager.initialize_adaptive_system()
        assert result is True

    @pytest.mark.asyncio
    async def test_initialize_sets_initialized_flag(self, manager):
        """Verify initialized flag is set on success."""
        with patch.object(manager, '_initialize_core_services', new_callable=AsyncMock):
            with patch.object(manager, '_initialize_adaptive_components', new_callable=AsyncMock):
                with patch.object(manager, '_initialize_orchestrator', new_callable=AsyncMock):
                    with patch.object(manager, '_wire_component_references', new_callable=AsyncMock):
                        await manager.initialize_adaptive_system()
        assert manager.initialized is True

    @pytest.mark.asyncio
    async def test_initialize_returns_false_on_failure(self, manager):
        """Verify initialization returns False when a step fails."""
        with patch.object(manager, '_initialize_core_services', new_callable=AsyncMock, side_effect=Exception("fail")):
            result = await manager.initialize_adaptive_system()
        assert result is False

    @pytest.mark.asyncio
    async def test_initialize_does_not_set_flag_on_failure(self, manager):
        """Verify initialized flag stays False on failure."""
        with patch.object(manager, '_initialize_core_services', new_callable=AsyncMock, side_effect=Exception("fail")):
            await manager.initialize_adaptive_system()
        assert manager.initialized is False

    @pytest.mark.asyncio
    async def test_initialize_calls_all_steps_in_order(self, manager):
        """Verify all initialization steps are called in order."""
        call_order = []

        async def mock_core():
            call_order.append('core')
        async def mock_adaptive():
            call_order.append('adaptive')
        async def mock_orch():
            call_order.append('orchestrator')
        async def mock_wire():
            call_order.append('wire')

        with patch.object(manager, '_initialize_core_services', side_effect=mock_core):
            with patch.object(manager, '_initialize_adaptive_components', side_effect=mock_adaptive):
                with patch.object(manager, '_initialize_orchestrator', side_effect=mock_orch):
                    with patch.object(manager, '_wire_component_references', side_effect=mock_wire):
                        await manager.initialize_adaptive_system()

        assert call_order == ['core', 'adaptive', 'orchestrator', 'wire']

    @pytest.mark.asyncio
    async def test_initialize_adaptive_fail_does_not_wire(self, manager):
        """Verify wiring is not called when adaptive component init fails."""
        wire_called = False

        async def mock_wire():
            nonlocal wire_called
            wire_called = True

        with patch.object(manager, '_initialize_core_services', new_callable=AsyncMock):
            with patch.object(manager, '_initialize_adaptive_components', new_callable=AsyncMock, side_effect=Exception("fail")):
                with patch.object(manager, '_wire_component_references', side_effect=mock_wire):
                    await manager.initialize_adaptive_system()

        assert wire_called is False


# Wire Component References Tests

class TestWireComponentReferences:
    """Tests for _wire_component_references method."""

    @pytest.mark.asyncio
    async def test_wire_references_handles_missing_modules(self, manager):
        """Verify wiring doesn't crash when modules are missing."""
        # _wire_component_references uses lazy imports with try/except
        # so it should just log warnings and not crash
        await manager._wire_component_references()

    @pytest.mark.asyncio
    async def test_wire_references_injects_components_into_orchestrator(self, manager):
        """Verify adaptive components are injected into scraping orchestrator."""
        mock_scraping_orch = Mock()
        mock_pattern_learning = Mock()
        mock_site_analyzer = Mock()
        mock_similarity = Mock()
        mock_url_discovery = Mock()

        manager.components['pattern_learning'] = mock_pattern_learning
        manager.components['site_analyzer'] = mock_site_analyzer
        manager.components['similarity_engine'] = mock_similarity
        manager.components['url_discovery'] = mock_url_discovery

        mock_module = MagicMock()
        mock_module.get_scraping_orchestrator = Mock(return_value=mock_scraping_orch)

        with patch.dict('sys.modules', {
            'engines.scraping_orchestrator': mock_module,
            'api.crawl4ai_api': MagicMock(update_orchestrator_reference=Mock()),
        }):
            await manager._wire_component_references()

        assert mock_scraping_orch.pattern_learning is mock_pattern_learning
        assert mock_scraping_orch.site_analyzer is mock_site_analyzer


# Global Helper Function Tests

class TestGlobalHelperFunctions:
    """Tests for module-level helper functions."""

    def test_get_integration_manager_returns_instance(self):
        """Verify get_integration_manager returns an AdaptiveIntegrationManager."""
        mgr = get_integration_manager()
        assert isinstance(mgr, AdaptiveIntegrationManager)

    def test_get_adaptive_component_returns_none_when_not_initialized(self):
        """Verify get_adaptive_component returns None for uninitialized manager."""
        result = get_adaptive_component('nonexistent')
        assert result is None

    def test_get_adaptive_orchestrator_returns_none_when_not_initialized(self):
        """Verify get_adaptive_orchestrator returns None before initialization."""
        result = get_adaptive_orchestrator()
        assert result is None

    def test_get_integration_manager_returns_singleton(self):
        """Verify the integration manager is a module-level singleton."""
        mgr1 = get_integration_manager()
        mgr2 = get_integration_manager()
        assert mgr1 is mgr2
