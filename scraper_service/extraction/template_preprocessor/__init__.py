"""``extraction.template_preprocessor`` package — re-exports the legacy
single-module surface. Submodules: ``core`` (preprocess/detect/markdown),
``sanitization`` (Cleaner pass), ``images`` (image extraction), ``json_ld``
(JSON-LD parsing).
"""

from .core import (
    _generic_preprocess,
    detect_page_type,
    get_template_for_site,
    html_to_markdown,
    preprocess_html_with_template,
)
from .images import (
    _AD_PATTERN,
    _BOAT_CDNS,
    _IMAGE_SKIP_PATTERNS,
    _extract_images_from_containers,
    _extract_images_from_soup,
    _extract_images_generic,
    _get_best_from_srcset,
    _get_image_src,
    _make_absolute,
)
from .json_ld import (
    _extract_item_list_entry,
    _extract_product_schema,
    extract_json_ld_data,
    extract_listings_from_json_ld,
)
from .sanitization import (
    _BAD_SCHEMES,
    _EXTRACTION_CLEANER,
    _MIN_FALLBACK_TEXT_LEN,
    _URL_ATTRS,
    _preserve_text_bearing_fallbacks,
    _sanitize_content,
    _scrub_data_uri_attrs,
)

__all__ = [
    "preprocess_html_with_template",
    "detect_page_type",
    "get_template_for_site",
    "html_to_markdown",
    "extract_json_ld_data",
    "extract_listings_from_json_ld",
]
