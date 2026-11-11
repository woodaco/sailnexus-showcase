"""
tests for moderation_webhooks API routes.
Tests moderation result processing, analytics, and learning integration.
"""

import pytest
from datetime import datetime
from fastapi import FastAPI
from fastapi.testclient import TestClient

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.moderation_webhooks import (
    router,
    moderation_store,
    ModerationResultStore,
    ModerationStatus,
    CorrectionType,
    ModerationResultRequest,
    FieldCorrection,
)


@pytest.fixture(autouse=True)
def reset_store():
    """Reset the moderation store before each test."""
    moderation_store.results.clear()
    moderation_store.domain_stats.clear()
    moderation_store.field_corrections.clear()
    moderation_store.rejection_reasons.clear()
    moderation_store.quality_scores.clear()
    moderation_store.review_durations.clear()
    yield


@pytest.fixture
def app():
    """Create a FastAPI app with the moderation webhooks router."""
    app = FastAPI()
    app.include_router(router)
    return app


@pytest.fixture
def client(app):
    """Create a test client."""
    return TestClient(app)


@pytest.fixture
def approved_result_payload():
    """Payload for an approved moderation result."""
    return {
        "listingId": 100,
        "extractionCaptureId": 50,
        "reviewId": 1,
        "status": "approved",
        "approvalStatus": True,
        "domain": "yachtworld.com",
        "sourceUrl": "https://yachtworld.com/boats/123",
        "scraperId": 5,
        "runId": 10,
        "qualityScore": 0.92,
        "confidenceScore": 0.88,
        "corrections": [],
        "correctionCount": 0,
        "rejectionReason": None,
        "rejectionCategory": None,
        "reviewedByUserId": 1,
        "reviewedAt": "2025-01-15T10:00:00",
        "reviewDurationMs": 5000,
        "notes": None,
        "metadata": None
    }


@pytest.fixture
def rejected_result_payload():
    """Payload for a rejected moderation result."""
    return {
        "listingId": 200,
        "status": "rejected",
        "approvalStatus": False,
        "domain": "boattrader.com",
        "sourceUrl": "https://boattrader.com/boats/456",
        "qualityScore": 0.25,
        "confidenceScore": 0.3,
        "corrections": [],
        "correctionCount": 0,
        "rejectionReason": "Duplicate listing",
        "rejectionCategory": "duplicate",
        "reviewedByUserId": 2,
        "reviewedAt": "2025-01-15T11:00:00",
        "reviewDurationMs": 2000,
    }


@pytest.fixture
def corrected_result_payload():
    """Payload for a corrected moderation result."""
    return {
        "listingId": 300,
        "status": "corrected",
        "approvalStatus": True,
        "domain": "sailboatlistings.com",
        "sourceUrl": "https://sailboatlistings.com/view/789",
        "qualityScore": 0.7,
        "confidenceScore": 0.6,
        "corrections": [
            {
                "fieldName": "price",
                "originalValue": "75000",
                "correctedValue": "85000",
                "correctionType": "field_value",
                "confidenceBefore": 0.4,
                "confidenceAfter": 0.9,
            },
            {
                "fieldName": "year",
                "originalValue": "2020",
                "correctedValue": "2019",
                "correctionType": "field_value",
                "confidenceBefore": 0.5,
                "confidenceAfter": 0.95,
            }
        ],
        "correctionCount": 2,
        "reviewedByUserId": 1,
        "reviewedAt": "2025-01-15T12:00:00",
        "reviewDurationMs": 8000,
    }


# ModerationResultStore tests

class TestModerationResultStore:
    def test_add_result_returns_id(self):
        """Verify adding a result returns a unique ID."""
        store = ModerationResultStore()
        result = ModerationResultRequest(
            listingId=1, status=ModerationStatus.APPROVED, approvalStatus=True,
            domain="test.com", sourceUrl="https://test.com/1",
            reviewedAt=datetime(2025, 1, 1)
        )
        result_id = store.add_result(result)
        assert isinstance(result_id, str)
        assert len(result_id) == 16

    def test_add_result_stored(self):
        """Verify result is stored in the results dict."""
        store = ModerationResultStore()
        result = ModerationResultRequest(
            listingId=1, status=ModerationStatus.APPROVED, approvalStatus=True,
            domain="test.com", sourceUrl="https://test.com/1",
            reviewedAt=datetime(2025, 1, 1)
        )
        result_id = store.add_result(result)
        assert result_id in store.results

    def test_domain_stats_updated_approved(self):
        """Verify domain stats are updated for approved results."""
        store = ModerationResultStore()
        result = ModerationResultRequest(
            listingId=1, status=ModerationStatus.APPROVED, approvalStatus=True,
            domain="test.com", sourceUrl="https://test.com/1",
            reviewedAt=datetime(2025, 1, 1)
        )
        store.add_result(result)
        assert store.domain_stats["test.com"]["approved"] == 1
        assert store.domain_stats["test.com"]["total"] == 1

    def test_domain_stats_updated_rejected(self):
        """Verify domain stats are updated for rejected results."""
        store = ModerationResultStore()
        result = ModerationResultRequest(
            listingId=2, status=ModerationStatus.REJECTED, approvalStatus=False,
            domain="test.com", sourceUrl="https://test.com/2",
            rejectionReason="bad data", reviewedAt=datetime(2025, 1, 1)
        )
        store.add_result(result)
        assert store.domain_stats["test.com"]["rejected"] == 1

    def test_domain_stats_updated_corrected(self):
        """Verify domain stats are updated for corrected results."""
        store = ModerationResultStore()
        result = ModerationResultRequest(
            listingId=3, status=ModerationStatus.CORRECTED, approvalStatus=True,
            domain="test.com", sourceUrl="https://test.com/3",
            reviewedAt=datetime(2025, 1, 1)
        )
        store.add_result(result)
        assert store.domain_stats["test.com"]["corrected"] == 1

    def test_rejection_reasons_tracked(self):
        """Verify rejection reasons are counted."""
        store = ModerationResultStore()
        for _ in range(3):
            result = ModerationResultRequest(
                listingId=1, status=ModerationStatus.REJECTED, approvalStatus=False,
                domain="test.com", sourceUrl="https://test.com/1",
                rejectionReason="duplicate", reviewedAt=datetime(2025, 1, 1)
            )
            store.add_result(result)
        assert store.rejection_reasons["duplicate"] == 3

    def test_field_corrections_tracked(self):
        """Verify field corrections are counted."""
        store = ModerationResultStore()
        correction = FieldCorrection(
            fieldName="price", correctionType=CorrectionType.FIELD_VALUE,
            confidenceBefore=0.3, confidenceAfter=0.9
        )
        result = ModerationResultRequest(
            listingId=1, status=ModerationStatus.CORRECTED, approvalStatus=True,
            domain="test.com", sourceUrl="https://test.com/1",
            corrections=[correction], reviewedAt=datetime(2025, 1, 1)
        )
        store.add_result(result)
        assert store.field_corrections["test.com:price"] == 1

    def test_quality_scores_tracked(self):
        """Verify quality scores are stored for rolling average."""
        store = ModerationResultStore()
        result = ModerationResultRequest(
            listingId=1, status=ModerationStatus.APPROVED, approvalStatus=True,
            domain="test.com", sourceUrl="https://test.com/1",
            qualityScore=0.85, reviewedAt=datetime(2025, 1, 1)
        )
        store.add_result(result)
        assert len(store.quality_scores) == 1
        assert store.quality_scores[0] == 0.85

    def test_review_durations_tracked(self):
        """Verify review durations are stored."""
        store = ModerationResultStore()
        result = ModerationResultRequest(
            listingId=1, status=ModerationStatus.APPROVED, approvalStatus=True,
            domain="test.com", sourceUrl="https://test.com/1",
            reviewDurationMs=5000, reviewedAt=datetime(2025, 1, 1)
        )
        store.add_result(result)
        assert len(store.review_durations) == 1
        assert store.review_durations[0] == 5000

    def test_max_results_enforced(self):
        """Verify store trims old results when max is reached."""
        store = ModerationResultStore(max_results=3)
        for i in range(5):
            result = ModerationResultRequest(
                listingId=i + 1, status=ModerationStatus.APPROVED, approvalStatus=True,
                domain="test.com", sourceUrl=f"https://test.com/{i}",
                reviewedAt=datetime(2025, 1, 1, 0, i)
            )
            store.add_result(result)
        assert len(store.results) == 3

    def test_get_analytics_empty(self):
        """Verify analytics returns zeros when empty."""
        store = ModerationResultStore()
        analytics = store.get_analytics()
        assert analytics["total_reviews"] == 0
        assert analytics["approval_rate"] == 0

    def test_get_analytics_populated(self):
        """Verify analytics computes correct values."""
        store = ModerationResultStore()
        for status in [ModerationStatus.APPROVED, ModerationStatus.APPROVED, ModerationStatus.REJECTED]:
            result = ModerationResultRequest(
                listingId=1, status=status, approvalStatus=status == ModerationStatus.APPROVED,
                domain="test.com", sourceUrl="https://test.com/1",
                qualityScore=0.8, reviewDurationMs=3000,
                rejectionReason="bad" if status == ModerationStatus.REJECTED else None,
                reviewedAt=datetime(2025, 1, 1)
            )
            store.add_result(result)
        analytics = store.get_analytics()
        assert analytics["total_reviews"] == 3
        assert analytics["approved_count"] == 2
        assert analytics["rejected_count"] == 1
        assert abs(analytics["approval_rate"] - 2 / 3) < 0.01

    def test_get_domain_stats_existing(self):
        """Verify get_domain_stats returns stats for known domain."""
        store = ModerationResultStore()
        result = ModerationResultRequest(
            listingId=1, status=ModerationStatus.APPROVED, approvalStatus=True,
            domain="known.com", sourceUrl="https://known.com/1",
            reviewedAt=datetime(2025, 1, 1)
        )
        store.add_result(result)
        stats = store.get_domain_stats("known.com")
        assert stats["total"] == 1
        assert stats["approved"] == 1

    def test_get_domain_stats_unknown(self):
        """Verify get_domain_stats returns zeros for unknown domain."""
        store = ModerationResultStore()
        stats = store.get_domain_stats("unknown.com")
        assert stats["total"] == 0


# POST /moderation-result endpoint tests

class TestReceiveModerationResult:
    def test_approved_result(self, client, approved_result_payload):
        """Verify approved result is processed successfully."""
        response = client.post("/api/v1/webhooks/moderation-result", json=approved_result_payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["analytics_logged"] is True
        assert data["learning_triggered"] is False

    def test_rejected_result_triggers_learning(self, client, rejected_result_payload):
        """Verify rejected result triggers learning."""
        response = client.post("/api/v1/webhooks/moderation-result", json=rejected_result_payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["learning_triggered"] is True

    def test_corrected_result_triggers_learning(self, client, corrected_result_payload):
        """Verify corrected result triggers learning and pattern updates."""
        response = client.post("/api/v1/webhooks/moderation-result", json=corrected_result_payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["learning_triggered"] is True
        assert data["patterns_updated"] == 2

    def test_result_stored_in_analytics(self, client, approved_result_payload):
        """Verify result is stored in the moderation store."""
        response = client.post("/api/v1/webhooks/moderation-result", json=approved_result_payload)
        assert response.status_code == 200
        assert len(moderation_store.results) == 1

    def test_result_id_returned(self, client, approved_result_payload):
        """Verify a result_id is returned."""
        response = client.post("/api/v1/webhooks/moderation-result", json=approved_result_payload)
        data = response.json()
        assert "result_id" in data
        assert len(data["result_id"]) > 0

    def test_missing_required_field(self, client):
        """Verify missing required fields return 422."""
        response = client.post("/api/v1/webhooks/moderation-result", json={"listingId": 1})
        assert response.status_code == 422

    def test_invalid_status(self, client):
        """Verify invalid status returns validation error."""
        payload = {
            "listingId": 1, "status": "invalid_status", "approvalStatus": True,
            "domain": "test.com", "sourceUrl": "https://test.com/1",
            "reviewedAt": "2025-01-01T00:00:00"
        }
        response = client.post("/api/v1/webhooks/moderation-result", json=payload)
        assert response.status_code == 422


# GET /moderation-analytics endpoint tests

class TestGetModerationAnalytics:
    def test_empty_analytics(self, client):
        """Verify analytics endpoint returns when empty."""
        response = client.get("/api/v1/webhooks/moderation-analytics")
        assert response.status_code == 200
        data = response.json()
        assert data["total_reviews"] == 0

    def test_analytics_after_submissions(self, client, approved_result_payload, rejected_result_payload):
        """Verify analytics reflect submitted results."""
        client.post("/api/v1/webhooks/moderation-result", json=approved_result_payload)
        client.post("/api/v1/webhooks/moderation-result", json=rejected_result_payload)
        response = client.get("/api/v1/webhooks/moderation-analytics")
        assert response.status_code == 200
        data = response.json()
        assert data["total_reviews"] == 2
        assert data["approved_count"] == 1
        assert data["rejected_count"] == 1

    def test_analytics_has_timestamp(self, client):
        """Verify analytics includes a timestamp."""
        response = client.get("/api/v1/webhooks/moderation-analytics")
        data = response.json()
        assert "timestamp" in data


# GET /moderation-analytics/{domain} endpoint tests

class TestGetDomainAnalytics:
    def test_unknown_domain(self, client):
        """Verify unknown domain returns zeros."""
        response = client.get("/api/v1/webhooks/moderation-analytics/unknown.com")
        assert response.status_code == 200
        data = response.json()
        assert data["domain"] == "unknown.com"
        assert data["total_reviews"] == 0

    def test_known_domain(self, client, approved_result_payload):
        """Verify known domain returns correct stats."""
        client.post("/api/v1/webhooks/moderation-result", json=approved_result_payload)
        response = client.get("/api/v1/webhooks/moderation-analytics/yachtworld.com")
        assert response.status_code == 200
        data = response.json()
        assert data["domain"] == "yachtworld.com"
        assert data["total_reviews"] == 1
        assert data["approved"] == 1

    def test_domain_approval_rate(self, client, approved_result_payload, rejected_result_payload):
        """Verify domain approval rate is calculated."""
        # Submit two for same domain
        approved_result_payload["domain"] = "mixed.com"
        approved_result_payload["sourceUrl"] = "https://mixed.com/1"
        rejected_result_payload["domain"] = "mixed.com"
        rejected_result_payload["sourceUrl"] = "https://mixed.com/2"
        client.post("/api/v1/webhooks/moderation-result", json=approved_result_payload)
        client.post("/api/v1/webhooks/moderation-result", json=rejected_result_payload)
        response = client.get("/api/v1/webhooks/moderation-analytics/mixed.com")
        data = response.json()
        assert data["total_reviews"] == 2
        assert data["approval_rate"] == 0.5


# Enum tests

class TestEnums:
    def test_moderation_status_values(self):
        """Verify all moderation statuses exist."""
        assert ModerationStatus.APPROVED == "approved"
        assert ModerationStatus.REJECTED == "rejected"
        assert ModerationStatus.CORRECTED == "corrected"
        assert ModerationStatus.SKIPPED == "skipped"

    def test_correction_type_values(self):
        """Verify all correction types exist."""
        assert CorrectionType.FIELD_VALUE == "field_value"
        assert CorrectionType.FIELD_MAPPING == "field_mapping"
        assert CorrectionType.ELEMENT_SELECTION == "element_selection"
        assert CorrectionType.DATA_FORMAT == "data_format"
        assert CorrectionType.MISSING_DATA == "missing_data"
