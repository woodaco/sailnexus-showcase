"""
Tests for the Progress Tracker module.

These tests verify progress tracking functionality including phase timing,
item counting, progress calculation, state transitions, and edge cases.
"""

import pytest
import asyncio
import sys
import os
import time
from unittest.mock import AsyncMock

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from engines.progress_tracker import ProgressTracker, PhaseTimingData
from models.scraper_phases import (
    ScraperPhase,
    InitializationSubPhase,
    DiscoverySubPhase,
    ExtractionSubPhase,
    ProcessingSubPhase,
    PersistenceSubPhase,
)
from models.progress_events import (
    DetailedProgressEvent,
    BrowserStateInfo,
    DiscoveryStats,
)


class TestPhaseTimingData:
    """Tests for PhaseTimingData dataclass."""

    def test_default_values(self):
        """Test PhaseTimingData initializes with default values."""
        timing = PhaseTimingData()

        assert timing.start_time == 0.0
        assert timing.end_time == 0.0
        assert timing.elapsed_ms == 0
        assert timing.items_at_start == 0
        assert timing.items_at_end == 0

    def test_custom_values(self):
        """Test PhaseTimingData with custom values."""
        timing = PhaseTimingData(
            start_time=1000.0,
            end_time=2000.0,
            elapsed_ms=1000,
            items_at_start=5,
            items_at_end=15
        )

        assert timing.start_time == 1000.0
        assert timing.end_time == 2000.0
        assert timing.elapsed_ms == 1000
        assert timing.items_at_start == 5
        assert timing.items_at_end == 15


class TestProgressTrackerInitialization:
    """Tests for ProgressTracker initialization."""

    def test_basic_initialization(self):
        """Test ProgressTracker initializes with basic parameters."""
        tracker = ProgressTracker(run_id=1, scraper_id=10)

        assert tracker.run_id == 1
        assert tracker.scraper_id == 10
        assert tracker.report_callback is None
        assert tracker.report_interval_ms == 500

    def test_initialization_with_callback(self):
        """Test ProgressTracker initializes with callback."""
        callback = AsyncMock()
        tracker = ProgressTracker(
            run_id=1,
            scraper_id=10,
            report_callback=callback,
            report_interval_ms=1000
        )

        assert tracker.report_callback is callback
        assert tracker.report_interval_ms == 1000

    def test_initial_state(self):
        """Test ProgressTracker initializes with correct initial state."""
        tracker = ProgressTracker(run_id=1, scraper_id=10)

        assert tracker._current_phase == ScraperPhase.INITIALIZATION.value
        assert tracker._current_sub_phase == ""
        assert tracker._phase_progress == 0
        assert tracker._items_found == 0
        assert tracker._items_processed == 0
        assert tracker._items_successful == 0
        assert tracker._items_failed == 0
        assert tracker._items_skipped == 0

    def test_initial_resource_tracking(self):
        """Test ProgressTracker initializes resource tracking correctly."""
        tracker = ProgressTracker(run_id=1, scraper_id=10)

        assert tracker._pages_loaded == 0
        assert tracker._bytes_downloaded == 0
        assert tracker._requests_made == 0
        assert tracker._errors_encountered == 0

    def test_initial_quality_tracking(self):
        """Test ProgressTracker initializes quality tracking correctly."""
        tracker = ProgressTracker(run_id=1, scraper_id=10)

        assert tracker._quality_scores == []
        assert tracker._confidence_scores == []
        assert tracker._browser_state is None
        assert tracker._discovery_stats is None


class TestPhaseManagement:
    """Tests for phase management functionality."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    @pytest.mark.asyncio
    async def test_start_phase(self, tracker):
        """Test starting a new phase."""
        await tracker.start_phase(
            ScraperPhase.DISCOVERY.value,
            DiscoverySubPhase.DISCOVERING_URLS.value,
            "Discovering listing URLs"
        )

        assert tracker._current_phase == ScraperPhase.DISCOVERY.value
        assert tracker._current_sub_phase == DiscoverySubPhase.DISCOVERING_URLS.value
        assert tracker._current_action == "Discovering listing URLs"
        assert tracker._phase_progress == 0

    @pytest.mark.asyncio
    async def test_start_phase_creates_timing_data(self, tracker):
        """Test that starting a phase creates timing data."""
        await tracker.start_phase(ScraperPhase.EXTRACTION.value)

        assert ScraperPhase.EXTRACTION.value in tracker._phase_timings
        timing = tracker._phase_timings[ScraperPhase.EXTRACTION.value]
        assert timing.start_time > 0

    @pytest.mark.asyncio
    async def test_start_phase_default_action(self, tracker):
        """Test starting a phase without explicit action sets default."""
        await tracker.start_phase(ScraperPhase.NAVIGATION.value)

        # Should set a default action based on phase display name
        assert "Starting" in tracker._current_action or "Navigating" in tracker._current_action

    @pytest.mark.asyncio
    async def test_phase_transition_records_previous_timing(self, tracker):
        """Test that transitioning phases records previous phase timing."""
        await tracker.start_phase(ScraperPhase.INITIALIZATION.value)

        # Process some items to have data
        await tracker.item_processed(success=True)
        await tracker.item_processed(success=True)

        # Small delay to ensure timing
        await asyncio.sleep(0.01)

        await tracker.start_phase(ScraperPhase.DISCOVERY.value)

        # Check previous phase timing was recorded
        assert ScraperPhase.INITIALIZATION.value in tracker._phase_timings
        timing = tracker._phase_timings[ScraperPhase.INITIALIZATION.value]
        assert timing.end_time > timing.start_time
        assert timing.elapsed_ms >= 0

    @pytest.mark.asyncio
    async def test_update_sub_phase(self, tracker):
        """Test updating sub-phase within current phase."""
        await tracker.start_phase(ScraperPhase.EXTRACTION.value)
        await tracker.update_sub_phase(
            ExtractionSubPhase.EXTRACTING_TEXT.value,
            "Extracting boat details"
        )

        assert tracker._current_sub_phase == ExtractionSubPhase.EXTRACTING_TEXT.value
        assert tracker._current_action == "Extracting boat details"

    @pytest.mark.asyncio
    async def test_update_sub_phase_with_progress(self, tracker):
        """Test updating sub-phase with explicit progress."""
        await tracker.start_phase(ScraperPhase.EXTRACTION.value)
        await tracker.update_sub_phase(
            ExtractionSubPhase.EXTRACTING_IMAGES.value,
            progress=50
        )

        assert tracker._phase_progress == 50

    @pytest.mark.asyncio
    async def test_update_progress(self, tracker):
        """Test updating progress within current phase."""
        await tracker.start_phase(ScraperPhase.NAVIGATION.value)
        await tracker.update_progress(
            phase_progress=75,
            action="Loading page 15 of 20",
            current_url="https://example.com/boats/15",
            current_element=".boat-listing"
        )

        assert tracker._phase_progress == 75
        assert tracker._current_action == "Loading page 15 of 20"
        assert tracker._current_url == "https://example.com/boats/15"
        assert tracker._current_element == ".boat-listing"

    @pytest.mark.asyncio
    async def test_update_progress_clamps_values(self, tracker):
        """Test that progress values are clamped to 0-100."""
        await tracker.start_phase(ScraperPhase.EXTRACTION.value)

        # Test clamping over 100
        await tracker.update_progress(phase_progress=150)
        assert tracker._phase_progress == 100

        # Test clamping below 0
        await tracker.update_progress(phase_progress=-10)
        assert tracker._phase_progress == 0


class TestItemTracking:
    """Tests for item tracking functionality."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    @pytest.mark.asyncio
    async def test_item_found(self, tracker):
        """Test recording items found."""
        await tracker.item_found(5)
        assert tracker._items_found == 5

        await tracker.item_found(3)
        assert tracker._items_found == 8

    @pytest.mark.asyncio
    async def test_item_found_default_count(self, tracker):
        """Test item_found with default count of 1."""
        await tracker.item_found()
        assert tracker._items_found == 1

    @pytest.mark.asyncio
    async def test_item_processed_success(self, tracker):
        """Test recording successful item processing."""
        await tracker.item_processed(success=True)

        assert tracker._items_processed == 1
        assert tracker._items_successful == 1
        assert tracker._items_failed == 0

    @pytest.mark.asyncio
    async def test_item_processed_failure(self, tracker):
        """Test recording failed item processing."""
        await tracker.item_processed(success=False)

        assert tracker._items_processed == 1
        assert tracker._items_successful == 0
        assert tracker._items_failed == 1

    @pytest.mark.asyncio
    async def test_item_processed_with_quality_scores(self, tracker):
        """Test recording quality scores with item processing."""
        await tracker.item_processed(
            success=True,
            quality_score=0.85,
            confidence=0.92
        )

        assert 0.85 in tracker._quality_scores
        assert 0.92 in tracker._confidence_scores

    @pytest.mark.asyncio
    async def test_item_processed_zero_scores_not_recorded(self, tracker):
        """Test that zero quality scores are not recorded."""
        await tracker.item_processed(
            success=True,
            quality_score=0.0,
            confidence=0.0
        )

        assert len(tracker._quality_scores) == 0
        assert len(tracker._confidence_scores) == 0

    @pytest.mark.asyncio
    async def test_item_skipped(self, tracker):
        """Test recording skipped items."""
        await tracker.item_skipped(10)
        assert tracker._items_skipped == 10

        await tracker.item_skipped(5)
        assert tracker._items_skipped == 15

    def test_set_estimated_total(self, tracker):
        """Test setting estimated total items."""
        tracker.set_estimated_total(100)
        assert tracker._estimated_total_items == 100


class TestActivityTracking:
    """Tests for activity tracking functionality."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    @pytest.mark.asyncio
    async def test_set_current_activity(self, tracker):
        """Test setting current activity."""
        await tracker.set_current_activity(
            action="Extracting boat specifications",
            url="https://example.com/boats/123",
            element=".spec-table"
        )

        assert tracker._current_action == "Extracting boat specifications"
        assert tracker._current_url == "https://example.com/boats/123"
        assert tracker._current_element == ".spec-table"

    @pytest.mark.asyncio
    async def test_set_current_activity_partial_update(self, tracker):
        """Test setting current activity with partial update."""
        tracker._current_url = "https://example.com/old"
        tracker._current_element = ".old-element"

        await tracker.set_current_activity(action="New action")

        assert tracker._current_action == "New action"
        # URL and element should remain unchanged
        assert tracker._current_url == "https://example.com/old"
        assert tracker._current_element == ".old-element"


class TestResourceTracking:
    """Tests for resource tracking functionality."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    @pytest.mark.asyncio
    async def test_page_loaded(self, tracker):
        """Test recording page load."""
        await tracker.page_loaded(bytes_size=50000)

        assert tracker._pages_loaded == 1
        assert tracker._bytes_downloaded == 50000
        assert tracker._requests_made == 1

    @pytest.mark.asyncio
    async def test_page_loaded_accumulates(self, tracker):
        """Test page load tracking accumulates."""
        await tracker.page_loaded(bytes_size=10000)
        await tracker.page_loaded(bytes_size=20000)
        await tracker.page_loaded(bytes_size=15000)

        assert tracker._pages_loaded == 3
        assert tracker._bytes_downloaded == 45000
        assert tracker._requests_made == 3

    @pytest.mark.asyncio
    async def test_request_made(self, tracker):
        """Test recording HTTP request."""
        await tracker.request_made(bytes_size=5000)

        assert tracker._requests_made == 1
        assert tracker._bytes_downloaded == 5000

    @pytest.mark.asyncio
    async def test_error_occurred(self, tracker):
        """Test recording error."""
        await tracker.error_occurred("Connection timeout")

        assert tracker._errors_encountered == 1

    @pytest.mark.asyncio
    async def test_multiple_errors(self, tracker):
        """Test multiple error recording."""
        await tracker.error_occurred("Error 1")
        await tracker.error_occurred("Error 2")
        await tracker.error_occurred()  # No message

        assert tracker._errors_encountered == 3


class TestDetailedState:
    """Tests for detailed state management."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    def test_update_browser_state(self, tracker):
        """Test updating browser state."""
        browser_state = BrowserStateInfo(
            page_title="Boat Listing",
            page_url="https://example.com/boat/123",
            viewport_width=1920,
            viewport_height=1080,
            network_status="loading"
        )

        tracker.update_browser_state(browser_state)

        assert tracker._browser_state is browser_state
        assert tracker._browser_state.page_title == "Boat Listing"

    def test_update_discovery_stats(self, tracker):
        """Test updating discovery statistics."""
        stats = DiscoveryStats(
            total_urls_discovered=50,
            sailboat_urls_identified=35,
            listing_pages_found=5,
            detail_pages_found=30
        )

        tracker.update_discovery_stats(stats)

        assert tracker._discovery_stats is stats
        assert tracker._discovery_stats.total_urls_discovered == 50


class TestCompletion:
    """Tests for completion functionality."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    @pytest.mark.asyncio
    async def test_complete_success(self, tracker):
        """Test successful completion."""
        event = await tracker.complete(success=True)

        assert event is not None
        assert isinstance(event, DetailedProgressEvent)
        assert tracker._phase_progress == 100
        assert tracker._current_phase == ScraperPhase.COMPLETION.value

    @pytest.mark.asyncio
    async def test_complete_failure(self, tracker):
        """Test completion on failure (does not change to completion phase)."""
        await tracker.start_phase(ScraperPhase.EXTRACTION.value)
        event = await tracker.complete(success=False)

        assert event is not None
        assert tracker._phase_progress == 100
        # On failure, phase should remain as extraction
        assert tracker._current_phase == ScraperPhase.EXTRACTION.value

    @pytest.mark.asyncio
    async def test_complete_calls_callback(self):
        """Test completion calls the report callback."""
        callback = AsyncMock()
        tracker = ProgressTracker(run_id=1, scraper_id=10, report_callback=callback)

        await tracker.complete(success=True)

        callback.assert_called()
        call_args = callback.call_args[0]
        assert isinstance(call_args[0], DetailedProgressEvent)


class TestProgressCalculation:
    """Tests for progress calculation functionality."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    @pytest.mark.asyncio
    async def test_build_event_creates_valid_event(self, tracker):
        """Test that _build_event creates a valid DetailedProgressEvent."""
        await tracker.start_phase(ScraperPhase.EXTRACTION.value)
        await tracker.item_found(10)
        await tracker.item_processed(success=True, quality_score=0.9)

        event = tracker._build_event()

        assert isinstance(event, DetailedProgressEvent)
        assert event.run_id == 1
        assert event.scraper_id == 10
        assert event.phase == ScraperPhase.EXTRACTION.value
        assert event.items_found == 10
        assert event.items_processed == 1

    @pytest.mark.asyncio
    async def test_build_event_calculates_timing(self, tracker):
        """Test that timing is calculated correctly."""
        await tracker.start_phase(ScraperPhase.EXTRACTION.value)
        await asyncio.sleep(0.05)  # Small delay

        event = tracker._build_event()

        assert event.total_elapsed_ms > 0
        assert event.phase_elapsed_ms > 0

    @pytest.mark.asyncio
    async def test_build_event_calculates_quality_averages(self, tracker):
        """Test quality average calculation."""
        await tracker.item_processed(success=True, quality_score=0.8, confidence=0.9)
        await tracker.item_processed(success=True, quality_score=0.9, confidence=0.85)
        await tracker.item_processed(success=True, quality_score=0.7, confidence=0.95)

        event = tracker._build_event()

        # Average should be approximately (0.8 + 0.9 + 0.7) / 3 = 0.8
        assert abs(event.average_quality_score - 0.8) < 0.01
        # Average confidence should be approximately (0.9 + 0.85 + 0.95) / 3 = 0.9
        assert abs(event.extraction_confidence - 0.9) < 0.01

    @pytest.mark.asyncio
    async def test_build_event_handles_empty_quality_scores(self, tracker):
        """Test quality average with no scores."""
        event = tracker._build_event()

        assert event.average_quality_score == 0.0
        assert event.extraction_confidence == 0.0


class TestEstimatedRemaining:
    """Tests for estimated remaining time calculation."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    def test_estimated_remaining_no_items_processed(self, tracker):
        """Test estimated remaining with zero items processed."""
        tracker.set_estimated_total(100)

        remaining = tracker._calculate_estimated_remaining()

        assert remaining is None

    def test_estimated_remaining_no_total(self, tracker):
        """Test estimated remaining with zero estimated total."""
        tracker._items_processed = 10

        remaining = tracker._calculate_estimated_remaining()

        assert remaining is None

    def test_estimated_remaining_all_done(self, tracker):
        """Test estimated remaining when all items are processed."""
        tracker.set_estimated_total(10)
        tracker._items_processed = 10

        remaining = tracker._calculate_estimated_remaining()

        assert remaining == 0

    def test_estimated_remaining_calculation(self, tracker):
        """Test estimated remaining time calculation."""
        tracker.set_estimated_total(100)
        tracker._items_processed = 25
        # Simulate 1 second elapsed
        tracker._start_time = time.time() - 1.0

        remaining = tracker._calculate_estimated_remaining()

        # Should estimate ~3 seconds for remaining 75 items
        # (25 items in 1s = 40ms per item, 75 items * 40ms = 3000ms)
        assert remaining is not None
        assert remaining > 0


class TestProperties:
    """Tests for ProgressTracker properties."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    def test_current_phase_property(self, tracker):
        """Test current_phase property."""
        assert tracker.current_phase == ScraperPhase.INITIALIZATION.value

    @pytest.mark.asyncio
    async def test_current_phase_changes(self, tracker):
        """Test current_phase property reflects phase changes."""
        await tracker.start_phase(ScraperPhase.EXTRACTION.value)
        assert tracker.current_phase == ScraperPhase.EXTRACTION.value

    def test_current_sub_phase_property(self, tracker):
        """Test current_sub_phase property."""
        assert tracker.current_sub_phase == ""

    def test_items_found_property(self, tracker):
        """Test items_found property."""
        assert tracker.items_found == 0

    def test_items_processed_property(self, tracker):
        """Test items_processed property."""
        assert tracker.items_processed == 0

    def test_elapsed_seconds_property(self, tracker):
        """Test elapsed_seconds property."""
        elapsed = tracker.elapsed_seconds
        assert elapsed >= 0


class TestReportingThrottling:
    """Tests for progress reporting throttling."""

    @pytest.mark.asyncio
    async def test_report_interval_respected(self):
        """Test that report interval is respected."""
        callback = AsyncMock()
        tracker = ProgressTracker(
            run_id=1,
            scraper_id=10,
            report_callback=callback,
            report_interval_ms=100
        )

        # Reset last report time
        tracker._last_report_time = 0

        # First call should report (force by using _report_progress)
        await tracker._report_progress()
        assert callback.call_count == 1

        # Immediate _maybe_report should not trigger (within interval)
        await tracker._maybe_report()
        # Should still be 1 since interval hasn't passed
        assert callback.call_count == 1

    @pytest.mark.asyncio
    async def test_maybe_report_after_interval(self):
        """Test _maybe_report triggers after interval."""
        callback = AsyncMock()
        tracker = ProgressTracker(
            run_id=1,
            scraper_id=10,
            report_callback=callback,
            report_interval_ms=10  # Short interval for testing
        )

        # Set last report time to past
        tracker._last_report_time = time.time() - 0.1  # 100ms ago

        await tracker._maybe_report()

        callback.assert_called()


class TestCallbackErrorHandling:
    """Tests for callback error handling."""

    @pytest.mark.asyncio
    async def test_callback_error_does_not_crash(self):
        """Test that callback errors don't crash the tracker."""
        callback = AsyncMock(side_effect=Exception("Callback failed"))
        tracker = ProgressTracker(
            run_id=1,
            scraper_id=10,
            report_callback=callback
        )

        # Should not raise exception
        await tracker._report_progress()

        callback.assert_called()


class TestEdgeCases:
    """Tests for edge cases."""

    @pytest.fixture
    def tracker(self):
        """Create ProgressTracker instance for testing."""
        return ProgressTracker(run_id=1, scraper_id=10)

    @pytest.mark.asyncio
    async def test_zero_items_handling(self, tracker):
        """Test handling with zero items."""
        event = tracker._build_event()

        assert event.items_found == 0
        assert event.items_processed == 0
        assert event.items_successful == 0
        assert event.items_failed == 0
        assert event.items_skipped == 0

    @pytest.mark.asyncio
    async def test_rapid_updates(self, tracker):
        """Test handling rapid successive updates."""
        for i in range(100):
            await tracker.item_found(1)
            await tracker.item_processed(success=True, quality_score=0.8)

        assert tracker._items_found == 100
        assert tracker._items_processed == 100
        assert tracker._items_successful == 100

    @pytest.mark.asyncio
    async def test_large_byte_counts(self, tracker):
        """Test handling large byte counts."""
        large_size = 1_000_000_000  # 1 GB
        await tracker.page_loaded(bytes_size=large_size)
        await tracker.page_loaded(bytes_size=large_size)

        assert tracker._bytes_downloaded == 2_000_000_000

    @pytest.mark.asyncio
    async def test_negative_progress_clamped(self, tracker):
        """Test negative progress is clamped to 0."""
        await tracker.update_sub_phase(
            ExtractionSubPhase.EXTRACTING_TEXT.value,
            progress=-50
        )

        assert tracker._phase_progress == 0

    @pytest.mark.asyncio
    async def test_over_100_progress_clamped(self, tracker):
        """Test progress over 100 is clamped to 100."""
        await tracker.update_sub_phase(
            ExtractionSubPhase.EXTRACTING_TEXT.value,
            progress=200
        )

        assert tracker._phase_progress == 100

    @pytest.mark.asyncio
    async def test_all_phases_can_be_started(self, tracker):
        """Test all phases can be started sequentially."""
        phases = [
            ScraperPhase.INITIALIZATION,
            ScraperPhase.DISCOVERY,
            ScraperPhase.NAVIGATION,
            ScraperPhase.EXTRACTION,
            ScraperPhase.PROCESSING,
            ScraperPhase.PERSISTENCE,
            ScraperPhase.COMPLETION,
        ]

        for phase in phases:
            await tracker.start_phase(phase.value)
            assert tracker.current_phase == phase.value

    def test_tracker_with_zero_run_id(self):
        """Test tracker can be created with run_id of 0."""
        tracker = ProgressTracker(run_id=0, scraper_id=0)
        assert tracker.run_id == 0
        assert tracker.scraper_id == 0


class TestIntegrationScenarios:
    """Integration tests for complete scraping scenarios."""

    @pytest.mark.asyncio
    async def test_complete_scraping_workflow(self):
        """Test a complete scraping workflow from start to finish."""
        callback = AsyncMock()
        tracker = ProgressTracker(
            run_id=42,
            scraper_id=7,
            report_callback=callback,
            report_interval_ms=0  # No throttling for test
        )

        # Initialization
        await tracker.start_phase(
            ScraperPhase.INITIALIZATION.value,
            InitializationSubPhase.LOADING_CONFIGURATION.value
        )
        await tracker.update_progress(50)
        await tracker.update_sub_phase(
            InitializationSubPhase.INITIALIZING_BROWSER.value,
            progress=100
        )

        # Discovery
        await tracker.start_phase(
            ScraperPhase.DISCOVERY.value,
            DiscoverySubPhase.DISCOVERING_URLS.value
        )
        await tracker.item_found(25)
        tracker.set_estimated_total(25)

        # Navigation & Extraction
        await tracker.start_phase(ScraperPhase.NAVIGATION.value)

        for i in range(5):
            await tracker.page_loaded(bytes_size=50000)
            await tracker.start_phase(
                ScraperPhase.EXTRACTION.value,
                ExtractionSubPhase.EXTRACTING_TEXT.value
            )
            await tracker.item_processed(
                success=True,
                quality_score=0.85,
                confidence=0.9
            )

        # Processing
        await tracker.start_phase(
            ScraperPhase.PROCESSING.value,
            ProcessingSubPhase.NORMALIZING_DATA.value
        )

        # Persistence
        await tracker.start_phase(
            ScraperPhase.PERSISTENCE.value,
            PersistenceSubPhase.SENDING_TO_BACKEND.value
        )

        # Completion
        event = await tracker.complete(success=True)

        # Verify final state
        assert tracker.items_found == 25
        assert tracker.items_processed == 5
        assert tracker._pages_loaded == 5
        assert event.phase == ScraperPhase.COMPLETION.value
        assert event.progress_percentage > 0

    @pytest.mark.asyncio
    async def test_scraping_with_errors(self):
        """Test scraping workflow with errors."""
        tracker = ProgressTracker(run_id=1, scraper_id=1)

        await tracker.start_phase(ScraperPhase.EXTRACTION.value)

        # Process with some failures
        await tracker.item_processed(success=True)
        await tracker.item_processed(success=False)
        await tracker.error_occurred("Parse error")
        await tracker.item_processed(success=True)
        await tracker.item_processed(success=False)
        await tracker.error_occurred("Connection timeout")

        assert tracker._items_processed == 4
        assert tracker._items_successful == 2
        assert tracker._items_failed == 2
        assert tracker._errors_encountered == 2


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
