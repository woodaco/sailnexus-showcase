"""
Progress Tracker

This module provides a class for tracking scraping progress, calculating timing,
and building detailed progress events. It maintains state throughout a scraping
run and provides consistent progress reporting.
"""

import time
from datetime import datetime, timezone
from typing import Optional, Callable, Awaitable, Dict, List
from dataclasses import dataclass
import logging

from models.scraper_phases import (
    ScraperPhase,
    CompletionSubPhase,
    get_phase_display_name,
    get_sub_phase_display_name,
    calculate_overall_progress,
)
from models.progress_events import (
    DetailedProgressEvent,
    BrowserStateInfo,
    DiscoveryStats,
)

logger = logging.getLogger(__name__)


@dataclass
class PhaseTimingData:
    """Timing data for a single phase."""
    start_time: float = 0.0
    end_time: float = 0.0
    elapsed_ms: int = 0
    items_at_start: int = 0
    items_at_end: int = 0


class ProgressTracker:
    """
    Tracks scraping progress and builds detailed progress events.
 
    This class maintains state throughout a scraping run, including:
    - Current phase and sub-phase
    - Timing data per phase
    - Item counts
    - Resource usage
    - Quality metrics
 
    It provides methods to report progress at each phase transition
    and calculates estimates for remaining time.
    """
    
    def __init__(
        self,
        run_id: int,
        scraper_id: int,
        report_callback: Optional[Callable[[DetailedProgressEvent], Awaitable[None]]] = None,
        report_interval_ms: int = 500
    ):
        """
        Initialize the progress tracker.
 
        Args:
        run_id: The scraper run ID
        scraper_id: The scraper configuration ID
        report_callback: Async callback to send progress events
        report_interval_ms: Minimum interval between progress reports
        """
        self.run_id = run_id
        self.scraper_id = scraper_id
        self.report_callback = report_callback
        self.report_interval_ms = report_interval_ms
        
        # Timing
        self._start_time = time.time()
        self._last_report_time = 0.0
        self._phase_start_time = 0.0
        self._phase_timings: Dict[str, PhaseTimingData] = {}
        
        # Current state
        self._current_phase = ScraperPhase.INITIALIZATION.value
        self._current_sub_phase = ""
        self._phase_progress = 0
        
        # Item counters
        self._items_found = 0
        self._items_processed = 0
        self._items_successful = 0
        self._items_failed = 0
        self._items_skipped = 0
        
        # Activity tracking
        self._current_url = ""
        self._current_action = ""
        self._current_element = ""
        
        # Resource tracking
        self._pages_loaded = 0
        self._bytes_downloaded = 0
        self._requests_made = 0
        self._errors_encountered = 0
        
        # Quality tracking
        self._quality_scores: List[float] = []
        self._confidence_scores: List[float] = []
        
        # Optional detailed data
        self._browser_state: Optional[BrowserStateInfo] = None
        self._discovery_stats: Optional[DiscoveryStats] = None
        
        # Estimate calculation
        self._estimated_total_items: int = 0
        
        logger.info(f"[ProgressTracker] Initialized for run {run_id}, scraper {scraper_id}")
    
    # Phase Management
    
    async def start_phase(
        self,
        phase: str,
        sub_phase: str = "",
        action: str = ""
    ) -> None:
        """
        Start a new phase or sub-phase.
 
        Args:
        phase: The phase to start
        sub_phase: Optional sub-phase within the phase
        action: Description of what's starting
        """
        now = time.time()
        
        # Record end of previous phase
        if self._current_phase and self._current_phase in self._phase_timings:
            timing = self._phase_timings[self._current_phase]
            timing.end_time = now
            timing.elapsed_ms = int((now - timing.start_time) * 1000)
            timing.items_at_end = self._items_processed
        
        # Start new phase
        self._current_phase = phase
        self._current_sub_phase = sub_phase
        self._phase_start_time = now
        self._phase_progress = 0
        
        # Initialize timing for new phase
        self._phase_timings[phase] = PhaseTimingData(
            start_time=now,
            items_at_start=self._items_processed
        )
        
        # Set action
        if action:
            self._current_action = action
        else:
            display_name = get_phase_display_name(phase)
            self._current_action = f"Starting {display_name}"
        
        logger.info(f"[ProgressTracker] Phase: {phase}, SubPhase: {sub_phase}, Action: {self._current_action}")
        
        # Report progress
        await self._report_progress()
    
    async def update_sub_phase(
        self,
        sub_phase: str,
        action: str = "",
        progress: int = -1
    ) -> None:
        """
        Update the current sub-phase without changing the main phase.
 
        Args:
        sub_phase: The new sub-phase
        action: Optional action description
        progress: Optional phase progress (0-100), -1 to keep current
        """
        self._current_sub_phase = sub_phase
        
        if action:
            self._current_action = action
        else:
            self._current_action = get_sub_phase_display_name(sub_phase)
        
        if progress >= 0:
            self._phase_progress = min(100, max(0, progress))
        
        await self._report_progress()
    
    async def update_progress(
        self,
        phase_progress: int,
        action: str = "",
        current_url: str = "",
        current_element: str = ""
    ) -> None:
        """
        Update progress within the current phase.
 
        Args:
        phase_progress: Progress within current phase (0-100)
        action: Optional action description
        current_url: Optional URL being processed
        current_element: Optional CSS selector or element
        """
        self._phase_progress = min(100, max(0, phase_progress))
        
        if action:
            self._current_action = action
        if current_url:
            self._current_url = current_url
        if current_element:
            self._current_element = current_element
        
        await self._report_progress()
    
    # Item Tracking
    
    async def item_found(self, count: int = 1) -> None:
        """Record items found."""
        self._items_found += count
        await self._maybe_report()
    
    async def item_processed(
        self,
        success: bool = True,
        quality_score: float = 0.0,
        confidence: float = 0.0
    ) -> None:
        """
        Record an item as processed.
 
        Args:
        success: Whether processing succeeded
        quality_score: Quality score (0-1)
        confidence: Extraction confidence (0-1)
        """
        self._items_processed += 1
        
        if success:
            self._items_successful += 1
        else:
            self._items_failed += 1
        
        if quality_score > 0:
            self._quality_scores.append(quality_score)
        if confidence > 0:
            self._confidence_scores.append(confidence)
        
        await self._maybe_report()
    
    async def item_skipped(self, count: int = 1) -> None:
        """Record items skipped."""
        self._items_skipped += count
        await self._maybe_report()
    
    def set_estimated_total(self, total: int) -> None:
        """Set expected total items for progress estimation."""
        self._estimated_total_items = total
    
    # Activity Tracking
    
    async def set_current_activity(
        self,
        action: str,
        url: str = "",
        element: str = ""
    ) -> None:
        """
        Set current activity for real-time display.
 
        Args:
        action: What the scraper is doing
        url: URL being processed
        element: CSS selector or element description
        """
        self._current_action = action
        if url:
            self._current_url = url
        if element:
            self._current_element = element
        
        await self._maybe_report()
    
    # Resource Tracking
    
    async def page_loaded(self, bytes_size: int = 0) -> None:
        """Record a page load."""
        self._pages_loaded += 1
        self._bytes_downloaded += bytes_size
        self._requests_made += 1
        await self._maybe_report()
    
    async def request_made(self, bytes_size: int = 0) -> None:
        """Record an HTTP request."""
        self._requests_made += 1
        self._bytes_downloaded += bytes_size
    
    async def error_occurred(self, error_msg: str = "") -> None:
        """Record an error."""
        self._errors_encountered += 1
        if error_msg:
            logger.warning(f"[ProgressTracker] Error: {error_msg}")
        await self._maybe_report()
    
    # Detailed State
    
    def update_browser_state(self, state: BrowserStateInfo) -> None:
        """Update browser state information."""
        self._browser_state = state
    
    def update_discovery_stats(self, stats: DiscoveryStats) -> None:
        """Update discovery statistics."""
        self._discovery_stats = stats
    
    # Completion
    
    async def complete(self, success: bool = True) -> DetailedProgressEvent:
        """
        Mark the scraping run as complete.
 
        Args:
        success: Whether the run completed successfully
 
        Returns:
        Final progress event
        """
        if success:
            await self.start_phase(
                ScraperPhase.COMPLETION.value,
                CompletionSubPhase.FINALIZING.value,
                "Scraping complete"
            )
        
        self._phase_progress = 100
        event = self._build_event()
        
        if self.report_callback:
            await self.report_callback(event)
        
        return event
    
    # Internal Methods
    
    async def _report_progress(self) -> None:
        """Report progress immediately."""
        self._last_report_time = time.time()
        
        event = self._build_event()
        
        if self.report_callback:
            try:
                await self.report_callback(event)
            except Exception as e:
                logger.error(f"[ProgressTracker] Failed to report progress: {e}")
    
    async def _maybe_report(self) -> None:
        """Report progress if enough time has passed since last report."""
        now = time.time()
        elapsed_since_last = (now - self._last_report_time) * 1000
        
        if elapsed_since_last >= self.report_interval_ms:
            await self._report_progress()
    
    def _build_event(self) -> DetailedProgressEvent:
        """Build a DetailedProgressEvent from current state."""
        now = time.time()
        
        # Calculate timing
        total_elapsed_ms = int((now - self._start_time) * 1000)
        phase_elapsed_ms = int((now - self._phase_start_time) * 1000)
        
        # Calculate estimated remaining
        estimated_remaining = self._calculate_estimated_remaining()
        
        # Calculate quality averages
        avg_quality = (
            sum(self._quality_scores) / len(self._quality_scores)
            if self._quality_scores else 0.0
        )
        avg_confidence = (
            sum(self._confidence_scores) / len(self._confidence_scores)
            if self._confidence_scores else 0.0
        )
        
        # Build event
        event = DetailedProgressEvent(
            run_id=self.run_id,
            scraper_id=self.scraper_id,
            timestamp=datetime.now(timezone.utc).isoformat(),
            
            # Phase
            phase=self._current_phase,
            sub_phase=self._current_sub_phase,
            phase_display_name=get_phase_display_name(self._current_phase),
            sub_phase_display_name=get_sub_phase_display_name(self._current_sub_phase) if self._current_sub_phase else "",
            
            # Progress
            progress_percentage=calculate_overall_progress(self._current_phase, self._phase_progress),
            phase_progress=self._phase_progress,
            
            # Items
            items_found=self._items_found,
            items_processed=self._items_processed,
            items_successful=self._items_successful,
            items_failed=self._items_failed,
            items_skipped=self._items_skipped,
            
            # Activity
            current_url=self._current_url,
            current_action=self._current_action,
            current_element=self._current_element,
            
            # Timing
            phase_start_time=datetime.fromtimestamp(self._phase_start_time).isoformat() if self._phase_start_time else "",
            phase_elapsed_ms=phase_elapsed_ms,
            estimated_remaining_ms=estimated_remaining,
            total_elapsed_ms=total_elapsed_ms,
            
            # Quality
            average_quality_score=avg_quality,
            extraction_confidence=avg_confidence,
            
            # Resources
            pages_loaded=self._pages_loaded,
            bytes_downloaded=self._bytes_downloaded,
            requests_made=self._requests_made,
            errors_encountered=self._errors_encountered,
            
            # Optional
            browser_state=self._browser_state,
            discovery_stats=self._discovery_stats
        )
        
        return event
    
    def _calculate_estimated_remaining(self) -> Optional[int]:
        """Calculate estimated remaining time in milliseconds."""
        if self._items_processed == 0 or self._estimated_total_items == 0:
            return None
        
        if self._items_processed >= self._estimated_total_items:
            return 0
        
        elapsed_ms = (time.time() - self._start_time) * 1000
        items_remaining = self._estimated_total_items - self._items_processed
        
        # Calculate rate
        ms_per_item = elapsed_ms / self._items_processed
        
        # Estimate remaining
        estimated_remaining = int(items_remaining * ms_per_item)
        
        return estimated_remaining
    
    # Properties
    
    @property
    def current_phase(self) -> str:
        """Get current phase."""
        return self._current_phase
    
    @property
    def current_sub_phase(self) -> str:
        """Get current sub-phase."""
        return self._current_sub_phase
    
    @property
    def items_found(self) -> int:
        """Get items found count."""
        return self._items_found
    
    @property
    def items_processed(self) -> int:
        """Get items processed count."""
        return self._items_processed
    
    @property
    def elapsed_seconds(self) -> float:
        """Get elapsed time in seconds."""
        return time.time() - self._start_time
