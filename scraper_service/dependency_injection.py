"""
Dependency Injection Container for Scraper Service

This module provides a centralized way to manage dependencies and avoid circular imports.
All components register themselves with the container and can be retrieved lazily.
"""

import importlib
import logging
from typing import Any, Optional, Callable, TypeVar
from functools import wraps
from dataclasses import dataclass
from enum import Enum

logger = logging.getLogger(__name__)

T = TypeVar('T')

class ComponentType(Enum):
    """Types of components that can be registered"""
    EXTRACTION = "extraction"
    VECTOR = "vector"
    ADAPTIVE = "adaptive"
    BROWSER = "browser"
    QUALITY = "quality"
    SERVICES = "services"
    INTEGRATION = "integration"
    SEMANTIC = "semantic"
    ML = "ml"
    OPTIMIZATION = "optimization"


@dataclass
class ComponentDefinition:
    """Definition of a component that can be lazily loaded"""
    component_type: ComponentType
    module_path: str
    class_name: str
    singleton: bool = True
    dependencies: Optional[list[str]] = None


class DependencyContainer:
    """
    Lightweight dependency injection container that manages component lifecycles
    and resolves dependencies without circular imports.
    """
    
    def __init__(self) -> None:
        self._definitions: dict[str, ComponentDefinition] = {}
        self._instances: dict[str, Any] = {}
        self._loading: set[str] = set()  # Track components being loaded to detect cycles
        
    def register(self, name: str, definition: ComponentDefinition) -> None:
        """Register a component definition"""
        self._definitions[name] = definition
        logger.debug(f"Registered component: {name}")
        
    def register_component(self, name: str, component_type: ComponentType, 
                         module_path: str, class_name: str, 
                         singleton: bool = True, dependencies: Optional[list[str]] = None) -> None:
        """Register a component with individual parameters"""
        definition = ComponentDefinition(
            component_type=component_type,
            module_path=module_path,
            class_name=class_name,
            singleton=singleton,
            dependencies=dependencies or []
        )
        self.register(name, definition)
        
    def get(self, name: str) -> Optional[Any]:
        """Get a component instance, loading it if necessary"""
        try:
            return self._get_component(name)
        except Exception as e:
            logger.error(f"Failed to get component {name}: {e}")
            return None
            
    def _get_component(self, name: str) -> Any:
        """Internal method to get component with cycle detection"""
        if name in self._loading:
            raise RuntimeError(f"Circular dependency detected for component: {name}")
            
        if name in self._instances:
            return self._instances[name]
            
        if name not in self._definitions:
            raise ValueError(f"Component not registered: {name}")
            
        definition = self._definitions[name]
        
        # Mark as loading to detect cycles
        self._loading.add(name)
        
        try:
            # Load the module and class
            module = importlib.import_module(definition.module_path)
            component_class = getattr(module, definition.class_name)
            
            # Resolve dependencies
            dependencies = {}
            for dep_name in (definition.dependencies or []):
                dependencies[dep_name] = self._get_component(dep_name)
            
            # Create instance
            if dependencies:
                instance = component_class(**dependencies)
            else:
                instance = component_class()
                
            # Store if singleton
            if definition.singleton:
                self._instances[name] = instance
                
            return instance
            
        finally:
            self._loading.discard(name)
            
    def has(self, name: str) -> bool:
        """Check if a component is registered"""
        return name in self._definitions
        
    def clear(self) -> None:
        """Clear all instances (but keep definitions)"""
        self._instances.clear()
        
    def reset(self) -> None:
        """Reset container completely"""
        self._definitions.clear()
        self._instances.clear()
        self._loading.clear()


# Global container instance
container = DependencyContainer()


def register_default_components() -> None:
    """Register all default components with the container"""

    # Extraction components
    container.register_component(
        "content_analyzer", ComponentType.EXTRACTION,
        "extraction.content_analyzer", "ContentAnalyzer"
    )
    container.register_component(
        "semantic_classifier", ComponentType.EXTRACTION,
        "extraction.semantic_classifier", "SemanticClassifier"
    )
    
    # Vector components
    container.register_component(
        "pattern_learning_service", ComponentType.VECTOR,
        "vector.pattern_learning_service", "PatternLearningService",
        dependencies=["vector_service"]
    )
    container.register_component(
        "content_similarity_engine", ComponentType.VECTOR,
        "vector.content_similarity_engine", "ContentSimilarityEngine"
    )
    container.register_component(
        "knowledge_graph_builder", ComponentType.VECTOR,
        "vector.knowledge_graph_builder", "KnowledgeGraphBuilder"
    )
    container.register_component(
        "vector_optimization_service", ComponentType.VECTOR,
        "vector.vector_optimization_service", "VectorOptimizationService"
    )
    
    # Adaptive components
    container.register_component(
        "site_analyzer", ComponentType.ADAPTIVE,
        "adaptive.site_analyzer", "SiteAnalyzer"
    )
    container.register_component(
        "crawling_strategy_engine", ComponentType.ADAPTIVE,
        "adaptive.crawling_strategy_engine", "CrawlingStrategyEngine"
    )
    container.register_component(
        "dynamic_content_handler", ComponentType.ADAPTIVE,
        "adaptive.dynamic_content_handler", "DynamicContentHandler"
    )
    container.register_component(
        "url_discovery_service", ComponentType.ADAPTIVE,
        "adaptive.url_discovery_service", "URLDiscoveryService"
    )
    
    # Browser components
    # NOTE: browser_manager, anti_detection_service, and interaction_engine
    # were removed in Phase 3 of the anti-bot rebuild. The AntiBotFetcher
    # (built via integrations.anti_bot.builder.build_anti_bot_fetcher) is
    # now the single entry point for all fetches, and browser.stealth +
    # browser.user_agents are the single source of UA + stealth JS.
    # ResourceOptimizer remains because it's unrelated to the fetch path.
    container.register_component(
        "resource_optimizer", ComponentType.BROWSER,
        "browser.resource_optimizer", "ResourceOptimizer"
    )
    
    # Quality components
    container.register_component(
        "content_validator", ComponentType.QUALITY,
        "quality.content_validator", "ContentValidator"
    )
    container.register_component(
        "extraction_quality_scorer", ComponentType.QUALITY,
        "quality.extraction_quality_scorer", "ExtractionQualityScorer"
    )
    container.register_component(
        "duplicate_detector", ComponentType.QUALITY,
        "quality.duplicate_detector", "DuplicateDetector"
    )
    container.register_component(
        "spec_normalization", ComponentType.QUALITY,
        "quality.spec_normalization", "DataEnrichmentPipeline"
    )
    
    # Services
    container.register_component(
        "vector_service", ComponentType.SERVICES,
        "services.vector_service", "VectorService"
    )
    container.register_component(
        "visited_url_service", ComponentType.SERVICES,
        "services.visited_url_service", "VisitedURLService",
        dependencies=["vector_service"]
    )
    
    # Integration components
    container.register_component(
        "qdrant_integration_service", ComponentType.INTEGRATION,
        "integrations.qdrant_integration_service", "QdrantIntegrationService",
        dependencies=["vector_service"]
    )
    
    # Semantic intelligence components
    container.register_component(
        "semantic_clustering_engine", ComponentType.SEMANTIC,
        "semantic.semantic_clustering_engine", "SemanticClusteringEngine"
    )
    container.register_component(
        "semantic_coordinator", ComponentType.SEMANTIC,
        "semantic.semantic_coordinator", "SemanticCoordinator"
    )
    container.register_component(
        "market_intelligence_analyzer", ComponentType.SEMANTIC,
        "semantic.market_intelligence_analyzer", "MarketIntelligenceAnalyzer"
    )


def inject_dependencies(*component_names: str) -> Callable:
    """
    Decorator to inject dependencies into a method or class

    Usage:
    @inject_dependencies('llm_processor', 'content_analyzer')
    def my_function(self, llm_processor, content_analyzer):
    # Use injected dependencies
    pass
    """
    def decorator(func: Callable[..., T]) -> Callable[..., T]:
        @wraps(func)
        def wrapper(*args: Any, **kwargs: Any) -> T:
            # Inject dependencies as keyword arguments
            for name in component_names:
                if name not in kwargs:
                    component = container.get(name)
                    if component is not None:
                        kwargs[name] = component
            return func(*args, **kwargs)
        return wrapper
    return decorator


def get_component(name: str, default: Optional[Any] = None) -> Optional[Any]:
    """Get a component from the container with optional default"""
    component = container.get(name)
    return component if component is not None else default


# ── Extraction pipeline singleton ───────────────────────────────────────
# ``ExtractionPipeline`` needs an already-built ``LlmClient`` at construction
# time, so it doesn't fit the parameter-less-constructor contract of the
# generic ``DependencyContainer``. We hold the singleton here and expose a
# ``get_extraction_pipeline()`` accessor that lazily builds it on first use.
_extraction_pipeline_singleton: Optional[Any] = None


def get_extraction_pipeline() -> Optional[Any]:
    """Return the process-wide :class:`ExtractionPipeline` instance.

    Lazily constructs the pipeline on first call, wiring it up with the
    shared ``LlmTransport`` singleton from :func:`transport.get_transport`.
    Returns ``None`` and logs a warning if construction fails — callers
    must be prepared to degrade gracefully when the LLM path is
    unavailable.
    """
    global _extraction_pipeline_singleton
    if _extraction_pipeline_singleton is not None:
        return _extraction_pipeline_singleton
    try:
        from extraction_pipeline import ExtractionPipeline
        from transport import get_transport

        transport = get_transport()
        _extraction_pipeline_singleton = ExtractionPipeline(transport=transport)
        return _extraction_pipeline_singleton
    except Exception as exc:
        logger.error(f"Failed to build ExtractionPipeline: {exc}")
        return None


def reset_extraction_pipeline_for_tests() -> None:
    """Clear the module-level ExtractionPipeline singleton (test hook)."""
    global _extraction_pipeline_singleton
    _extraction_pipeline_singleton = None


# Initialize default components when module is imported
register_default_components()