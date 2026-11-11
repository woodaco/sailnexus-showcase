"""Configuration and schema validation tests.

Auto-extracted from end_to_end_validator.py during the validator split.
Behavior unchanged. State (self.* attributes) lives on EndToEndValidator.
"""

import asyncio
import time

import httpx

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


def _config():
    """Resolve config via the parent module so mock.patch on
    validators.end_to_end_validator.config flows through here."""
    from validators import end_to_end_validator as _so
    return _so.config


class ConfigSchemaTestsMixin:
    async def _test_target_url_connectivity(self) -> ValidationResult:
        """Test connectivity to target scraping URLs"""
        start_time = time.time()

        try:
            connectivity_results = {}
            accessible_count = 0

            for test_url in self.test_urls:
                try:
                    response = await self.session.get(
                        test_url,
                        timeout=httpx.Timeout(
                            connect=5.0, read=15.0, write=5.0, pool=5.0,
                        ),
                        allow_redirects=True
                    )
                    if response.status_code == 200:
                        connectivity_results[test_url] = {
                            "status": "accessible",
                            "http_status": response.status_code,
                            "content_type": response.headers.get("content-type", "unknown")
                        }
                        accessible_count += 1
                    elif response.status_code in [301, 302, 307, 308]:
                        connectivity_results[test_url] = {
                            "status": "redirect",
                            "http_status": response.status_code
                        }
                        accessible_count += 1  # Redirects are often acceptable
                    elif response.status_code == 403:
                        connectivity_results[test_url] = {
                            "status": "blocked",
                            "http_status": response.status_code,
                            "note": "Cloudflare or bot protection detected"
                        }
                    else:
                        connectivity_results[test_url] = {
                            "status": "error",
                            "http_status": response.status_code
                        }
                except asyncio.TimeoutError:
                    connectivity_results[test_url] = {
                        "status": "timeout",
                        "error": "Connection timed out"
                    }
                except Exception as e:
                    connectivity_results[test_url] = {
                        "status": "error",
                        "error": str(e)[:100]
                    }

            duration_ms = (time.time() - start_time) * 1000
            total_urls = len(self.test_urls)

            if accessible_count == total_urls:
                status = ValidationStatus.PASSED
                message = f"All {total_urls} target URLs are accessible"
            elif accessible_count > 0:
                status = ValidationStatus.WARNING
                message = f"{accessible_count}/{total_urls} target URLs are accessible"
            else:
                status = ValidationStatus.FAILED
                message = "No target URLs are accessible"

            return ValidationResult(
                test_name="Target URL Connectivity",
                category=TestCategory.CONNECTIVITY,
                status=status,
                duration_ms=duration_ms,
                message=message,
                details={
                    "urls_tested": total_urls,
                    "accessible_count": accessible_count,
                    "results": connectivity_results
                }
            )

        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Target URL Connectivity",
                category=TestCategory.CONNECTIVITY,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Target URL connectivity test failed: {e}",
                error=str(e)
            )

    async def _test_scraper_configuration_validity(self) -> ValidationResult:
        """Test scraper configuration validity"""
        start_time = time.time()

        try:
            validation_issues = []
            validation_passed = []

            # Test 1: Validate base URL format
            base_url = self.sample_scraper_config.get("base_url", "")
            if base_url:
                if base_url.startswith(("http://", "https://")):
                    validation_passed.append("base_url_format")
                else:
                    validation_issues.append("base_url must start with http:// or https://")
            else:
                validation_issues.append("base_url is required")

            # Test 2: Validate extraction selectors
            selectors = self.sample_scraper_config.get("extraction_selectors", {})
            if selectors:
                valid_selectors = 0
                for name, selector in selectors.items():
                    if selector and isinstance(selector, str) and len(selector) > 0:
                        valid_selectors += 1
                    else:
                        validation_issues.append(f"Invalid selector for '{name}'")

                if valid_selectors > 0:
                    validation_passed.append(f"extraction_selectors ({valid_selectors} valid)")
            else:
                validation_issues.append("extraction_selectors should be defined")

            # Test 3: Validate scraper name
            name = self.sample_scraper_config.get("name", "")
            if name and len(name) >= 3:
                validation_passed.append("scraper_name")
            else:
                validation_issues.append("Scraper name must be at least 3 characters")

            # Test 4: Validate enabled flag
            if "enabled" in self.sample_scraper_config:
                if isinstance(self.sample_scraper_config["enabled"], bool):
                    validation_passed.append("enabled_flag")
                else:
                    validation_issues.append("enabled must be a boolean")

            # Test 5: Test API endpoint for configuration validation
            api_key = _config().get('PYTHON_SCRAPER_API_KEY')
            headers = {'X-API-Key': api_key} if api_key else {}

            try:
                response = await self.session.post(
                    f"{self.python_base_url}/api/v1/scrapers/validate",
                    json=self.sample_scraper_config,
                    headers=headers,
                    timeout=httpx.Timeout(
                        connect=5.0, read=10.0, write=5.0, pool=5.0,
                    )
                )
                if response.status_code in [200, 400, 422]:
                    validation_passed.append("api_validation_endpoint")
                    if response.status_code == 200:
                        validation_passed.append("config_passed_api_validation")
                    else:
                        api_result = response.json()
                        if "error" in api_result or "detail" in api_result:
                            validation_issues.append(f"API validation: {api_result.get('error') or api_result.get('detail')}")
                else:
                    validation_issues.append(f"API validation endpoint returned unexpected status: {response.status_code}")
            except Exception as api_error:
                validation_issues.append(f"API validation check failed: {str(api_error)[:50]}")

            duration_ms = (time.time() - start_time) * 1000

            if len(validation_issues) == 0:
                status = ValidationStatus.PASSED
                message = f"All {len(validation_passed)} configuration checks passed"
            elif len(validation_passed) > len(validation_issues):
                status = ValidationStatus.WARNING
                message = f"{len(validation_passed)} checks passed, {len(validation_issues)} issues found"
            else:
                status = ValidationStatus.FAILED
                message = f"Configuration validation failed: {len(validation_issues)} issues"

            return ValidationResult(
                test_name="Scraper Configuration Validity",
                category=TestCategory.CONFIGURATION,
                status=status,
                duration_ms=duration_ms,
                message=message,
                details={
                    "passed_checks": validation_passed,
                    "issues": validation_issues,
                    "sample_config": self.sample_scraper_config
                }
            )

        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Scraper Configuration Validity",
                category=TestCategory.CONFIGURATION,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Configuration validity test failed: {e}",
                error=str(e)
            )

    async def _test_extraction_schema_validation(self) -> ValidationResult:
        """Skip — extraction schemas are now DB-driven.

        Phase 2e deleted ``schemas/boat_extraction_schema.py`` together
        with the hardcoded ``BoatDiscoveryResult`` / ``BoatSpecifications``
        Pydantic models. Field-level validation now runs inside
        :class:`extraction_pipeline.json_validator.JsonValidator` against
        the ``FieldSchema`` seed rows on the .NET side. The end-to-end
        validator has no authoritative hardcoded schema to check against
        anymore, so this test is reported as a warning with a clear
        migration note rather than failing on a stale Python model.
        """
        start_time = time.time()

        try:
            schema_tests = [
                (
                    "schema_source",
                    "warning",
                    (
                        "Extraction schemas moved to the .NET "
                        "ExtractionTemplate / FieldSchema seed data in "
                        "Phase 2e; no Python-side schema to validate."
                    ),
                )
            ]

            duration_ms = (time.time() - start_time) * 1000

            passed_tests = sum(1 for _, status, _ in schema_tests if status == "passed")
            total_tests = len(schema_tests)

            # Phase 2e: schema validation now runs on the .NET side, so
            # the Python end-to-end validator only reports a warning
            # with a migration note.
            status = ValidationStatus.WARNING
            message = (
                "Extraction schema validation moved to the .NET "
                "ExtractionTemplate seed data in Phase 2e"
            )

            return ValidationResult(
                test_name="Extraction Schema Validation",
                category=TestCategory.SCHEMA,
                status=status,
                duration_ms=duration_ms,
                message=message,
                details={
                    "tests": [{"name": name, "status": status, "message": msg} for name, status, msg in schema_tests],
                    "passed": passed_tests,
                    "total": total_tests
                }
            )

        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Extraction Schema Validation",
                category=TestCategory.SCHEMA,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Schema validation test failed: {e}",
                error=str(e)
            )

    async def _test_authentication_configuration(self) -> ValidationResult:
        """Test authentication configuration completeness"""
        start_time = time.time()

        try:
            auth_checks = []

            # Check 1: Python Scraper API Key
            api_key = _config().get('PYTHON_SCRAPER_API_KEY')
            if api_key:
                if len(api_key) >= 32:
                    auth_checks.append(("python_api_key", "passed", "API key configured and has sufficient length"))
                else:
                    auth_checks.append(("python_api_key", "warning", f"API key length ({len(api_key)}) is below recommended 32 characters"))
            else:
                auth_checks.append(("python_api_key", "failed", "PYTHON_SCRAPER_API_KEY is not configured"))

            # Check 2: Request Signing Secret
            signing_secret = _config().get('REQUEST_SIGNING_SECRET')
            if signing_secret:
                if len(signing_secret) >= 64:
                    auth_checks.append(("signing_secret", "passed", "Signing secret configured and has sufficient length"))
                else:
                    auth_checks.append(("signing_secret", "warning", f"Signing secret length ({len(signing_secret)}) is below recommended 64 characters"))
            else:
                auth_checks.append(("signing_secret", "warning", "REQUEST_SIGNING_SECRET is not configured (optional but recommended)"))

            # Check 3: ASP.NET callback authentication
            aspnet_url = _config().get('ASPNET_BASE_URL')
            if aspnet_url:
                auth_checks.append(("aspnet_url", "passed", "ASP.NET base URL configured"))

                # Test if callback endpoint requires authentication
                try:
                    response = await self.session.post(
                        f"{aspnet_url}/api/python-callback/test",
                        json={"test": True},
                        timeout=httpx.Timeout(
                            connect=5.0, read=10.0, write=5.0, pool=5.0,
                        )
                    )
                    if response.status_code == 401:
                        auth_checks.append(("aspnet_auth_required", "passed", "ASP.NET callback requires authentication"))
                    elif response.status_code == 200 or response.status_code == 204:
                        auth_checks.append(("aspnet_auth_required", "warning", "ASP.NET callback does not require authentication"))
                    elif response.status_code == 404:
                        auth_checks.append(("aspnet_auth_required", "skipped", "Test endpoint not found"))
                    else:
                        auth_checks.append(("aspnet_auth_required", "warning", f"Unexpected response: {response.status_code}"))
                except Exception as e:
                    auth_checks.append(("aspnet_auth_required", "skipped", f"Could not test: {str(e)[:30]}"))
            else:
                auth_checks.append(("aspnet_url", "warning", "ASP.NET base URL not configured"))

            # Check 4: Environment-specific security
            environment = _config().get('ENVIRONMENT', 'development')
            if environment.lower() in ['production', 'prod']:
                # Production environment checks
                if api_key and len(api_key) >= 32:
                    auth_checks.append(("production_security", "passed", "Production API key meets requirements"))
                else:
                    auth_checks.append(("production_security", "failed", "Production environment requires a strong API key"))
            else:
                auth_checks.append(("development_mode", "passed", f"Running in {environment} mode"))

            # Check 5: LLM authentication (if applicable)
            llm_url = _config().get('LLM_URL')
            if llm_url:
                auth_checks.append(("llm_configured", "passed", "LLM URL configured"))
            else:
                auth_checks.append(("llm_configured", "warning", "LLM URL not configured"))

            duration_ms = (time.time() - start_time) * 1000

            # Calculate results
            passed = sum(1 for _, status, _ in auth_checks if status == "passed")
            warnings = sum(1 for _, status, _ in auth_checks if status == "warning")
            failed = sum(1 for _, status, _ in auth_checks if status == "failed")
            total = len(auth_checks)

            if failed > 0:
                status = ValidationStatus.FAILED
                message = f"Authentication configuration has {failed} critical issues"
            elif warnings > 0:
                status = ValidationStatus.WARNING
                message = f"Authentication configured with {warnings} warnings"
            else:
                status = ValidationStatus.PASSED
                message = f"All {passed} authentication checks passed"

            return ValidationResult(
                test_name="Authentication Configuration",
                category=TestCategory.AUTHENTICATION,
                status=status,
                duration_ms=duration_ms,
                message=message,
                details={
                    "checks": [{"name": name, "status": status, "message": msg} for name, status, msg in auth_checks],
                    "passed": passed,
                    "warnings": warnings,
                    "failed": failed,
                    "total": total
                }
            )

        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return ValidationResult(
                test_name="Authentication Configuration",
                category=TestCategory.AUTHENTICATION,
                status=ValidationStatus.FAILED,
                duration_ms=duration_ms,
                message=f"Authentication configuration test failed: {e}",
                error=str(e)
            )

