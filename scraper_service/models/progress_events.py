"""
Progress Event Data Classes

This module defines the data structures for detailed progress reporting
throughout the scraping pipeline. These events are sent to ASP.NET for
real-time visibility into scraper operations.
"""

from dataclasses import dataclass, field
from datetime import datetime, timezone
from typing import Optional, Dict, Any
from .scraper_phases import (
    ScraperPhase,
    get_phase_display_name,
    get_sub_phase_display_name,
    calculate_overall_progress
)


@dataclass
class BrowserStateInfo:
    """Browser state for visual debugging and monitoring."""
    page_title: str = ""
    page_url: str = ""
    viewport_width: int = 0
    viewport_height: int = 0
    scroll_position: int = 0
    page_height: int = 0
    network_status: str = "idle"  # "idle", "loading", "waiting"
    pending_requests: int = 0
    memory_usage_mb: float = 0.0
    
    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for JSON serialization."""
        return {
            "pageTitle": self.page_title,
            "pageUrl": self.page_url,
            "viewportWidth": self.viewport_width,
            "viewportHeight": self.viewport_height,
            "scrollPosition": self.scroll_position,
            "pageHeight": self.page_height,
            "networkStatus": self.network_status,
            "pendingRequests": self.pending_requests,
            "memoryUsageMb": self.memory_usage_mb
        }


@dataclass
class DiscoveryStats:
    """URL discovery phase statistics."""
    total_urls_discovered: int = 0
    sailboat_urls_identified: int = 0
    listing_pages_found: int = 0
    detail_pages_found: int = 0
    duplicates_avoided: int = 0
    urls_in_queue: int = 0
    urls_processed: int = 0
    
    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for JSON serialization."""
        return {
            "totalUrlsDiscovered": self.total_urls_discovered,
            "sailboatUrlsIdentified": self.sailboat_urls_identified,
            "listingPagesFound": self.listing_pages_found,
            "detailPagesFound": self.detail_pages_found,
            "duplicatesAvoided": self.duplicates_avoided,
            "urlsInQueue": self.urls_in_queue,
            "urlsProcessed": self.urls_processed
        }


@dataclass
class DetailedProgressEvent:
    """
    Complete progress event with all visibility data.
 
    This is the primary data structure sent from Python to ASP.NET
    for real-time scraper progress reporting.
    """
    
    # Required identification
    run_id: int = 0
    scraper_id: int = 0
    timestamp: str = field(default_factory=lambda: datetime.now(timezone.utc).isoformat())
    
    # Phase information (CRITICAL - eliminates "unknown")
    phase: str = ScraperPhase.INITIALIZATION.value
    sub_phase: str = ""
    phase_display_name: str = ""
    sub_phase_display_name: str = ""
    
    # Progress metrics
    progress_percentage: int = 0      # 0-100 overall
    phase_progress: int = 0           # 0-100 within current phase
    
    # Item metrics
    items_found: int = 0
    items_processed: int = 0
    items_successful: int = 0
    items_failed: int = 0
    items_skipped: int = 0
    
    # Current activity (for real-time display)
    current_url: str = ""
    current_action: str = ""           # "Extracting price from listing #42"
    current_element: str = ""          # CSS selector or element description
    
    # Timing data
    phase_start_time: str = ""
    phase_elapsed_ms: int = 0
    estimated_remaining_ms: Optional[int] = None
    total_elapsed_ms: int = 0
    
    # Quality metrics
    average_quality_score: float = 0.0
    extraction_confidence: float = 0.0
    
    # Resource usage
    pages_loaded: int = 0
    bytes_downloaded: int = 0
    requests_made: int = 0
    errors_encountered: int = 0
    
    # Optional detailed data
    browser_state: Optional[BrowserStateInfo] = None
    discovery_stats: Optional[DiscoveryStats] = None
    
    # Additional metadata
    metadata: Optional[Dict[str, Any]] = None
    
    def __post_init__(self):
        """Set display names if not provided."""
        if not self.phase_display_name and self.phase:
            self.phase_display_name = get_phase_display_name(self.phase)
        if not self.sub_phase_display_name and self.sub_phase:
            self.sub_phase_display_name = get_sub_phase_display_name(self.sub_phase)
    
    def calculate_overall_progress(self) -> int:
        """Calculate and update overall progress percentage."""
        self.progress_percentage = calculate_overall_progress(self.phase, self.phase_progress)
        return self.progress_percentage
    
    def to_api_payload(self) -> Dict[str, Any]:
        """
        Convert to API payload format for sending to ASP.NET.
        Uses camelCase keys to match ASP.NET conventions.
        """
        payload = {
            "runId": self.run_id,
            "scraperId": self.scraper_id,
            "timestamp": self.timestamp,
            
            # Phase info
            "phase": self.phase,
            "subPhase": self.sub_phase,
            "phaseDisplayName": self.phase_display_name,
            "subPhaseDisplayName": self.sub_phase_display_name,
            
            # Progress
            "progressPercentage": self.progress_percentage,
            "phaseProgress": self.phase_progress,
            
            # Items
            "itemsFound": self.items_found,
            "itemsProcessed": self.items_processed,
            "itemsSuccessful": self.items_successful,
            "itemsFailed": self.items_failed,
            "itemsSkipped": self.items_skipped,
            
            # Current activity
            "currentUrl": self.current_url,
            "currentAction": self.current_action,
            "currentElement": self.current_element,
            
            # Timing
            "phaseStartTime": self.phase_start_time,
            "phaseElapsedMs": self.phase_elapsed_ms,
            "estimatedRemainingMs": self.estimated_remaining_ms,
            "totalElapsedMs": self.total_elapsed_ms,
            
            # Quality
            "averageQualityScore": self.average_quality_score,
            "extractionConfidence": self.extraction_confidence,
            
            # Resources
            "pagesLoaded": self.pages_loaded,
            "bytesDownloaded": self.bytes_downloaded,
            "requestsMade": self.requests_made,
            "errorsEncountered": self.errors_encountered,
            
            # Optional data
            "browserState": self.browser_state.to_dict() if self.browser_state else None,
            "discoveryStats": self.discovery_stats.to_dict() if self.discovery_stats else None,
            "metadata": self.metadata
        }
        
        return payload
    
    def to_progress_dict(self) -> Dict[str, Any]:
        """
        Convert to Progress dictionary format for ASP.NET's FromDictionary method.
        Uses snake_case keys to match ASP.NET's expected format.
        """
        return {
            "phase": self.phase,
            "sub_phase": self.sub_phase,
            "phase_display_name": self.phase_display_name,
            "sub_phase_display_name": self.sub_phase_display_name,
            "progress_percentage": self.progress_percentage,
            "phase_progress": self.phase_progress,
            "items_found": self.items_found,
            "items_processed": self.items_processed,
            "items_successful": self.items_successful,
            "items_failed": self.items_failed,
            "current_url": self.current_url,
            "current_action": self.current_action,
            "current_element": self.current_element,
            "phase_elapsed_ms": self.phase_elapsed_ms,
            "estimated_remaining_ms": self.estimated_remaining_ms,
            "total_elapsed_ms": self.total_elapsed_ms,
            "average_quality_score": self.average_quality_score,
            "extraction_confidence": self.extraction_confidence,
            "pages_loaded": self.pages_loaded,
            "bytes_downloaded": self.bytes_downloaded,
            "requests_made": self.requests_made,
            "errors_encountered": self.errors_encountered,
            "browser_state": self.browser_state.to_dict() if self.browser_state else None,
            "discovery_stats": self.discovery_stats.to_dict() if self.discovery_stats else None
        }


@dataclass
class ProgressEventBuilder:
    """
    Builder for creating DetailedProgressEvent instances.
    Provides a fluent interface for constructing progress events.
    """
    _event: DetailedProgressEvent = field(default_factory=DetailedProgressEvent)
    
    def for_run(self, run_id: int, scraper_id: int) -> 'ProgressEventBuilder':
        """Set run and scraper identifiers."""
        self._event.run_id = run_id
        self._event.scraper_id = scraper_id
        return self
    
    def at_phase(self, phase: str, sub_phase: str = "") -> 'ProgressEventBuilder':
        """Set current phase and sub-phase."""
        self._event.phase = phase
        self._event.sub_phase = sub_phase
        self._event.phase_display_name = get_phase_display_name(phase)
        self._event.sub_phase_display_name = get_sub_phase_display_name(sub_phase) if sub_phase else ""
        return self
    
    def with_progress(self, phase_progress: int) -> 'ProgressEventBuilder':
        """Set phase progress and calculate overall progress."""
        self._event.phase_progress = phase_progress
        self._event.calculate_overall_progress()
        return self
    
    def with_items(
        self,
        found: int = 0,
        processed: int = 0,
        successful: int = 0,
        failed: int = 0,
        skipped: int = 0
    ) -> 'ProgressEventBuilder':
        """Set item counts."""
        self._event.items_found = found
        self._event.items_processed = processed
        self._event.items_successful = successful
        self._event.items_failed = failed
        self._event.items_skipped = skipped
        return self
    
    def with_activity(
        self,
        action: str,
        url: str = "",
        element: str = ""
    ) -> 'ProgressEventBuilder':
        """Set current activity information."""
        self._event.current_action = action
        self._event.current_url = url
        self._event.current_element = element
        return self
    
    def with_timing(
        self,
        phase_elapsed_ms: int,
        total_elapsed_ms: int,
        estimated_remaining_ms: Optional[int] = None
    ) -> 'ProgressEventBuilder':
        """Set timing information."""
        self._event.phase_elapsed_ms = phase_elapsed_ms
        self._event.total_elapsed_ms = total_elapsed_ms
        self._event.estimated_remaining_ms = estimated_remaining_ms
        return self
    
    def with_quality(
        self,
        quality_score: float,
        confidence: float = 0.0
    ) -> 'ProgressEventBuilder':
        """Set quality metrics."""
        self._event.average_quality_score = quality_score
        self._event.extraction_confidence = confidence
        return self
    
    def with_resources(
        self,
        pages: int = 0,
        bytes_downloaded: int = 0,
        requests: int = 0,
        errors: int = 0
    ) -> 'ProgressEventBuilder':
        """Set resource usage."""
        self._event.pages_loaded = pages
        self._event.bytes_downloaded = bytes_downloaded
        self._event.requests_made = requests
        self._event.errors_encountered = errors
        return self
    
    def with_browser_state(self, browser_state: BrowserStateInfo) -> 'ProgressEventBuilder':
        """Set browser state information."""
        self._event.browser_state = browser_state
        return self
    
    def with_discovery_stats(self, stats: DiscoveryStats) -> 'ProgressEventBuilder':
        """Set discovery statistics."""
        self._event.discovery_stats = stats
        return self
    
    def build(self) -> DetailedProgressEvent:
        """Build and return the progress event."""
        self._event.timestamp = datetime.now(timezone.utc).isoformat()
        return self._event
    
    def reset(self) -> 'ProgressEventBuilder':
        """Reset builder for reuse."""
        self._event = DetailedProgressEvent()
        return self
