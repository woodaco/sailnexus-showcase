"""
Tests for the Extraction Debug Capture System.

These tests verify that the debug_capture module correctly:
- Records pipeline stages with timing information
- Serializes debug data in both camelCase and snake_case
- Tracks data transformations through the pipeline
- Handles edge cases like empty stages, large data, and nested structures
"""

import pytest
import sys
import os
import time
from unittest.mock import AsyncMock

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.debug_capture import (
    PipelineStageCapture,
    PipelineCapture,
    PIPELINE_STAGES,
    get_pipeline_capture,
    enable_pipeline_capture,
    disable_pipeline_capture,
)


# Test Fixtures

@pytest.fixture
def capture():
    """Create a fresh PipelineCapture instance for testing."""
    return PipelineCapture(enabled=True)


@pytest.fixture
def disabled_capture():
    """Create a disabled PipelineCapture instance for testing."""
    return PipelineCapture(enabled=False)


@pytest.fixture
def sample_extraction_data():
    """Provide sample extraction data for testing."""
    return {
        "title": "2005 Catalina 34 MkII",
        "make": "Catalina",
        "model": "34 MkII",
        "year": 2005,
        "price": 75000,
        "currency": "USD",
        "length_overall": 34.0,
        "location": "San Diego, CA",
        "description": "Well-maintained cruiser with many upgrades."
    }


@pytest.fixture
def sample_validation_errors():
    """Provide sample validation errors for testing."""
    return ["Missing required field: source_url", "Invalid price format"]


@pytest.fixture
def sample_validation_warnings():
    """Provide sample validation warnings for testing."""
    return ["Year is suspiciously old", "Price seems low for this model"]


# PipelineStageCapture Tests

class TestPipelineStageCapture:
    """Tests for the PipelineStageCapture dataclass."""

    def test_create_stage_capture_with_minimal_data(self):
        """Test creating a stage capture with minimal required data."""
        stage = PipelineStageCapture(
            step_number=1,
            stage_name="url_input",
            timestamp="2024-01-15T10:30:00"
        )

        assert stage.step_number == 1
        assert stage.stage_name == "url_input"
        assert stage.timestamp == "2024-01-15T10:30:00"
        assert stage.duration_ms == 0.0
        assert stage.success is True
        assert stage.error is None
        assert stage.input_data is None
        assert stage.output_data is None
        assert stage.metadata == {}

    def test_create_stage_capture_with_full_data(self):
        """Test creating a stage capture with all fields populated."""
        stage = PipelineStageCapture(
            step_number=8,
            stage_name="llm_execution",
            timestamp="2024-01-15T10:30:00",
            duration_ms=1500.5,
            success=True,
            error=None,
            input_data={"prompt": "Extract boat data"},
            output_data={"title": "Test Boat"},
            metadata={"model": "llama3"},
            decision="model=llama3",
            field_count=5,
            error_count=0,
            warning_count=1,
            llm_model="llama3",
            token_count=1024,
            repair_method_used="direct",
            repair_notes=["Parsed successfully"],
            validation_errors=[],
            validation_warnings=["Year unverified"],
            completeness_score=0.85,
            semantic_relevance_score=0.90,
            schema_compliance_score=0.95,
            content_accuracy_score=0.88,
            extraction_confidence_score=0.92
        )

        assert stage.llm_model == "llama3"
        assert stage.token_count == 1024
        assert stage.completeness_score == 0.85
        assert len(stage.repair_notes) == 1

    def test_to_dict_camel_case(self):
        """Test conversion to camelCase dictionary for API."""
        stage = PipelineStageCapture(
            step_number=1,
            stage_name="url_input",
            timestamp="2024-01-15T10:30:00",
            duration_ms=100.5,
            field_count=3,
            llm_model="llama3"
        )

        result = stage.to_dict()

        assert "stepNumber" in result
        assert "stageName" in result
        assert "durationMs" in result
        assert "fieldCount" in result
        assert "llmModel" in result
        assert result["stepNumber"] == 1
        assert result["stageName"] == "url_input"
        assert result["durationMs"] == 100.5

    def test_to_dict_snake_case(self):
        """Test conversion to snake_case dictionary for aspnet_client."""
        stage = PipelineStageCapture(
            step_number=1,
            stage_name="url_input",
            timestamp="2024-01-15T10:30:00",
            duration_ms=100.5,
            field_count=3,
            llm_model="llama3"
        )

        result = stage.to_dict_snake_case()

        assert "step_number" in result
        assert "stage_name" in result
        assert "duration_ms" in result
        assert "field_count" in result
        assert "llm_model" in result
        assert result["step_number"] == 1
        assert result["stage_name"] == "url_input"
        assert result["duration_ms"] == 100.5


# PipelineCapture - Basic Operations Tests

class TestPipelineCaptureBasicOperations:
    """Tests for basic PipelineCapture operations."""

    def test_capture_initialization(self, capture):
        """Test that capture initializes with correct defaults."""
        assert capture.enabled is True
        assert capture.scraper_run_id is None
        assert capture.scraper_config_id is None
        assert capture.source_url == ""
        assert capture.stages == []
        assert capture.extraction_success is False
        assert capture.final_stage == ""
        assert capture.quality_score == 0.0
        assert capture.quality_level == "UNKNOWN"

    def test_disabled_capture_initialization(self, disabled_capture):
        """Test that disabled capture is properly configured."""
        assert disabled_capture.enabled is False

    def test_start_capture(self, capture):
        """Test starting a capture session."""
        capture.start_capture(
            scraper_run_id=123,
            scraper_config_id=456,
            url="https://example.com/boat/123"
        )

        assert capture.scraper_run_id == 123
        assert capture.scraper_config_id == 456
        assert capture.source_url == "https://example.com/boat/123"
        assert capture._start_time is not None
        # Should have recorded url_input stage
        assert len(capture.stages) == 1
        assert capture.stages[0].stage_name == "url_input"

    def test_start_capture_when_disabled(self, disabled_capture):
        """Test that starting capture when disabled does nothing."""
        disabled_capture.start_capture(
            scraper_run_id=123,
            scraper_config_id=456,
            url="https://example.com/boat/123"
        )

        assert disabled_capture.scraper_run_id is None
        assert disabled_capture.stages == []

    def test_start_capture_resets_state(self, capture):
        """Test that starting a new capture resets previous state."""
        # First capture
        capture.start_capture(1, 1, "https://first.com")
        capture.extraction_success = True
        capture.quality_score = 0.9

        # Second capture should reset
        capture.start_capture(2, 2, "https://second.com")

        assert capture.scraper_run_id == 2
        assert capture.source_url == "https://second.com"
        assert capture.extraction_success is False
        assert capture.quality_score == 0.0
        assert len(capture.stages) == 1  # Only url_input from second start


# PipelineCapture - Stage Recording Tests

class TestPipelineCaptureStageRecording:
    """Tests for recording pipeline stages."""

    def test_record_stage_basic(self, capture):
        """Test recording a basic stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_stage(
            "html_fetch",
            input_data={"url": "https://example.com"},
            output_data={"html": "<html>...</html>"},
            metadata={"status_code": 200}
        )

        assert len(capture.stages) == 2  # url_input + html_fetch
        stage = capture.stages[1]
        assert stage.stage_name == "html_fetch"
        assert stage.success is True
        assert stage.input_data["url"] == "https://example.com"
        assert stage.metadata["status_code"] == 200

    def test_record_stage_with_error(self, capture):
        """Test recording a stage with an error."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_stage(
            "html_fetch",
            success=False,
            error="Connection timeout"
        )

        stage = capture.stages[1]
        assert stage.success is False
        assert stage.error == "Connection timeout"
        assert capture.overall_error == "Connection timeout"

    def test_record_stage_timing(self, capture):
        """Test that stage timing is recorded correctly."""
        capture.start_capture(1, 1, "https://example.com")

        capture.start_stage("html_fetch")
        time.sleep(0.1)  # Wait 100ms
        capture.record_stage("html_fetch", output_data={"html": "..."})

        stage = capture.stages[1]
        assert stage.duration_ms >= 90  # Should be ~100ms with some tolerance

    def test_record_stage_step_number_from_pipeline_stages(self, capture):
        """Test that step numbers come from PIPELINE_STAGES order."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_stage("llm_execution")
        capture.record_stage("validation")

        llm_stage = capture.stages[1]
        validation_stage = capture.stages[2]

        assert llm_stage.step_number == PIPELINE_STAGES.index("llm_execution") + 1
        assert validation_stage.step_number == PIPELINE_STAGES.index("validation") + 1

    def test_record_stage_custom_step_number_for_unknown_stage(self, capture):
        """Test that unknown stages get sequential step numbers."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_stage("custom_stage_1")
        capture.record_stage("custom_stage_2")

        stage1 = capture.stages[1]
        stage2 = capture.stages[2]

        # Unknown stages get sequential step numbers based on current stage count
        assert stage1.step_number == 2
        assert stage2.step_number == 3

    def test_record_stage_when_disabled(self, disabled_capture):
        """Test that recording stages when disabled does nothing."""
        disabled_capture.record_stage(
            "html_fetch",
            input_data={"url": "https://example.com"}
        )

        assert disabled_capture.stages == []


# PipelineCapture - Specialized Stage Recording Tests

class TestPipelineCaptureSpecializedStages:
    """Tests for specialized stage recording methods."""

    def test_record_llm_stage(self, capture):
        """Test recording an LLM execution stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_llm_stage(
            prompt="Extract boat data from this HTML...",
            response='{"title": "Test Boat", "price": 50000}',
            model="llama3",
            token_count=512
        )

        stage = capture.stages[1]
        assert stage.stage_name == "llm_execution"
        assert stage.llm_model == "llama3"
        assert stage.token_count == 512
        assert "prompt" in stage.input_data
        assert "response" in stage.output_data
        assert "has_markdown_wrapper" in stage.output_data
        assert "brace_balance" in stage.output_data

    def test_record_llm_stage_with_markdown_response(self, capture):
        """Test that markdown wrapper detection works."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_llm_stage(
            prompt="Extract data",
            response='```json\n{"title": "Test"}\n```',
            model="llama3"
        )

        stage = capture.stages[1]
        assert stage.output_data["has_markdown_wrapper"] is True

    def test_record_llm_stage_brace_balance(self, capture):
        """Test that brace balance is calculated correctly."""
        capture.start_capture(1, 1, "https://example.com")

        # Balanced braces
        capture.record_llm_stage(
            prompt="",
            response='{"nested": {"value": 1}}',
            model="llama3"
        )
        assert capture.stages[1].output_data["brace_balance"] == 0

        # Unbalanced braces (missing closing)
        capture.record_llm_stage(
            prompt="",
            response='{"nested": {"value": 1}',
            model="llama3"
        )
        assert capture.stages[2].output_data["brace_balance"] == 1

    def test_record_llm_stage_with_none_response(self, capture):
        """Test that record_llm_stage handles None response without crashing."""
        capture.start_capture(1, 1, "https://example.com")

        # Should not raise TypeError
        capture.record_llm_stage(
            prompt="Extract boat data from this HTML...",
            response=None,
            model="Qwen3.5-9B-Q4_K_M",
            success=False,
            token_count=0
        )

        stage = capture.stages[1]
        assert stage.stage_name == "llm_execution"
        assert stage.success is False
        assert stage.output_data["response"] is None
        assert stage.output_data["response_length"] == 0
        assert stage.output_data["has_markdown_wrapper"] is False
        assert stage.output_data["brace_balance"] == 0

    def test_record_json_repair_stage(self, capture):
        """Test recording a JSON repair stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_json_repair_stage(
            raw_json='{"title": "Test", invalid}',
            parsed_data={"title": "Test"},
            method_used="regex_extraction",
            success=True,
            repair_notes=["Removed invalid syntax", "Extracted key-value pairs"]
        )

        stage = capture.stages[1]
        assert stage.stage_name == "json_repair"
        assert stage.repair_method_used == "regex_extraction"
        assert len(stage.repair_notes) == 2
        assert stage.field_count == 1

    def test_record_json_repair_stage_failure(self, capture):
        """Test recording a failed JSON repair stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_json_repair_stage(
            raw_json="not json at all",
            parsed_data=None,
            method_used="all_methods_failed",
            success=False,
            error="Could not parse JSON from response"
        )

        stage = capture.stages[1]
        assert stage.success is False
        assert stage.error == "Could not parse JSON from response"
        assert stage.field_count == 0

    def test_record_validation_stage(self, capture, sample_validation_errors, sample_validation_warnings):
        """Test recording a validation stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_validation_stage(
            data={"title": "Test"},
            passed=False,
            errors=sample_validation_errors,
            warnings=sample_validation_warnings
        )

        stage = capture.stages[1]
        assert stage.stage_name == "validation"
        assert stage.success is False
        assert stage.error_count == 2
        assert stage.warning_count == 2
        assert stage.validation_errors == sample_validation_errors
        assert stage.validation_warnings == sample_validation_warnings
        assert stage.decision == "failed"

    def test_record_validation_stage_passed(self, capture):
        """Test recording a successful validation stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_validation_stage(
            data={"title": "Test", "price": 50000},
            passed=True,
            errors=[],
            warnings=[]
        )

        stage = capture.stages[1]
        assert stage.success is True
        assert stage.decision == "passed"
        assert stage.error_count == 0

    def test_record_quality_stage(self, capture):
        """Test recording a quality assessment stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_quality_stage(
            quality_score=0.85,
            quality_level="GOOD",
            completeness=0.90,
            semantic_relevance=0.80,
            schema_compliance=0.95,
            content_accuracy=0.82,
            extraction_confidence=0.88
        )

        stage = capture.stages[1]
        assert stage.stage_name == "quality_assessment"
        assert capture.quality_score == 0.85
        assert capture.quality_level == "GOOD"
        assert stage.completeness_score == 0.90
        assert stage.semantic_relevance_score == 0.80
        assert stage.schema_compliance_score == 0.95
        assert stage.success is True  # GOOD is not FAILED or POOR

    def test_record_quality_stage_poor(self, capture):
        """Test that POOR quality level marks stage as unsuccessful."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_quality_stage(
            quality_score=0.25,
            quality_level="POOR"
        )

        stage = capture.stages[1]
        assert stage.success is False

    def test_record_final_output(self, capture, sample_extraction_data):
        """Test recording the final output stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_final_output(
            success=True,
            extracted_data=sample_extraction_data
        )

        stage = capture.stages[1]
        assert stage.stage_name == "final_output"
        assert capture.extraction_success is True
        assert capture.extracted_data == sample_extraction_data
        assert stage.field_count == len(sample_extraction_data)
        assert stage.decision == "success"

    def test_record_final_output_failure(self, capture):
        """Test recording a failed final output stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_final_output(
            success=False,
            error="No valid data extracted"
        )

        stage = capture.stages[1]
        assert stage.success is False
        assert capture.extraction_success is False
        assert capture.overall_error == "No valid data extracted"
        assert stage.decision == "failed"


# PipelineCapture - Learning Rules Tests

class TestPipelineCaptureLearningRules:
    """Tests for recording applied learning rules."""

    def test_record_applied_learning_rule(self, capture):
        """Test recording a single applied learning rule."""
        capture.start_capture(1, 1, "https://example.com")
        capture._current_stage = "content_analysis"

        capture.record_applied_learning_rule(
            rule_id="rule_123",
            rule_name="Price Format Rule",
            rule_type="extraction",
            confidence_score=0.92,
            impact_score=0.75,
            was_successful=True,
            rule_category="price_parsing",
            description="Parse price with currency symbol",
            effect="Extracted price: $75,000"
        )

        assert len(capture.applied_learning_rules) == 1
        rule = capture.applied_learning_rules[0]
        assert rule["rule_id"] == "rule_123"
        assert rule["rule_name"] == "Price Format Rule"
        assert rule["rule_type"] == "extraction"
        assert rule["confidence_score"] == 0.92
        assert rule["applied_at_stage"] == "content_analysis"

    def test_record_applied_learning_rule_with_explicit_stage(self, capture):
        """Test recording a rule with explicit stage override."""
        capture.start_capture(1, 1, "https://example.com")
        capture._current_stage = "content_analysis"

        capture.record_applied_learning_rule(
            rule_id="rule_456",
            rule_name="Navigation Rule",
            rule_type="navigation",
            applied_at_stage="url_input"
        )

        rule = capture.applied_learning_rules[0]
        assert rule["applied_at_stage"] == "url_input"

    def test_record_applied_learning_rule_when_disabled(self, disabled_capture):
        """Test that learning rules are not recorded when disabled."""
        disabled_capture.record_applied_learning_rule(
            rule_id="rule_123",
            rule_name="Test Rule",
            rule_type="test"
        )

        assert disabled_capture.applied_learning_rules == []

    def test_record_applied_learning_rules_from_info(self, capture):
        """Test recording learning rules from info dictionary."""
        capture.start_capture(1, 1, "https://example.com")

        learned_rules_info = {
            "rules_count": 5,
            "avoid_selectors_count": 3,
            "validation_rules_count": 2,
            "fields_requiring_validation": ["price", "year"]
        }

        capture.record_applied_learning_rules_from_info(
            learned_rules_info=learned_rules_info,
            domain="example.com"
        )

        assert len(capture.applied_learning_rules) == 1
        rule = capture.applied_learning_rules[0]
        assert rule["rule_type"] == "domain_ruleset"
        assert "5 learned rules" in rule["description"]
        assert "avoid_selectors=3" in rule["effect"]

    def test_record_applied_learning_rules_from_empty_info(self, capture):
        """Test that empty learning rules info does nothing."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_applied_learning_rules_from_info(
            learned_rules_info=None,
            domain="example.com"
        )

        assert capture.applied_learning_rules == []

        capture.record_applied_learning_rules_from_info(
            learned_rules_info={"rules_count": 0},
            domain="example.com"
        )

        assert capture.applied_learning_rules == []


# PipelineCapture - Data Truncation Tests

class TestPipelineCaptureDataTruncation:
    """Tests for data truncation functionality."""

    def test_truncate_long_string(self, capture):
        """Test that long strings are truncated."""
        long_string = "x" * 200000  # 200K characters
        truncated = capture._truncate_data(long_string)

        assert len(truncated) < len(long_string)
        assert "truncated" in truncated
        assert "200000 chars" in truncated

    def test_truncate_long_list(self, capture):
        """Test that long lists are truncated."""
        long_list = list(range(200))  # 200 items
        truncated = capture._truncate_data(long_list)

        assert len(truncated) == 101  # 100 items + truncation message
        assert "truncated" in str(truncated[-1])

    def test_truncate_nested_dict(self, capture):
        """Test that nested dictionaries are truncated recursively."""
        nested = {
            "level1": {
                "data": "x" * 50000  # 50K characters
            }
        }
        truncated = capture._truncate_data(nested)

        # Nested values get smaller truncation limits
        assert len(truncated["level1"]["data"]) < 50000

    def test_truncate_preserves_none(self, capture):
        """Test that None values are preserved."""
        assert capture._truncate_data(None) is None

    def test_truncate_preserves_small_data(self, capture):
        """Test that small data is not truncated."""
        small_string = "Hello World"
        small_list = [1, 2, 3]
        small_dict = {"a": 1, "b": 2}

        assert capture._truncate_data(small_string) == small_string
        assert capture._truncate_data(small_list) == small_list
        assert capture._truncate_data(small_dict) == small_dict


# PipelineCapture - API Payload Tests

class TestPipelineCaptureAPIPayload:
    """Tests for API payload generation."""

    def test_to_api_payload_basic(self, capture):
        """Test basic API payload generation."""
        capture.start_capture(123, 456, "https://example.com/boat")
        capture.record_stage("html_fetch", output_data={"html": "<html>...</html>"})
        capture.extraction_success = True
        capture.quality_score = 0.85
        capture.quality_level = "GOOD"

        payload = capture.to_api_payload()

        assert payload["scraper_run_id"] == 123
        assert payload["scraper_configuration_id"] == 456
        assert payload["source_url"] == "https://example.com/boat"
        assert payload["extraction_success"] is True
        assert payload["quality_score"] == 0.85
        assert payload["quality_level"] == "GOOD"
        assert len(payload["steps"]) == 2  # url_input + html_fetch

    def test_to_api_payload_calculates_duration(self, capture):
        """Test that total duration is calculated."""
        capture.start_capture(1, 1, "https://example.com")
        time.sleep(0.1)  # Wait 100ms

        payload = capture.to_api_payload()

        assert payload["total_duration_ms"] >= 90  # ~100ms with tolerance

    def test_to_api_payload_includes_learning_rules(self, capture):
        """Test that applied learning rules are included in payload."""
        capture.start_capture(1, 1, "https://example.com")
        capture.record_applied_learning_rule(
            rule_id="rule_123",
            rule_name="Test Rule",
            rule_type="extraction"
        )

        payload = capture.to_api_payload()

        assert len(payload["applied_learning_rules"]) == 1
        assert payload["applied_learning_rules"][0]["rule_id"] == "rule_123"

    def test_to_api_payload_uses_snake_case(self, capture):
        """Test that payload uses snake_case keys."""
        capture.start_capture(1, 1, "https://example.com")

        payload = capture.to_api_payload()

        # All top-level keys should be snake_case
        for key in payload.keys():
            assert "_" in key or key.islower()
            assert not any(c.isupper() for c in key)


# PipelineCapture - Send to Backend Tests

class TestPipelineCaptureSendToBackend:
    """Tests for sending capture data to the backend."""

    @pytest.mark.asyncio
    async def test_send_to_backend_when_disabled(self, disabled_capture):
        """Test that sending is skipped when disabled."""
        result = await disabled_capture.send_to_backend()
        assert result is False

    @pytest.mark.asyncio
    async def test_send_to_backend_when_no_run_id(self, capture):
        """Test that sending is skipped without a scraper run ID."""
        capture.enabled = True
        capture.scraper_run_id = None

        result = await capture.send_to_backend()
        assert result is False

    @pytest.mark.asyncio
    async def test_send_to_backend_success(self, capture):
        """Test successful send to backend."""
        capture.start_capture(123, 456, "https://example.com")

        mock_client = AsyncMock()
        mock_client.report_pipeline_capture = AsyncMock()

        result = await capture.send_to_backend(aspnet_client=mock_client)

        assert result is True
        mock_client.report_pipeline_capture.assert_called_once()

        # Verify payload was passed
        call_args = mock_client.report_pipeline_capture.call_args
        payload = call_args[0][0]
        assert payload["scraper_run_id"] == 123

    @pytest.mark.asyncio
    async def test_send_to_backend_handles_exception(self, capture):
        """Test that exceptions are handled gracefully."""
        capture.start_capture(123, 456, "https://example.com")

        mock_client = AsyncMock()
        mock_client.report_pipeline_capture = AsyncMock(
            side_effect=Exception("Network error")
        )

        result = await capture.send_to_backend(aspnet_client=mock_client)

        assert result is False


# Global Functions Tests

class TestGlobalFunctions:
    """Tests for global capture management functions."""

    def test_enable_pipeline_capture(self):
        """Test enabling pipeline capture globally."""
        capture = enable_pipeline_capture()

        assert capture is not None
        assert capture.enabled is True

    def test_disable_pipeline_capture(self):
        """Test disabling pipeline capture globally."""
        disable_pipeline_capture()

        # Get the capture from contextvars and verify it's disabled
        capture = get_pipeline_capture()
        assert capture is not None
        assert capture.enabled is False

    def test_get_pipeline_capture_creates_instance(self):
        """Test that get_pipeline_capture creates a new instance if needed."""
        # Reset contextvar state
        from extraction.debug_capture import _capture_var
        _capture_var.set(None)

        capture = get_pipeline_capture()

        assert capture is not None


# Pipeline Stages Constants Tests

class TestPipelineStagesConstants:
    """Tests for the PIPELINE_STAGES constant."""

    def test_pipeline_stages_defined(self):
        """Test that all expected pipeline stages are defined."""
        expected_stages = [
            "url_input",
            "html_fetch",
            "content_analysis",
            "content_cleaning",
            "markdown_conversion",
            "pattern_cache",
            "semantic_classification",
            "prompt_construction",
            "llm_execution",
            "json_repair",
            "post_processing",
            "validation",
            "quality_assessment",
            "final_output"
        ]

        assert PIPELINE_STAGES == expected_stages

    def test_pipeline_stages_count(self):
        """Test that there are 14 pipeline stages."""
        assert len(PIPELINE_STAGES) == 14

    def test_pipeline_stages_order(self):
        """Test that stages are in logical order."""
        assert PIPELINE_STAGES.index("url_input") < PIPELINE_STAGES.index("html_fetch")
        assert PIPELINE_STAGES.index("html_fetch") < PIPELINE_STAGES.index("llm_execution")
        assert PIPELINE_STAGES.index("llm_execution") < PIPELINE_STAGES.index("json_repair")
        assert PIPELINE_STAGES.index("validation") < PIPELINE_STAGES.index("final_output")


# Edge Cases and Error Handling Tests

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    def test_record_stage_with_empty_metadata(self, capture):
        """Test recording stage with empty metadata."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_stage("test_stage", metadata={})

        stage = capture.stages[1]
        assert stage.metadata == {}

    def test_record_stage_with_none_input_output(self, capture):
        """Test recording stage with None input and output."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_stage("test_stage", input_data=None, output_data=None)

        stage = capture.stages[1]
        assert stage.input_data is None
        assert stage.output_data is None

    def test_record_multiple_stages(self, capture):
        """Test recording multiple stages in sequence."""
        capture.start_capture(1, 1, "https://example.com")

        for stage_name in PIPELINE_STAGES[1:]:  # Skip url_input (already recorded)
            capture.record_stage(stage_name)

        assert len(capture.stages) == len(PIPELINE_STAGES)
        assert capture.final_stage == "final_output"

    def test_record_stage_updates_final_stage(self, capture):
        """Test that final_stage is updated with each recorded stage."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_stage("html_fetch")
        assert capture.final_stage == "html_fetch"

        capture.record_stage("llm_execution")
        assert capture.final_stage == "llm_execution"

    def test_record_stage_with_very_large_data(self, capture):
        """Test recording stage with very large data gets truncated."""
        capture.start_capture(1, 1, "https://example.com")

        large_html = "<html>" + "x" * 500000 + "</html>"
        capture.record_stage("html_fetch", output_data={"html": large_html})

        stage = capture.stages[1]
        # Data should be truncated
        assert len(str(stage.output_data)) < 500000

    def test_record_llm_stage_with_long_prompt(self, capture):
        """Test that long prompts are truncated in LLM stage."""
        capture.start_capture(1, 1, "https://example.com")

        long_prompt = "x" * 100000  # 100K characters
        capture.record_llm_stage(
            prompt=long_prompt,
            response="{}",
            model="llama3"
        )

        stage = capture.stages[1]
        assert len(stage.input_data["prompt"]) <= 50000
        assert stage.input_data["prompt_length"] == 100000

    def test_record_json_repair_with_long_raw_json(self, capture):
        """Test that long raw JSON is truncated in repair stage."""
        capture.start_capture(1, 1, "https://example.com")

        long_json = '{"data": "' + "x" * 50000 + '"}'
        capture.record_json_repair_stage(
            raw_json=long_json,
            parsed_data={"data": "truncated"},
            method_used="direct",
            success=True
        )

        stage = capture.stages[1]
        assert len(stage.input_data["raw_json"]) <= 20000
        assert stage.input_data["raw_length"] == len(long_json)

    def test_start_stage_without_record(self, capture):
        """Test starting a stage without recording it."""
        capture.start_capture(1, 1, "https://example.com")

        capture.start_stage("test_stage")

        # Stage timing should be set
        assert capture._stage_start_time is not None
        assert capture._current_stage == "test_stage"

    def test_record_stage_without_start_stage(self, capture):
        """Test recording a stage without explicitly starting it."""
        capture.start_capture(1, 1, "https://example.com")

        # Record without start_stage - should still work, just with 0 duration
        capture.record_stage("test_stage")

        stage = capture.stages[1]
        assert stage.duration_ms == 0.0

    def test_multiple_errors_only_first_becomes_overall(self, capture):
        """Test that only the first error becomes the overall error."""
        capture.start_capture(1, 1, "https://example.com")

        capture.record_stage("stage1", success=False, error="First error")
        capture.record_stage("stage2", success=False, error="Second error")

        assert capture.overall_error == "First error"


# Integration-like Tests

class TestIntegrationScenarios:
    """Integration-like tests for complete capture scenarios."""

    def test_successful_extraction_flow(self, capture, sample_extraction_data):
        """Test a complete successful extraction flow."""
        capture.start_capture(1, 1, "https://example.com/boat/123")

        # HTML fetch
        capture.start_stage("html_fetch")
        capture.record_stage("html_fetch", output_data={"html": "<html>boat data</html>"})

        # Content analysis
        capture.record_stage("content_analysis", metadata={"page_type": "listing"})

        # LLM execution
        capture.record_llm_stage(
            prompt="Extract boat data",
            response='{"title": "Test Boat"}',
            model="llama3",
            token_count=256
        )

        # JSON repair
        capture.record_json_repair_stage(
            raw_json='{"title": "Test Boat"}',
            parsed_data={"title": "Test Boat"},
            method_used="direct",
            success=True
        )

        # Validation
        capture.record_validation_stage(
            data=sample_extraction_data,
            passed=True,
            errors=[],
            warnings=[]
        )

        # Quality assessment
        capture.record_quality_stage(
            quality_score=0.90,
            quality_level="EXCELLENT",
            completeness=0.95
        )

        # Final output
        capture.record_final_output(
            success=True,
            extracted_data=sample_extraction_data
        )

        # Verify final state
        assert capture.extraction_success is True
        assert capture.quality_score == 0.90
        assert len(capture.stages) == 8  # url_input + 7 recorded stages

        # Verify payload
        payload = capture.to_api_payload()
        assert payload["extraction_success"] is True
        assert len(payload["steps"]) == 8

    def test_failed_extraction_flow(self, capture):
        """Test a failed extraction flow."""
        capture.start_capture(1, 1, "https://example.com/boat/123")

        # HTML fetch succeeds
        capture.record_stage("html_fetch", output_data={"html": "<html>...</html>"})

        # LLM execution fails
        capture.record_llm_stage(
            prompt="Extract data",
            response="I cannot process this request",
            model="llama3",
            success=False,
            error="No JSON in response"
        )

        # Final output - note: record_final_output explicitly sets overall_error
        # when an error is provided, overwriting any previous error
        capture.record_final_output(
            success=False,
            error="Extraction failed at LLM stage"
        )

        # Verify final state
        assert capture.extraction_success is False
        # record_final_output overwrites overall_error when error is provided
        assert capture.overall_error == "Extraction failed at LLM stage"

        # Verify payload
        payload = capture.to_api_payload()
        assert payload["extraction_success"] is False
        assert payload["overall_error"] is not None

    def test_failed_extraction_preserves_first_error(self, capture):
        """Test that first error is preserved when final_output has no error."""
        capture.start_capture(1, 1, "https://example.com/boat/123")

        # Stage fails with error
        capture.record_stage(
            "html_fetch",
            success=False,
            error="Connection timeout"
        )

        # Final output without explicit error
        capture.record_final_output(success=False)

        # First error should be preserved
        assert capture.overall_error == "Connection timeout"


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
