"""
ExtractionType enum for the Python scraper service
"""
from enum import Enum


class ExtractionType(Enum):
    """Extraction types for Crawl4AI"""
    LLM = "llm"
    CSS = "css"
    CUSTOM = "custom"
    HYBRID = "hybrid"
    NONE = "none"