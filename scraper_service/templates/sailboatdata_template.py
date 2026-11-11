"""
SailboatData.com site template - verified against actual HTML structure.

Last verified: Feb 2026 via FlareSolverr fetch of /sailboat/lagoon-42/

ACTUAL PAGE STRUCTURE (from HTML analysis):
body.single-sailboat
 div#cmplz-cookiebanner-container <- REMOVE (cookie consent, huge)
 header#masthead.site-header <- REMOVE
 nav.navbar <- REMOVE
 div#page.site
 main#primary.site-main
 div.container
 div.col-lg-8.sailboat-content-wrapper <- TARGET THIS
 div.boats-dimension <- IMAGES HERE
 h1 (boat name)
 div.dimen > img <- MAIN PHOTO
 div.boat > img <- SAIL PLAN DRAWING
 div.ad <- REMOVE
 div.filter-list <- unit toggles, can remove
 div.spec (multiple) <- SPEC SECTIONS
 div.spec-bord
 table.table <- SPEC DATA
 aside (sidebar with ads) <- REMOVE
 footer#colophon.site-footer <- REMOVE

SPEC TABLE STRUCTURE:
<div class="spec">
 <h2>Sailboat Specifications</h2>
 <div class="spec-bord">
 <table class="table">
 <tr><td>Hull Type:</td><td>Catamaran Twin Keel</td></tr>
 <tr><td>LOA:</td><td>42.50 ft / 12.95 m</td></tr>
 <tr><td>Beam:</td><td>22.67 ft / 6.91 m</td></tr>
...
 </table>
 </div>
</div>

IMAGE URLS:
- Photo: https://sailboatdata.com/wp-content/uploads/YYYY/MM/{boat}_photo.jpg
- Drawing: https://sailboatdata.com/wp-content/uploads/YYYY/MM/{boat}_drawing.jpg
- Pattern: Images in.boats-dimension.dimen img and.boats-dimension.boat img
"""
from .site_templates import (
    SiteTemplate, PaginationType, PaginationConfig
)

SAILBOATDATA_TEMPLATE = SiteTemplate(
    domain="sailboatdata.com",
    name="SailboatData",
    alt_domains=["www.sailboatdata.com"],

    requires_js=False,
    requires_flaresolverr=True,  # Cloudflare protected

    # Wait for main content before capturing/extracting
    wait_for_selector=".sailboat-content-wrapper, main#primary",
    page_load_delay=1.0,

    # VERIFIED: Main content is in this container
    main_container=".sailboat-content-wrapper, main#primary, .site-main",

    # VERIFIED: Boat images live in these two containers only
    # - div.boats-dimension.dimen > img = main boat photo (_photo.jpg)
    # - div.boats-dimension.boat > img = sail plan drawing (_drawing.jpg)
    # Everything else on the page (sidebar, ads, banners) is junk
    image_container_selectors=[
        "div.boats-dimension .dimen",
        "div.boats-dimension .boat",
    ],

    # VERIFIED: Spec tables are in div.spec > div.spec-bord > table.table
    specs_table_selector="div.spec table.table, div.spec-bord table.table, div.spec",

    # VERIFIED: These elements must be removed (from actual HTML analysis)
    # Page is ~50KB with 44 ad placeholder divs - aggressive cleanup needed
    exclude_selectors=[
        # Cookie consent - HUGE, must remove first
        "#cmplz-cookiebanner-container",
        ".cmplz-cookiebanner",
        "#cmplz-manage-consent",
        ".cmplz-categories",

        # Header/Footer/Nav
        "header#masthead",
        "header.site-header",
        "footer#colophon",
        "footer.site-footer",
        "nav.navbar",
        ".site-header",
        ".site-footer",
        "#masthead",
        "#colophon",

        # Ads - 44 sailb-* ad containers found on page
        "div.ad",
        "[class*='sailb-']",
        ".advertisement",
        ".sponsor",
        ".sponsored",
        "[data-ad]",
        "ins.adsbygoogle",

        # Sidebar - contains ads and unrelated content
        "aside",
        ".sidebar",
        ".widget",
        ".widgets",

        # Scripts/styles/iframe
        "script",
        "style",
        "noscript",
        "iframe",

        # Modals and popups
        ".modal",
        "[class*='-help-modal']",
        ".popup",

        # Navigation elements
        ".breadcrumb",
        ".breadcrumbs",
        ".nav-menu",
        ".top-nav",

        # Social/sharing
        ".share",
        ".social",
        ".social-buttons",
        ".share-buttons",

        # Forms (not needed for spec extraction)
        "form",
        ".contact-form",
        ".inquiry",
        ".newsletter",
        ".subscribe",

        # Filter/unit toggle controls (user interaction, not data)
        ".filter-list",

        # Related boats section (large, unneeded)
        "[class*='related']",
        "[class*='similar']",
        ".other-boats",
        ".more-boats",
        ".browse-more",
        ".you-may-also-like",
        ".recommended",
        ".suggestions",
    ],

    # Spec field mapping based on actual table labels from sailboatdata.com
    # Labels include trailing colon in HTML: "LOA:", "Beam:", etc.
    specs_field_mapping={
        # Core dimensions
        'LOA:': 'length_overall',
        'LWL:': 'length_waterline',
        'Beam:': 'beam',
        'Max Draft:': 'draft',
        'Min Draft:': 'draft',
        'Draft:': 'draft',
        'Displacement:': 'displacement',
        'Ballast:': 'ballast',
        'Ballast Type:': 'ballast_type',

        # Sail measurements
        'S.A. (reported):': 'sail_area_total',
        'S.A. Fore:': 'sail_area_fore',
        'S.A. Main:': 'sail_area_main',
        'S.A. Total:': 'sail_area_total',
        'S.A. Total (100% Fore + Main):': 'sail_area_total',
        'S.A. Total (100% Fore + Main Triangles):': 'sail_area_total',
        'S.A./Displ. (calc.):': 'sail_area_displacement_ratio',

        # Sail plan measurements (I, J, P, E)
        'I:': 'i_measurement',
        'J:': 'j_measurement',
        'P:': 'p_measurement',
        'E:': 'e_measurement',
        'ISP:': 'isp_measurement',
        'Est. Forestay Length:': 'forestay_length',

        # Hull and rig
        'Hull Type:': 'hull_type',
        'Rigging Type:': 'rig_type',
        'Construction:': 'hull_material',

        # Production info
        'First Built:': 'first_built',
        'Last Built:': 'last_built',
        '# Built:': 'number_built',
        'Designer:': 'designer',
        'Builder:': 'builder',

        # Performance ratios (labels verified against actual sailboatdata.com HTML)
        'S.A. / Displ.:': 'sail_area_displacement_ratio',
        'Disp: / Len:': 'displacement_length_ratio',
        'Bal. / Displ.:': 'ballast_displacement_ratio',
        'Comfort Ratio:': 'comfort_ratio',
        'Capsize Screening Formula:': 'capsize_screening_formula',
        'S#:': 'stiffness_number',
        'Hull Speed:': 'hull_speed',
        'Pounds/Inch Immersion:': 'pounds_per_inch_immersion',

        # Engine
        'Make:': 'engine_make',
        'Model:': 'engine_model',
        'Type:': 'engine_type',
        'HP:': 'engine_power',

        # Capacities
        'Fuel:': 'fuel_capacity',
        'Water:': 'water_capacity',

        # Accommodations
        'Berths:': 'berths',
        'Headroom:': 'headroom',
    },

    # Pagination config (not typically used for spec pages)
    pagination=PaginationConfig(
        type=PaginationType.NONE,
        max_pages=1,
    ),

    # URL patterns for page type detection
    specs_url_patterns=[
        r'/sailboat/',
        r'/boat/',
        r'sailboatdata\.com/[a-z0-9-]+/$',
    ],
    detail_url_patterns=[
        r'/sailboat/',
        r'/boat/',
    ],
    listing_url_patterns=[
        r'/search',
        r'/browse',
        r'/list',
        r'\?',  # Query params usually mean search/filter
    ],
)
