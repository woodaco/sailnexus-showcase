"""
End-to-End Data Flow Validation for Python Scraper Service

This module provides validation of the entire data flow from
web scraping through to ASP.NET Core backend integration.
"""

import asyncio
import httpx
from transport.http_pool import HttpClientKind, get_client
import time
from datetime import datetime, timezone
from typing import Dict, List, Optional, Any
from dataclasses import dataclass, field
from enum import Enum

from utils.error_handling import with_error_handling
from utils.logging_setup import get_logger
from config import config

logger = get_logger(__name__)


class ValidationStatus(str, Enum):
    """Validation status enumeration"""
    PASSED = "passed"
    FAILED = "failed"
    WARNING = "warning"
    SKIPPED = "skipped"
    TIMEOUT = "timeout"


class TestCategory(str, Enum):
    """Test category enumeration"""
    CONNECTIVITY = "connectivity"
    AUTHENTICATION = "authentication"
    DATA_FLOW = "data_flow"
    SCRAPING = "scraping"
    CALLBACK = "callback"
    PERFORMANCE = "performance"
    INTEGRATION = "integration"
    CONFIGURATION = "configuration"
    SCHEMA = "schema"


@dataclass
class ValidationResult:
    """Individual validation test result"""
    test_name: str
    category: TestCategory
    status: ValidationStatus
    duration_ms: float
    message: str
    details: Dict[str, Any] = field(default_factory=dict)
    timestamp: datetime = field(default_factory=datetime.utcnow)
    error: Optional[str] = None


@dataclass
class EndToEndValidationReport:
    """ validation report"""
    test_run_id: str
    start_time: datetime
    end_time: Optional[datetime]
    total_duration_ms: float
    total_tests: int
    passed_tests: int
    failed_tests: int
    warning_tests: int
    skipped_tests: int
    overall_status: ValidationStatus
    results: List[ValidationResult] = field(default_factory=list)
    summary: Dict[str, Any] = field(default_factory=dict)


from validators.end_to_end import (
    ConnectivityTestsMixin,
    AuthDataTestsMixin,
    IntegrationPerfTestsMixin,
    ConfigSchemaTestsMixin,
    ReportingHelpersMixin,
)


class EndToEndValidator(
    ConnectivityTestsMixin,
    AuthDataTestsMixin,
    IntegrationPerfTestsMixin,
    ConfigSchemaTestsMixin,
    ReportingHelpersMixin,
):
    """ end-to-end validation service.

    Uses database config for timeouts and URLs where available.
    Test-specific settings use derived values from existing configs.
    """

    def __init__(self):
        self.session: Optional[httpx.AsyncClient] = None

        # Timeouts derived from resilience config
        timeout_seconds = config.get('TIMEOUT_SECONDS')
        if timeout_seconds is None:
            raise ValueError("TIMEOUT_SECONDS not configured - resilience config not loaded?")
        self.test_timeout = float(timeout_seconds)  # Per-test timeout
        self.overall_timeout = float(timeout_seconds) * 10  # Overall test suite timeout

        # Configuration from database
        self.aspnet_base_url = config.get('ASPNET_BASE_URL')
        if not self.aspnet_base_url:
            raise ValueError("ASPNET_BASE_URL not configured")

        # Python service URL from scraper config
        python_port = config.get('python_service_port')
        if python_port is None:
            # Try env var as fallback for PORT (bootstrap config)
            import os
            python_port = os.environ.get('PYTHON_SERVICE_PORT')
        if python_port is None:
            raise ValueError("Python service port not configured")
        self.python_base_url = f"http://localhost:{python_port}"

        # Test URLs - these are test fixtures, not production config
        # Use common sailboat marketplace URLs for E2E testing
        self.test_urls = [
            "https://www.yachtworld.com/boats-for-sale/type-sail/",
            "https://www.boattrader.com/boats/type-sail/"
        ]
        
        # Test data
        self.sample_scraper_config = {
            "name": "E2E Test Scraper",
            "base_url": "https://www.yachtworld.com",
            "extraction_selectors": {
                "title": ".boat-title",
                "price": ".price-display",
                "location": ".boat-location"
            },
            "enabled": True,
            "test_mode": True
        }
    
    async def initialize(self) -> bool:
        """Initialize the validator"""
        try:
            self.session = get_client(HttpClientKind.Internal)
            return True
        except Exception as e:
            logger.error(f"Failed to initialize validator: {e}")
            return False
    
    @with_error_handling("run_validation", max_retries=1)
    async def run_validation(self) -> EndToEndValidationReport:
        """Run end-to-end validation"""
        test_run_id = f"e2e_{int(time.time())}"
        start_time = datetime.now(timezone.utc)

        logger.info(f"🔍 Starting end-to-end validation: {test_run_id}")
        
        report = EndToEndValidationReport(
            test_run_id=test_run_id,
            start_time=start_time,
            end_time=None,
            total_duration_ms=0.0,
            total_tests=0,
            passed_tests=0,
            failed_tests=0,
            warning_tests=0,
            skipped_tests=0,
            overall_status=ValidationStatus.FAILED
        )
        
        try:
            # Run all validation tests
            tests = [
                # Connectivity Tests
                self._test_python_service_health(),
                self._test_aspnet_connectivity(),
                self._test_external_dependencies(),
                self._test_target_url_connectivity(),

                # Authentication Tests
                self._test_api_authentication(),
                self._test_callback_authentication(),
                self._test_authentication_configuration(),

                # Configuration Tests
                self._test_scraper_configuration_validity(),

                # Schema Tests
                self._test_extraction_schema_validation(),

                # Data Flow Tests
                self._test_scraper_configuration_flow(),
                self._test_boat_extraction_flow(),
                self._test_callback_flow(),

                # Integration Tests
                self._test_full_scraping_workflow(),
                self._test_semantic_intelligence_integration(),
                self._test_error_handling_flow(),

                # Performance Tests
                self._test_response_times(),
                self._test_concurrent_requests(),
            ]
            
            # Execute tests with timeout protection
            try:
                results = await asyncio.wait_for(
                    asyncio.gather(*tests, return_exceptions=True),
                    timeout=self.overall_timeout
                )
            except asyncio.TimeoutError:
                logger.error("Validation tests timed out")
                timeout_result = ValidationResult(
                    test_name="Overall Timeout",
                    category=TestCategory.PERFORMANCE,
                    status=ValidationStatus.TIMEOUT,
                    duration_ms=self.overall_timeout * 1000,
                    message="Validation tests exceeded overall timeout"
                )
                results = [timeout_result]
            
            # Process results
            for result in results:
                if isinstance(result, Exception):
                    error_result = ValidationResult(
                        test_name="Exception during test",
                        category=TestCategory.INTEGRATION,
                        status=ValidationStatus.FAILED,
                        duration_ms=0.0,
                        message=str(result),
                        error=str(result)
                    )
                    report.results.append(error_result)
                else:
                    report.results.append(result)
            
            # Calculate statistics
            end_time = datetime.now(timezone.utc)
            report.end_time = end_time
            report.total_duration_ms = (end_time - start_time).total_seconds() * 1000
            report.total_tests = len(report.results)
            
            for result in report.results:
                if result.status == ValidationStatus.PASSED:
                    report.passed_tests += 1
                elif result.status == ValidationStatus.FAILED:
                    report.failed_tests += 1
                elif result.status == ValidationStatus.WARNING:
                    report.warning_tests += 1
                elif result.status == ValidationStatus.SKIPPED:
                    report.skipped_tests += 1
            
            # Determine overall status
            if report.failed_tests == 0:
                if report.warning_tests == 0:
                    report.overall_status = ValidationStatus.PASSED
                else:
                    report.overall_status = ValidationStatus.WARNING
            else:
                report.overall_status = ValidationStatus.FAILED
            
            # Generate summary
            report.summary = self._generate_summary(report)
            
            # Log results
            self._log_validation_results(report)
            
            return report
            
        except Exception as e:
            logger.error(f"Validation failed with exception: {e}")
            report.end_time = datetime.now(timezone.utc)
            report.total_duration_ms = (report.end_time - start_time).total_seconds() * 1000
            report.overall_status = ValidationStatus.FAILED
            
            error_result = ValidationResult(
                test_name="Validation Exception",
                category=TestCategory.INTEGRATION,
                status=ValidationStatus.FAILED,
                duration_ms=report.total_duration_ms,
                message=f"Validation failed: {e}",
                error=str(e)
            )
            report.results.append(error_result)
            report.total_tests = 1
            report.failed_tests = 1
            
            return report

async def get_validator() -> EndToEndValidator:
    """Get the global validator instance"""
    global _validator
    if _validator is None:
        _validator = EndToEndValidator()
        await _validator.initialize()
    return _validator


async def run_validation() -> EndToEndValidationReport:
    """Run validation and return report"""
    validator = await get_validator()
    return await validator.run_validation()