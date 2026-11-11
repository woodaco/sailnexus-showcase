"""
CrawlerRunConfig class from models.py
"""
from typing import List, Optional
from pydantic import BaseModel, Field
from .LLMExtractionStrategy import LLMExtractionStrategy
from .ExtractionMode import ExtractionMode


class CrawlerRunConfig(BaseModel):
    """
    Configuration for a crawl/scrape run.

    LLM extraction is the ONLY supported method. No fallbacks.
    """
    wait_until: str = "networkidle"
    page_timeout: int = 45000
    simulate_user: bool = True
    magic: bool = True
    override_navigator: bool = True
    screenshot: bool = False
    exclude_external_links: bool = True
    excluded_tags: List[str] = Field(default_factory=lambda: ["nav", "footer", "aside", "script", "style"])

    # Extraction mode - LLM is the ONLY supported method
    extraction_mode: ExtractionMode = ExtractionMode.LLM

    # LLM extraction strategy configuration
    extraction_strategy: Optional[LLMExtractionStrategy] = None

    # Site template override - if specified, use this template domain instead of auto-detection
    template_domain: Optional[str] = None

    # Note: JavaScript is enabled at BrowserConfig level, not here
    # js_code and js_only are available if needed for custom JS execution