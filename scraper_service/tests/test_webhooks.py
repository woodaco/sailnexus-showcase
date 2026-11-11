"""
Tests for the Webhook APIs (moderation_webhooks.py and n8n_webhooks.py).

These tests verify webhook functionality including:
- Callback processing
- Payload validation
- Response handling
- Authentication (API key headers)
- Edge cases: malformed payloads, missing fields
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock, patch
from datetime import datetime, timedelta, timezone
from fastapi.testclient import TestClient
from fastapi import FastAPI

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.moderation_webhooks import (
    router as moderation_router,
    ModerationStatus,
    CorrectionType,
    FieldCorrection,
    ModerationResultRequest,
    ModerationResultResponse,
    ModerationResultStore,
    moderation_store,
)
from api.n8n_webhooks import (
    router as n8n_router,
    DiscoveryWorkflowRequest,
    EnrichmentWorkflowRequest,
    MaintenanceWorkflowRequest,
)


# Test App Setup

# Create test apps for each router
moderation_app = FastAPI()
moderation_app.include_router(moderation_router)
moderation_client = TestClient(moderation_app)

n8n_app = FastAPI()
n8n_app.include_router(n8n_router)
n8n_client = TestClient(n8n_app)


# Fixtures

@pytest.fixture(autouse=True)
def reset_moderation_store():
    """Reset moderation store before and after each test."""
    # Reset before test
    moderation_store.results.clear()
    moderation_store.domain_stats.clear()
    moderation_store.field_corrections.clear()
    moderation_store.rejection_reasons.clear()
    moderation_store.quality_scores.clear()
    moderation_store.review_durations.clear()
    yield
    # Reset after test
    moderation_store.results.clear()
    moderation_store.domain_stats.clear()
    moderation_store.field_corrections.clear()
    moderation_store.rejection_reasons.clear()
    moderation_store.quality_scores.clear()
    moderation_store.review_durations.clear()


@pytest.fixture
def sample_moderation_result():
    """Provide sample moderation result data for testing."""
    return {
        "listingId": 12345,
        "extractionCaptureId": 1001,
        "reviewId": 5001,
        "status": "approved",
        "approvalStatus": True,
        "domain": "yachtworld.com",
        "sourceUrl": "https://yachtworld.com/boats/123",
        "scraperId": 1,
        "runId": 100,
        "qualityScore": 0.85,
        "confidenceScore": 0.92,
        "corrections": [],
        "correctionCount": 0,
        "rejectionReason": None,
        "rejectionCategory": None,
        "reviewedByUserId": 42,
        "reviewedAt": datetime.now(timezone.utc).isoformat(),
        "reviewDurationMs": 15000,
        "notes": "Looks good",
        "metadata": {"version": "1.0"}
    }


@pytest.fixture
def sample_rejected_moderation_result(sample_moderation_result):
    """Provide sample rejected moderation result data."""
    result = sample_moderation_result.copy()
    result.update({
        "status": "rejected",
        "approvalStatus": False,
        "qualityScore": 0.35,
        "rejectionReason": "Incorrect price extraction",
        "rejectionCategory": "data_quality",
        "notes": "Price was extracted incorrectly"
    })
    return result


@pytest.fixture
def sample_corrected_moderation_result(sample_moderation_result):
    """Provide sample corrected moderation result data."""
    result = sample_moderation_result.copy()
    result.update({
        "status": "corrected",
        "approvalStatus": True,
        "qualityScore": 0.65,
        "correctionCount": 2,
        "corrections": [
            {
                "fieldName": "price",
                "originalValue": "$50,000",
                "correctedValue": "$75,000",
                "correctionType": "field_value",
                "xpath": "//div[@class='price']",
                "cssSelector": ".price",
                "confidenceBefore": 0.5,
                "confidenceAfter": 0.95,
                "notes": "Price was misread"
            },
            {
                "fieldName": "year",
                "originalValue": "2005",
                "correctedValue": "2010",
                "correctionType": "data_format",
                "xpath": "//span[@class='year']",
                "cssSelector": ".year",
                "confidenceBefore": 0.6,
                "confidenceAfter": 0.99,
                "notes": "Year was incorrect"
            }
        ]
    })
    return result


@pytest.fixture
def sample_discovery_request():
    """Provide sample discovery workflow request data."""
    return {
        "website_url": "https://yachtworld.com",
        "data_type": "sailboat_listings",
        "max_pages": 50,
        "include_enrichment": True,
        "webhook_callback": "https://n8n.example.com/webhook/callback"
    }


@pytest.fixture
def sample_enrichment_request():
    """Provide sample enrichment workflow request data."""
    return {
        "listings": [
            {"id": "boat-1", "title": "Catalina 34", "make": "Catalina"},
            {"id": "boat-2", "title": "Beneteau 38", "make": "Beneteau"}
        ],
        "batch_size": 10,
        "webhook_callback": "https://n8n.example.com/webhook/enrichment-callback"
    }


@pytest.fixture
def sample_maintenance_request():
    """Provide sample maintenance workflow request data."""
    return {
        "tasks": ["cleanup", "optimize", "health_check"],
        "webhook_callback": "https://n8n.example.com/webhook/maintenance-callback"
    }


# Moderation Webhooks - Model Tests

class TestModerationModels:
    """Tests for moderation webhook Pydantic models."""

    def test_moderation_status_enum_values(self):
        """Test ModerationStatus enum contains expected values."""
        assert ModerationStatus.APPROVED.value == "approved"
        assert ModerationStatus.REJECTED.value == "rejected"
        assert ModerationStatus.CORRECTED.value == "corrected"
        assert ModerationStatus.SKIPPED.value == "skipped"

    def test_correction_type_enum_values(self):
        """Test CorrectionType enum contains expected values."""
        assert CorrectionType.FIELD_VALUE.value == "field_value"
        assert CorrectionType.FIELD_MAPPING.value == "field_mapping"
        assert CorrectionType.ELEMENT_SELECTION.value == "element_selection"
        assert CorrectionType.DATA_FORMAT.value == "data_format"
        assert CorrectionType.MISSING_DATA.value == "missing_data"

    def test_field_correction_model_creation(self):
        """Test FieldCorrection model can be created with valid data."""
        correction = FieldCorrection(
            fieldName="price",
            originalValue="$50,000",
            correctedValue="$75,000",
            correctionType=CorrectionType.FIELD_VALUE,
            xpath="//div[@class='price']",
            cssSelector=".price",
            confidenceBefore=0.5,
            confidenceAfter=0.95,
            notes="Test note"
        )

        assert correction.field_name == "price"
        assert correction.original_value == "$50,000"
        assert correction.corrected_value == "$75,000"
        assert correction.correction_type == CorrectionType.FIELD_VALUE

    def test_moderation_result_request_with_aliases(self, sample_moderation_result):
        """Test ModerationResultRequest handles camelCase aliases correctly."""
        request = ModerationResultRequest(**sample_moderation_result)

        assert request.listing_id == 12345
        assert request.extraction_capture_id == 1001
        assert request.source_url == "https://yachtworld.com/boats/123"
        assert request.quality_score == 0.85

    def test_moderation_result_response_creation(self):
        """Test ModerationResultResponse model creation."""
        response = ModerationResultResponse(
            success=True,
            message="Processed successfully",
            result_id="abc123",
            learning_triggered=True,
            patterns_updated=3,
            analytics_logged=True
        )

        assert response.success is True
        assert response.result_id == "abc123"
        assert response.learning_triggered is True
        assert response.patterns_updated == 3


# Moderation Webhooks - Store Tests

class TestModerationResultStore:
    """Tests for ModerationResultStore functionality."""

    def test_add_result_generates_unique_id(self, sample_moderation_result, reset_moderation_store):
        """Test that add_result generates a unique result ID."""
        request = ModerationResultRequest(**sample_moderation_result)
        result_id = moderation_store.add_result(request)

        assert result_id is not None
        assert len(result_id) == 16
        assert result_id in moderation_store.results

    def test_add_result_updates_domain_stats(self, sample_moderation_result, reset_moderation_store):
        """Test that add_result updates domain statistics."""
        request = ModerationResultRequest(**sample_moderation_result)
        moderation_store.add_result(request)

        domain_stats = moderation_store.domain_stats["yachtworld.com"]
        assert domain_stats["total"] == 1
        assert domain_stats["approved"] == 1
        assert domain_stats["rejected"] == 0

    def test_add_rejected_result_updates_stats(self, sample_rejected_moderation_result, reset_moderation_store):
        """Test that rejected results update stats correctly."""
        request = ModerationResultRequest(**sample_rejected_moderation_result)
        moderation_store.add_result(request)

        domain_stats = moderation_store.domain_stats["yachtworld.com"]
        assert domain_stats["rejected"] == 1
        assert domain_stats["approved"] == 0

    def test_add_corrected_result_updates_stats(self, sample_corrected_moderation_result, reset_moderation_store):
        """Test that corrected results update stats and track corrections."""
        request = ModerationResultRequest(**sample_corrected_moderation_result)
        moderation_store.add_result(request)

        domain_stats = moderation_store.domain_stats["yachtworld.com"]
        assert domain_stats["corrected"] == 1

        # Check field corrections are tracked
        assert "yachtworld.com:price" in moderation_store.field_corrections
        assert "yachtworld.com:year" in moderation_store.field_corrections

    def test_add_result_tracks_rejection_reasons(self, sample_rejected_moderation_result, reset_moderation_store):
        """Test that rejection reasons are tracked."""
        request = ModerationResultRequest(**sample_rejected_moderation_result)
        moderation_store.add_result(request)

        assert "Incorrect price extraction" in moderation_store.rejection_reasons
        assert moderation_store.rejection_reasons["Incorrect price extraction"] == 1

    def test_add_result_tracks_quality_scores(self, sample_moderation_result, reset_moderation_store):
        """Test that quality scores are tracked."""
        request = ModerationResultRequest(**sample_moderation_result)
        moderation_store.add_result(request)

        assert len(moderation_store.quality_scores) == 1
        assert moderation_store.quality_scores[0] == 0.85

    def test_add_result_tracks_review_durations(self, sample_moderation_result, reset_moderation_store):
        """Test that review durations are tracked."""
        request = ModerationResultRequest(**sample_moderation_result)
        moderation_store.add_result(request)

        assert len(moderation_store.review_durations) == 1
        assert moderation_store.review_durations[0] == 15000

    def test_store_respects_max_results_limit(self, sample_moderation_result, reset_moderation_store):
        """Test that store respects max_results limit."""
        store = ModerationResultStore(max_results=3)

        for i in range(5):
            result_data = sample_moderation_result.copy()
            result_data["listingId"] = i + 1
            result_data["reviewedAt"] = (datetime.now(timezone.utc) + timedelta(seconds=i)).isoformat()
            request = ModerationResultRequest(**result_data)
            store.add_result(request)

        # Should only have 3 results (max)
        assert len(store.results) == 3

    def test_get_analytics_returns_correct_data(self, sample_moderation_result, sample_rejected_moderation_result, reset_moderation_store):
        """Test get_analytics returns correct aggregated data."""
        # Add an approved result
        approved = ModerationResultRequest(**sample_moderation_result)
        moderation_store.add_result(approved)

        # Add a rejected result
        rejected = ModerationResultRequest(**sample_rejected_moderation_result)
        moderation_store.add_result(rejected)

        analytics = moderation_store.get_analytics()

        assert analytics["total_reviews"] == 2
        assert analytics["approved_count"] == 1
        assert analytics["rejected_count"] == 1
        assert analytics["approval_rate"] == 0.5

    def test_get_domain_stats_for_unknown_domain(self, reset_moderation_store):
        """Test get_domain_stats returns empty stats for unknown domain."""
        stats = moderation_store.get_domain_stats("unknown-domain.com")

        assert stats["total"] == 0
        assert stats["approved"] == 0
        assert stats["rejected"] == 0
        assert stats["corrected"] == 0


# Moderation Webhooks - Endpoint Tests

class TestModerationWebhookEndpoints:
    """Tests for moderation webhook API endpoints."""

    def test_receive_moderation_result_approved(self, sample_moderation_result, reset_moderation_store):
        """Test receiving an approved moderation result."""
        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json=sample_moderation_result
        )

        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "result_id" in data
        assert data["analytics_logged"] is True

    def test_receive_moderation_result_rejected_triggers_learning(self, sample_rejected_moderation_result, reset_moderation_store):
        """Test that rejected results trigger learning."""
        with patch('api.moderation_webhooks._process_moderation_for_learning', new_callable=AsyncMock):
            response = moderation_client.post(
                "/api/v1/webhooks/moderation-result",
                json=sample_rejected_moderation_result
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert data["learning_triggered"] is True

    def test_receive_moderation_result_corrected_updates_patterns(self, sample_corrected_moderation_result, reset_moderation_store):
        """Test that corrected results update patterns."""
        with patch('api.moderation_webhooks._process_corrections_for_learning', new_callable=AsyncMock):
            response = moderation_client.post(
                "/api/v1/webhooks/moderation-result",
                json=sample_corrected_moderation_result
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert data["patterns_updated"] == 2  # Two corrections

    def test_receive_moderation_result_with_api_key(self, sample_moderation_result, reset_moderation_store):
        """Test receiving moderation result with API key header."""
        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json=sample_moderation_result,
            headers={"X-API-Key": "test-api-key-123"}
        )

        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_receive_moderation_result_missing_required_fields(self, reset_moderation_store):
        """Test receiving moderation result with missing required fields."""
        incomplete_data = {
            "listingId": 12345,
            "status": "approved"
            # Missing domain, sourceUrl, approvalStatus, reviewedAt
        }

        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json=incomplete_data
        )

        # Should return 422 for validation error
        assert response.status_code == 422

    def test_receive_moderation_result_invalid_status(self, sample_moderation_result, reset_moderation_store):
        """Test receiving moderation result with invalid status."""
        sample_moderation_result["status"] = "invalid_status"

        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json=sample_moderation_result
        )

        # Should return 422 for validation error
        assert response.status_code == 422

    def test_get_moderation_analytics_empty(self, reset_moderation_store):
        """Test getting moderation analytics when no data exists."""
        response = moderation_client.get("/api/v1/webhooks/moderation-analytics")

        assert response.status_code == 200
        data = response.json()
        assert data["total_reviews"] == 0
        assert data["approval_rate"] == 0
        assert "timestamp" in data

    def test_get_moderation_analytics_with_data(self, sample_moderation_result, sample_rejected_moderation_result, reset_moderation_store):
        """Test getting moderation analytics with existing data."""
        # Add some data first
        moderation_client.post("/api/v1/webhooks/moderation-result", json=sample_moderation_result)
        moderation_client.post("/api/v1/webhooks/moderation-result", json=sample_rejected_moderation_result)

        response = moderation_client.get("/api/v1/webhooks/moderation-analytics")

        assert response.status_code == 200
        data = response.json()
        assert data["total_reviews"] == 2
        assert data["approved_count"] == 1
        assert data["rejected_count"] == 1

    def test_get_domain_moderation_analytics(self, sample_moderation_result, reset_moderation_store):
        """Test getting domain-specific moderation analytics."""
        # Add some data first
        moderation_client.post("/api/v1/webhooks/moderation-result", json=sample_moderation_result)

        response = moderation_client.get("/api/v1/webhooks/moderation-analytics/yachtworld.com")

        assert response.status_code == 200
        data = response.json()
        assert data["domain"] == "yachtworld.com"
        assert data["total_reviews"] == 1
        assert "timestamp" in data

    def test_get_domain_moderation_analytics_unknown_domain(self, reset_moderation_store):
        """Test getting analytics for unknown domain returns empty stats."""
        response = moderation_client.get("/api/v1/webhooks/moderation-analytics/unknown-domain.com")

        assert response.status_code == 200
        data = response.json()
        assert data["total_reviews"] == 0
        assert data["approval_rate"] == 0


# n8n Webhooks - Model Tests

class TestN8nModels:
    """Tests for n8n webhook Pydantic models."""

    def test_discovery_workflow_request_defaults(self):
        """Test DiscoveryWorkflowRequest default values."""
        request = DiscoveryWorkflowRequest(website_url="https://example.com")

        assert request.website_url == "https://example.com"
        assert request.data_type == "sailboat_listings"
        assert request.max_pages == 50
        assert request.include_enrichment is True
        assert request.webhook_callback is None

    def test_enrichment_workflow_request_validation(self, sample_enrichment_request):
        """Test EnrichmentWorkflowRequest validation."""
        request = EnrichmentWorkflowRequest(**sample_enrichment_request)

        assert len(request.listings) == 2
        assert request.batch_size == 10
        assert request.webhook_callback is not None

    def test_maintenance_workflow_request_validation(self, sample_maintenance_request):
        """Test MaintenanceWorkflowRequest validation."""
        request = MaintenanceWorkflowRequest(**sample_maintenance_request)

        assert len(request.tasks) == 3
        assert "cleanup" in request.tasks


# n8n Webhooks - Endpoint Tests

class TestN8nWebhookEndpoints:
    """Tests for n8n webhook API endpoints."""

    def test_trigger_discovery_workflow(self, sample_discovery_request):
        """Test triggering discovery workflow."""
        with patch('api.n8n_webhooks.execute_discovery_workflow', new_callable=AsyncMock):
            response = n8n_client.post(
                "/api/v1/n8n/webhook/discovery",
                json=sample_discovery_request
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert "workflow_id" in data
            assert "discovery_" in data["workflow_id"]
            assert "estimated_completion" in data

    def test_trigger_discovery_workflow_minimal(self):
        """Test triggering discovery workflow with minimal data."""
        with patch('api.n8n_webhooks.execute_discovery_workflow', new_callable=AsyncMock):
            response = n8n_client.post(
                "/api/v1/n8n/webhook/discovery",
                json={"website_url": "https://example.com"}
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    def test_trigger_discovery_workflow_missing_url(self):
        """Test triggering discovery workflow without required URL."""
        response = n8n_client.post(
            "/api/v1/n8n/webhook/discovery",
            json={"max_pages": 100}
        )

        # Should return 422 for validation error
        assert response.status_code == 422

    def test_trigger_enrichment_workflow(self, sample_enrichment_request):
        """Test deprecated enrichment webhook returns success stub."""
        response = n8n_client.post(
            "/api/v1/n8n/webhook/enrichment",
            json=sample_enrichment_request
        )

        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["listings_count"] == 2

    def test_trigger_enrichment_workflow_empty_listings(self):
        """Test deprecated enrichment webhook with empty listings."""
        response = n8n_client.post(
            "/api/v1/n8n/webhook/enrichment",
            json={"listings": [], "batch_size": 10}
        )

        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["listings_count"] == 0

    def test_trigger_maintenance_workflow(self, sample_maintenance_request):
        """Test triggering maintenance workflow."""
        with patch('api.n8n_webhooks.execute_maintenance_workflow', new_callable=AsyncMock):
            response = n8n_client.post(
                "/api/v1/n8n/webhook/maintenance",
                json=sample_maintenance_request
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert data["tasks"] == ["cleanup", "optimize", "health_check"]
            assert "maintenance_" in data["workflow_id"]

    def test_trigger_error_recovery_workflow(self):
        """Test triggering error recovery workflow."""
        error_data = {
            "error_type": "timeout",
            "context": {
                "url": "https://example.com/page",
                "retry_count": 2
            }
        }

        with patch('api.n8n_webhooks.analyze_error_for_recovery', new_callable=AsyncMock) as mock_analyze, \
             patch('api.n8n_webhooks.execute_error_recovery', new_callable=AsyncMock):

            mock_analyze.return_value = {"type": "retry", "delay": 60, "max_attempts": 2}

            response = n8n_client.post(
                "/api/v1/n8n/webhook/error-recovery",
                json=error_data
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert data["error_type"] == "timeout"
            assert data["recovery_strategy"]["type"] == "retry"

    def test_trigger_error_recovery_unknown_error_type(self):
        """Test triggering error recovery with unknown error type."""
        error_data = {
            "error_type": "unknown_error",
            "context": {}
        }

        with patch('api.n8n_webhooks.analyze_error_for_recovery', new_callable=AsyncMock) as mock_analyze, \
             patch('api.n8n_webhooks.execute_error_recovery', new_callable=AsyncMock):

            mock_analyze.return_value = {"type": "manual_intervention", "notify": True}

            response = n8n_client.post(
                "/api/v1/n8n/webhook/error-recovery",
                json=error_data
            )

            assert response.status_code == 200
            data = response.json()
            assert data["recovery_strategy"]["type"] == "manual_intervention"

    def test_get_workflow_status(self):
        """Workflow status endpoint is intentionally 501 (not yet implemented)."""
        response = n8n_client.get("/api/v1/n8n/status/discovery_2024-01-15T10:30:00")

        # Production explicitly raises HTTPException(501) because workflow
        # tracking requires a database that isn't wired up yet.
        assert response.status_code == 501
        data = response.json()
        assert "not yet implemented" in data.get("detail", "").lower()

    def test_get_workflow_statistics(self):
        """Test getting workflow statistics.

        Enrichment is now handled out-of-band via the Redis enrichment
        stream, so there's no in-process enrichment service to mock.
        """
        with patch('api.n8n_webhooks.get_vector_service') as mock_vs:
            mock_vs.return_value = None

            response = n8n_client.get("/api/v1/n8n/workflows/stats")

            assert response.status_code == 200
            data = response.json()
            assert data["system_status"] == "operational"
            assert "vector_database" in data
            assert "enrichment_service" in data
            assert "workflow_counts" in data
            assert "last_updated" in data


# Edge Cases and Error Handling

class TestWebhookEdgeCases:
    """Tests for edge cases and error handling in webhooks."""

    def test_moderation_result_with_malformed_json(self, reset_moderation_store):
        """Test handling of malformed JSON payload."""
        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            content="not valid json",
            headers={"Content-Type": "application/json"}
        )

        assert response.status_code == 422

    def test_moderation_result_with_empty_body(self, reset_moderation_store):
        """Test handling of empty request body."""
        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json={}
        )

        assert response.status_code == 422

    def test_moderation_result_with_negative_listing_id(self, sample_moderation_result, reset_moderation_store):
        """Test handling of negative listing ID — rejected by the
        ``listingId >= 1`` constraint on ModerationResultRequest."""
        sample_moderation_result["listingId"] = -1

        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json=sample_moderation_result
        )

        assert response.status_code == 422

    def test_moderation_result_with_extremely_long_notes(self, sample_moderation_result, reset_moderation_store):
        """Test that notes exceeding the 10k char cap are rejected."""
        sample_moderation_result["notes"] = "x" * 100000

        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json=sample_moderation_result
        )

        assert response.status_code == 422

    def test_moderation_result_with_null_optional_fields(self, reset_moderation_store):
        """Test handling of null optional fields."""
        minimal_result = {
            "listingId": 1,
            "status": "approved",
            "approvalStatus": True,
            "domain": "test.com",
            "sourceUrl": "https://test.com/boat",
            "reviewedAt": datetime.now(timezone.utc).isoformat(),
            "extractionCaptureId": None,
            "reviewId": None,
            "scraperId": None,
            "runId": None,
            "rejectionReason": None,
            "rejectionCategory": None,
            "reviewedByUserId": None,
            "notes": None,
            "metadata": None
        }

        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json=minimal_result
        )

        assert response.status_code == 200

    def test_n8n_discovery_with_invalid_url_format(self):
        """Test discovery workflow with invalid URL format."""
        # Note: This may or may not be validated depending on Pydantic config
        with patch('api.n8n_webhooks.execute_discovery_workflow', new_callable=AsyncMock):
            response = n8n_client.post(
                "/api/v1/n8n/webhook/discovery",
                json={"website_url": "not-a-valid-url"}
            )

            # If URL validation is not strict, this should succeed
            assert response.status_code in [200, 422]

    def test_n8n_enrichment_with_large_batch(self):
        """Test deprecated enrichment webhook with large listing batch."""
        large_listings = [{"id": f"boat-{i}", "title": f"Boat {i}"} for i in range(1000)]

        response = n8n_client.post(
            "/api/v1/n8n/webhook/enrichment",
            json={"listings": large_listings, "batch_size": 50}
        )

        assert response.status_code == 200
        data = response.json()
        assert data["listings_count"] == 1000

    def test_n8n_maintenance_with_unknown_tasks(self):
        """Test maintenance workflow with unknown task types."""
        with patch('api.n8n_webhooks.execute_maintenance_workflow', new_callable=AsyncMock):
            response = n8n_client.post(
                "/api/v1/n8n/webhook/maintenance",
                json={"tasks": ["unknown_task", "another_unknown"]}
            )

            # Should still accept - unknown tasks are handled in execution
            assert response.status_code == 200

    def test_n8n_error_recovery_with_empty_context(self):
        """Test error recovery with empty context."""
        with patch('api.n8n_webhooks.analyze_error_for_recovery', new_callable=AsyncMock) as mock_analyze, \
             patch('api.n8n_webhooks.execute_error_recovery', new_callable=AsyncMock):

            mock_analyze.return_value = {"type": "manual_intervention", "notify": True}

            response = n8n_client.post(
                "/api/v1/n8n/webhook/error-recovery",
                json={"error_type": "test", "context": {}}
            )

            assert response.status_code == 200


# Integration-like Tests

class TestWebhookIntegration:
    """Integration-style tests for webhook workflows."""

    def test_full_moderation_workflow_approved(self, sample_moderation_result, reset_moderation_store):
        """Test complete moderation workflow for approved listing."""
        # Submit moderation result
        response = moderation_client.post(
            "/api/v1/webhooks/moderation-result",
            json=sample_moderation_result
        )
        assert response.status_code == 200

        # Verify analytics updated
        analytics_response = moderation_client.get("/api/v1/webhooks/moderation-analytics")
        analytics = analytics_response.json()

        assert analytics["total_reviews"] == 1
        assert analytics["approved_count"] == 1

        # Verify domain stats
        domain_response = moderation_client.get(
            f"/api/v1/webhooks/moderation-analytics/{sample_moderation_result['domain']}"
        )
        domain_stats = domain_response.json()

        assert domain_stats["total_reviews"] == 1
        assert domain_stats["approved"] == 1

    def test_full_moderation_workflow_rejected_with_corrections(
        self, sample_corrected_moderation_result, reset_moderation_store
    ):
        """Test complete moderation workflow for rejected listing with corrections."""
        with patch('api.moderation_webhooks._process_moderation_for_learning', new_callable=AsyncMock), \
             patch('api.moderation_webhooks._process_corrections_for_learning', new_callable=AsyncMock):

            # Submit corrected moderation result
            response = moderation_client.post(
                "/api/v1/webhooks/moderation-result",
                json=sample_corrected_moderation_result
            )
            assert response.status_code == 200

            result = response.json()
            assert result["patterns_updated"] == 2

            # Verify corrections tracked
            analytics_response = moderation_client.get("/api/v1/webhooks/moderation-analytics")
            analytics = analytics_response.json()

            assert analytics["corrected_count"] == 1
            assert len(analytics["top_corrected_fields"]) > 0

    def test_multiple_domains_statistics(self, sample_moderation_result, reset_moderation_store):
        """Test statistics tracking across multiple domains."""
        domains = ["yachtworld.com", "boats.com", "sailboatlistings.com"]

        for domain in domains:
            result_data = sample_moderation_result.copy()
            result_data["domain"] = domain
            result_data["sourceUrl"] = f"https://{domain}/boat/123"
            moderation_client.post(
                "/api/v1/webhooks/moderation-result",
                json=result_data
            )

        # Check analytics
        analytics_response = moderation_client.get("/api/v1/webhooks/moderation-analytics")
        analytics = analytics_response.json()

        assert analytics["total_reviews"] == 3
        assert len(analytics["domain_breakdown"]) == 3

        # Verify each domain
        for domain in domains:
            assert domain in analytics["domain_breakdown"]


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
