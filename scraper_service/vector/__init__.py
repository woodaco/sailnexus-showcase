"""
Vector Intelligence Layer

Provides vector database operations, pattern learning, and semantic intelligence.
Maximizes Qdrant capabilities for intelligent content analysis and similarity matching.

Complete vector intelligence services:
- PatternLearningService: Advanced pattern learning and caching using vector similarity
- ContentSimilarityEngine: Semantic clustering, duplicate detection, content relationships
- KnowledgeGraphBuilder: semantic relationship graphs between content
- VectorOptimizationService: Advanced Qdrant collection management and optimization

This layer provides the semantic intelligence backbone for the entire scraping system,
enabling pattern reuse, content relationships, and vector operations.
"""

from .pattern_learning_service import PatternLearningService
from .content_similarity_engine import ContentSimilarityEngine
try:
    from .knowledge_graph_builder import KnowledgeGraphBuilder
except ImportError:
    KnowledgeGraphBuilder = None

try:
    from .vector_optimization_service import VectorOptimizationService  
except ImportError:
    VectorOptimizationService = None

__all__ = [
    'PatternLearningService',
    'ContentSimilarityEngine', 
    'KnowledgeGraphBuilder',
    'VectorOptimizationService'
]