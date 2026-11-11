"""
Integration tests for the extraction pipeline.

Tests the Python side of:
- Feedback learning loop
- Cache invalidation
- Pipeline state management
- Configuration snapshot persistence
"""

import pytest
import json
import os
import sys
import tempfile
from unittest.mock import AsyncMock, MagicMock, patch
from datetime import datetime, timedelta, timezone
from pathlib import Path

# Ensure test mode and path setup
os.environ.setdefault("PYTHON_TEST_MODE", "true")
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


# Fixtures

@pytest.fixture
def learned_rules_service():
    """Create a fresh LearnedRulesService for each test."""
    from extraction.learned_rules_service import LearnedRulesService
    return LearnedRulesService()


@pytest.fixture
def feedback_store():
    """Create a fresh RejectionFeedbackStore for each test."""
    from api.adaptive_learning import RejectionFeedbackStore
    return RejectionFeedbackStore()


@pytest.fixture
def pipeline_state_manager():
    """Create a fresh PipelineStateManager with no Redis."""
    from engines.pipeline_state_manager import PipelineStateManager
    return PipelineStateManager(redis_client=None)


@pytest.fixture
def make_rejection_feedback():
    """Factory fixture to create RejectionFeedbackRequest instances."""
    from api.adaptive_learning import RejectionFeedbackRequest

    def _factory(
        review_id=1,
        extraction_capture_id=100,
        domain="yachtworld.com",
        source_url="https://yachtworld.com/boat/123",
        rejection_category="wrong_field_value",
        review_notes="Price is wrong",
        affected_fields=None,
        quality_score=0.5,
        quality_level="POOR",
        rejected_at=None,
    ):
        return RejectionFeedbackRequest(
            reviewId=review_id,
            extractionCaptureId=extraction_capture_id,
            domain=domain,
            sourceUrl=source_url,
            rejectionCategory=rejection_category,
            reviewNotes=review_notes,
            affectedFields=affected_fields or ["price"],
            qualityScore=quality_score,
            qualityLevel=quality_level,
            rejectedAt=rejected_at or datetime.now(timezone.utc),
        )

    return _factory


# Test: LearnedRulesService Cache Invalidation

class TestLearnedRulesServiceCache:
    """Test learned rules cache invalidation."""

    def test_invalidate_cache_removes_domain(self, learned_rules_service):
        """Test that invalidate_cache(domain) removes cached rules."""
        from extraction.learned_rules_service import DomainRules

        learned_rules_service._cache["yachtworld.com"] = DomainRules(
            domain="yachtworld.com", rules_count=3
        )
        assert "yachtworld.com" in learned_rules_service._cache

        learned_rules_service.invalidate_cache("yachtworld.com")
        assert "yachtworld.com" not in learned_rules_service._cache

    def test_invalidate_cache_normalizes_www_prefix(self, learned_rules_service):
        """Test that invalidate_cache strips www. and normalizes."""
        from extraction.learned_rules_service import DomainRules

        learned_rules_service._cache["yachtworld.com"] = DomainRules(
            domain="yachtworld.com", rules_count=3
        )

        learned_rules_service.invalidate_cache("www.yachtworld.com")
        assert "yachtworld.com" not in learned_rules_service._cache

    def test_invalidate_cache_normalizes_case(self, learned_rules_service):
        """Test that invalidate_cache normalizes case."""
        from extraction.learned_rules_service import DomainRules

        learned_rules_service._cache["yachtworld.com"] = DomainRules(
            domain="yachtworld.com", rules_count=3
        )

        learned_rules_service.invalidate_cache("YachtWorld.COM")
        assert "yachtworld.com" not in learned_rules_service._cache

    def test_invalidate_cache_strips_whitespace(self, learned_rules_service):
        """Test that invalidate_cache strips whitespace."""
        from extraction.learned_rules_service import DomainRules

        learned_rules_service._cache["yachtworld.com"] = DomainRules(
            domain="yachtworld.com", rules_count=5
        )

        learned_rules_service.invalidate_cache("  yachtworld.com  ")
        assert "yachtworld.com" not in learned_rules_service._cache

    def test_invalidate_cache_no_error_for_missing_domain(self, learned_rules_service):
        """Test that invalidating a domain not in cache does not raise."""
        # Should not raise any exception
        learned_rules_service.invalidate_cache("nonexistent-domain.com")

    def test_invalidate_all_caches_clears_everything(self, learned_rules_service):
        """Test that invalidate_all_caches clears all cached domains."""
        from extraction.learned_rules_service import DomainRules

        learned_rules_service._cache["domain1.com"] = DomainRules(domain="domain1.com", rules_count=1)
        learned_rules_service._cache["domain2.com"] = DomainRules(domain="domain2.com", rules_count=2)
        learned_rules_service._cache["domain3.com"] = DomainRules(domain="domain3.com", rules_count=0)
        assert len(learned_rules_service._cache) == 3

        learned_rules_service.invalidate_all_caches()
        assert len(learned_rules_service._cache) == 0

    @pytest.mark.asyncio
    async def test_cache_miss_triggers_fresh_fetch(self, learned_rules_service):
        """Test that a cache miss triggers a call to _fetch_rules_from_aspnet."""
        from extraction.learned_rules_service import DomainRules

        mock_rules = DomainRules(domain="boats.com", rules_count=5)

        with patch.object(
            learned_rules_service, "_fetch_rules_from_aspnet", new_callable=AsyncMock
        ) as mock_fetch:
            mock_fetch.return_value = mock_rules

            result = await learned_rules_service.get_rules_for_domain("boats.com")

            mock_fetch.assert_awaited_once_with("boats.com")
            assert result.domain == "boats.com"
            assert result.rules_count == 5
            # Should now be cached
            assert "boats.com" in learned_rules_service._cache

    @pytest.mark.asyncio
    async def test_cache_hit_does_not_fetch(self, learned_rules_service):
        """Test that a fresh cache hit does NOT call the backend."""
        from extraction.learned_rules_service import DomainRules

        cached_rules = DomainRules(
            domain="sailboatlistings.com",
            rules_count=2,
            fetched_at=datetime.now(timezone.utc),  # Fresh
        )
        learned_rules_service._cache["sailboatlistings.com"] = cached_rules

        with patch.object(
            learned_rules_service, "_fetch_rules_from_aspnet", new_callable=AsyncMock
        ) as mock_fetch:
            result = await learned_rules_service.get_rules_for_domain("sailboatlistings.com")

            mock_fetch.assert_not_awaited()
            assert result is cached_rules

    @pytest.mark.asyncio
    async def test_stale_cache_triggers_refresh(self, learned_rules_service):
        """Test that stale cached rules trigger a fresh fetch."""
        from extraction.learned_rules_service import DomainRules

        stale_rules = DomainRules(
            domain="boats.com",
            rules_count=1,
            fetched_at=datetime.now(timezone.utc) - timedelta(hours=2),  # Stale
        )
        learned_rules_service._cache["boats.com"] = stale_rules

        fresh_rules = DomainRules(domain="boats.com", rules_count=10)

        with patch.object(
            learned_rules_service, "_fetch_rules_from_aspnet", new_callable=AsyncMock
        ) as mock_fetch:
            mock_fetch.return_value = fresh_rules

            result = await learned_rules_service.get_rules_for_domain("boats.com")

            mock_fetch.assert_awaited_once_with("boats.com")
            assert result.rules_count == 10

    @pytest.mark.asyncio
    async def test_invalidate_then_fetch_triggers_refresh(self, learned_rules_service):
        """Test that invalidating cache then fetching triggers a backend call."""
        from extraction.learned_rules_service import DomainRules

        learned_rules_service._cache["yachtworld.com"] = DomainRules(
            domain="yachtworld.com", rules_count=3, fetched_at=datetime.now(timezone.utc)
        )

        learned_rules_service.invalidate_cache("yachtworld.com")

        fresh_rules = DomainRules(domain="yachtworld.com", rules_count=7)
        with patch.object(
            learned_rules_service, "_fetch_rules_from_aspnet", new_callable=AsyncMock
        ) as mock_fetch:
            mock_fetch.return_value = fresh_rules

            result = await learned_rules_service.get_rules_for_domain("yachtworld.com")

            mock_fetch.assert_awaited_once()
            assert result.rules_count == 7


# Test: Rejection Feedback Store

class TestRejectionFeedbackStore:
    """Test rejection feedback storage and pattern identification."""

    def test_add_feedback_returns_id(self, feedback_store, make_rejection_feedback):
        """Test that add_feedback returns a 16-char hex feedback ID."""
        feedback = make_rejection_feedback()
        feedback_id = feedback_store.add_feedback(feedback)

        assert feedback_id is not None
        assert isinstance(feedback_id, str)
        assert len(feedback_id) == 16
        # Should be hex chars only
        assert all(c in "0123456789abcdef" for c in feedback_id)

    def test_feedback_stored_by_id(self, feedback_store, make_rejection_feedback):
        """Test that feedback can be retrieved by its ID."""
        feedback = make_rejection_feedback(review_id=42)
        feedback_id = feedback_store.add_feedback(feedback)

        assert feedback_id in feedback_store.feedbacks
        assert feedback_store.feedbacks[feedback_id].review_id == 42

    def test_domain_stats_updated_on_add(self, feedback_store, make_rejection_feedback):
        """Test that domain stats are updated when feedback is added."""
        feedback = make_rejection_feedback(
            domain="yachtworld.com",
            rejection_category="wrong_field_value",
            affected_fields=["price", "make"],
            quality_score=0.4,
        )
        feedback_store.add_feedback(feedback)

        stats = feedback_store.get_domain_stats("yachtworld.com")

        assert stats["total_rejections"] == 1
        assert "wrong_field_value" in stats["categories"]
        assert stats["categories"]["wrong_field_value"] == 1
        assert "price" in stats["affected_fields"]
        assert "make" in stats["affected_fields"]

    def test_domain_stats_accumulate(self, feedback_store, make_rejection_feedback):
        """Test that multiple feedbacks accumulate stats correctly."""
        for i in range(5):
            feedback = make_rejection_feedback(
                review_id=i + 1,
                domain="boats.com",
                rejection_category="wrong_field_value" if i < 3 else "missing_data",
                quality_score=0.3 + (i * 0.1),
            )
            feedback_store.add_feedback(feedback)

        stats = feedback_store.get_domain_stats("boats.com")

        assert stats["total_rejections"] == 5
        assert stats["categories"]["wrong_field_value"] == 3
        assert stats["categories"]["missing_data"] == 2

    def test_domain_stats_missing_domain_returns_empty(self, feedback_store):
        """Test that querying a domain with no data returns zero rejections."""
        stats = feedback_store.get_domain_stats("nonexistent.com")
        assert stats["total_rejections"] == 0

    def test_pattern_not_triggered_below_threshold(self, feedback_store, make_rejection_feedback):
        """Test that learning is NOT triggered with fewer than 3 feedbacks."""
        for i in range(2):
            feedback = make_rejection_feedback(
                review_id=i + 1,
                extraction_capture_id=100 + i,
                domain="yachtworld.com",
                rejection_category="wrong_element",
            )
            feedback_store.add_feedback(feedback)

        events = feedback_store.get_learning_events()
        assert len(events) == 0

    def test_pattern_identified_after_threshold(self, feedback_store, make_rejection_feedback):
        """Test that learning is triggered when 3+ similar feedbacks arrive."""
        for i in range(3):
            feedback = make_rejection_feedback(
                review_id=i + 1,
                extraction_capture_id=100 + i,
                domain="yachtworld.com",
                source_url=f"https://yachtworld.com/boat/{i}",
                rejection_category="wrong_element",
                affected_fields=["price", "make"],
                quality_score=0.4,
            )
            feedback_store.add_feedback(feedback)

        events = feedback_store.get_learning_events()
        assert len(events) >= 1
        assert events[0]["domain"] == "yachtworld.com"
        assert events[0]["category"] == "wrong_element"
        assert events[0]["pattern_count"] >= 3

    def test_learning_event_contains_problematic_fields(self, feedback_store, make_rejection_feedback):
        """Test that learning events identify problematic fields."""
        for i in range(4):
            feedback = make_rejection_feedback(
                review_id=i + 10,
                extraction_capture_id=200 + i,
                domain="sailboatlistings.com",
                rejection_category="wrong_field_value",
                affected_fields=["price"],  # price appears in all
                quality_score=0.3,
            )
            feedback_store.add_feedback(feedback)

        events = feedback_store.get_learning_events()
        assert len(events) >= 1

        # "price" appears in >50% of patterns, so it should be flagged
        event = events[-1]
        assert "price" in event["problematic_fields"]

    def test_learning_event_has_recommendation(self, feedback_store, make_rejection_feedback):
        """Test that learning events include a recommendation string."""
        for i in range(3):
            feedback = make_rejection_feedback(
                review_id=i + 1,
                extraction_capture_id=100 + i,
                domain="boats.com",
                rejection_category="missing_data",
                affected_fields=["year"],
            )
            feedback_store.add_feedback(feedback)

        events = feedback_store.get_learning_events()
        assert len(events) >= 1
        assert "recommendation" in events[-1]
        assert len(events[-1]["recommendation"]) > 0

    def test_multiple_domains_tracked_independently(self, feedback_store, make_rejection_feedback):
        """Test that different domains have independent stats."""
        for i in range(3):
            feedback_store.add_feedback(make_rejection_feedback(
                review_id=i + 1, domain="domainA.com", rejection_category="wrong_element"
            ))
        for i in range(2):
            feedback_store.add_feedback(make_rejection_feedback(
                review_id=i + 100, domain="domainB.com", rejection_category="missing_data"
            ))

        stats_a = feedback_store.get_domain_stats("domainA.com")
        stats_b = feedback_store.get_domain_stats("domainB.com")

        assert stats_a["total_rejections"] == 3
        assert stats_b["total_rejections"] == 2
        assert "wrong_element" in stats_a["categories"]
        assert "missing_data" in stats_b["categories"]

    def test_get_all_domain_stats(self, feedback_store, make_rejection_feedback):
        """Test that get_all_domain_stats returns stats for all tracked domains."""
        feedback_store.add_feedback(make_rejection_feedback(review_id=1, domain="a.com"))
        feedback_store.add_feedback(make_rejection_feedback(review_id=2, domain="b.com"))
        feedback_store.add_feedback(make_rejection_feedback(review_id=3, domain="c.com"))

        all_stats = feedback_store.get_all_domain_stats()
        assert len(all_stats) == 3
        assert "a.com" in all_stats
        assert "b.com" in all_stats
        assert "c.com" in all_stats


# Cache Invalidation Endpoint tests deleted with Round 2 of the adaptive
# learning rebuild — the legacy POST /invalidate-rules-cache/{domain}
# endpoint was removed (see routes_url.py:51 for the rationale) and now
# flows through the scraper:learning_rules Redis stream instead.


# Test: Rejection Feedback Endpoint

class TestRejectionFeedbackEndpoint:
    """Test the rejection feedback API endpoint."""

    @pytest.mark.asyncio
    async def test_receive_rejection_feedback_stores_feedback(self, make_rejection_feedback):
        """Test that POST /rejection-feedback stores the feedback."""
        from api.adaptive_learning import (
            receive_rejection_feedback,
            RejectionFeedbackStore,
        )

        store = RejectionFeedbackStore()
        mock_bg_tasks = MagicMock()

        feedback = make_rejection_feedback(
            review_id=99,
            domain="test-domain.com",
            rejection_category="wrong_field_value",
        )

        with patch("api.adaptive_learning.routes_feedback.feedback_store", store):
            response = await receive_rejection_feedback(feedback, mock_bg_tasks)

        assert response.success is True
        assert len(response.feedback_id) == 16
        assert store.get_domain_stats("test-domain.com")["total_rejections"] == 1

    @pytest.mark.asyncio
    async def test_receive_feedback_triggers_learning_at_threshold(self, make_rejection_feedback):
        """Test that background learning is triggered when pattern threshold is met."""
        from api.adaptive_learning import (
            receive_rejection_feedback,
            RejectionFeedbackStore,
        )

        store = RejectionFeedbackStore()
        mock_bg_tasks = MagicMock()

        # Pre-add 2 feedbacks for the same domain+category
        for i in range(2):
            store.add_feedback(make_rejection_feedback(
                review_id=i + 1,
                extraction_capture_id=100 + i,
                domain="boats.com",
                rejection_category="wrong_element",
            ))

        # Third feedback should trigger learning
        feedback = make_rejection_feedback(
            review_id=10,
            extraction_capture_id=200,
            domain="boats.com",
            rejection_category="wrong_element",
        )

        with patch("api.adaptive_learning.routes_feedback.feedback_store", store):
            response = await receive_rejection_feedback(feedback, mock_bg_tasks)

        assert response.success is True
        assert response.learning_triggered is True
        assert response.patterns_identified >= 3
        mock_bg_tasks.add_task.assert_called_once()

    @pytest.mark.asyncio
    async def test_receive_feedback_no_learning_below_threshold(self, make_rejection_feedback):
        """Test that learning is not triggered below pattern threshold."""
        from api.adaptive_learning import (
            receive_rejection_feedback,
            RejectionFeedbackStore,
        )

        store = RejectionFeedbackStore()
        mock_bg_tasks = MagicMock()

        feedback = make_rejection_feedback(review_id=1, domain="new-domain.com")

        with patch("api.adaptive_learning.routes_feedback.feedback_store", store):
            response = await receive_rejection_feedback(feedback, mock_bg_tasks)

        assert response.success is True
        assert response.learning_triggered is False
        mock_bg_tasks.add_task.assert_not_called()


# Test: Pipeline State Manager

class TestPipelineStateManager:
    """Test pipeline state persistence and atomic writes."""

    @pytest.mark.asyncio
    async def test_default_state_is_idle(self, pipeline_state_manager):
        """Test that a new manager starts with idle status."""
        state = await pipeline_state_manager.get_state()
        assert state["status"] == "idle"
        assert state["fixtures_captured"] == 0

    @pytest.mark.asyncio
    async def test_set_and_get_state(self, pipeline_state_manager):
        """Test setting and retrieving state."""
        await pipeline_state_manager.set_state({
            "status": "capturing",
            "fixtures_captured": 5,
            "run_id": "test-abc",
        })

        state = await pipeline_state_manager.get_state()
        assert state["status"] == "capturing"
        assert state["fixtures_captured"] == 5
        assert state["run_id"] == "test-abc"

    @pytest.mark.asyncio
    async def test_update_state_partial(self, pipeline_state_manager):
        """Test that update_state merges fields into existing state."""
        await pipeline_state_manager.update_state(fixtures_captured=10)

        state = await pipeline_state_manager.get_state()
        assert state["fixtures_captured"] == 10
        # Other fields should still be present
        assert state["status"] == "idle"

    @pytest.mark.asyncio
    async def test_save_to_disk_creates_valid_json(self, pipeline_state_manager):
        """Test that state is persisted to disk as valid JSON."""
        with tempfile.NamedTemporaryFile(mode="w", suffix=".json", delete=False) as f:
            temp_path = Path(f.name)

        try:
            # Override the disk path
            import engines.pipeline_state_manager as psm_module
            original_path = psm_module.PIPELINE_STATE_PATH
            psm_module.PIPELINE_STATE_PATH = temp_path

            # Directly set in-memory state to avoid set_state's async side effects
            pipeline_state_manager._mem_state["status"] = "complete"
            pipeline_state_manager._mem_state["fixtures_captured"] = 42

            await pipeline_state_manager.save_to_disk()

            assert temp_path.exists()
            data = json.loads(temp_path.read_text(encoding="utf-8"))

            assert "state" in data
            assert "history" in data
            assert "saved_at" in data
            assert data["state"]["status"] == "complete"
            assert data["state"]["fixtures_captured"] == 42
        finally:
            psm_module.PIPELINE_STATE_PATH = original_path
            if temp_path.exists():
                temp_path.unlink()

    @pytest.mark.asyncio
    async def test_load_from_disk_restores_state(self):
        """Test that state can be loaded from disk after save."""
        with tempfile.NamedTemporaryFile(mode="w", suffix=".json", delete=False) as f:
            temp_path = Path(f.name)

        try:
            import engines.pipeline_state_manager as psm_module
            original_path = psm_module.PIPELINE_STATE_PATH
            psm_module.PIPELINE_STATE_PATH = temp_path

            # Write a known state file directly (simulating a previous save)
            state_data = {
                "state": {
                    "status": "complete",
                    "fixtures_captured": 99,
                    "last_run": "2026-03-25T12:00:00",
                    "listings_extracted": 0,
                    "models_extracted": 0,
                    "auto_run_completed": False,
                },
                "history": [{"id": 1, "status": "complete"}],
                "saved_at": datetime.now(timezone.utc).isoformat(),
            }
            temp_path.write_text(json.dumps(state_data), encoding="utf-8")

            # Create a new manager and load from disk
            new_mgr = psm_module.PipelineStateManager(redis_client=None)
            await new_mgr.load_from_disk()

            state = await new_mgr.get_state()
            assert state["status"] == "complete"
            assert state["fixtures_captured"] == 99
            assert state["last_run"] == "2026-03-25T12:00:00"
        finally:
            psm_module.PIPELINE_STATE_PATH = original_path
            if temp_path.exists():
                temp_path.unlink()

    @pytest.mark.asyncio
    async def test_atomic_write_no_temp_file_left(self, pipeline_state_manager):
        """Test that atomic write does not leave a .tmp file behind."""
        with tempfile.NamedTemporaryFile(mode="w", suffix=".json", delete=False) as f:
            temp_path = Path(f.name)

        try:
            import engines.pipeline_state_manager as psm_module
            original_path = psm_module.PIPELINE_STATE_PATH
            psm_module.PIPELINE_STATE_PATH = temp_path

            await pipeline_state_manager.save_to_disk()

            # The .tmp file should have been cleaned up via os.replace
            assert not Path(f"{temp_path}.tmp").exists()
            # The final file should exist
            assert temp_path.exists()
        finally:
            psm_module.PIPELINE_STATE_PATH = original_path
            if temp_path.exists():
                temp_path.unlink()

    @pytest.mark.asyncio
    async def test_load_from_disk_handles_missing_file(self):
        """Test that load_from_disk does not crash if the file does not exist."""
        import engines.pipeline_state_manager as psm_module
        original_path = psm_module.PIPELINE_STATE_PATH

        try:
            psm_module.PIPELINE_STATE_PATH = Path("/tmp/nonexistent_pipeline_state_12345.json")

            mgr = psm_module.PipelineStateManager(redis_client=None)
            # Should not raise
            await mgr.load_from_disk()

            state = await mgr.get_state()
            assert state["status"] == "idle"
        finally:
            psm_module.PIPELINE_STATE_PATH = original_path

    @pytest.mark.asyncio
    async def test_load_from_disk_handles_corrupted_file(self):
        """Test that corrupted JSON on disk does not crash load_from_disk."""
        with tempfile.NamedTemporaryFile(mode="w", suffix=".json", delete=False) as f:
            temp_path = Path(f.name)
            f.write("{corrupted json!!!")

        try:
            import engines.pipeline_state_manager as psm_module
            original_path = psm_module.PIPELINE_STATE_PATH
            psm_module.PIPELINE_STATE_PATH = temp_path

            mgr = psm_module.PipelineStateManager(redis_client=None)
            # Should not raise even with corrupted file
            await mgr.load_from_disk()

            # Should fall back to default state
            state = await mgr.get_state()
            assert state["status"] == "idle"
        finally:
            psm_module.PIPELINE_STATE_PATH = original_path
            if temp_path.exists():
                temp_path.unlink()

    @pytest.mark.asyncio
    async def test_record_run_persists_to_disk(self):
        """Test that recording a run triggers disk persistence."""
        with tempfile.NamedTemporaryFile(mode="w", suffix=".json", delete=False) as f:
            temp_path = Path(f.name)

        try:
            import engines.pipeline_state_manager as psm_module
            original_path = psm_module.PIPELINE_STATE_PATH
            psm_module.PIPELINE_STATE_PATH = temp_path

            mgr = psm_module.PipelineStateManager(redis_client=None)

            # Patch _report_state_to_aspnet to avoid network calls
            with patch.object(mgr, "_report_state_to_aspnet", new_callable=AsyncMock):
                await mgr.record_run({
                    "status": "complete",
                    "fixtures_captured": 15,
                    "started_at": "2026-03-25T10:00:00",
                })

            assert temp_path.exists()
            data = json.loads(temp_path.read_text(encoding="utf-8"))
            assert len(data["history"]) == 1
            assert data["history"][0]["status"] == "complete"
        finally:
            psm_module.PIPELINE_STATE_PATH = original_path
            if temp_path.exists():
                temp_path.unlink()

    @pytest.mark.asyncio
    async def test_run_history_capped_at_max(self, pipeline_state_manager):
        """Test that run history does not exceed MAX_RUN_HISTORY."""
        from engines.pipeline_state_manager import MAX_RUN_HISTORY

        for i in range(MAX_RUN_HISTORY + 5):
            await pipeline_state_manager.record_run({
                "status": "complete",
                "run_number": i,
            })

        history = await pipeline_state_manager.get_run_history()
        assert len(history) <= MAX_RUN_HISTORY

    @pytest.mark.asyncio
    async def test_set_and_get_pid(self, pipeline_state_manager):
        """Test setting and getting the subprocess PID."""
        assert await pipeline_state_manager.get_current_pid() is None

        await pipeline_state_manager.set_current_pid(12345)
        assert await pipeline_state_manager.get_current_pid() == 12345

        await pipeline_state_manager.set_current_pid(None)
        assert await pipeline_state_manager.get_current_pid() is None


# Test: Config Snapshot Persistence

class TestConfigSnapshotPersistence:
    """Test config snapshot save and load for fallback."""

    @pytest.mark.asyncio
    async def test_save_config_snapshot(self):
        """Test that config snapshot is saved to disk."""
        from config.core import Config

        cfg = Config()
        cfg._test_mode = True
        cfg._db_config = {"LLM_URL": "http://localhost:1234", "LLM_MODEL": "llama3"}

        with tempfile.TemporaryDirectory() as tmpdir:
            snapshot_path = os.path.join(tmpdir, "config_snapshot.json")

            # Patch the path computation inside _save_config_snapshot
            with patch(
                "os.path.join",
                wraps=os.path.join,
            ) as mock_join:
                # The function calls os.path.join twice: once for the snapshot_path,
                # once for os.path.dirname. We just redirect the final path.
                original_join = os.path.join

                def patched_join(*args):
                    if len(args) >= 2 and args[-1] == "config_snapshot.json":
                        return snapshot_path
                    return original_join(*args)

                mock_join.side_effect = patched_join

                await cfg._save_config_snapshot()

            assert os.path.exists(snapshot_path)
            data = json.loads(open(snapshot_path).read())
            assert "values" in data
            assert "saved_at" in data
            assert data["values"]["LLM_URL"] == "http://localhost:1234"

    @pytest.mark.asyncio
    async def test_load_config_snapshot_fallback(self):
        """Test that config snapshot can be loaded as fallback."""
        from config.core import Config

        cfg = Config()
        cfg._test_mode = True
        cfg._db_config = {}

        with tempfile.TemporaryDirectory() as tmpdir:
            snapshot_path = os.path.join(tmpdir, "config_snapshot.json")

            snapshot_data = {
                "values": {
                    "LLM_URL": "http://localhost:9999",
                    "LLM_MODEL": "test-model",
                },
                "saved_at": datetime.now(timezone.utc).isoformat(),
            }
            with open(snapshot_path, "w") as f:
                json.dump(snapshot_data, f)

            original_join = os.path.join

            def patched_join(*args):
                if len(args) >= 2 and args[-1] == "config_snapshot.json":
                    return snapshot_path
                return original_join(*args)

            with patch("os.path.join", side_effect=patched_join):
                result = await cfg._load_config_snapshot()

            assert result is True
            assert cfg._db_config["LLM_URL"] == "http://localhost:9999"
            assert cfg._db_config["LLM_MODEL"] == "test-model"

    @pytest.mark.asyncio
    async def test_load_config_snapshot_returns_false_when_missing(self):
        """Test that loading a missing snapshot returns False."""
        from config.core import Config

        cfg = Config()
        cfg._test_mode = True
        cfg._db_config = {}

        original_join = os.path.join

        def patched_join(*args):
            if len(args) >= 2 and args[-1] == "config_snapshot.json":
                return "/nonexistent/path_12345.json"
            return original_join(*args)

        with patch("os.path.join", side_effect=patched_join):
            result = await cfg._load_config_snapshot()

        assert result is False

    @pytest.mark.asyncio
    async def test_load_config_snapshot_handles_corrupted_file(self):
        """Test that a corrupted snapshot file returns False gracefully."""
        from config.core import Config

        cfg = Config()
        cfg._test_mode = True
        cfg._db_config = {}

        with tempfile.NamedTemporaryFile(mode="w", suffix=".json", delete=False) as f:
            f.write("{not valid json!!!")
            snapshot_path = f.name

        try:
            original_join = os.path.join

            def patched_join(*args):
                if len(args) >= 2 and args[-1] == "config_snapshot.json":
                    return snapshot_path
                return original_join(*args)

            with patch("os.path.join", side_effect=patched_join):
                result = await cfg._load_config_snapshot()

            assert result is False
        finally:
            os.unlink(snapshot_path)

    @pytest.mark.asyncio
    async def test_load_config_snapshot_empty_values_returns_false(self):
        """Test that a snapshot with empty values dict returns False."""
        from config.core import Config

        cfg = Config()
        cfg._test_mode = True
        cfg._db_config = {}

        with tempfile.NamedTemporaryFile(mode="w", suffix=".json", delete=False) as f:
            json.dump({"values": {}, "saved_at": "2026-01-01"}, f)
            snapshot_path = f.name

        try:
            original_join = os.path.join

            def patched_join(*args):
                if len(args) >= 2 and args[-1] == "config_snapshot.json":
                    return snapshot_path
                return original_join(*args)

            with patch("os.path.join", side_effect=patched_join):
                result = await cfg._load_config_snapshot()

            assert result is False
        finally:
            os.unlink(snapshot_path)
