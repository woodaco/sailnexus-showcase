"""
Boats.com site template.

Last verified: Feb 2026

NOTE: Boats.com is an aggregator that pulls listings from multiple sources.
The site has complex JavaScript rendering and may redirect between pages.

KNOWN CHARACTERISTICS:
- Aggregates listings from multiple marketplaces
- Heavy JavaScript/React-based rendering
- Uses search-form based navigation
- May have dynamic URL structures
- Cookie consent via custom implementation

TYPICAL URL PATTERNS:
- Home: /
- Category: /sailing-boats/
- Search: /boats-for-sale/?boatType=Sail
- Detail: /boat-details/Sail/{year}-{make}-{model}-{id}

NOTE: Actual data extraction may be limited due to heavy JS rendering.
Consider using API endpoints if available.
"""
from .site_templates import (
    SiteTemplate, PaginationType, PaginationConfig, FieldTemplate, FieldType
)

BOATS_COM_TEMPLATE = SiteTemplate(
    domain="boats.com",
    name="Boats.com",
    alt_domains=["www.boats.com"],

    requires_js=True,  # Heavy React/JS rendering
    requires_flaresolverr=True,  # Bot protection

    # Wait for dynamic content
    wait_for_selector=".search-results, .boat-listing, .boat-details, [class*='listing']",
    page_load_delay=3.0,  # Longer delay for JS rendering

    # Main content containers
    main_container="main, .main-content, [role='main'], body",

    # Listing card selector
    listing_card_selector="[class*='listing-card'], [class*='boat-card'], [class*='search-result']",

    # Elements to remove
    exclude_selectors=[
        # Cookie consent
        "[class*='cookie']",
        "[class*='Cookie']",
        "[class*='consent']",
        "#cookie-banner",

        # Navigation
        "header",
        "nav",
        ".c-main-nav",
        "[class*='nav']",
        "[class*='header']",
        "[class*='breadcrumb']",

        # Footer
        "footer",
        ".c-footer",
        "[class*='footer']",

        # Ads
        "script",
        "style",
        "noscript",
        "iframe",
        "[class*='ad']",
        "[class*='sponsor']",

        # Modals
        "[class*='modal']",
        "[class*='overlay']",
        "[class*='popup']",

        # Social
        "[class*='share']",
        "[class*='social']",

        # Quick search form (large)
        ".c-quick-search",
        "[class*='quick-search']",

        # Related content
        "[class*='related']",
        "[class*='similar']",
        "[class*='recommend']",

        # Finance
        "[class*='finance']",
        "[class*='calculator']",
        "[class*='loan']",

        # Contact forms
        "[class*='contact']",
        "[class*='inquiry']",
    ],

    # Listing page fields
    listing_fields=[
        FieldTemplate(name="title", selector="[class*='title'], h2, h3, a", field_type=FieldType.TEXT, required=True),
        FieldTemplate(name="price", selector="[class*='price']", field_type=FieldType.PRICE),
        FieldTemplate(name="year", selector="[class*='year']", field_type=FieldType.YEAR),
        FieldTemplate(name="length", selector="[class*='length']", field_type=FieldType.LENGTH),
        FieldTemplate(name="location", selector="[class*='location']", field_type=FieldType.TEXT),
        FieldTemplate(name="image", selector="img[src*='boat'], img[data-src]", field_type=FieldType.IMAGE, attribute="src"),
        FieldTemplate(name="url", selector="a[href*='/boat']", field_type=FieldType.URL, attribute="href"),
    ],

    # Detail page fields
    detail_fields=[
        FieldTemplate(name="title", selector="h1, [class*='title']", field_type=FieldType.TEXT, required=True),
        FieldTemplate(name="price", selector="[class*='price']", field_type=FieldType.PRICE),
        FieldTemplate(name="year", selector="[class*='year']", field_type=FieldType.YEAR),
        FieldTemplate(name="make", selector="[class*='make']", field_type=FieldType.TEXT),
        FieldTemplate(name="model", selector="[class*='model']", field_type=FieldType.TEXT),
        FieldTemplate(name="length", selector="[class*='length']", field_type=FieldType.LENGTH),
        FieldTemplate(name="beam", selector="[class*='beam']", field_type=FieldType.LENGTH),
        FieldTemplate(name="draft", selector="[class*='draft']", field_type=FieldType.LENGTH),
        FieldTemplate(name="location", selector="[class*='location']", field_type=FieldType.TEXT),
        FieldTemplate(name="description", selector="[class*='description']", field_type=FieldType.TEXT),
        FieldTemplate(name="images", selector="img[src*='boat']", field_type=FieldType.IMAGE, attribute="src", multiple=True),
    ],

    # Pagination
    pagination=PaginationConfig(
        type=PaginationType.QUERY_PARAM,
        param_name="page",
        start_value=1,
        increment=1,
        max_pages=50,
        items_per_page=24,
    ),

    # URL patterns
    listing_url_patterns=[
        r'/boats-for-sale/',
        r'/sailing-boats/',
        r'/search',
        r'\?.*boatType=',
    ],
    detail_url_patterns=[
        r'/boat-details/',
        r'/boat/\d+',
    ],
)
