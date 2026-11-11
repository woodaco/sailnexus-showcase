"""
BoatTrader.com site template - verified against actual HTML structure.

Last verified: Feb 2026 via FlareSolverr fetch

IMPORTANT: BoatTrader has EXCELLENT JSON-LD structured data
- ItemList JSON-LD on listing pages with boat names, URLs, images
- Product JSON-LD on detail pages with price, description, location
- BreadcrumbList for navigation context

ACTUAL PAGE STRUCTURE (from HTML analysis):

LISTING PAGE STRUCTURE:
- JSON-LD ItemList with all boats (name, url, image, position)
- JSON-LD Vehicle with aggregate offer (price range, count)
- Listing cards: div.listing-wrap
- Main container: section.boat-listings
- Ads interspersed via adbutler
- Filter sidebar with price, length, year filters

DETAIL PAGE STRUCTURE:
- JSON-LD BreadcrumbList for navigation
- JSON-LD Product with:
 - name: "2013 Fountaine Pajot Lipari 41"
 - image: Full URL to images.boattrader.com
 - description: Full listing description
 - offers: price (289000), currency (USD), location
 - productID: Numeric listing ID
 - itemCondition: "UsedCondition" or "NewCondition"
- Specs in div.collapsible-details-section
- Boat details in div.style-module_boatDetails__*
- Individual spec items: div.style-module_boatDetail__*
- Images from images.boattrader.com CDN

SPEC PATTERNS (from detail page text):
- "Length 41ft" (in boatDetail divs)
- "Beam: 22.08 ft" (in text)
- "Draft: 3.67 ft" (in text)
- "Engine Volvo Penta D1-30"
- "Total Power 60hp"
- "Class Catamaran"

IMAGE URLS:
- Pattern: https://images.boattrader.com/resize/1/{id1}/{id2}/{year}-{make}-{model}-sail-{id}-*.jpg
"""
from .site_templates import (
    SiteTemplate, PaginationType, PaginationConfig, FieldTemplate, FieldType
)

BOATTRADER_TEMPLATE = SiteTemplate(
    domain="boattrader.com",
    name="BoatTrader",
    alt_domains=["www.boattrader.com"],

    requires_js=True,  # Some dynamic content
    requires_flaresolverr=True,  # Cloudflare protected

    # Wait for content to load
    wait_for_selector=".boat-listings, .boat-details, [class*='boatDetails']",
    page_load_delay=1.0,

    # Main content containers
    main_container="section.boat-listings, .boat-details, main, [role='main']",

    # Listing card selector (search results pages)
    listing_card_selector=".listing-wrap, [class*='listing-card'], [class*='boat-card']",

    # Elements to remove before LLM processing
    #
    # IMPORTANT: Avoid broad [class*='X'] selectors — BoatTrader uses hashed
    # CSS module class names (style-module_details-header__*) that contain
    # common substrings like "header". Broad selectors destroy section headings,
    # seller names, and other content the LLM needs.
    exclude_selectors=[
        # Cookie consent
        "[class*='cookie']",
        "[class*='Cookie']",
        "#cookie-banner",
        "[id*='consent']",

        # Navigation and header (specific selectors to avoid matching
        # style-module_details-header__* on <summary> elements)
        "header",
        "nav",
        ".navbar",
        "[class*='nav-']",
        ".page-header",
        ".site-header",
        "[class*='breadcrumb']",
        ".next-previous-info-container",

        # Footer (specific classes instead of broad [class*='footer'])
        "footer",
        ".site-footer",
        ".bt-footer-social",
        ".bt-footer-links",
        ".bt-footer-disclaimer",
        ".lead-form-basic__footer",

        # Ads (adbutler and others)
        "script",
        "style",
        "noscript",
        "iframe",
        "[src*='adbutler']",
        "[class*='ad-']",
        "[class*='advertisement']",
        ".ad-wrapper",
        ".ad-nine-description",
        "[data-ad]",

        # Modals and overlays
        "[class*='modal']",
        "[class*='blocker']",
        "[class*='overlay']",

        # Social and sharing
        "[class*='share']",
        "[class*='social']",

        # Related listings and sidebar noise (keep focus on main listing)
        "[class*='related']",
        "[class*='similar']",
        "[class*='recommend']",
        "[class*='carousel']",
        "[class*='spotlight']",
        "[class*='nearby']",
        "[class*='other-boats']",
        "[class*='explore']",

        # Finance/insurance calculators
        ".payment-calculator",
        "[class*='calculator']",
        "[class*='finance']",
        "[class*='insurance']",
        "[class*='loan']",

        # Contact/inquiry forms (specific selectors to keep seller name visible)
        ".contact-buttons",
        ".contact-button",
        "[class*='contact-seller']",
        ".details-contact",
        ".cta-modal",
        "[class*='inquiry']",

        # Seller card chrome (keep seller NAME elements like.dealer-name,
        #.profile-info__dealer-name — only remove the card wrapper and actions)
        ".private-seller-calculator-v2",
        ".enhanced-seller-details-card",

        # User actions
        "[class*='favorite']",
        "[class*='heart']",
        "[class*='save']",
        "[class*='liked']",

        # Filter sidebar (on listing pages)
        ".search-filter",
        "[class*='filter']",
        ".collapse-content",

        # Dealer carousel and links (keep dealer-name, remove noise)
        ".dealerListingsCarouselWrapper",
        ".dealer-links",
        ".dealer-website",
    ],

    # Fields to extract from listing cards (leveraging JSON-LD ItemList)
    listing_fields=[
        FieldTemplate(name="title", selector=".listing-wrap a, [class*='title'], h2, h3", field_type=FieldType.TEXT, required=True),
        FieldTemplate(name="price", selector="[class*='price']", field_type=FieldType.PRICE),
        FieldTemplate(name="year", selector="[class*='year']", field_type=FieldType.YEAR),
        FieldTemplate(name="length", selector="[class*='length']", field_type=FieldType.LENGTH),
        FieldTemplate(name="location", selector="[class*='location']", field_type=FieldType.TEXT),
        FieldTemplate(name="image", selector="img[src*='images.boattrader'], img[data-src*='boattrader']", field_type=FieldType.IMAGE, attribute="src"),
        FieldTemplate(name="url", selector="a[href*='/boat/']", field_type=FieldType.URL, attribute="href"),
    ],

    # Fields to extract from detail pages (leveraging JSON-LD Product)
    detail_fields=[
        FieldTemplate(name="title", selector="h1, [class*='title']", field_type=FieldType.TEXT, required=True),
        FieldTemplate(name="price", selector="[class*='price']", field_type=FieldType.PRICE, required=True),
        FieldTemplate(name="year", selector="[class*='year']", field_type=FieldType.YEAR),
        FieldTemplate(name="make", selector="[class*='make']", field_type=FieldType.TEXT),
        FieldTemplate(name="model", selector="[class*='model']", field_type=FieldType.TEXT),
        FieldTemplate(name="length", selector="[class*='length']", field_type=FieldType.LENGTH),
        FieldTemplate(name="beam", selector="[class*='beam']", field_type=FieldType.LENGTH),
        FieldTemplate(name="draft", selector="[class*='draft']", field_type=FieldType.LENGTH),
        FieldTemplate(name="class", selector="[class*='boat-type'], [class*='boatType'], [class*='category'], [class*='boatClass'], [data-testid*='type']", field_type=FieldType.TEXT),  # e.g., "Catamaran"
        FieldTemplate(name="engine", selector="[class*='engine']", field_type=FieldType.TEXT),
        FieldTemplate(name="power", selector="[class*='power']", field_type=FieldType.TEXT),
        FieldTemplate(name="fuel_type", selector="[class*='fuel']", field_type=FieldType.TEXT),
        FieldTemplate(name="hull_material", selector="[class*='hull']", field_type=FieldType.TEXT),
        FieldTemplate(name="location", selector="[class*='location']", field_type=FieldType.TEXT),
        FieldTemplate(name="description", selector="[class*='description']", field_type=FieldType.TEXT),
        FieldTemplate(name="images", selector="img[src*='images.boattrader']", field_type=FieldType.IMAGE, attribute="src", multiple=True),
    ],

    # Pagination configuration
    pagination=PaginationConfig(
        type=PaginationType.QUERY_PARAM,
        param_name="page",
        start_value=1,
        increment=1,
        max_pages=100,
        items_per_page=28,  # BoatTrader shows ~28 per page
    ),

    # URL patterns for page type detection
    listing_url_patterns=[
        r'/boats/',
        r'/boats-for-sale/',
        r'/boats/type-',
        r'/boats/make-',
        r'\?.*page=',
    ],
    detail_url_patterns=[
        r'/boat/\d',
        r'-\d{6,8}/?$',  # URLs ending with boat ID (6-8 digits, optional trailing slash)
    ],
)
