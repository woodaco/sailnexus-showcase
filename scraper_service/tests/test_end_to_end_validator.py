"""
Tests for the End-to-End Data Flow Validator module.

Validates the EndToEndValidator, its dataclasses, enums, and validation logic
including configuration checks, schema validation, report generation, and
recommendations.
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock, MagicMock, patch
from datetime import datetime, timezone

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from validators.end_to_end_validator import (
    ValidationStatus,
    TestCategory,
    ValidationResult,
    EndToEndValidationReport,
    EndToEndValidator,
)


# Dataclass / Enum unit tests

class TestValidationStatus:
    """Tests for ValidationStatus enum."""

    def test_all_statuses_exist(self):
        """All expected validation statuses are defined."""
        expected = ["PASSED", "FAILED", "WARNING", "SKIPPED", "TIMEOUT"]
        for name in expected:
            assert hasattr(ValidationStatus, name)

    def test_status_values(self):
        """Status string values are lowercase."""
        assert ValidationStatus.PASSED.value == "passed"
        assert ValidationStatus.FAILED.value == "failed"
        assert ValidationStatus.WARNING.value == "warning"
        assert ValidationStatus.SKIPPED.value == "skipped"
        assert ValidationStatus.TIMEOUT.value == "timeout"

    def test_status_is_string_enum(self):
        """ValidationStatus is a str-based enum."""
        assert isinstance(ValidationStatus.PASSED, str)
        assert ValidationStatus.PASSED == "passed"


class TestTestCategory:
    """Tests for TestCategory enum."""

    def test_all_categories_exist(self):
        """All expected test categories are defined."""
        expected = [
            "CONNECTIVITY", "AUTHENTICATION", "DATA_FLOW",
            "SCRAPING", "CALLBACK", "PERFORMANCE",
            "INTEGRATION", "CONFIGURATION", "SCHEMA"
        ]
        for name in expected:
            assert hasattr(TestCategory, name)

    def test_category_values(self):
        """Category string values are lowercase."""
        assert TestCategory.CONNECTIVITY.value == "connectivity"
        assert TestCategory.SCHEMA.value == "schema"
        assert TestCategory.PERFORMANCE.value == "performance"

    def test_category_is_string_enum(self):
        """TestCategory is a str-based enum."""
        assert isinstance(TestCategory.CONNECTIVITY, str)


class TestValidationResultDataclass:
    """Tests for ValidationResult dataclass."""

    def test_basic_creation(self):
        """Create a ValidationResult with required fields."""
        result = ValidationResult(
            test_name="Test Health",
            category=TestCategory.CONNECTIVITY,
            status=ValidationStatus.PASSED,
            duration_ms=42.5,
            message="All good"
        )
        assert result.test_name == "Test Health"
        assert result.category == TestCategory.CONNECTIVITY
        assert result.status == ValidationStatus.PASSED
        assert result.duration_ms == 42.5
        assert result.message == "All good"

    def test_defaults(self):
        """Default values for optional fields are sensible."""
        result = ValidationResult(
            test_name="t", category=TestCategory.SCRAPING,
            status=ValidationStatus.FAILED, duration_ms=0,
            message=""
        )
        assert result.details == {}
        assert result.error is None
        assert isinstance(result.timestamp, datetime)

    def test_with_details_and_error(self):
        """ValidationResult stores details dict and error string."""
        result = ValidationResult(
            test_name="t", category=TestCategory.DATA_FLOW,
            status=ValidationStatus.FAILED, duration_ms=10,
            message="broken",
            details={"key": "val"},
            error="Connection refused"
        )
        assert result.details["key"] == "val"
        assert result.error == "Connection refused"


class TestEndToEndValidationReport:
    """Tests for EndToEndValidationReport dataclass."""

    def _make_report(self, **overrides):
        """Helper to build a report with sensible defaults."""
        defaults = dict(
            test_run_id="e2e_123",
            start_time=datetime.now(timezone.utc),
            end_time=None,
            total_duration_ms=0.0,
            total_tests=0,
            passed_tests=0,
            failed_tests=0,
            warning_tests=0,
            skipped_tests=0,
            overall_status=ValidationStatus.PASSED,
        )
        defaults.update(overrides)
        return EndToEndValidationReport(**defaults)

    def test_empty_report(self):
        """Create a report with zero tests."""
        report = self._make_report()
        assert report.total_tests == 0
        assert report.results == []
        assert report.summary == {}

    def test_report_with_results(self):
        """Report accumulates result objects."""
        r1 = ValidationResult(
            test_name="A", category=TestCategory.CONNECTIVITY,
            status=ValidationStatus.PASSED, duration_ms=5, message="ok"
        )
        r2 = ValidationResult(
            test_name="B", category=TestCategory.AUTHENTICATION,
            status=ValidationStatus.FAILED, duration_ms=10, message="fail"
        )
        report = self._make_report(
            total_tests=2, passed_tests=1, failed_tests=1,
            overall_status=ValidationStatus.FAILED,
            results=[r1, r2]
        )
        assert report.total_tests == 2
        assert len(report.results) == 2


# EndToEndValidator logic tests (constructor must be patched because it
# reads from global config).

def _make_validator(timeout=30, aspnet_url="http://localhost:5000", python_port="8001"):
    """Create an EndToEndValidator with mocked config."""
    with patch("validators.end_to_end_validator.config") as mock_config:
        def _cfg(key, default=None):
            mapping = {
                'TIMEOUT_SECONDS': timeout,
                'ASPNET_BASE_URL': aspnet_url,
                'python_service_port': python_port,
            }
            return mapping.get(key, default)
        mock_config.get = MagicMock(side_effect=_cfg)
        validator = EndToEndValidator()
    return validator


class TestEndToEndValidatorInit:
    """Tests for EndToEndValidator constructor and config reading."""

    def test_valid_initialization(self):
        """Validator initializes with proper config values."""
        v = _make_validator(timeout=30, aspnet_url="http://backend:5000", python_port="9001")
        assert v.test_timeout == 30.0
        assert v.overall_timeout == 300.0
        assert v.aspnet_base_url == "http://backend:5000"
        assert v.python_base_url == "http://localhost:9001"

    def test_missing_timeout_raises(self):
        """Missing TIMEOUT_SECONDS raises ValueError."""
        with pytest.raises(ValueError, match="TIMEOUT_SECONDS"):
            _make_validator(timeout=None)

    def test_missing_aspnet_url_raises(self):
        """Missing ASPNET_BASE_URL raises ValueError."""
        with pytest.raises(ValueError, match="ASPNET_BASE_URL"):
            _make_validator(aspnet_url="")

    def test_missing_python_port_with_env_fallback(self):
        """Falls back to PYTHON_SERVICE_PORT env var when config has no port."""
        with patch("validators.end_to_end_validator.config") as mock_config:
            def _cfg(key, default=None):
                mapping = {
                    'TIMEOUT_SECONDS': 30,
                    'ASPNET_BASE_URL': 'http://localhost:5000',
                    'python_service_port': None,
                }
                return mapping.get(key, default)
            mock_config.get = MagicMock(side_effect=_cfg)
            with patch.dict(os.environ, {"PYTHON_SERVICE_PORT": "7777"}):
                v = EndToEndValidator()
                assert v.python_base_url == "http://localhost:7777"

    def test_missing_python_port_no_env_raises(self):
        """Missing python port without env fallback raises ValueError."""
        with patch("validators.end_to_end_validator.config") as mock_config:
            def _cfg(key, default=None):
                mapping = {
                    'TIMEOUT_SECONDS': 30,
                    'ASPNET_BASE_URL': 'http://localhost:5000',
                    'python_service_port': None,
                }
                return mapping.get(key, default)
            mock_config.get = MagicMock(side_effect=_cfg)
            with patch.dict(os.environ, {}, clear=True):
                # Remove PYTHON_SERVICE_PORT if present
                os.environ.pop("PYTHON_SERVICE_PORT", None)
                with pytest.raises(ValueError, match="port not configured"):
                    EndToEndValidator()

    def test_sample_scraper_config_has_expected_keys(self):
        """Sample scraper config contains name, base_url, selectors, enabled."""
        v = _make_validator()
        cfg = v.sample_scraper_config
        assert "name" in cfg
        assert "base_url" in cfg
        assert "extraction_selectors" in cfg
        assert "enabled" in cfg
        assert cfg["test_mode"] is True

    def test_test_urls_not_empty(self):
        """Validator has at least one test URL."""
        v = _make_validator()
        assert len(v.test_urls) >= 1
        for url in v.test_urls:
            assert url.startswith("https://")


class TestEndToEndValidatorInitialize:
    """Tests for the async initialize method."""

    @pytest.mark.asyncio
    async def test_initialize_success(self):
        """initialize() returns True and creates an aiohttp session."""
        v = _make_validator()
        result = await v.initialize()
        assert result is True
        assert v.session is not None
        await v.cleanup()

    @pytest.mark.asyncio
    async def test_cleanup_closes_session(self):
        """cleanup() is a no-op; the pooled httpx session stays open.

        The validator now uses the process-wide HTTP pool from
        transport.http_pool, which is closed at process shutdown via
        close_all(). cleanup() intentionally does not close the shared client.
        """
        v = _make_validator()
        await v.initialize()
        session = v.session
        await v.cleanup()
        assert session is not None
        assert not session.is_closed


# Summary and recommendation generation

class TestGenerateSummary:
    """Tests for _generate_summary."""

    def _make_report_with_results(self, results):
        """Helper that builds a report from a list of results."""
        report = EndToEndValidationReport(
            test_run_id="test_run",
            start_time=datetime.now(timezone.utc),
            end_time=datetime.now(timezone.utc),
            total_duration_ms=100.0,
            total_tests=len(results),
            passed_tests=sum(1 for r in results if r.status == ValidationStatus.PASSED),
            failed_tests=sum(1 for r in results if r.status == ValidationStatus.FAILED),
            warning_tests=sum(1 for r in results if r.status == ValidationStatus.WARNING),
            skipped_tests=sum(1 for r in results if r.status == ValidationStatus.SKIPPED),
            overall_status=ValidationStatus.PASSED,
            results=results,
        )
        return report

    def test_summary_with_all_passed(self):
        """Summary shows 100% success rate when all tests pass."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="A", category=TestCategory.CONNECTIVITY,
                             status=ValidationStatus.PASSED, duration_ms=10, message="ok"),
            ValidationResult(test_name="B", category=TestCategory.AUTHENTICATION,
                             status=ValidationStatus.PASSED, duration_ms=20, message="ok"),
        ]
        report = self._make_report_with_results(results)
        summary = v._generate_summary(report)
        assert summary["success_rate"] == 1.0
        assert summary["overall_status"] == report.overall_status.value
        assert len(summary["critical_failures"]) == 0

    def test_summary_with_failures_in_connectivity(self):
        """Connectivity failures appear in critical_failures list."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="NetFail", category=TestCategory.CONNECTIVITY,
                             status=ValidationStatus.FAILED, duration_ms=5,
                             message="cannot connect", error="timeout"),
        ]
        report = self._make_report_with_results(results)
        report.failed_tests = 1
        summary = v._generate_summary(report)
        assert len(summary["critical_failures"]) == 1
        assert summary["critical_failures"][0]["test"] == "NetFail"

    def test_summary_with_data_flow_failure(self):
        """Data flow failures appear in critical_failures."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="DataFlowFail", category=TestCategory.DATA_FLOW,
                             status=ValidationStatus.FAILED, duration_ms=5,
                             message="flow broken"),
        ]
        report = self._make_report_with_results(results)
        summary = v._generate_summary(report)
        assert any(f["test"] == "DataFlowFail" for f in summary["critical_failures"])

    def test_summary_category_breakdown(self):
        """Category breakdown contains correct counts and averages."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="A", category=TestCategory.PERFORMANCE,
                             status=ValidationStatus.PASSED, duration_ms=100, message="ok"),
            ValidationResult(test_name="B", category=TestCategory.PERFORMANCE,
                             status=ValidationStatus.WARNING, duration_ms=200, message="slow"),
        ]
        report = self._make_report_with_results(results)
        summary = v._generate_summary(report)
        perf_stats = summary["category_breakdown"]["performance"]
        assert perf_stats["total"] == 2
        assert perf_stats["passed"] == 1
        assert perf_stats["warnings"] == 1
        assert perf_stats["avg_duration_ms"] == 150.0

    def test_summary_zero_tests_does_not_crash(self):
        """Summary handles zero-test report without division by zero."""
        v = _make_validator()
        report = self._make_report_with_results([])
        report.total_tests = 0
        summary = v._generate_summary(report)
        assert summary["success_rate"] == 0


class TestGenerateRecommendations:
    """Tests for _generate_recommendations."""

    def _make_report_with_results(self, results):
        return EndToEndValidationReport(
            test_run_id="r",
            start_time=datetime.now(timezone.utc),
            end_time=datetime.now(timezone.utc),
            total_duration_ms=0,
            total_tests=len(results),
            passed_tests=0, failed_tests=0, warning_tests=0, skipped_tests=0,
            overall_status=ValidationStatus.FAILED,
            results=results,
        )

    def test_connectivity_failure_recommendation(self):
        """Connectivity failure yields network recommendation."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="net", category=TestCategory.CONNECTIVITY,
                             status=ValidationStatus.FAILED, duration_ms=0, message="fail"),
        ]
        report = self._make_report_with_results(results)
        recs = v._generate_recommendations(report)
        assert any("network" in r.lower() or "connectivity" in r.lower() for r in recs)

    def test_auth_failure_recommendation(self):
        """Authentication failure yields auth recommendation."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="auth", category=TestCategory.AUTHENTICATION,
                             status=ValidationStatus.FAILED, duration_ms=0, message="fail"),
        ]
        report = self._make_report_with_results(results)
        recs = v._generate_recommendations(report)
        assert any("api key" in r.lower() or "authentication" in r.lower() for r in recs)

    def test_performance_warning_recommendation(self):
        """Performance warning yields performance recommendation."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="perf", category=TestCategory.PERFORMANCE,
                             status=ValidationStatus.WARNING, duration_ms=0, message="slow"),
        ]
        report = self._make_report_with_results(results)
        recs = v._generate_recommendations(report)
        assert any("performance" in r.lower() for r in recs)

    def test_callback_warning_recommendation(self):
        """Callback warning yields ASP.NET recommendation."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="cb", category=TestCategory.CALLBACK,
                             status=ValidationStatus.WARNING, duration_ms=0, message="warn"),
        ]
        report = self._make_report_with_results(results)
        recs = v._generate_recommendations(report)
        assert any("asp.net" in r.lower() or "callback" in r.lower() for r in recs)

    def test_high_failure_rate_recommendation(self):
        """More than 50% failures yields general review recommendation."""
        v = _make_validator()
        results = [
            ValidationResult(test_name=f"t{i}", category=TestCategory.INTEGRATION,
                             status=ValidationStatus.FAILED, duration_ms=0, message="fail")
            for i in range(6)
        ] + [
            ValidationResult(test_name="pass", category=TestCategory.INTEGRATION,
                             status=ValidationStatus.PASSED, duration_ms=0, message="ok")
        ]
        report = self._make_report_with_results(results)
        recs = v._generate_recommendations(report)
        assert any("configuration" in r.lower() or "dependencies" in r.lower() for r in recs)

    def test_no_failures_yields_no_recommendations(self):
        """All-passing report yields no recommendations."""
        v = _make_validator()
        results = [
            ValidationResult(test_name="ok", category=TestCategory.CONNECTIVITY,
                             status=ValidationStatus.PASSED, duration_ms=0, message="ok"),
        ]
        report = self._make_report_with_results(results)
        recs = v._generate_recommendations(report)
        assert len(recs) == 0


class TestLogValidationResults:
    """Tests for _log_validation_results."""

    def test_logging_does_not_raise_and_preserves_report(self):
        """Logging a report should complete and leave report data intact."""
        v = _make_validator()
        report = EndToEndValidationReport(
            test_run_id="log_test",
            start_time=datetime.now(timezone.utc),
            end_time=datetime.now(timezone.utc),
            total_duration_ms=100,
            total_tests=2,
            passed_tests=1, failed_tests=1, warning_tests=0, skipped_tests=0,
            overall_status=ValidationStatus.FAILED,
            results=[
                ValidationResult(test_name="A", category=TestCategory.CONNECTIVITY,
                                 status=ValidationStatus.PASSED, duration_ms=10, message="ok"),
                ValidationResult(test_name="B", category=TestCategory.AUTHENTICATION,
                                 status=ValidationStatus.FAILED, duration_ms=10, message="bad"),
            ],
            summary={"recommendations": ["Fix things"]}
        )
        v._log_validation_results(report)
        # Report should be unchanged after logging
        assert report.total_tests == 2
        assert report.test_run_id == "log_test"
        assert len(report.results) == 2
        assert report.overall_status == ValidationStatus.FAILED


# validation report status logic

class TestOverallStatusDetermination:
    """Tests for overall_status logic in run_validation."""

    @pytest.mark.asyncio
    async def test_all_passed_yields_passed(self):
        """When all results are PASSED, overall is PASSED."""
        v = _make_validator()
        await v.initialize()

        # Patch all individual test methods to return PASSED
        passed_result = ValidationResult(
            test_name="test", category=TestCategory.CONNECTIVITY,
            status=ValidationStatus.PASSED, duration_ms=1, message="ok"
        )
        methods = [m for m in dir(v) if m.startswith("_test_")]
        for method in methods:
            setattr(v, method, AsyncMock(return_value=passed_result))

        report = await v.run_validation()
        assert report.overall_status == ValidationStatus.PASSED
        assert report.failed_tests == 0
        await v.cleanup()

    @pytest.mark.asyncio
    async def test_one_failed_yields_failed(self):
        """One FAILED result makes overall status FAILED."""
        v = _make_validator()
        await v.initialize()

        passed = ValidationResult(
            test_name="pass", category=TestCategory.CONNECTIVITY,
            status=ValidationStatus.PASSED, duration_ms=1, message="ok"
        )
        failed = ValidationResult(
            test_name="fail", category=TestCategory.AUTHENTICATION,
            status=ValidationStatus.FAILED, duration_ms=1, message="bad"
        )
        methods = [m for m in dir(v) if m.startswith("_test_")]
        for i, method in enumerate(methods):
            if i == 0:
                setattr(v, method, AsyncMock(return_value=failed))
            else:
                setattr(v, method, AsyncMock(return_value=passed))

        report = await v.run_validation()
        assert report.overall_status == ValidationStatus.FAILED
        assert report.failed_tests >= 1
        await v.cleanup()

    @pytest.mark.asyncio
    async def test_only_warnings_yields_warning(self):
        """Only WARNING results (no failures) produce overall WARNING."""
        v = _make_validator()
        await v.initialize()

        warning = ValidationResult(
            test_name="warn", category=TestCategory.CONNECTIVITY,
            status=ValidationStatus.WARNING, duration_ms=1, message="meh"
        )
        methods = [m for m in dir(v) if m.startswith("_test_")]
        for method in methods:
            setattr(v, method, AsyncMock(return_value=warning))

        report = await v.run_validation()
        assert report.overall_status == ValidationStatus.WARNING
        assert report.failed_tests == 0
        assert report.warning_tests > 0
        await v.cleanup()

    @pytest.mark.asyncio
    async def test_exception_in_test_becomes_failed_result(self):
        """An exception from a test coroutine becomes a FAILED entry."""
        v = _make_validator()
        await v.initialize()

        # Make one test raise an exception
        async def explode():
            raise RuntimeError("boom")

        methods = [m for m in dir(v) if m.startswith("_test_")]
        for i, method in enumerate(methods):
            if i == 0:
                setattr(v, method, explode)
            else:
                passed = ValidationResult(
                    test_name="ok", category=TestCategory.CONNECTIVITY,
                    status=ValidationStatus.PASSED, duration_ms=1, message="ok"
                )
                setattr(v, method, AsyncMock(return_value=passed))

        report = await v.run_validation()
        # The exception should appear as a FAILED result
        exception_results = [r for r in report.results if "Exception" in r.test_name or "boom" in r.message]
        assert len(exception_results) >= 1
        assert report.overall_status == ValidationStatus.FAILED
        await v.cleanup()


# Configuration validity checks (offline, no HTTP)

class TestScraperConfigValidityLogic:
    """Tests for the offline configuration validation logic in _test_scraper_configuration_validity."""

    @pytest.mark.asyncio
    async def test_valid_config_passes_base_url_check(self):
        """Valid base_url with https passes validation."""
        v = _make_validator()
        await v.initialize()

        # Patch the HTTP call in the method to avoid network access
        with patch.object(v.session, 'post', new_callable=AsyncMock) as mock_post:
            mock_response = AsyncMock()
            mock_response.status = 200
            mock_response.__aenter__ = AsyncMock(return_value=mock_response)
            mock_response.__aexit__ = AsyncMock(return_value=False)
            mock_post.return_value = mock_response

            result = await v._test_scraper_configuration_validity()
            # The sample config has valid base_url, selectors, name, enabled
            assert result.status in (ValidationStatus.PASSED, ValidationStatus.WARNING)
            assert result.category == TestCategory.CONFIGURATION
            # Check details contain passed checks
            passed_checks = result.details.get("passed_checks", [])
            assert any("base_url" in c for c in passed_checks)
            assert any("scraper_name" in c for c in passed_checks)
            assert any("enabled_flag" in c for c in passed_checks)

        await v.cleanup()

    @pytest.mark.asyncio
    async def test_invalid_config_detects_issues(self):
        """Config with invalid fields produces issues in details."""
        v = _make_validator()
        v.sample_scraper_config = {
            "name": "ab",  # Too short (< 3 chars)
            "base_url": "ftp://bad-protocol",  # Not http/https
            "extraction_selectors": {},  # Empty selectors
            "enabled": "yes"  # Not boolean
        }
        await v.initialize()

        with patch.object(v.session, 'post', new_callable=AsyncMock) as mock_post:
            mock_response = AsyncMock()
            mock_response.status = 400
            mock_response.json = AsyncMock(return_value={"error": "invalid"})
            mock_response.__aenter__ = AsyncMock(return_value=mock_response)
            mock_response.__aexit__ = AsyncMock(return_value=False)
            mock_post.return_value = mock_response

            result = await v._test_scraper_configuration_validity()
            issues = result.details.get("issues", [])
            # Should detect: bad protocol, empty selectors, short name, non-boolean enabled
            assert len(issues) >= 2
            assert result.status in (ValidationStatus.WARNING, ValidationStatus.FAILED)

        await v.cleanup()


# Schema validation offline tests

class TestExtractionSchemaValidation:
    """Tests for _test_extraction_schema_validation."""

    @pytest.mark.asyncio
    async def test_schema_validation_runs_without_network(self):
        """Schema validation does not require HTTP; it imports and validates locally."""
        v = _make_validator()
        await v.initialize()

        result = await v._test_extraction_schema_validation()
        # This method imports schemas and validates sample data offline
        assert result.category == TestCategory.SCHEMA
        assert result.status in (
            ValidationStatus.PASSED, ValidationStatus.WARNING, ValidationStatus.FAILED
        )
        assert result.duration_ms >= 0
        assert "tests" in result.details or "total" in result.details

        await v.cleanup()


# Authentication configuration checks (offline)

class TestAuthenticationConfiguration:
    """Tests for _test_authentication_configuration."""

    @pytest.mark.asyncio
    async def test_auth_config_check_reports_status(self):
        """Auth config check produces results with checks list."""
        v = _make_validator()
        await v.initialize()

        # Patch HTTP call to ASP.NET
        with patch.object(v.session, 'post', new_callable=AsyncMock) as mock_post:
            mock_response = AsyncMock()
            mock_response.status = 401
            mock_response.__aenter__ = AsyncMock(return_value=mock_response)
            mock_response.__aexit__ = AsyncMock(return_value=False)
            mock_post.return_value = mock_response

            with patch("validators.end_to_end_validator.config") as mock_config:
                def _cfg(key, default=None):
                    mapping = {
                        'PYTHON_SCRAPER_API_KEY': 'a' * 32,
                        'REQUEST_SIGNING_SECRET': 'b' * 64,
                        'ASPNET_BASE_URL': 'http://localhost:5000',
                        'ENVIRONMENT': 'development',
                        'LLM_URL': 'http://localhost:1234',
                    }
                    return mapping.get(key, default)
                mock_config.get = MagicMock(side_effect=_cfg)

                result = await v._test_authentication_configuration()
                assert result.category == TestCategory.AUTHENTICATION
                assert "checks" in result.details
                assert result.details["total"] >= 3

        await v.cleanup()

    @pytest.mark.asyncio
    async def test_auth_config_weak_api_key_warning(self):
        """Short API key produces a warning-level check."""
        v = _make_validator()
        await v.initialize()

        with patch.object(v.session, 'post', new_callable=AsyncMock) as mock_post:
            mock_response = AsyncMock()
            mock_response.status = 404
            mock_response.__aenter__ = AsyncMock(return_value=mock_response)
            mock_response.__aexit__ = AsyncMock(return_value=False)
            mock_post.return_value = mock_response

            with patch("validators.end_to_end_validator.config") as mock_config:
                def _cfg(key, default=None):
                    mapping = {
                        'PYTHON_SCRAPER_API_KEY': 'short',  # < 32 chars
                        'REQUEST_SIGNING_SECRET': None,
                        'ASPNET_BASE_URL': 'http://localhost:5000',
                        'ENVIRONMENT': 'development',
                        'LLM_URL': None,
                    }
                    return mapping.get(key, default)
                mock_config.get = MagicMock(side_effect=_cfg)

                result = await v._test_authentication_configuration()
                checks = result.details.get("checks", [])
                api_key_check = [c for c in checks if c["name"] == "python_api_key"]
                assert len(api_key_check) == 1
                assert api_key_check[0]["status"] == "warning"

        await v.cleanup()


# Global accessor / singleton tests

class TestGlobalAccessors:
    """Tests for module-level get_validator and run_validation."""

    @pytest.mark.asyncio
    async def test_get_validator_returns_same_instance(self):
        """get_validator returns the same object on repeat calls."""
        import validators.end_to_end_validator as mod
        # Reset global
        mod._validator = None

        with patch.object(mod, 'EndToEndValidator') as MockCls:
            instance = MagicMock()
            instance.initialize = AsyncMock(return_value=True)
            MockCls.return_value = instance

            v1 = await mod.get_validator()
            v2 = await mod.get_validator()
            assert v1 is v2
            # Constructor called only once
            assert MockCls.call_count == 1

        mod._validator = None  # Cleanup
