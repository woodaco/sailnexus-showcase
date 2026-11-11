"""Connectivity validation tests: Python health, ASP.NET, external deps.

Auto-extracted from end_to_end_validator.py during the validator split.
Behavior unchanged. State (self.* attributes) lives on EndToEndValidator.
"""

import time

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


class ConnectivityTestsMixin:
    async def _test_python_service_health(self) -> ValidationResult:
        """Test Python service health endpoint"""
        start_time = time.time()
        
        try:
            response = await self.session.get(f"{self.python_base_url}/health")
            duration_ms = (time.time() - start_time) * 1000
            
            if response.status_code == 200:
                health_data = response.json()
                return ValidationResult(
                    test_name="Python Service Health",
                    category=TestCategory.CONNECTIVITY,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message="Python service is healthy",
                    details=health_data
                )
            else:
                return ValidationResult(
                    test_name="Python Service Health",
                    category=TestCategory.CONNECTIVITY,
                    status=ValidationStatus.FAILED,
                    duration_ms=duration_ms,
                    message=f"Health check failed with status {response.status_code}"
                )
                
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Python Service Health",
                category=TestCategory.CONNECTIVITY,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Failed to connect to Python service: {e}",
                error=str(e)
            )
    
    async def _test_aspnet_connectivity(self) -> ValidationResult:
        """Test ASP.NET Core connectivity"""
        start_time = time.time()
        
        if not self.aspnet_base_url:
            return ValidationResult(
                test_name="ASP.NET Connectivity",
                category=TestCategory.CONNECTIVITY,
                status=ValidationStatus.SKIPPED,
                duration_ms=0.0,
                message="ASP.NET base URL not configured"
            )
        
        try:
            response = await self.session.get(f"{self.aspnet_base_url}/health")
            duration_ms = (time.time() - start_time) * 1000
            
            if response.status_code == 200:
                return ValidationResult(
                    test_name="ASP.NET Connectivity",
                    category=TestCategory.CONNECTIVITY,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message="ASP.NET service is accessible"
                )
            else:
                return ValidationResult(
                    test_name="ASP.NET Connectivity",
                    category=TestCategory.CONNECTIVITY,
                    status=ValidationStatus.WARNING,
                    duration_ms=duration_ms,
                    message=f"ASP.NET responded with status {response.status_code}"
                )
                
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="ASP.NET Connectivity",
                category=TestCategory.CONNECTIVITY,
                status=ValidationStatus.WARNING,
                duration_ms=duration_ms,
                message=f"ASP.NET not accessible: {e}",
                error=str(e)
            )
    
    async def _test_external_dependencies(self) -> ValidationResult:
        """Test external service dependencies"""
        start_time = time.time()
        
        dependencies = {
            "LLM": config.get('LLM_URL'),
            "Qdrant": config.get('QDRANT_URL'),
            "Redis": config.get('REDIS_URL'),
            "FlareSolverr": config.get('FLARESOLVERR_URL')
        }

        results = {}

        for service_name, service_url in dependencies.items():
            if not service_url:
                results[service_name] = "not_configured"
                continue

            try:
                # Test basic connectivity
                test_url = service_url
                if service_name == "LLM":
                    test_url = f"{service_url}/v1/models"
                elif service_name == "Qdrant":
                    test_url = f"{service_url}/health"
                elif service_name == "FlareSolverr":
                    test_url = f"{service_url}/health"
                
                if service_name == "Redis":
                    # Redis requires special handling
                    results[service_name] = "skipped_special_protocol"
                else:
                    response = await self.session.get(test_url)
                    if response.status_code == 200:
                        results[service_name] = "accessible"
                    else:
                        results[service_name] = f"status_{response.status_code}"
                        
            except Exception as e:
                results[service_name] = f"error: {str(e)[:50]}"
        
        duration_ms = (time.time() - start_time) * 1000
        accessible_count = sum(1 for status in results.values() if status == "accessible")
        total_count = len([url for url in dependencies.values() if url])
        
        if accessible_count == total_count:
            status = ValidationStatus.PASSED
            message = "All external dependencies are accessible"
        elif accessible_count > 0:
            status = ValidationStatus.WARNING
            message = f"{accessible_count}/{total_count} external dependencies accessible"
        else:
            status = ValidationStatus.WARNING
            message = "No external dependencies could be verified"
        
        return ValidationResult(
            test_name="External Dependencies",
            category=TestCategory.CONNECTIVITY,
            status=status,
            duration_ms=duration_ms,
            message=message,
            details=results
        )
    
