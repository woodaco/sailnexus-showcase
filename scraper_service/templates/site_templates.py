"""
Site template definitions for LLM-assisted extraction.

IMPORTANT: This is NOT traditional CSS-selector scraping.
All actual data extraction is performed by Crawl4AI's LLM integration.

These templates optimize LLM input quality by defining:
- Domain matching patterns for site identification
- Main content container selectors (to focus LLM on relevant content)
- Noise elements to remove before LLM processing (ads, navigation, etc.)
- Browser requirements (JavaScript rendering, Cloudflare bypass)
- Pagination handling for multi-page scraping

The field templates (listing_fields, detail_fields) provide extraction guidance
to the LLM, NOT CSS selectors for direct scraping.
"""
from dataclasses import dataclass, field
from enum import Enum
from typing import List, Optional, Dict, Any
from urllib.parse import urlparse
import re


class PageType(str, Enum):
    """Type of page being scraped."""
    LISTING = "listing"      # Search results / catalog page with multiple boats
    DETAIL = "detail"        # Individual boat detail page
    SPECS = "specs"          # Boat specifications page (like SailboatData)
    SEARCH = "search"        # Search form / landing page


class FieldType(str, Enum):
    """Data type for field extraction and validation."""
    TEXT = "text"            # Plain text
    NUMBER = "number"        # Numeric value (int or float)
    PRICE = "price"          # Price with currency
    LENGTH = "length"        # Length measurement (feet/meters)
    WEIGHT = "weight"        # Weight measurement (lbs/kg)
    YEAR = "year"            # Year value
    URL = "url"              # URL/link
    IMAGE = "image"          # Image URL
    LIST = "list"            # List of values
    HTML = "html"            # Raw HTML content


class PaginationType(str, Enum):
    """How pagination works on the site."""
    QUERY_PARAM = "query_param"    # ?page=2, ?offset=20
    PATH = "path"                   # /page/2/
    NEXT_BUTTON = "next_button"     # Click next button
    INFINITE_SCROLL = "infinite"    # Scroll to load more
    LOAD_MORE = "load_more"         # Click load more button
    NONE = "none"                   # No pagination


@dataclass
class PaginationConfig:
    """Configuration for handling pagination."""
    type: PaginationType = PaginationType.QUERY_PARAM
    param_name: str = "page"        # Query parameter name
    start_value: int = 1            # First page value
    increment: int = 1              # Page increment
    next_button_selector: Optional[str] = None  # CSS selector for next button
    load_more_selector: Optional[str] = None    # CSS selector for load more
    max_pages: int = 50             # Safety limit
    items_per_page: int = 20        # Expected items per page


@dataclass
class FieldTemplate:
    """
    Configuration for extracting a single field from HTML.

    Supports CSS selectors, XPath, regex, and custom extraction functions.
    """
    name: str                       # Field name in output
    selector: str                   # CSS selector to find element
    field_type: FieldType = FieldType.TEXT
    attribute: Optional[str] = None # HTML attribute to extract (None = text content)
    required: bool = False          # Fail if field not found
    default: Any = None             # Default value if not found
    regex: Optional[str] = None     # Regex to extract value from text
    xpath: Optional[str] = None     # Alternative XPath selector
    multiple: bool = False          # Extract all matches as list
    post_process: Optional[str] = None  # Post-processing function name

    # Validation
    min_value: Optional[float] = None
    max_value: Optional[float] = None
    allowed_values: Optional[List[str]] = None

    def __post_init__(self):
        """Validate field configuration."""
        if not self.selector and not self.xpath:
            raise ValueError(f"Field '{self.name}' must have either selector or xpath")


@dataclass
class SiteTemplate:
    """
    Complete template for scraping a website.

    Defines how to extract data from both listing pages and detail pages,
    how to handle navigation, and what elements to exclude.
    """
    # Site identification
    domain: str                     # Primary domain (e.g., "sailboatdata.com")
    name: str                       # Human-readable name
    alt_domains: List[str] = field(default_factory=list)  # Alternative domains

    # Browser requirements
    requires_js: bool = False       # Needs JavaScript rendering
    requires_flaresolverr: bool = False  # Needs Cloudflare bypass
    wait_for_selector: Optional[str] = None  # Wait for this element before extracting
    page_load_delay: float = 0.0    # Additional delay after page load (seconds)

    # Content containers
    main_container: str = "body"    # Main content area selector

    # Image extraction containers - when non-empty, image extraction ONLY
    # searches inside these CSS selectors (e.g., boat photo + sail plan divs).
    # Empty default preserves existing full-page behavior for marketplace sites.
    image_container_selectors: List[str] = field(default_factory=list)

    # Noise removal - elements to remove before extraction
    exclude_selectors: List[str] = field(default_factory=lambda: [
        # Related/similar content
        "div[class*='related']", "div[id*='related']",
        "div[class*='similar']", "div[id*='similar']",
        "div[class*='recommend']", "div[id*='recommend']",
        "section[class*='related']", "section[id*='related']",
        # Navigation and footer
        "nav", "footer", "header",
        "div[class*='footer']", "div[id*='footer']",
        "div[class*='navigation']", "div[id*='navigation']",
        "div[class*='breadcrumb']",
        # Ads and tracking
        "div[class*='ad-']", "div[class*='advertisement']",
        "div[class*='sponsor']",
        "script", "style", "noscript",
        # Social/sharing
        "div[class*='share']", "div[class*='social']",
        # Comments
        "div[class*='comment']", "section[class*='comment']",
    ])

    # Listing page configuration (for pages with multiple boats)
    listing_card_selector: Optional[str] = None  # Selector for each boat card
    listing_fields: List[FieldTemplate] = field(default_factory=list)  # Fields to extract from cards

    # Detail page configuration (for individual boat pages)
    detail_fields: List[FieldTemplate] = field(default_factory=list)  # Fields to extract

    # Specifications page configuration (for spec databases like SailboatData)
    specs_table_selector: Optional[str] = None   # Selector for specs table
    specs_row_selector: Optional[str] = None     # Selector for each row in table
    specs_label_selector: Optional[str] = None   # Selector for label within row
    specs_value_selector: Optional[str] = None   # Selector for value within row
    specs_field_mapping: Dict[str, str] = field(default_factory=dict)  # Label -> field name mapping

    # Pagination
    pagination: PaginationConfig = field(default_factory=PaginationConfig)

    # URL patterns for page type detection
    listing_url_patterns: List[str] = field(default_factory=list)
    detail_url_patterns: List[str] = field(default_factory=list)
    specs_url_patterns: List[str] = field(default_factory=list)

    def matches_domain(self, url: str) -> bool:
        """Check if URL matches this template's domain."""
        try:
            parsed = urlparse(url)
            hostname = parsed.netloc.lower()

            # Remove www. prefix for comparison
            hostname = hostname.replace("www.", "")

            # Check primary domain
            if self.domain in hostname:
                return True

            # Check alternative domains
            for alt in self.alt_domains:
                if alt in hostname:
                    return True

            return False
        except Exception:
            return False

    def detect_page_type(self, url: str) -> PageType:
        """Detect the type of page from URL patterns."""
        url_lower = url.lower()

        # Check specs patterns first (most specific)
        for pattern in self.specs_url_patterns:
            if re.search(pattern, url_lower):
                return PageType.SPECS

        # Check detail patterns
        for pattern in self.detail_url_patterns:
            if re.search(pattern, url_lower):
                return PageType.DETAIL

        # Check listing patterns
        for pattern in self.listing_url_patterns:
            if re.search(pattern, url_lower):
                return PageType.LISTING

        # Default to detail for boat-specific URLs
        return PageType.DETAIL

    def get_fields_for_page_type(self, page_type: PageType) -> List[FieldTemplate]:
        """Get the appropriate field list for a page type."""
        if page_type == PageType.LISTING:
            return self.listing_fields
        elif page_type in (PageType.DETAIL, PageType.SPECS):
            return self.detail_fields
        return []


# Registry of site templates
SITE_TEMPLATES: Dict[str, SiteTemplate] = {}


def register_template(template: SiteTemplate) -> None:
    """Register a site template."""
    SITE_TEMPLATES[template.domain] = template
    for alt in template.alt_domains:
        SITE_TEMPLATES[alt] = template


def get_template_for_domain(domain: str) -> Optional[SiteTemplate]:
    """Get template by domain name."""
    domain = domain.lower().replace("www.", "")
    return SITE_TEMPLATES.get(domain)


def get_template_for_url(url: str) -> Optional[SiteTemplate]:
    """Find the appropriate template for a URL."""
    try:
        parsed = urlparse(url)
        hostname = parsed.netloc.lower().replace("www.", "")

        # Direct lookup
        if hostname in SITE_TEMPLATES:
            return SITE_TEMPLATES[hostname]

        # Check all templates for domain match
        for template in SITE_TEMPLATES.values():
            if template.matches_domain(url):
                return template

        return None
    except Exception:
        return None


# Import and register site-specific templates
# These will be defined in separate files for each site
def load_all_templates():
    """Load all site templates. Called at module import."""
    # SailboatData.com - Boat MODEL specifications (for enrichment + scraping specs)
    try:
        from .sailboatdata_template import SAILBOATDATA_TEMPLATE
        register_template(SAILBOATDATA_TEMPLATE)
    except ImportError:
        pass  # Template not yet created

    # YachtWorld - Boat LISTINGS marketplace
    try:
        from .yachtworld_template import YACHTWORLD_TEMPLATE
        register_template(YACHTWORLD_TEMPLATE)
    except ImportError:
        pass  # Template not yet created

    # BoatTrader - Boat LISTINGS marketplace
    try:
        from .boattrader_template import BOATTRADER_TEMPLATE
        register_template(BOATTRADER_TEMPLATE)
    except ImportError:
        pass  # Template not yet created

    # Boats.com - Boat LISTINGS marketplace
    try:
        from .boats_com_template import BOATS_COM_TEMPLATE
        register_template(BOATS_COM_TEMPLATE)
    except ImportError:
        pass  # Template not yet created

    # SailboatListings - Sailboat-specific LISTINGS marketplace
    try:
        from .sailboatlistings_template import SAILBOATLISTINGS_TEMPLATE
        register_template(SAILBOATLISTINGS_TEMPLATE)
    except ImportError:
        pass  # Template not yet created


# Load templates on import
load_all_templates()
