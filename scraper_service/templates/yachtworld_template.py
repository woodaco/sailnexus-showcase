"""
YachtWorld.com site template - verified against actual HTML structure.

Last verified: Feb 2026 via FlareSolverr fetch

IMPORTANT: YachtWorld uses React with client-side rendering.
- Most content is loaded via JavaScript after initial page load
- JSON-LD structured data may be minimal or absent
- Need to wait for JS rendering before extraction
- Images use images.boatsgroup.com CDN

ACTUAL PAGE STRUCTURE (from HTML analysis):
- React-based SPA with data-react-helmet attributes
- Main content is dynamically rendered
- Listing cards use style-module CSS classes (hashed names)
- Images are preloaded in <link rel="preload"> tags
- Cookie consent via TrustArc

LISTING PAGE STRUCTURE:
- Listing cards: div.style-module_listingPreviewCard__*
- Images preloaded in <head> from images.boatsgroup.com
- Pagination via query params or infinite scroll

DETAIL PAGE STRUCTURE:
- May contain Product schema.org JSON-LD (varies)
- Specs in collapsible sections
- Image gallery with carousel

IMAGE URLS:
- Pattern: https://images.boatsgroup.com/resize/1/{id1}/{id2}/{year}-{make}-{model}-sail-{id}-*.jpg
- Supports width/height params: ?w=400&h=267&exact&format=webp
"""
from .site_templates import (
    SiteTemplate, PaginationType, PaginationConfig, FieldTemplate, FieldType
)

YACHTWORLD_TEMPLATE = SiteTemplate(
    domain="yachtworld.com",
    name="YachtWorld",
    alt_domains=["www.yachtworld.com"],

    requires_js=True,  # React SPA - needs JS rendering
    requires_flaresolverr=True,  # Cloudflare protected

    # Wait for listing cards to load
    wait_for_selector="[class*='listingPreviewCard'], [class*='boatDetails'], .boat-details",
    page_load_delay=2.0,  # Extra delay for JS rendering

    # Main content containers (multiple fallbacks due to dynamic class names)
    main_container="main, [role='main'], .boat-details, [class*='searchResults'], body",

    # Listing card selector (search results pages)
    # Note: Actual class names are hashed like style-module_listingPreviewCard__m2FTr
    listing_card_selector="[class*='listingPreviewCard'], [class*='listingCard'], [class*='boat-card']",

    # Elements to remove before LLM processing
    exclude_selectors=[
        # Cookie consent (TrustArc)
        "[class*='truste']",
        ".truste_overlay",
        ".truste_box_overlay",
        "[id*='truste']",
        "#consent-banner",
        "[class*='cookie']",
        "[class*='Cookie']",

        # Navigation and header
        "header",
        "nav",
        "[class*='nav']",
        "[class*='Nav']",
        "[class*='header']",
        "[class*='Header']",
        "[class*='topBar']",
        "[class*='TopBar']",
        "[class*='breadcrumb']",

        # Footer
        "footer",
        "[class*='footer']",
        "[class*='Footer']",

        # Ads and tracking
        "script",
        "style",
        "noscript",
        "iframe",
        "[class*='ad-']",
        "[class*='Ad']",
        "[class*='advertisement']",
        "[class*='sponsor']",
        "[class*='Sponsor']",
        "[data-ad]",
        "[class*='promo']",
        "[class*='banner']",

        # Modals and overlays
        "[class*='modal']",
        "[class*='Modal']",
        "[class*='overlay']",
        "[class*='Overlay']",
        "[class*='popup']",
        "[class*='Popup']",
        "[class*='blocker']",

        # Social and sharing
        "[class*='share']",
        "[class*='Share']",
        "[class*='social']",
        "[class*='Social']",

        # Related/similar boats (not the main listing)
        "[class*='related']",
        "[class*='Related']",
        "[class*='similar']",
        "[class*='Similar']",
        "[class*='recommend']",
        "[class*='Recommend']",

        # Finance calculators and forms
        "[class*='calculator']",
        "[class*='Calculator']",
        "[class*='payment']",
        "[class*='Payment']",
        "form:not([class*='search'])",

        # Contact/inquiry forms
        "[class*='inquiry']",
        "[class*='Inquiry']",
        "[class*='contact']",
        "[class*='Contact']",

        # User actions (login, favorites, etc)
        "[class*='login']",
        "[class*='Login']",
        "[class*='favorite']",
        "[class*='Favorite']",
        "[class*='save']",
        "[class*='heart']",

        # Other boats sections (not the primary listings)
        "[class*='otherBoats']",
    ],

    # Fields to extract from listing cards (search results)
    listing_fields=[
        FieldTemplate(name="title", selector="[class*='title'], h2, h3", field_type=FieldType.TEXT, required=True),
        FieldTemplate(name="price", selector="[class*='price'], [class*='Price']", field_type=FieldType.PRICE),
        FieldTemplate(name="year", selector="[class*='year']", field_type=FieldType.YEAR),
        FieldTemplate(name="length", selector="[class*='length'], [class*='Length']", field_type=FieldType.LENGTH),
        FieldTemplate(name="location", selector="[class*='location'], [class*='Location']", field_type=FieldType.TEXT),
        FieldTemplate(name="image", selector="img[src*='boatsgroup'], img[data-src*='boatsgroup']", field_type=FieldType.IMAGE, attribute="src"),
        FieldTemplate(name="url", selector="a[href*='/yacht/'], a[href*='/boat/']", field_type=FieldType.URL, attribute="href"),
    ],

    # Fields to extract from detail pages
    detail_fields=[
        FieldTemplate(name="title", selector="h1, [class*='title']", field_type=FieldType.TEXT, required=True),
        FieldTemplate(name="price", selector="[class*='price']", field_type=FieldType.PRICE, required=True),
        FieldTemplate(name="year", selector="[class*='year']", field_type=FieldType.YEAR),
        FieldTemplate(name="make", selector="[class*='make'], [class*='manufacturer']", field_type=FieldType.TEXT),
        FieldTemplate(name="model", selector="[class*='model']", field_type=FieldType.TEXT),
        FieldTemplate(name="length", selector="[class*='length']", field_type=FieldType.LENGTH),
        FieldTemplate(name="beam", selector="[class*='beam']", field_type=FieldType.LENGTH),
        FieldTemplate(name="draft", selector="[class*='draft']", field_type=FieldType.LENGTH),
        FieldTemplate(name="location", selector="[class*='location']", field_type=FieldType.TEXT),
        FieldTemplate(name="description", selector="[class*='description']", field_type=FieldType.TEXT),
        FieldTemplate(name="images", selector="img[src*='boatsgroup']", field_type=FieldType.IMAGE, attribute="src", multiple=True),
    ],

    # Pagination configuration
    pagination=PaginationConfig(
        type=PaginationType.QUERY_PARAM,
        param_name="page",
        start_value=1,
        increment=1,
        max_pages=50,
        items_per_page=20,
    ),

    # URL patterns for page type detection
    listing_url_patterns=[
        r'/boats-for-sale/',
        r'/boats/',
        r'\?.*type=',
        r'\?.*make=',
        r'/search',
    ],
    detail_url_patterns=[
        r'/yacht/\d',
        r'/boat/\d',
        r'-\d{6,8}/?$',  # URLs ending with boat ID (6-8 digits, optional trailing slash)
    ],
)
