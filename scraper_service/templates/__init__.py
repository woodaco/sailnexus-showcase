"""
Site templates for LLM-assisted extraction.

These templates provide guidance to the LLM extraction layer:
- Domain matching patterns for site identification
- Noise element selectors to remove before LLM processing
- Main content container selectors for focused extraction
- Browser requirements (JS rendering, Cloudflare bypass)

NOTE: This is NOT traditional CSS-selector scraping. All actual data extraction
is performed by the LLM (Crawl4AI). These templates optimize LLM input quality.
"""
from .site_templates import (
    SiteTemplate,
    FieldTemplate,
    PaginationConfig,
    PageType,
    FieldType,
    get_template_for_url,
    get_template_for_domain,
    SITE_TEMPLATES,
)

__all__ = [
    "SiteTemplate",
    "FieldTemplate",
    "PaginationConfig",
    "PageType",
    "FieldType",
    "get_template_for_url",
    "get_template_for_domain",
    "SITE_TEMPLATES",
]
