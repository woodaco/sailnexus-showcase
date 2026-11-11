"""Tests for the Adaptive Learning API Routes.

These tests verify the surviving adaptive learning API surface:

- Rejection feedback submission endpoint (POST /rejection-feedback)
- URL feedback + cache invalidation endpoints
- Pydantic request/response models
- ``RejectionFeedbackStore`` in-memory aggregates
- Background learning helpers

The legacy GET /insights, GET /domain/{d}, GET /patterns, and
GET /recommendations/{d} routes have moved to the .NET side. Their
endpoint tests have been removed; the corresponding aggregate logic is
still exercised through ``RejectionFeedbackStore`` because the
write-through publisher reuses it.
"""

import os
import sys
from datetime import datetime, timezone
from unittest.mock import AsyncMock, Mock, patch

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.adaptive_learning import (
    DomainLearningStatus,
    ExtractedElementFeedback,
    LearningInsightResponse,
    RejectionFeedbackRequest,
    RejectionFeedbackResponse,
    RejectionFeedbackStore,
    _calculate_category_distribution,
    _calculate_performance_metrics,
    _estimate_success_rate_before,
    _extract_features_from_patterns,
    _find_affected_fields,
    _find_common_reasons,
    feedback_store,
    process_learning_for_domain,
    router,
)


# Create test app
app = FastAPI()
app.include_router(router)
client = TestClient(app)


# Pydantic Model Tests


class TestExtractedElementFeedback:
    """Tests for ExtractedElementFeedback model."""

    def test_default_values(self):
        element = ExtractedElementFeedback(field_name="price")

        assert element.field_name == "price"
        assert element.xpath is None
        assert element.css_selector is None
        assert element.extracted_value is None
        assert element.confidence == 0.0
        assert element.extraction_stage is None
        assert element.was_affected is False

    def test_custom_values(self):
        element = ExtractedElementFeedback(
            field_name="title",
            xpath="//h1[@class='listing-title']",
            css_selector="h1.listing-title",
            extracted_value="2010 Catalina 34",
            confidence=0.85,
            extraction_stage="llm",
            was_affected=True,
        )

        assert element.field_name == "title"
        assert element.xpath == "//h1[@class='listing-title']"
        assert element.css_selector == "h1.listing-title"
        assert element.extracted_value == "2010 Catalina 34"
        assert element.confidence == 0.85
        assert element.extraction_stage == "llm"
        assert element.was_affected is True

    def test_alias_support(self):
        element = ExtractedElementFeedback(
            fieldName="price",
            cssSelector=".price",
            extractedValue="$50,000",
            extractionStage="template",
            wasAffected=True,
        )

        assert element.field_name == "price"
        assert element.css_selector == ".price"
        assert element.extracted_value == "$50,000"
        assert element.extraction_stage == "template"
        assert element.was_affected is True


class TestRejectionFeedbackRequest:
    """Tests for RejectionFeedbackRequest model."""

    def test_valid_request_minimal(self):
        request = RejectionFeedbackRequest(
            review_id=123,
            extraction_capture_id=456,
            domain="example.com",
            source_url="https://example.com/boat/123",
            rejection_category="wrong_field_value",
            review_notes="Price was incorrectly extracted",
            quality_score=0.3,
            quality_level="poor",
            rejected_at=datetime.now(timezone.utc),
        )

        assert request.review_id == 123
        assert request.extraction_capture_id == 456
        assert request.domain == "example.com"
        assert request.rejection_category == "wrong_field_value"
        assert request.affected_fields == []
        assert request.extracted_elements is None

    def test_valid_request_complete(self):
        now = datetime.now(timezone.utc)
        element = ExtractedElementFeedback(
            field_name="price",
            xpath="//span[@class='price']",
            confidence=0.45,
            was_affected=True,
        )

        request = RejectionFeedbackRequest(
            reviewId=123,
            extractionCaptureId=456,
            domain="yachtworld.com",
            sourceUrl="https://yachtworld.com/boat/123",
            rejectionCategory="parsing_error",
            reviewNotes="Price parsing failed",
            affectedFields=["price", "currency"],
            qualityScore=0.25,
            qualityLevel="poor",
            rejectedAt=now,
            reviewedByUserId=789,
            extractedElements=[element],
        )

        assert request.review_id == 123
        assert request.affected_fields == ["price", "currency"]
        assert request.reviewed_by_user_id == 789
        assert len(request.extracted_elements) == 1
        assert request.extracted_elements[0].field_name == "price"


class TestRejectionFeedbackResponse:
    def test_response_model_creation(self):
        response = RejectionFeedbackResponse(
            success=True,
            message="Rejection feedback received and stored",
            feedback_id="abc123def456",
            learning_triggered=True,
            patterns_identified=5,
            rules_updated=2,
        )

        assert response.success is True
        assert response.feedback_id == "abc123def456"
        assert response.learning_triggered is True
        assert response.patterns_identified == 5
        assert response.rules_updated == 2

    def test_response_default_values(self):
        response = RejectionFeedbackResponse(
            success=True,
            message="Test",
            feedback_id="test123",
        )

        assert response.learning_triggered is False
        assert response.patterns_identified == 0
        assert response.rules_updated == 0


class TestLearningInsightResponse:
    """LearningInsightResponse stays around — it's still referenced by
    moderation webhook payloads even though the GET /insights endpoint
    has moved to .NET."""

    def test_response_creation(self):
        response = LearningInsightResponse(
            total_rejections_processed=100,
            rejection_patterns={"example.com": {"wrong_field_value": 25}},
            domain_accuracy_trends={"example.com": 0.85},
            top_failure_reasons=[{"category": "parsing_error", "count": 30}],
            recent_adaptations=[{"domain": "example.com", "timestamp": "2024-01-15"}],
            learning_metrics={"patterns_discovered": 10, "domains_analyzed": 5},
        )

        assert response.total_rejections_processed == 100
        assert "example.com" in response.rejection_patterns


class TestDomainLearningStatus:
    def test_status_creation(self):
        status = DomainLearningStatus(
            domain="yachtworld.com",
            total_extractions=500,
            total_rejections=25,
            rejection_rate=0.05,
            top_rejection_categories=[{"category": "wrong_element", "count": 10}],
            learning_score=0.8,
            last_learning_event=datetime.now(timezone.utc),
            adaptation_rules_count=3,
        )

        assert status.domain == "yachtworld.com"
        assert status.total_rejections == 25


# RejectionFeedbackStore Tests


class TestRejectionFeedbackStore:
    """Tests for the RejectionFeedbackStore class."""

    @pytest.fixture
    def store(self):
        return RejectionFeedbackStore()

    @pytest.fixture
    def sample_feedback(self):
        return RejectionFeedbackRequest(
            review_id=1,
            extraction_capture_id=100,
            domain="example.com",
            source_url="https://example.com/boat/1",
            rejection_category="wrong_field_value",
            review_notes="Price was wrong",
            affected_fields=["price", "currency"],
            quality_score=0.3,
            quality_level="poor",
            rejected_at=datetime.now(timezone.utc),
        )

    def test_add_feedback_returns_id(self, store, sample_feedback):
        feedback_id = store.add_feedback(sample_feedback)

        assert feedback_id is not None
        assert len(feedback_id) == 16  # MD5 hash truncated to 16 chars

    def test_add_feedback_updates_domain_stats(self, store, sample_feedback):
        store.add_feedback(sample_feedback)

        stats = store.get_domain_stats("example.com")

        assert stats["total_rejections"] == 1
        assert stats["categories"]["wrong_field_value"] == 1
        assert "price" in stats["affected_fields"]
        assert stats["average_quality_score"] == 0.3

    def test_add_multiple_feedbacks(self, store):
        for i in range(5):
            feedback = RejectionFeedbackRequest(
                review_id=i + 1,
                extraction_capture_id=100 + i,
                domain="example.com",
                source_url=f"https://example.com/boat/{i}",
                rejection_category="wrong_field_value",
                review_notes="Test",
                quality_score=0.2 + (i * 0.1),
                quality_level="poor",
                rejected_at=datetime.now(timezone.utc),
            )
            store.add_feedback(feedback)

        stats = store.get_domain_stats("example.com")

        assert stats["total_rejections"] == 5
        assert stats["categories"]["wrong_field_value"] == 5

    def test_pattern_identification(self, store):
        for i in range(3):
            feedback = RejectionFeedbackRequest(
                review_id=i + 1,
                extraction_capture_id=100 + i,
                domain="example.com",
                source_url=f"https://example.com/boat/{i}",
                rejection_category="parsing_error",
                review_notes="Parse failed",
                affected_fields=["price"],
                quality_score=0.25,
                quality_level="poor",
                rejected_at=datetime.now(timezone.utc),
            )
            store.add_feedback(feedback)

        pattern_key = "example.com:parsing_error"
        assert pattern_key in store.patterns
        assert len(store.patterns[pattern_key]) == 3

    def test_learning_event_triggered(self, store):
        for i in range(3):
            feedback = RejectionFeedbackRequest(
                review_id=i + 1,
                extraction_capture_id=100 + i,
                domain="example.com",
                source_url=f"https://example.com/boat/{i}",
                rejection_category="wrong_element",
                review_notes="Element was wrong",
                affected_fields=["price"],
                quality_score=0.25,
                quality_level="poor",
                rejected_at=datetime.now(timezone.utc),
            )
            store.add_feedback(feedback)

        events = store.get_learning_events()
        assert len(events) >= 1
        assert events[-1]["domain"] == "example.com"
        assert events[-1]["category"] == "wrong_element"

    def test_get_domain_stats_empty(self, store):
        stats = store.get_domain_stats("nonexistent.com")

        assert stats["domain"] == "nonexistent.com"
        assert stats["total_rejections"] == 0

    def test_get_all_domain_stats(self, store):
        for domain in ["example.com", "boats.com", "yacht.com"]:
            feedback = RejectionFeedbackRequest(
                review_id=abs(hash(domain)) + 1,
                extraction_capture_id=100,
                domain=domain,
                source_url=f"https://{domain}/boat/1",
                rejection_category="wrong_field_value",
                review_notes="Test",
                quality_score=0.3,
                quality_level="poor",
                rejected_at=datetime.now(timezone.utc),
            )
            store.add_feedback(feedback)

        all_stats = store.get_all_domain_stats()

        assert len(all_stats) == 3
        assert "example.com" in all_stats
        assert "boats.com" in all_stats
        assert "yacht.com" in all_stats

    def test_generate_recommendation_categories(self, store):
        categories = [
            "wrong_field_value",
            "wrong_element",
            "missing_data",
            "duplicate_listing",
            "not_a_listing",
            "parsing_error",
            "wrong_currency",
            "low_quality_data",
        ]

        for category in categories:
            recommendation = store._generate_recommendation(
                "example.com", category, ["price", "title"]
            )
            assert recommendation is not None
            assert len(recommendation) > 0


# API Endpoint Tests


class TestRejectionFeedbackEndpoint:
    """Tests for the /rejection-feedback endpoint."""

    @pytest.fixture(autouse=True)
    def reset_store(self):
        feedback_store.feedbacks.clear()
        feedback_store.domain_stats.clear()
        feedback_store.patterns.clear()
        feedback_store.learning_events.clear()
        yield

    def test_submit_feedback_success(self):
        response = client.post(
            "/api/v1/adaptive-learning/rejection-feedback",
            json={
                "reviewId": 123,
                "extractionCaptureId": 456,
                "domain": "example.com",
                "sourceUrl": "https://example.com/boat/123",
                "rejectionCategory": "wrong_field_value",
                "reviewNotes": "Price was incorrect",
                "affectedFields": ["price"],
                "qualityScore": 0.3,
                "qualityLevel": "poor",
                "rejectedAt": datetime.now(timezone.utc).isoformat(),
            },
        )

        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "feedback_id" in data
        assert data["learning_triggered"] is False

    def test_submit_feedback_with_extracted_elements(self):
        response = client.post(
            "/api/v1/adaptive-learning/rejection-feedback",
            json={
                "reviewId": 124,
                "extractionCaptureId": 457,
                "domain": "example.com",
                "sourceUrl": "https://example.com/boat/124",
                "rejectionCategory": "wrong_element",
                "reviewNotes": "Wrong element targeted",
                "affectedFields": ["title"],
                "qualityScore": 0.2,
                "qualityLevel": "very_poor",
                "rejectedAt": datetime.now(timezone.utc).isoformat(),
                "extractedElements": [
                    {
                        "fieldName": "title",
                        "xpath": "//h1",
                        "cssSelector": "h1",
                        "extractedValue": "Wrong Title",
                        "confidence": 0.4,
                        "wasAffected": True,
                    }
                ],
            },
        )

        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_submit_feedback_triggers_learning(self):
        for i in range(3):
            response = client.post(
                "/api/v1/adaptive-learning/rejection-feedback",
                json={
                    "reviewId": 100 + i,
                    "extractionCaptureId": 500 + i,
                    "domain": "boats.com",
                    "sourceUrl": f"https://boats.com/boat/{i}",
                    "rejectionCategory": "parsing_error",
                    "reviewNotes": "Parse failed",
                    "affectedFields": ["price"],
                    "qualityScore": 0.25,
                    "qualityLevel": "poor",
                    "rejectedAt": datetime.now(timezone.utc).isoformat(),
                },
            )
            assert response.status_code == 200

        data = response.json()
        assert data["patterns_identified"] >= 3

    def test_submit_feedback_invalid_request(self):
        response = client.post(
            "/api/v1/adaptive-learning/rejection-feedback",
            json={"reviewId": 123},
        )

        assert response.status_code == 422


# Helper Function Tests


class TestHelperFunctions:
    def test_extract_features_from_patterns(self):
        patterns = [
            {
                "timestamp": datetime.now(timezone.utc).isoformat(),
                "url": "https://example.com/1",
                "severity": "high",
                "affected_elements": [
                    {"field_name": "price", "confidence": 0.4, "was_affected": True}
                ],
            },
            {
                "timestamp": datetime.now(timezone.utc).isoformat(),
                "url": "https://example.com/2",
                "severity": "medium",
                "affected_elements": [
                    {"field_name": "price", "confidence": 0.3, "was_affected": True}
                ],
            },
        ]

        features = _extract_features_from_patterns(patterns, "example.com", "parsing_error")

        assert "domain_features" in features
        assert "category_features" in features
        assert features["domain_features"]["domain"] == "example.com"
        assert features["domain_features"]["pattern_count"] == 2

    def test_calculate_performance_metrics(self):
        patterns = [
            {"affected_elements": [{"confidence": 0.4}, {"confidence": 0.6}]},
            {"affected_elements": [{"confidence": 0.5}]},
        ]

        metrics = _calculate_performance_metrics(patterns)

        assert "extraction_accuracy" in metrics
        assert "rejection_rate" in metrics
        assert "confidence_avg" in metrics
        assert metrics["rejection_rate"] == 1.0

    def test_calculate_performance_metrics_empty(self):
        metrics = _calculate_performance_metrics([])

        assert metrics["extraction_accuracy"] == 0.0
        assert metrics["confidence_avg"] == 0.0

    def test_find_common_reasons(self):
        patterns = [
            {"reason": "parsing_error"},
            {"reason": "parsing_error"},
            {"reason": "wrong_element"},
            {"reason": "parsing_error"},
        ]

        reasons = _find_common_reasons(patterns)

        assert len(reasons) <= 5
        assert reasons[0] == "parsing_error"

    def test_find_common_reasons_empty(self):
        reasons = _find_common_reasons([])
        assert reasons == []

    def test_find_affected_fields(self):
        patterns = [
            {
                "affected_elements": [
                    {"field_name": "price", "was_affected": True},
                    {"field_name": "title", "was_affected": False},
                ]
            },
            {"affected_elements": [{"fieldName": "price", "wasAffected": True}]},
        ]

        fields = _find_affected_fields(patterns)

        assert "price" in fields

    def test_calculate_category_distribution(self):
        patterns = [
            {"rejection_category": "parsing_error"},
            {"rejection_category": "parsing_error"},
            {"rejection_category": "wrong_element"},
            {"rejection_category": "missing_data"},
        ]

        distribution = _calculate_category_distribution(patterns)

        assert distribution["parsing_error"] == 0.5
        assert distribution["wrong_element"] == 0.25
        assert distribution["missing_data"] == 0.25

    def test_estimate_success_rate_before(self):
        rate = _estimate_success_rate_before([])
        assert rate == 0.7


# Background Task Tests


class TestBackgroundLearning:
    @pytest.mark.asyncio
    async def test_process_learning_insufficient_patterns(self):
        feedback_store.patterns.clear()
        await process_learning_for_domain("example.com", "parsing_error")

    @pytest.mark.asyncio
    async def test_process_learning_no_semantic_service(self):
        feedback_store.patterns["example.com:parsing_error"] = [
            {"quality_score": 0.3, "affected_fields": ["price"]},
            {"quality_score": 0.3, "affected_fields": ["price"]},
            {"quality_score": 0.3, "affected_fields": ["price"]},
        ]

        with patch.dict("sys.modules", {"api.semantic_routes": Mock(semantic_service=None)}):
            await process_learning_for_domain("example.com", "parsing_error")

    @pytest.mark.asyncio
    async def test_process_learning_with_mock_semantic_service(self):
        feedback_store.patterns["test.com:wrong_element"] = [
            {"quality_score": 0.3, "affected_fields": ["price"], "source_url": "https://test.com/1"},
            {"quality_score": 0.3, "affected_fields": ["price"], "source_url": "https://test.com/2"},
            {"quality_score": 0.3, "affected_fields": ["price"], "source_url": "https://test.com/3"},
        ]

        mock_learning_system = AsyncMock()
        mock_learning_system.learn_from_scraping_session = AsyncMock(
            return_value={
                "learning_value": 0.5,
                "new_rules_created": 0,
                "adaptations_applied": 0,
            }
        )

        mock_semantic_service = Mock()
        mock_semantic_service.is_initialized = True
        mock_semantic_service.learning_system = mock_learning_system

        mock_module = Mock()
        mock_module.semantic_service = mock_semantic_service

        with patch.dict("sys.modules", {"api.semantic_routes": mock_module}):
            await process_learning_for_domain("test.com", "wrong_element")


# Edge Cases and Error Handling


class TestEdgeCases:
    @pytest.fixture(autouse=True)
    def reset_store(self):
        feedback_store.feedbacks.clear()
        feedback_store.domain_stats.clear()
        feedback_store.patterns.clear()
        feedback_store.learning_events.clear()
        yield

    def test_feedback_with_empty_affected_fields(self):
        response = client.post(
            "/api/v1/adaptive-learning/rejection-feedback",
            json={
                "reviewId": 999,
                "extractionCaptureId": 999,
                "domain": "test.com",
                "sourceUrl": "https://test.com/boat/1",
                "rejectionCategory": "other",
                "reviewNotes": "General issue",
                "affectedFields": [],
                "qualityScore": 0.5,
                "qualityLevel": "moderate",
                "rejectedAt": datetime.now(timezone.utc).isoformat(),
            },
        )

        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_feedback_with_special_characters_in_notes(self):
        response = client.post(
            "/api/v1/adaptive-learning/rejection-feedback",
            json={
                "reviewId": 888,
                "extractionCaptureId": 888,
                "domain": "test.com",
                "sourceUrl": "https://test.com/boat/1",
                "rejectionCategory": "wrong_field_value",
                "reviewNotes": "Price had <script>alert('xss')</script> and \"quotes\" and 'apostrophes'",
                "qualityScore": 0.3,
                "qualityLevel": "poor",
                "rejectedAt": datetime.now(timezone.utc).isoformat(),
            },
        )

        assert response.status_code == 200

    def test_feedback_with_very_long_notes(self):
        long_notes = "A" * 10000

        response = client.post(
            "/api/v1/adaptive-learning/rejection-feedback",
            json={
                "reviewId": 777,
                "extractionCaptureId": 777,
                "domain": "test.com",
                "sourceUrl": "https://test.com/boat/1",
                "rejectionCategory": "wrong_field_value",
                "reviewNotes": long_notes,
                "qualityScore": 0.3,
                "qualityLevel": "poor",
                "rejectedAt": datetime.now(timezone.utc).isoformat(),
            },
        )

        assert response.status_code == 200
        pattern_key = "test.com:wrong_field_value"
        if pattern_key in feedback_store.patterns:
            pattern = feedback_store.patterns[pattern_key][-1]
            if pattern.get("notes"):
                assert len(pattern["notes"]) <= 200


# New: AdaptiveRulesCache hydration tests
#
# Rule storage moved off RejectionFeedbackStore in the Round 2 adaptive-
# learning rebuild. The single Python-side rule cache now lives in
# ``extraction.adaptive_rules_cache.AdaptiveRulesCache`` (see CLAUDE.md →
# "Adaptive Learning Subsystem → Single source of truth"). The tests
# below preserve the original intent of the prior store-based tests
# against the canonical cache.


class TestRulesHydration:
    """Verify the canonical :class:`AdaptiveRulesCache` behaviour.

    The cache hydrates lazily on first lookup from
    ``GET /api/SemanticIntelligence/learning/rules/active`` and falls back
    to an empty shard when the .NET backend is unreachable — extraction
    must keep running rather than crash. Inactive rules are filtered out
    of every ``get_rules_for_field`` result.
    """

    @pytest.mark.asyncio
    async def test_get_rules_without_backend_returns_empty_gracefully(self):
        """When no backend is configured (or it errors), the cache must
        return an empty list, stamp the shard's fetched_at marker, and
        skip the HTTP path on the next call within the TTL window."""
        from extraction.adaptive_rules_cache import AdaptiveRulesCache

        cache = AdaptiveRulesCache()

        # Stub the HTTP fetch so we can both (a) assert graceful degradation
        # and (b) verify the second call short-circuits without re-fetching.
        fetch_calls = 0

        async def empty_fetch(domain: str, scraper_id: int):
            nonlocal fetch_calls
            fetch_calls += 1
            return []

        with patch.object(cache, "_fetch_active_rules", side_effect=empty_fetch), \
             patch.object(cache, "_refresh_runtime_config", new=AsyncMock(return_value=None)):
            rules = await cache.get_rules_for_field(
                domain="unreachable.example", scraper_id=0, field_name="price"
            )
            assert rules == []
            shard_key = ("unreachable.example", 0)
            assert shard_key in cache._shards
            assert cache._shard_fetched_at.get(shard_key, 0.0) > 0.0

            # Second call within TTL must NOT re-fetch.
            rules2 = await cache.get_rules_for_field(
                domain="unreachable.example", scraper_id=0, field_name="price"
            )
            assert rules2 == []
            assert fetch_calls == 1

    @pytest.mark.asyncio
    async def test_get_rules_filters_active_only(self):
        """``get_rules_for_field`` must drop ``is_active=False`` rules
        from its output and order remaining rules by priority desc."""
        from extraction.adaptive_rules_cache import AdaptiveRulesCache

        cache = AdaptiveRulesCache()

        active_rule = {
            "rule_id": "r1",
            "rule_name": "Active price guard",
            "rule_type": "AVOID_SELECTOR",
            "domain": "a.com",
            "field_name": "price",
            "scraper_id": 0,
            "is_active": True,
            "priority": 10,
            "confidence_score": 0.9,
            "impact_score": 0.7,
            "conditions": {},
            "actions": {},
        }
        inactive_rule = {
            "rule_id": "r2",
            "rule_name": "Deactivated validator",
            "rule_type": "VALIDATION",
            "domain": "a.com",
            "field_name": "price",
            "scraper_id": 0,
            "is_active": False,
            "priority": 5,
            "confidence_score": 0.5,
            "impact_score": 0.4,
            "conditions": {},
            "actions": {},
        }

        async def seeded_fetch(domain: str, scraper_id: int):
            return [active_rule, inactive_rule]

        with patch.object(cache, "_fetch_active_rules", side_effect=seeded_fetch), \
             patch.object(cache, "_refresh_runtime_config", new=AsyncMock(return_value=None)):
            rules = await cache.get_rules_for_field(
                domain="a.com", scraper_id=0, field_name="price"
            )

        assert len(rules) == 1
        assert rules[0]["rule_id"] == "r1"
        assert rules[0]["is_active"] is True

        # Explicit active_only=False round-trip surfaces the inactive row,
        # proving the filter is the only thing hiding it.
        with patch.object(cache, "_refresh_runtime_config", new=AsyncMock(return_value=None)):
            all_rules = await cache.get_rules_for_field(
                domain="a.com", scraper_id=0, field_name="price", active_only=False
            )
        assert {r["rule_id"] for r in all_rules} == {"r1", "r2"}


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
