"""
SailboatListings.com site template.

Last verified: Feb 2026

NOTE: SailboatListings.com may block non-US visitors and some cloud IPs.
This template is based on historical knowledge of the site structure.

KNOWN CHARACTERISTICS:
- Sailboat-focused marketplace (no powerboats)
- Uses older CGI-based URLs: /cgi-bin/saildata/db.cgi
- Simpler HTML structure than YachtWorld/BoatTrader
- Good for finding sailboat-specific listings
- May require US-based proxy or IP

TYPICAL URL PATTERNS:
- Listing: /cgi-bin/saildata/db.cgi?db=default&uid=default&view_records=1
- Detail: /view/{listing_id}
- Search: /sailboats-for-sale/

EXPECTED PAGE STRUCTURE:
- Simpler table-based layouts
- Direct image URLs (not CDN-based)
- Inline specs in listing cards
"""
from .site_templates import (
    SiteTemplate, PaginationType, PaginationConfig, FieldTemplate, FieldType
)

SAILBOATLISTINGS_TEMPLATE = SiteTemplate(
    domain="sailboatlistings.com",
    name="SailboatListings",
    alt_domains=["www.sailboatlistings.com"],

    requires_js=False,  # Traditional server-rendered pages
    requires_flaresolverr=True,  # May have bot protection

    # Page load settings
    wait_for_selector="table, .listing, .boat-listing, .sailboat",
    page_load_delay=0.5,

    # Main content container - div[align="center"] holds all listing content
    # IMPORTANT: body must be LAST since it matches everything and gives no reduction
    main_container="div[align='center'], main, .content, #content, body",

    # Listing card selector
    listing_card_selector="tr.listing, .boat-listing, .sailboat-listing, .listing-row",

    # Elements to remove
    exclude_selectors=[
        # Scripts/styles/embeds
        "script",
        "style",
        "noscript",
        "iframe",

        # SailboatListings-specific navigation and chrome
        "#sailboatlogo",
        "#sailboat-ios",
        ".sailhomemenugrid",      # Top menu (View All, Post, Search, etc.)
        ".sailmenugrid",          # Bottom menu
        ".sailblueline",          # Decorative dividers
        ".sailboat-blue",         # Entire brand/state/size directory block
        ".sailboat-navy-blue",    # Brand directory links
        ".sailboat-horizon-blue", # State directory links
        ".sailboat-caribbean-blue", # Size/type filter links

        # Cookie/privacy banners
        "[class*='cookie']",
        "[class*='consent']",
        "[class*='privacy']",

        # Generic navigation
        "header",
        "nav",
        ".navbar",
        ".navigation",

        # Footer
        "footer",
        ".footer",

        # Ads
        "[class*='ad']",
        "[class*='sponsor']",
        ".advertisement",
        "[data-ad]",

        # Social
        "[class*='share']",
        "[class*='social']",

        # Forms (except search)
        "form:not([action*='search'])",

        # Sidebars
        ".sidebar",
        "aside",

        # Related content
        "[class*='related']",
        "[class*='similar']",
    ],

    # Listing page fields
    listing_fields=[
        FieldTemplate(name="title", selector="a, .title, h2, h3, td:first-child", field_type=FieldType.TEXT, required=True),
        FieldTemplate(name="price", selector=".price, td.price, td[class*='price'], td[data-label*='price'], td:nth-child(3)", field_type=FieldType.PRICE),
        FieldTemplate(name="year", selector=".year", field_type=FieldType.YEAR),
        FieldTemplate(name="length", selector=".length, .loa", field_type=FieldType.LENGTH),
        FieldTemplate(name="location", selector=".location", field_type=FieldType.TEXT),
        FieldTemplate(name="image", selector="img", field_type=FieldType.IMAGE, attribute="src"),
        FieldTemplate(name="url", selector="a[href*='/view/']", field_type=FieldType.URL, attribute="href"),
    ],

    # Detail page fields
    detail_fields=[
        FieldTemplate(name="title", selector="h1, .title, .boat-title", field_type=FieldType.TEXT, required=True),
        FieldTemplate(name="price", selector=".price", field_type=FieldType.PRICE),
        FieldTemplate(name="year", selector=".year", field_type=FieldType.YEAR),
        FieldTemplate(name="make", selector=".make, .manufacturer", field_type=FieldType.TEXT),
        FieldTemplate(name="model", selector=".model", field_type=FieldType.TEXT),
        FieldTemplate(name="length", selector=".length, .loa", field_type=FieldType.LENGTH),
        FieldTemplate(name="beam", selector=".beam", field_type=FieldType.LENGTH),
        FieldTemplate(name="draft", selector=".draft", field_type=FieldType.LENGTH),
        FieldTemplate(name="displacement", selector=".displacement", field_type=FieldType.WEIGHT),
        FieldTemplate(name="rig_type", selector=".rig, .rig-type", field_type=FieldType.TEXT),
        FieldTemplate(name="hull_material", selector=".hull, .construction", field_type=FieldType.TEXT),
        FieldTemplate(name="location", selector=".location", field_type=FieldType.TEXT),
        FieldTemplate(name="description", selector=".description, .details", field_type=FieldType.TEXT),
        FieldTemplate(name="images", selector="img", field_type=FieldType.IMAGE, attribute="src", multiple=True),
    ],

    # Pagination
    pagination=PaginationConfig(
        type=PaginationType.QUERY_PARAM,
        param_name="nh",  # next hit (offset)
        start_value=0,
        increment=25,
        max_pages=40,
        items_per_page=25,
    ),

    # URL patterns
    listing_url_patterns=[
        r'/cgi-bin/',
        r'/sailboats-for-sale/',
        r'/search',
        r'view_records=1',
        r'db\.cgi.*nh=\d+',
    ],
    detail_url_patterns=[
        r'/view/\d+',
        r'ID=\d+',
    ],
)
