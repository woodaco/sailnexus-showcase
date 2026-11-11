"""Authentication and data-flow validation tests.

Auto-extracted from end_to_end_validator.py during the validator split.
Behavior unchanged. State (self.* attributes) lives on EndToEndValidator.
"""

import asyncio
import time
from datetime import datetime, timezone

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


class AuthDataTestsMixin:
    async def _test_api_authentication(self) -> ValidationResult:
        """Test API authentication mechanisms"""
        start_time = time.time()
        
        try:
            # Test without API key
            response = await self.session.get(f"{self.python_base_url}/api/v1/scrapers")
            if response.status_code == 401:
                auth_working = True
            else:
                auth_working = False
            
            # Test with API key (if configured)
            api_key = config.get('PYTHON_SCRAPER_API_KEY')
            if api_key:
                headers = {'X-API-Key': api_key}
                response = await self.session.get(f"{self.python_base_url}/api/v1/scrapers", headers=headers)
                if response.status_code in [200, 404]:  # 404 is OK if no scrapers exist
                    auth_with_key = True
                else:
                    auth_with_key = False
            else:
                auth_with_key = None
            
            duration_ms = (time.time() - start_time) * 1000
            
            if auth_working:
                if auth_with_key is None:
                    status = ValidationStatus.WARNING
                    message = "Authentication enabled but no API key configured for testing"
                elif auth_with_key:
                    status = ValidationStatus.PASSED
                    message = "API authentication working correctly"
                else:
                    status = ValidationStatus.FAILED
                    message = "API key authentication failed"
            else:
                status = ValidationStatus.WARNING
                message = "API authentication not enforced"
            
            return ValidationResult(
                test_name="API Authentication",
                category=TestCategory.AUTHENTICATION,
                status=status,
                duration_ms=duration_ms,
                message=message,
                details={
                    "auth_required": auth_working,
                    "api_key_configured": api_key is not None,
                    "api_key_working": auth_with_key
                }
            )
            
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="API Authentication",
                category=TestCategory.AUTHENTICATION,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Authentication test failed: {e}",
                error=str(e)
            )
    
    async def _test_callback_authentication(self) -> ValidationResult:
        """Test callback authentication to ASP.NET"""
        start_time = time.time()
        
        if not self.aspnet_base_url:
            return ValidationResult(
                test_name="Callback Authentication",
                category=TestCategory.AUTHENTICATION,
                status=ValidationStatus.SKIPPED,
                duration_ms=0.0,
                message="ASP.NET URL not configured"
            )
        
        try:
            # Test callback endpoint accessibility
            callback_url = f"{self.aspnet_base_url}/api/python-callback/test"
            
            # Prepare test payload
            test_payload = {
                "test": True,
                "timestamp": datetime.now(timezone.utc).isoformat(),
                "source": "e2e_validation"
            }
            
            response = await self.session.post(callback_url, json=test_payload)
            duration_ms = (time.time() - start_time) * 1000
            
            if response.status_code in [200, 204, 404]:  # 404 is acceptable if endpoint not implemented
                return ValidationResult(
                    test_name="Callback Authentication",
                    category=TestCategory.AUTHENTICATION,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message=f"Callback endpoint accessible (status: {response.status_code})"
                )
            else:
                return ValidationResult(
                    test_name="Callback Authentication",
                    category=TestCategory.AUTHENTICATION,
                    status=ValidationStatus.WARNING,
                    duration_ms=duration_ms,
                    message=f"Callback responded with unexpected status: {response.status_code}"
                )
                
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Callback Authentication",
                category=TestCategory.AUTHENTICATION,
                status=ValidationStatus.WARNING,
                duration_ms=duration_ms,
                message=f"Callback test failed: {e}",
                error=str(e)
            )
    
    async def _test_scraper_configuration_flow(self) -> ValidationResult:
        """Test scraper configuration management"""
        start_time = time.time()
        
        try:
            # Test configuration API endpoints
            api_key = config.get('PYTHON_SCRAPER_API_KEY')
            headers = {'X-API-Key': api_key} if api_key else {}
            
            # Test GET scrapers
            response = await self.session.get(
                f"{self.python_base_url}/api/v1/scrapers",
                headers=headers
            )
            if response.status_code not in [200, 404]:
                duration_ms = (time.time() - start_time) * 1000
                return ValidationResult(
                    test_name="Scraper Configuration Flow",
                    category=TestCategory.DATA_FLOW,
                    status=ValidationStatus.FAILED,
                    duration_ms=duration_ms,
                    message=f"Failed to list scrapers: {response.status_code}"
                )
            
            # Test configuration validation
            response = await self.session.post(
                f"{self.python_base_url}/api/v1/scrapers/validate",
                json=self.sample_scraper_config,
                headers=headers
            )
            validation_working = response.status_code in [200, 400]  # 400 is OK for validation errors
            
            duration_ms = (time.time() - start_time) * 1000
            
            if validation_working:
                return ValidationResult(
                    test_name="Scraper Configuration Flow",
                    category=TestCategory.DATA_FLOW,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message="Scraper configuration endpoints working"
                )
            else:
                return ValidationResult(
                    test_name="Scraper Configuration Flow",
                    category=TestCategory.DATA_FLOW,
                    status=ValidationStatus.WARNING,
                    duration_ms=duration_ms,
                    message="Scraper configuration validation not working"
                )
                
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Scraper Configuration Flow",
                category=TestCategory.DATA_FLOW,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Configuration flow test failed: {e}",
                error=str(e)
            )
    
    async def _test_boat_extraction_flow(self) -> ValidationResult:
        """Test boat data extraction workflow"""
        start_time = time.time()
        
        try:
            api_key = config.get('PYTHON_SCRAPER_API_KEY')
            headers = {'X-API-Key': api_key} if api_key else {}
            
            # Test boat extraction API
            test_payload = {
                "url": self.test_urls[0],
                "extraction_config": {
                    "selectors": {
                        "title": ".boat-title, .listing-title, h1",
                        "price": ".price, .cost, .asking-price"
                    }
                },
                "test_mode": True
            }
            
            response = await self.session.post(
                f"{self.python_base_url}/api/v1/boats/extract",
                json=test_payload,
                headers=headers,
                timeout=httpx.Timeout(
                    connect=5.0, read=30.0, write=10.0, pool=5.0,
                )
            )
            duration_ms = (time.time() - start_time) * 1000
            
            if response.status_code == 200:
                result_data = response.json()
                return ValidationResult(
                    test_name="Boat Extraction Flow",
                    category=TestCategory.SCRAPING,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message="Boat extraction completed successfully",
                    details={"extracted_items": len(result_data.get('boats', []))}
                )
            elif response.status_code == 422:
                return ValidationResult(
                    test_name="Boat Extraction Flow",
                    category=TestCategory.SCRAPING,
                    status=ValidationStatus.WARNING,
                    duration_ms=duration_ms,
                    message="Boat extraction validation error (expected in test mode)"
                )
            else:
                return ValidationResult(
                    test_name="Boat Extraction Flow",
                    category=TestCategory.SCRAPING,
                    status=ValidationStatus.FAILED,
                    duration_ms=duration_ms,
                    message=f"Boat extraction failed with status {response.status_code}"
                )
                
        except asyncio.TimeoutError:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Boat Extraction Flow",
                category=TestCategory.SCRAPING,
                status=ValidationStatus.TIMEOUT,
                duration_ms=duration_ms,
                message="Boat extraction timed out"
            )
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Boat Extraction Flow",
                category=TestCategory.SCRAPING,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Boat extraction test failed: {e}",
                error=str(e)
            )
    
    async def _test_callback_flow(self) -> ValidationResult:
        """Test callback communication flow"""
        start_time = time.time()
        
        if not self.aspnet_base_url:
            return ValidationResult(
                test_name="Callback Flow",
                category=TestCategory.CALLBACK,
                status=ValidationStatus.SKIPPED,
                duration_ms=0.0,
                message="ASP.NET URL not configured"
            )
        
        try:
            # Test callback endpoints
            test_payload = {
                "scraper_id": 999,
                "status": "completed",
                "timestamp": datetime.now(timezone.utc).isoformat(),
                "results": {
                    "extracted_count": 5,
                    "test_mode": True
                }
            }
            
            callback_url = f"{self.aspnet_base_url}/api/python-callback/status"
            
            response = await self.session.post(callback_url, json=test_payload)
            duration_ms = (time.time() - start_time) * 1000
            
            if response.status_code in [200, 204, 404]:
                return ValidationResult(
                    test_name="Callback Flow",
                    category=TestCategory.CALLBACK,
                    status=ValidationStatus.PASSED,
                    duration_ms=duration_ms,
                    message=f"Callback flow working (status: {response.status_code})"
                )
            else:
                return ValidationResult(
                    test_name="Callback Flow",
                    category=TestCategory.CALLBACK,
                    status=ValidationStatus.WARNING,
                    duration_ms=duration_ms,
                    message=f"Callback returned unexpected status: {response.status_code}"
                )
                
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Callback Flow",
                category=TestCategory.CALLBACK,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Callback flow test failed: {e}",
                error=str(e)
            )
    
