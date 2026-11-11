"""
Scraper Phase Definitions

This module defines all scraping phases and sub-phases with human-readable display names.
These phases are used for progress reporting throughout the scraping pipeline.
"""

from enum import Enum
from typing import Dict, NamedTuple


class PhaseInfo(NamedTuple):
    """Information about a phase or sub-phase."""
    name: str
    display_name: str
    description: str


class ScraperPhase(str, Enum):
    """Main scraping phases."""
    INITIALIZATION = "initialization"
    DISCOVERY = "discovery"
    NAVIGATION = "navigation"
    EXTRACTION = "extraction"
    PROCESSING = "processing"
    PERSISTENCE = "persistence"
    COMPLETION = "completion"


class InitializationSubPhase(str, Enum):
    """Sub-phases for initialization."""
    LOADING_CONFIGURATION = "loading_configuration"
    INITIALIZING_BROWSER = "initializing_browser"
    ESTABLISHING_SESSION = "establishing_session"
    VALIDATING_TARGET = "validating_target"


class DiscoverySubPhase(str, Enum):
    """Sub-phases for URL discovery."""
    ANALYZING_SITE_STRUCTURE = "analyzing_site_structure"
    DISCOVERING_URLS = "discovering_urls"
    CATEGORIZING_URLS = "categorizing_urls"
    PRIORITIZING_URLS = "prioritizing_urls"


class NavigationSubPhase(str, Enum):
    """Sub-phases for page navigation."""
    LOADING_PAGE = "loading_page"
    WAITING_FOR_CONTENT = "waiting_for_content"
    BYPASSING_PROTECTION = "bypassing_protection"
    SCROLLING_PAGE = "scrolling_page"


class ExtractionSubPhase(str, Enum):
    """Sub-phases for data extraction."""
    DETECTING_CONTENT = "detecting_content"
    EXTRACTING_TEXT = "extracting_text"
    EXTRACTING_IMAGES = "extracting_images"
    PARSING_STRUCTURED_DATA = "parsing_structured_data"
    VALIDATING_CONTENT = "validating_content"


class ProcessingSubPhase(str, Enum):
    """Sub-phases for data processing."""
    NORMALIZING_DATA = "normalizing_data"
    ENRICHING_DATA = "enriching_data"
    DEDUPLICATING = "deduplicating"
    CALCULATING_QUALITY = "calculating_quality"


class PersistenceSubPhase(str, Enum):
    """Sub-phases for data persistence."""
    PREPARING_PAYLOAD = "preparing_payload"
    SENDING_TO_BACKEND = "sending_to_backend"
    CONFIRMING_SAVE = "confirming_save"
    UPDATING_METRICS = "updating_metrics"


class CompletionSubPhase(str, Enum):
    """Sub-phases for completion."""
    GENERATING_SUMMARY = "generating_summary"
    CLEANUP = "cleanup"
    FINALIZING = "finalizing"


# Phase display information
PHASE_INFO: Dict[str, PhaseInfo] = {
    ScraperPhase.INITIALIZATION.value: PhaseInfo(
        name=ScraperPhase.INITIALIZATION.value,
        display_name="Initializing",
        description="Setting up scraper components"
    ),
    ScraperPhase.DISCOVERY.value: PhaseInfo(
        name=ScraperPhase.DISCOVERY.value,
        display_name="Discovering URLs",
        description="Finding pages to scrape"
    ),
    ScraperPhase.NAVIGATION.value: PhaseInfo(
        name=ScraperPhase.NAVIGATION.value,
        display_name="Navigating",
        description="Loading web pages"
    ),
    ScraperPhase.EXTRACTION.value: PhaseInfo(
        name=ScraperPhase.EXTRACTION.value,
        display_name="Extracting Data",
        description="Parsing boat listings"
    ),
    ScraperPhase.PROCESSING.value: PhaseInfo(
        name=ScraperPhase.PROCESSING.value,
        display_name="Processing",
        description="Transforming extracted data"
    ),
    ScraperPhase.PERSISTENCE.value: PhaseInfo(
        name=ScraperPhase.PERSISTENCE.value,
        display_name="Saving Results",
        description="Storing to database"
    ),
    ScraperPhase.COMPLETION.value: PhaseInfo(
        name=ScraperPhase.COMPLETION.value,
        display_name="Complete",
        description="Scraping finished"
    ),
}

# Sub-phase display information
SUB_PHASE_INFO: Dict[str, PhaseInfo] = {
    # Initialization sub-phases
    InitializationSubPhase.LOADING_CONFIGURATION.value: PhaseInfo(
        name=InitializationSubPhase.LOADING_CONFIGURATION.value,
        display_name="Loading Configuration",
        description="Loading scraper settings"
    ),
    InitializationSubPhase.INITIALIZING_BROWSER.value: PhaseInfo(
        name=InitializationSubPhase.INITIALIZING_BROWSER.value,
        display_name="Starting Browser",
        description="Starting browser instance"
    ),
    InitializationSubPhase.ESTABLISHING_SESSION.value: PhaseInfo(
        name=InitializationSubPhase.ESTABLISHING_SESSION.value,
        display_name="Establishing Session",
        description="Creating HTTP/browser session"
    ),
    InitializationSubPhase.VALIDATING_TARGET.value: PhaseInfo(
        name=InitializationSubPhase.VALIDATING_TARGET.value,
        display_name="Validating Target",
        description="Checking target URL accessibility"
    ),
    
    # Discovery sub-phases
    DiscoverySubPhase.ANALYZING_SITE_STRUCTURE.value: PhaseInfo(
        name=DiscoverySubPhase.ANALYZING_SITE_STRUCTURE.value,
        display_name="Analyzing Site Structure",
        description="Understanding website layout"
    ),
    DiscoverySubPhase.DISCOVERING_URLS.value: PhaseInfo(
        name=DiscoverySubPhase.DISCOVERING_URLS.value,
        display_name="Discovering URLs",
        description="Finding potential URLs"
    ),
    DiscoverySubPhase.CATEGORIZING_URLS.value: PhaseInfo(
        name=DiscoverySubPhase.CATEGORIZING_URLS.value,
        display_name="Categorizing URLs",
        description="Classifying as listing/detail pages"
    ),
    DiscoverySubPhase.PRIORITIZING_URLS.value: PhaseInfo(
        name=DiscoverySubPhase.PRIORITIZING_URLS.value,
        display_name="Prioritizing URLs",
        description="Sorting by relevance"
    ),
    
    # Navigation sub-phases
    NavigationSubPhase.LOADING_PAGE.value: PhaseInfo(
        name=NavigationSubPhase.LOADING_PAGE.value,
        display_name="Loading Page",
        description="Fetching page content"
    ),
    NavigationSubPhase.WAITING_FOR_CONTENT.value: PhaseInfo(
        name=NavigationSubPhase.WAITING_FOR_CONTENT.value,
        display_name="Waiting for Content",
        description="Waiting for dynamic content"
    ),
    NavigationSubPhase.BYPASSING_PROTECTION.value: PhaseInfo(
        name=NavigationSubPhase.BYPASSING_PROTECTION.value,
        display_name="Bypassing Protection",
        description="Handling CAPTCHAs/blocks"
    ),
    NavigationSubPhase.SCROLLING_PAGE.value: PhaseInfo(
        name=NavigationSubPhase.SCROLLING_PAGE.value,
        display_name="Scrolling Page",
        description="Loading lazy content"
    ),
    
    # Extraction sub-phases
    ExtractionSubPhase.DETECTING_CONTENT.value: PhaseInfo(
        name=ExtractionSubPhase.DETECTING_CONTENT.value,
        display_name="Detecting Content",
        description="Finding data regions"
    ),
    ExtractionSubPhase.EXTRACTING_TEXT.value: PhaseInfo(
        name=ExtractionSubPhase.EXTRACTING_TEXT.value,
        display_name="Extracting Text",
        description="Pulling text content"
    ),
    ExtractionSubPhase.EXTRACTING_IMAGES.value: PhaseInfo(
        name=ExtractionSubPhase.EXTRACTING_IMAGES.value,
        display_name="Extracting Images",
        description="Downloading images"
    ),
    ExtractionSubPhase.PARSING_STRUCTURED_DATA.value: PhaseInfo(
        name=ExtractionSubPhase.PARSING_STRUCTURED_DATA.value,
        display_name="Parsing Structured Data",
        description="Parsing prices/specs"
    ),
    ExtractionSubPhase.VALIDATING_CONTENT.value: PhaseInfo(
        name=ExtractionSubPhase.VALIDATING_CONTENT.value,
        display_name="Validating Content",
        description="Quality checking"
    ),
    
    # Processing sub-phases
    ProcessingSubPhase.NORMALIZING_DATA.value: PhaseInfo(
        name=ProcessingSubPhase.NORMALIZING_DATA.value,
        display_name="Normalizing Data",
        description="Standardizing formats"
    ),
    ProcessingSubPhase.ENRICHING_DATA.value: PhaseInfo(
        name=ProcessingSubPhase.ENRICHING_DATA.value,
        display_name="Enriching Data",
        description="Adding computed fields"
    ),
    ProcessingSubPhase.DEDUPLICATING.value: PhaseInfo(
        name=ProcessingSubPhase.DEDUPLICATING.value,
        display_name="Deduplicating",
        description="Removing duplicates"
    ),
    ProcessingSubPhase.CALCULATING_QUALITY.value: PhaseInfo(
        name=ProcessingSubPhase.CALCULATING_QUALITY.value,
        display_name="Calculating Quality",
        description="Computing quality scores"
    ),
    
    # Persistence sub-phases
    PersistenceSubPhase.PREPARING_PAYLOAD.value: PhaseInfo(
        name=PersistenceSubPhase.PREPARING_PAYLOAD.value,
        display_name="Preparing Payload",
        description="Formatting for API"
    ),
    PersistenceSubPhase.SENDING_TO_BACKEND.value: PhaseInfo(
        name=PersistenceSubPhase.SENDING_TO_BACKEND.value,
        display_name="Sending to Backend",
        description="Transmitting data"
    ),
    PersistenceSubPhase.CONFIRMING_SAVE.value: PhaseInfo(
        name=PersistenceSubPhase.CONFIRMING_SAVE.value,
        display_name="Confirming Save",
        description="Verifying success"
    ),
    PersistenceSubPhase.UPDATING_METRICS.value: PhaseInfo(
        name=PersistenceSubPhase.UPDATING_METRICS.value,
        display_name="Updating Metrics",
        description="Recording stats"
    ),
    
    # Completion sub-phases
    CompletionSubPhase.GENERATING_SUMMARY.value: PhaseInfo(
        name=CompletionSubPhase.GENERATING_SUMMARY.value,
        display_name="Generating Summary",
        description="Creating run report"
    ),
    CompletionSubPhase.CLEANUP.value: PhaseInfo(
        name=CompletionSubPhase.CLEANUP.value,
        display_name="Cleanup",
        description="Releasing resources"
    ),
    CompletionSubPhase.FINALIZING.value: PhaseInfo(
        name=CompletionSubPhase.FINALIZING.value,
        display_name="Finalizing",
        description="Final state update"
    ),
}


def get_phase_display_name(phase: str) -> str:
    """Get the display name for a phase."""
    info = PHASE_INFO.get(phase)
    return info.display_name if info else phase.replace("_", " ").title()


def get_sub_phase_display_name(sub_phase: str) -> str:
    """Get the display name for a sub-phase."""
    info = SUB_PHASE_INFO.get(sub_phase)
    return info.display_name if info else sub_phase.replace("_", " ").title()


def get_phase_description(phase: str) -> str:
    """Get the description for a phase."""
    info = PHASE_INFO.get(phase)
    return info.description if info else ""


def get_sub_phase_description(sub_phase: str) -> str:
    """Get the description for a sub-phase."""
    info = SUB_PHASE_INFO.get(sub_phase)
    return info.description if info else ""


# Phase order for progress calculation (0-100% mapping)
PHASE_ORDER = [
    ScraperPhase.INITIALIZATION.value,
    ScraperPhase.DISCOVERY.value,
    ScraperPhase.NAVIGATION.value,
    ScraperPhase.EXTRACTION.value,
    ScraperPhase.PROCESSING.value,
    ScraperPhase.PERSISTENCE.value,
    ScraperPhase.COMPLETION.value,
]

# Weight of each phase for overall progress calculation
PHASE_WEIGHTS = {
    ScraperPhase.INITIALIZATION.value: 5,   # 5%
    ScraperPhase.DISCOVERY.value: 10,        # 10%
    ScraperPhase.NAVIGATION.value: 20,       # 20%
    ScraperPhase.EXTRACTION.value: 35,       # 35%
    ScraperPhase.PROCESSING.value: 15,       # 15%
    ScraperPhase.PERSISTENCE.value: 10,      # 10%
    ScraperPhase.COMPLETION.value: 5,        # 5%
}


def calculate_overall_progress(phase: str, phase_progress: int) -> int:
    """
    Calculate overall progress percentage based on current phase and phase progress.
 
    Args:
    phase: Current phase name
    phase_progress: Progress within current phase (0-100)
 
    Returns:
    Overall progress percentage (0-100)
    """
    if phase not in PHASE_ORDER:
        return 0
    
    phase_index = PHASE_ORDER.index(phase)
    
    # Calculate completed phases percentage
    completed_percentage = sum(PHASE_WEIGHTS[p] for p in PHASE_ORDER[:phase_index])
    
    # Add current phase contribution
    current_phase_weight = PHASE_WEIGHTS.get(phase, 0)
    current_contribution = (phase_progress / 100) * current_phase_weight
    
    return int(completed_percentage + current_contribution)
