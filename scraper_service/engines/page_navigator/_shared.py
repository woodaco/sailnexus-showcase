"""Shared imports, logger, and feature-flag for the page navigator sub-package."""

import structlog

logger = structlog.get_logger(__name__)
try:
    from extraction.template_preprocessor import (
        preprocess_html_with_template,
        extract_json_ld_data,
        extract_listings_from_json_ld,
        get_template_for_site,
        html_to_markdown,
    )
    TEMPLATE_PREPROCESSOR_AVAILABLE = True
except ImportError as e:
    TEMPLATE_PREPROCESSOR_AVAILABLE = False
    logger.warning(f"Template preprocessor not available: {e}")
    preprocess_html_with_template = None
    extract_json_ld_data = None
    extract_listings_from_json_ld = None
    get_template_for_site = None
    html_to_markdown = None
