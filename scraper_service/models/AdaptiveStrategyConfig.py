"""
AdaptiveStrategyConfig class from models.py
"""
from typing import List, Dict
from pydantic import BaseModel, Field


class AdaptiveStrategyConfig(BaseModel):
    """Adaptive crawling strategy configuration"""
    strategy: str = "embedding"  # embedding, statistical
    confidence_threshold: float = 0.8
    min_gain_threshold: float = 0.1
    top_k_links: int = 10
    max_pages: int = 100
    patience: int = 3
    score_decay_factor: float = 0.95
    adaptive_threshold: float = 0.5
    max_retries: int = 2
    concurrent_requests: int = 5
    enable_feedback_loop: bool = True
    diversification_factor: float = 0.2
    
    # Embedding strategy specific
    embedding_model: str = "sentence-transformers/all-MiniLM-L6-v2"
    n_query_variations: int = 15
    embedding_min_confidence_threshold: float = 0.2
    semantic_similarity_threshold: float = 0.6
    query_expansion_method: str = "llm"
    enable_query_refinement: bool = True
    clustering_threshold: float = 0.7
    cross_reference_boost: float = 1.2
    topic_drift_detection: bool = True
    adaptive_query_weights: bool = True
    
    # Statistical strategy specific
    feature_extractors: List[str] = Field(default_factory=lambda: ['url_pattern', 'content_similarity', 'link_density'])
    statistical_model: str = "logistic_regression"
    feature_weights: Dict[str, float] = Field(default_factory=lambda: {'url_pattern': 0.3, 'content_similarity': 0.4, 'link_density': 0.3})
    learning_rate: float = 0.01
    regularization: float = 0.1