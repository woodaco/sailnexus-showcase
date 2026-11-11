"""End-to-end integration and performance validation tests.

Auto-extracted from end_to_end_validator.py during the validator split.
Behavior unchanged. State (self.* attributes) lives on EndToEndValidator.
"""

import asyncio
import time

import httpx

from config import config
from utils.logging_setup import get_logger

from validators.end_to_end_validator import (
    ValidationStatus,
    TestCategory,
    ValidationResult,
)

logger = get_logger(__name__)


def __getattr__(name):
    # Forward to validators.end_to_end_validator so mock.patch reaches mixins.
    if name in ('config',):
        from validators import end_to_end_validator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class IntegrationPerfTestsMixin:
    async def _test_full_scraping_workflow(self) -> ValidationResult:
        """Test complete scraping workflow"""
        start_time = time.time()
        
        try:
            api_key = config.get('PYTHON_SCRAPER_API_KEY')
            headers = {'X-API-Key': api_key} if api_key else {}
            
            # Test complete workflow
            workflow_payload = {
                "url": self.test_urls[0],
                "callback_url": f"{self.aspnet_base_url}/api/python-callback/results" if self.aspnet_base_url else None,
                "test_mode": True,
                "timeout_seconds": 20
            }
            
            response = await self.session.post(
                f"{self.python_base_url}/api/v1/scrape/workflow",
                json=workflow_payload,
                headers=headers,
                timeout=httpx.Timeout(
                    connect=5.0, read=25.0, write=10.0, pool=5.0,
                )
            )
            duration_ms = (time.time() - start_time) * 1000
            
            if response.status_code in [200, 202]:  # 202 for async processing
                workflow_data = response.json()
                return ValidationResult(
                    test_name="Full Scraping Workflow",
                    category=TestCategory.INTEGRATION,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message="Complete scraping workflow executed successfully",
                    details=workflow_data
                )
            else:
                return ValidationResult(
                    test_name="Full Scraping Workflow",
                    category=TestCategory.INTEGRATION,
                    status=ValidationStatus.WARNING,
                    duration_ms=duration_ms,
                    message=f"Workflow returned status {response.status_code}"
                )
                
        except asyncio.TimeoutError:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Full Scraping Workflow",
                category=TestCategory.INTEGRATION,
                status=ValidationStatus.TIMEOUT,
                duration_ms=duration_ms,
                message="Scraping workflow timed out"
            )
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Full Scraping Workflow",
                category=TestCategory.INTEGRATION,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Workflow test failed: {e}",
                error=str(e)
            )
    
    async def _test_semantic_intelligence_integration(self) -> ValidationResult:
        """Test semantic intelligence integration"""
        start_time = time.time()
        
        try:
            api_key = config.get('PYTHON_SCRAPER_API_KEY')
            headers = {'X-API-Key': api_key} if api_key else {}
            
            # Test semantic analysis endpoint
            test_payload = {
                "text": "Beautiful 35-foot sailboat with ocean-ready rigging",
                "analysis_type": "boat_classification"
            }
            
            response = await self.session.post(
                f"{self.python_base_url}/api/v1/semantic/analyze",
                json=test_payload,
                headers=headers
            )
            duration_ms = (time.time() - start_time) * 1000
            
            if response.status_code == 200:
                return ValidationResult(
                    test_name="Semantic Intelligence Integration",
                    category=TestCategory.INTEGRATION,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message="Semantic intelligence working"
                )
            elif response.status_code == 404:
                return ValidationResult(
                    test_name="Semantic Intelligence Integration",
                    category=TestCategory.INTEGRATION,
                    status=ValidationStatus.SKIPPED,
                    duration_ms=duration_ms,
                    message="Semantic intelligence not implemented"
                )
            else:
                return ValidationResult(
                    test_name="Semantic Intelligence Integration",
                    category=TestCategory.INTEGRATION,
                    status=ValidationStatus.WARNING,
                    duration_ms=duration_ms,
                    message=f"Semantic analysis returned status {response.status_code}"
                )
                
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Semantic Intelligence Integration",
                category=TestCategory.INTEGRATION,
                status=ValidationStatus.WARNING,
                duration_ms=duration_ms,
                message=f"Semantic intelligence test failed: {e}",
                error=str(e)
            )
    
    async def _test_error_handling_flow(self) -> ValidationResult:
        """Test error handling and recovery"""
        start_time = time.time()
        
        try:
            api_key = config.get('PYTHON_SCRAPER_API_KEY')
            headers = {'X-API-Key': api_key} if api_key else {}
            
            # Test error scenarios
            error_tests = []
            
            # Test invalid URL
            response = await self.session.post(
                f"{self.python_base_url}/api/v1/boats/extract",
                json={"url": "invalid-url", "test_mode": True},
                headers=headers
            )
            error_tests.append(("invalid_url", response.status_code in [400, 422]))
            
            # Test missing parameters
            response = await self.session.post(
                f"{self.python_base_url}/api/v1/boats/extract",
                json={},
                headers=headers
            )
            error_tests.append(("missing_params", response.status_code in [400, 422]))
            
            duration_ms = (time.time() - start_time) * 1000
            
            passed_tests = sum(1 for _, passed in error_tests if passed)
            total_tests = len(error_tests)
            
            if passed_tests == total_tests:
                return ValidationResult(
                    test_name="Error Handling Flow",
                    category=TestCategory.INTEGRATION,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message="Error handling working correctly",
                    details={"error_tests_passed": f"{passed_tests}/{total_tests}"}
                )
            else:
                return ValidationResult(
                    test_name="Error Handling Flow",
                    category=TestCategory.INTEGRATION,
                    status=ValidationStatus.WARNING,
                    duration_ms=duration_ms,
                    message=f"Some error handling tests failed ({passed_tests}/{total_tests})",
                    details={"error_tests": error_tests}
                )
                
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Error Handling Flow",
                category=TestCategory.INTEGRATION,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Error handling test failed: {e}",
                error=str(e)
            )
    
    async def _test_response_times(self) -> ValidationResult:
        """Test API response times"""
        start_time = time.time()
        
        try:
            response_times = []
            
            # Test health endpoint response time
            for _ in range(3):
                test_start = time.time()
                response = await self.session.get(f"{self.python_base_url}/health")
                test_duration = (time.time() - test_start) * 1000
                response_times.append(test_duration)
                if response.status_code != 200:
                    break
            
            duration_ms = (time.time() - start_time) * 1000
            avg_response_time = sum(response_times) / len(response_times) if response_times else 0
            
            if avg_response_time < 1000:  # Less than 1 second
                status = ValidationStatus.PASSED
                message = f"Response times are good (avg: {avg_response_time:.1f}ms)"
            elif avg_response_time < 5000:  # Less than 5 seconds
                status = ValidationStatus.WARNING
                message = f"Response times are acceptable (avg: {avg_response_time:.1f}ms)"
            else:
                status = ValidationStatus.FAILED
                message = f"Response times are too slow (avg: {avg_response_time:.1f}ms)"
            
            return ValidationResult(
                test_name="Response Times",
                category=TestCategory.PERFORMANCE,
                status=status,
                duration_ms=duration_ms,
                message=message,
                details={
                    "average_response_time_ms": avg_response_time,
                    "response_times": response_times
                }
            )
            
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Response Times",
                category=TestCategory.PERFORMANCE,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Response time test failed: {e}",
                error=str(e)
            )
    
    async def _test_concurrent_requests(self) -> ValidationResult:
        """Test concurrent request handling"""
        start_time = time.time()
        
        try:
            # Make concurrent requests to health endpoint
            concurrent_requests = 5
            tasks = []
            
            for i in range(concurrent_requests):
                task = self.session.get(f"{self.python_base_url}/health")
                tasks.append(task)
            
            responses = await asyncio.gather(*tasks, return_exceptions=True)
            duration_ms = (time.time() - start_time) * 1000
            
            # Close all responses
            successful_responses = 0
            for response in responses:
                if isinstance(response, httpx.Response):
                    if response.status_code == 200:
                        successful_responses += 1
                    response.close()
            
            success_rate = successful_responses / concurrent_requests
            
            if success_rate >= 0.9:  # 90% success rate
                status = ValidationStatus.PASSED
                message = f"Concurrent requests handled well ({successful_responses}/{concurrent_requests})"
            elif success_rate >= 0.5:  # 50% success rate
                status = ValidationStatus.WARNING
                message = f"Some concurrent requests failed ({successful_responses}/{concurrent_requests})"
            else:
                status = ValidationStatus.FAILED
                message = f"Many concurrent requests failed ({successful_responses}/{concurrent_requests})"
            
            return ValidationResult(
                test_name="Concurrent Requests",
                category=TestCategory.PERFORMANCE,
                status=status,
                duration_ms=duration_ms,
                message=message,
                details={
                    "successful_requests": successful_responses,
                    "total_requests": concurrent_requests,
                    "success_rate": success_rate
                }
            )

        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Concurrent Requests",
                category=TestCategory.PERFORMANCE,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Concurrent request test failed: {e}",
                error=str(e)
            )

