"""
Shared crawl result types for LLM processor compatibility.

This module provides a minimal crawl result type that can be used with
LLMProcessor.comprehensive_analysis() without requiring the full Crawl4AI
dependency.

Consolidates duplicate _MinimalCrawlResult classes that were defined in:
- services/sailboatdata_llm_extractor.py
- services/listing_llm_extractor.py (dead code - deleted)
"""

from dataclasses import dataclass, field
from typing import Dict, Any


@dataclass
class MinimalCrawlResult:
    """
    Minimal crawl result compatible with LLMProcessor.comprehensive_analysis().

    LLMProcessor expects a crawl result with certain attributes (url, html,
    cleaned_html, metadata, etc.). This provides the minimum required interface
    for specification extraction without depending on Crawl4AI.

    Attributes:
    url: Source URL
    html: Raw HTML content
    final_url: Final URL after redirects (defaults to url)
    cleaned_html: Preprocessed HTML (defaults to html)
    markdown: Markdown representation (optional)
    success: Whether the crawl was successful
    status_code: HTTP status code
    metadata: Additional metadata dict
    """
    url: str
    html: str
    final_url: str = ""
    cleaned_html: str = ""
    markdown: str = ""
    success: bool = True
    status_code: int = 200
    metadata: Dict[str, Any] = field(default_factory=dict)

    def __post_init__(self):
        """Initialize default values that depend on other fields."""
        if not self.final_url:
            self.final_url = self.url
        if not self.cleaned_html:
            self.cleaned_html = self.html
        if not self.metadata:
            self.metadata = {'url': self.url, 'source_url': self.url}

    def __str__(self) -> str:
        """Return HTML content when used as a string."""
        return self.html
