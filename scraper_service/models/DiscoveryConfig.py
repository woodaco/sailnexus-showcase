"""
DiscoveryConfig class from models.py
"""
from typing import List, Optional
from pydantic import BaseModel, Field
from .ValidationConfig import ValidationConfig
from .ExtractionConfig import ExtractionConfig
from .VirtualScrollConfig import VirtualScrollConfig
from .AdaptiveStrategyConfig import AdaptiveStrategyConfig


class DiscoveryConfig(BaseModel):  
    """Discovery configuration for intelligent crawling"""
    url_patterns: List[str] = Field(default_factory=lambda: ["*"])
    exclude_patterns: List[str] = Field(default_factory=list)
    keywords: List[str] = Field(default_factory=list)
    content_query: str = ""
    max_depth: int = 2
    max_pages: int = 50
    max_listings_to_process: int = 10
    score_threshold: float = 0.3
    relevance_threshold: float = 0.4
    fallback_patterns: List[str] = Field(default_factory=list)
    strategy: str = "best_first"
    include_external: bool = False
    scorer_weight: float = 0.8
    page_timeout: int = 30000
    simulate_user: bool = True
    magic: bool = True
    word_count_threshold: int = 50
    bypass_cache: bool = True
    use_sitemap_fallback: bool = True
    use_adaptive_fallback: bool = False
    min_results_threshold: int = 3
    adaptive_query: str = ""
    adaptive_confidence: float = 0.6
    adaptive_strategy: str = "statistical"
    adaptive_max_pages: int = 20
    adaptive_top_k: int = 10
    verbose: bool = True
    validation_config: Optional[ValidationConfig] = None
    extraction_config: Optional[ExtractionConfig] = None
    
    # New virtual scrolling and adaptive features
    virtual_scroll_config: Optional[VirtualScrollConfig] = None
    adaptive_strategy_config: Optional[AdaptiveStrategyConfig] = None