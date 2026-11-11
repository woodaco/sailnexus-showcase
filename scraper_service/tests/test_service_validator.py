"""
Tests for the Service Health Validator module.

Validates ServiceValidator, ServiceHealth, SystemHealth, health check logic,
overall status calculation, caching, recovery strategies, runtime monitoring,
and reporting.
"""

import pytest
import sys
import os
import time
from unittest.mock import AsyncMock, MagicMock, patch
from datetime import datetime

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from models.enums import ServiceStatus
from validators.service_validator import (
    ServiceCriticality,
    ServiceHealth,
    SystemHealth,
    ServiceValidator,
    _get_ssl_verify_setting,
)


# SSL verify setting

class TestGetSslVerifySetting:
    """Tests for _get_ssl_verify_setting helper."""

    def test_production_always_true(self):
        """Production environment always returns True."""
        with patch.dict(os.environ, {"ENVIRONMENT": "production"}, clear=False):
            assert _get_ssl_verify_setting() is True

    def test_development_default_false(self):
        """Development environment defaults to False (self-signed certs)."""
        with patch.dict(os.environ, {"ENVIRONMENT": "development"}, clear=False):
            os.environ.pop("SSL_VERIFY", None)
            assert _get_ssl_verify_setting() is False

    def test_development_with_ssl_verify_override_true(self):
        """Development environment with SSL_VERIFY=true returns True."""
        with patch.dict(os.environ, {"ENVIRONMENT": "development", "SSL_VERIFY": "true"}, clear=False):
            assert _get_ssl_verify_setting() is True

    def test_local_environment_is_development(self):
        """'local' environment is treated as development."""
        with patch.dict(os.environ, {"ENVIRONMENT": "local"}, clear=False):
            os.environ.pop("SSL_VERIFY", None)
            assert _get_ssl_verify_setting() is False

    def test_staging_environment_is_not_development(self):
        """'staging' environment is treated as non-development (SSL on)."""
        with patch.dict(os.environ, {"ENVIRONMENT": "staging"}, clear=False):
            assert _get_ssl_verify_setting() is True


# Enum tests

class TestServiceCriticality:
    """Tests for ServiceCriticality enum."""

    def test_all_criticalities_exist(self):
        """All expected criticality levels are defined."""
        for name in ["CRITICAL", "IMPORTANT", "OPTIONAL", "ENHANCEMENT"]:
            assert hasattr(ServiceCriticality, name)

    def test_criticality_values(self):
        """Criticality string values are lowercase."""
        assert ServiceCriticality.CRITICAL.value == "critical"
        assert ServiceCriticality.ENHANCEMENT.value == "enhancement"


# ServiceHealth dataclass

class TestServiceHealth:
    """Tests for ServiceHealth dataclass."""

    def _make_health(self, **overrides):
        """Helper to create ServiceHealth with sensible defaults."""
        defaults = dict(
            name="Test Service",
            status=ServiceStatus.HEALTHY,
            criticality=ServiceCriticality.OPTIONAL,
            url="http://localhost:8080",
            response_time_ms=42.0,
            last_check=datetime.now(),
            error_message=None,
            consecutive_failures=0,
            recovery_attempts=0,
            metadata={},
        )
        defaults.update(overrides)
        return ServiceHealth(**defaults)

    def test_basic_creation(self):
        """Create ServiceHealth with basic fields."""
        health = self._make_health()
        assert health.name == "Test Service"
        assert health.status == ServiceStatus.HEALTHY
        assert health.consecutive_failures == 0

    def test_to_dict(self):
        """to_dict returns JSON-serializable dictionary."""
        health = self._make_health(
            metadata={'type': 'api'},
            error_message="something wrong"
        )
        d = health.to_dict()
        assert d['status'] == 'healthy'
        assert d['criticality'] == 'optional'
        assert isinstance(d['last_check'], str)
        assert d['metadata'] == {'type': 'api'}

    def test_to_dict_with_unhealthy_status(self):
        """to_dict serializes UNHEALTHY status correctly."""
        health = self._make_health(
            status=ServiceStatus.UNHEALTHY,
            error_message="connection refused"
        )
        d = health.to_dict()
        assert d['status'] == 'unhealthy'


# SystemHealth dataclass

class TestSystemHealth:
    """Tests for SystemHealth dataclass."""

    def test_to_dict(self):
        """SystemHealth.to_dict returns correct structure."""
        service = ServiceHealth(
            name="SVC", status=ServiceStatus.HEALTHY,
            criticality=ServiceCriticality.CRITICAL,
            url="http://example.com",
            response_time_ms=10.0,
            last_check=datetime.now(),
            error_message=None,
            consecutive_failures=0,
            recovery_attempts=0,
            metadata={}
        )
        system = SystemHealth(
            overall_status=ServiceStatus.HEALTHY,
            services={'svc': service},
            last_update=datetime.now(),
            startup_complete=True,
            runtime_checks_enabled=False,
        )
        d = system.to_dict()
        assert d['overall_status'] == 'healthy'
        assert 'svc' in d['services']
        assert isinstance(d['last_update'], str)
        assert d['startup_complete'] is True
        assert d['runtime_checks_enabled'] is False


# ServiceValidator initialization (mocked config and clients)

@pytest.fixture
def mock_config():
    """Fixture to patch config for ServiceValidator initialization."""
    def _cfg(key, default=None):
        mapping = {
            'ASPNET_BASE_URL': 'http://localhost:5000',
            'FLARESOLVERR_URL': 'http://localhost:8191',
            'LLM_URL': 'http://localhost:1234',
            'LLM_MODEL': 'llama3',
            'QDRANT_URL': 'http://localhost:6333',
            'REDIS_URL': 'redis://localhost:6379',
            'PYTHON_SCRAPER_API_KEY': 'testkey123',
        }
        return mapping.get(key, default)

    with patch("validators.service.validator.config") as mock_cfg, \
         patch("validators.service.checks.config") as mock_cfg_checks, \
         patch("validators.service.recovery.config") as mock_cfg_recovery:
        mock_cfg.get = MagicMock(side_effect=_cfg)
        mock_cfg_checks.get = MagicMock(side_effect=_cfg)
        mock_cfg_recovery.get = MagicMock(side_effect=_cfg)

        with patch("validators.service.validator.get_aspnet_client"):
            with patch("validators.service.validator.FlareSolverrClient"):
                with patch("validators.service.validator.get_transport"):
                    yield mock_cfg


class TestServiceValidatorInit:
    """Tests for ServiceValidator initialization."""

    def test_default_initialization(self, mock_config):
        """Validator initializes with expected services."""
        sv = ServiceValidator()
        assert 'aspnet' in sv.services
        assert 'flaresolverr' in sv.services
        assert 'llm' in sv.services
        assert 'qdrant' in sv.services
        assert 'redis' in sv.services

    def test_service_criticalities(self, mock_config):
        """Services have correct criticality levels."""
        sv = ServiceValidator()
        assert sv.services['aspnet'].criticality == ServiceCriticality.CRITICAL
        assert sv.services['flaresolverr'].criticality == ServiceCriticality.IMPORTANT
        assert sv.services['llm'].criticality == ServiceCriticality.OPTIONAL
        assert sv.services['qdrant'].criticality == ServiceCriticality.OPTIONAL
        assert sv.services['redis'].criticality == ServiceCriticality.ENHANCEMENT

    def test_service_initial_status_unknown(self, mock_config):
        """All services start with UNKNOWN status."""
        sv = ServiceValidator()
        for service in sv.services.values():
            assert service.status == ServiceStatus.UNKNOWN

    def test_auto_recovery_enabled_by_default(self, mock_config):
        """Auto recovery is enabled by default."""
        sv = ServiceValidator()
        assert sv.enable_auto_recovery is True

    def test_auto_recovery_disabled(self, mock_config):
        """Auto recovery can be disabled."""
        sv = ServiceValidator(enable_auto_recovery=False)
        assert sv.enable_auto_recovery is False

    def test_custom_check_interval(self, mock_config):
        """Custom check interval is stored."""
        sv = ServiceValidator(check_interval=120)
        assert sv.check_interval == 120

    def test_startup_not_complete_initially(self, mock_config):
        """Startup is not complete initially."""
        sv = ServiceValidator()
        assert sv.startup_complete is False

    def test_recovery_strategies_registered(self, mock_config):
        """Recovery strategies are registered for key services."""
        sv = ServiceValidator()
        assert 'aspnet' in sv.recovery_strategies
        assert 'flaresolverr' in sv.recovery_strategies
        assert 'llm' in sv.recovery_strategies

    def test_no_redis_when_url_not_configured(self):
        """Redis is not added when REDIS_URL is not configured."""
        with patch("validators.service.validator.config") as mock_cfg:
            def _cfg(key, default=None):
                mapping = {
                    'ASPNET_BASE_URL': 'http://localhost:5000',
                    'FLARESOLVERR_URL': None,
                    'LLM_URL': None,
                    'LLM_MODEL': None,
                    'QDRANT_URL': None,
                    'REDIS_URL': None,
                    'PYTHON_SCRAPER_API_KEY': None,
                }
                return mapping.get(key, default)
            mock_cfg.get = MagicMock(side_effect=_cfg)
            with patch("validators.service.validator.get_aspnet_client"):
                with patch("validators.service.validator.FlareSolverrClient"):
                    with patch("validators.service.validator.get_transport"):
                        sv = ServiceValidator()
                        assert 'redis' not in sv.services


# Calculate overall status

class TestCalculateOverallStatus:
    """Tests for _calculate_overall_status."""

    def test_all_healthy_yields_healthy(self, mock_config):
        """All healthy services yield HEALTHY overall."""
        sv = ServiceValidator()
        for service in sv.services.values():
            service.status = ServiceStatus.HEALTHY
        assert sv._calculate_overall_status() == ServiceStatus.HEALTHY

    def test_critical_unhealthy_yields_unhealthy(self, mock_config):
        """Unhealthy critical service yields UNHEALTHY overall."""
        sv = ServiceValidator()
        for service in sv.services.values():
            service.status = ServiceStatus.HEALTHY
        sv.services['aspnet'].status = ServiceStatus.UNHEALTHY
        assert sv._calculate_overall_status() == ServiceStatus.UNHEALTHY

    def test_critical_degraded_yields_degraded(self, mock_config):
        """Degraded critical service yields DEGRADED overall."""
        sv = ServiceValidator()
        for service in sv.services.values():
            service.status = ServiceStatus.HEALTHY
        sv.services['aspnet'].status = ServiceStatus.DEGRADED
        assert sv._calculate_overall_status() == ServiceStatus.DEGRADED

    def test_critical_unknown_yields_unhealthy(self, mock_config):
        """Unknown status for critical service yields UNHEALTHY."""
        sv = ServiceValidator()
        for service in sv.services.values():
            service.status = ServiceStatus.HEALTHY
        sv.services['aspnet'].status = ServiceStatus.UNKNOWN
        assert sv._calculate_overall_status() == ServiceStatus.UNHEALTHY

    def test_important_service_issue_yields_degraded(self, mock_config):
        """Issue with important (non-critical) service yields DEGRADED."""
        sv = ServiceValidator()
        for service in sv.services.values():
            service.status = ServiceStatus.HEALTHY
        sv.services['flaresolverr'].status = ServiceStatus.UNHEALTHY
        assert sv._calculate_overall_status() == ServiceStatus.DEGRADED

    def test_optional_service_down_still_healthy(self, mock_config):
        """Optional service down does not affect overall health if important/critical are up."""
        sv = ServiceValidator()
        for service in sv.services.values():
            service.status = ServiceStatus.HEALTHY
        sv.services['llm'].status = ServiceStatus.UNHEALTHY
        sv.services['qdrant'].status = ServiceStatus.UNHEALTHY
        # Redis and Qdrant are optional/enhancement; FlareSolverr is important
        # If flaresolverr is healthy and aspnet is healthy, overall depends on important
        overall = sv._calculate_overall_status()
        # LLM and Qdrant are OPTIONAL, so they shouldn't cause degradation
        # Important (flaresolverr) is healthy, critical (aspnet) is healthy
        assert overall == ServiceStatus.HEALTHY


# Health check caching

class TestHealthCaching:
    """Tests for health check caching."""

    def test_cache_stores_and_retrieves(self, mock_config):
        """Cached health is returned within TTL."""
        sv = ServiceValidator()
        health = sv.services['aspnet']
        health.status = ServiceStatus.HEALTHY
        sv._cache_health('aspnet', health)

        cached = sv._get_cached_health('aspnet')
        assert cached is not None
        assert cached.status == ServiceStatus.HEALTHY

    def test_cache_expires_after_ttl(self, mock_config):
        """Cached health expires after TTL."""
        sv = ServiceValidator()
        sv._cache_ttl = 0  # Expire immediately
        health = sv.services['aspnet']
        sv._cache_health('aspnet', health)

        # Sleep to ensure cache expires
        time.sleep(0.01)
        cached = sv._get_cached_health('aspnet')
        assert cached is None

    def test_cache_miss_for_unknown_service(self, mock_config):
        """Cache miss for service not in cache."""
        sv = ServiceValidator()
        cached = sv._get_cached_health('nonexistent')
        assert cached is None


# System readiness

class TestIsSystemReady:
    """Tests for is_system_ready."""

    def test_ready_when_critical_healthy(self, mock_config):
        """System is ready when critical services are healthy."""
        sv = ServiceValidator()
        sv.services['aspnet'].status = ServiceStatus.HEALTHY
        assert sv.is_system_ready() is True

    def test_ready_when_critical_degraded(self, mock_config):
        """System is ready when critical services are degraded (but not unhealthy)."""
        sv = ServiceValidator()
        sv.services['aspnet'].status = ServiceStatus.DEGRADED
        assert sv.is_system_ready() is True

    def test_not_ready_when_critical_unhealthy(self, mock_config):
        """System is not ready when critical services are unhealthy."""
        sv = ServiceValidator()
        sv.services['aspnet'].status = ServiceStatus.UNHEALTHY
        assert sv.is_system_ready() is False

    def test_not_ready_when_critical_unknown(self, mock_config):
        """System is not ready when critical services are unknown."""
        sv = ServiceValidator()
        sv.services['aspnet'].status = ServiceStatus.UNKNOWN
        assert sv.is_system_ready() is False


# Get critical services status

class TestGetCriticalServicesStatus:
    """Tests for get_critical_services_status."""

    def test_returns_only_critical(self, mock_config):
        """Only services with CRITICAL criticality are returned."""
        sv = ServiceValidator()
        critical = sv.get_critical_services_status()
        assert 'aspnet' in critical
        assert 'flaresolverr' not in critical
        assert 'llm' not in critical

    def test_returns_correct_status(self, mock_config):
        """Status values are correct."""
        sv = ServiceValidator()
        sv.services['aspnet'].status = ServiceStatus.HEALTHY
        critical = sv.get_critical_services_status()
        assert critical['aspnet'] == ServiceStatus.HEALTHY


# Get system health

class TestGetSystemHealth:
    """Tests for get_system_health."""

    def test_returns_system_health_object(self, mock_config):
        """get_system_health returns SystemHealth instance."""
        sv = ServiceValidator()
        health = sv.get_system_health()
        assert isinstance(health, SystemHealth)
        assert 'aspnet' in health.services
        assert health.startup_complete is False

    def test_reflects_current_status(self, mock_config):
        """System health reflects current service statuses."""
        sv = ServiceValidator()
        sv.services['aspnet'].status = ServiceStatus.UNHEALTHY
        health = sv.get_system_health()
        assert health.overall_status == ServiceStatus.UNHEALTHY


# Export health report

class TestExportHealthReport:
    """Tests for export_health_report."""

    def test_report_structure(self, mock_config):
        """Health report has expected top-level keys."""
        sv = ServiceValidator()
        report = sv.export_health_report()
        assert 'timestamp' in report
        assert 'overall_status' in report
        assert 'startup_complete' in report
        assert 'runtime_monitoring' in report
        assert 'services' in report

    def test_report_includes_all_services(self, mock_config):
        """Report includes all registered services."""
        sv = ServiceValidator()
        report = sv.export_health_report()
        assert 'aspnet' in report['services']
        assert 'flaresolverr' in report['services']

    def test_report_service_has_status_and_criticality(self, mock_config):
        """Each service in report has status and criticality."""
        sv = ServiceValidator()
        report = sv.export_health_report()
        for name, svc in report['services'].items():
            assert 'status' in svc
            assert 'criticality' in svc

    def test_report_with_error_message(self, mock_config):
        """Service with error_message includes it in report."""
        sv = ServiceValidator()
        sv.services['aspnet'].error_message = "Connection refused"
        report = sv.export_health_report()
        assert report['services']['aspnet']['error'] == "Connection refused"

    def test_report_without_metadata(self, mock_config):
        """Report without metadata does not include metadata key."""
        sv = ServiceValidator()
        report = sv.export_health_report(include_metadata=False)
        for svc in report['services'].values():
            assert 'metadata' not in svc

    def test_report_with_metadata(self, mock_config):
        """Report with metadata includes metadata for services that have it."""
        sv = ServiceValidator()
        sv.services['aspnet'].metadata = {'type': 'api'}
        report = sv.export_health_report(include_metadata=True)
        assert report['services']['aspnet']['metadata'] == {'type': 'api'}


# Startup validation

class TestStartupValidation:
    """Tests for startup_validation."""

    @pytest.mark.asyncio
    async def test_startup_marks_complete(self, mock_config):
        """Startup validation marks startup_complete = True."""
        sv = ServiceValidator()
        # Mock all health checks to return healthy
        async def mock_check(name):
            health = sv.services[name]
            health.status = ServiceStatus.HEALTHY
            return health

        sv._check_service_health = mock_check

        result = await sv.startup_validation(timeout=10)
        assert sv.startup_complete is True
        assert isinstance(result, SystemHealth)

    @pytest.mark.asyncio
    async def test_startup_fail_on_critical_raises(self, mock_config):
        """fail_on_critical=True raises when critical services fail."""
        sv = ServiceValidator()

        async def mock_check(name):
            health = sv.services[name]
            if name == 'aspnet':
                health.status = ServiceStatus.UNHEALTHY
            else:
                health.status = ServiceStatus.HEALTHY
            return health

        sv._check_service_health = mock_check

        with pytest.raises(RuntimeError, match="Critical services failed"):
            await sv.startup_validation(timeout=10, fail_on_critical=True)

    @pytest.mark.asyncio
    async def test_startup_continues_on_critical_failure_by_default(self, mock_config):
        """By default, critical failure does not raise."""
        sv = ServiceValidator()

        async def mock_check(name):
            health = sv.services[name]
            if name == 'aspnet':
                health.status = ServiceStatus.UNHEALTHY
            else:
                health.status = ServiceStatus.HEALTHY
            return health

        sv._check_service_health = mock_check

        result = await sv.startup_validation(timeout=10)
        assert result.overall_status == ServiceStatus.UNHEALTHY
        assert sv.startup_complete is True


# Individual health checks (offline tests with mocked HTTP)

class TestCheckAspnetHealth:
    """Tests for _check_aspnet_health."""

    @pytest.mark.asyncio
    async def test_aspnet_disabled_when_no_url(self, mock_config):
        """ASP.NET check returns DISABLED when URL is None."""
        sv = ServiceValidator()
        sv.services['aspnet'].url = None
        result = await sv._check_aspnet_health()
        assert result.status == ServiceStatus.DISABLED

    @pytest.mark.asyncio
    async def test_aspnet_healthy_on_200(self, mock_config):
        """ASP.NET check returns HEALTHY on 200 from health endpoint."""
        sv = ServiceValidator()

        mock_response = MagicMock()
        mock_response.status_code = 200

        mock_client = AsyncMock()
        mock_client.get = AsyncMock(return_value=mock_response)

        with patch("validators.service.checks.get_client", return_value=mock_client):
            result = await sv._check_aspnet_health()
            assert result.status == ServiceStatus.HEALTHY

    @pytest.mark.asyncio
    async def test_aspnet_healthy_on_401(self, mock_config):
        """ASP.NET check returns HEALTHY on 401 (service up, auth required)."""
        sv = ServiceValidator()

        # First call (health) returns 404, second (api/health) returns 401
        mock_response_404 = MagicMock()
        mock_response_404.status_code = 404
        mock_response_401 = MagicMock()
        mock_response_401.status_code = 401

        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=[mock_response_404, mock_response_401])

        with patch("validators.service.checks.get_client", return_value=mock_client):
            # Reset the service object first
            sv.services['aspnet'].status = ServiceStatus.UNKNOWN
            result = await sv._check_aspnet_health()
            # The first call is to /health. If it gets 404, it raises HTTPStatusError
            # Actually the code catches HTTPStatusError for the first try and continues
            # The second call to /api/health returns 401 -> HEALTHY
            # But mock doesn't raise HTTPStatusError, it just returns 404
            # Then it falls to /api/health which gets 401
            # Actually looking at code: first try is get("/health"), if 200 -> healthy
            # If not 200, no exception, falls through. Then get("/api/health").
            # But wait, the code has: if response.status_code == 200: healthy
            # The first mock returns 404 (not 200), so no early return.
            # Actually, the code structure is try: get /health -> if 200 -> return healthy
            # except HTTPStatusError: pass. Then: get /api/health ...
            # Since our mock returns 404 (not raise), it doesn't trigger the except
            # and the code proceeds past the try block. Hmm, let me re-check.
            # The mock for first get returns status_code=404, code checks if == 200, not,
            # doesn't return. Falls to get("/api/health") which returns 401 -> HEALTHY.
            # Wait, mock_client.get is called twice but we only set side_effect for 2 calls.
            # Actually the code does:
            #   try: response = await client.get(f"{service.url}/health")
            #        if response.status_code == 200: ...
            #   except httpx.HTTPStatusError: pass
            #   response = await client.get(f"{service.url}/api/health")
            #   ... status_code checks
            # But wait - the first get doesn't raise, it returns 404, code checks !=200, continues.
            # Then second get returns 401 -> code path: elif 401 -> HEALTHY
            assert result.status == ServiceStatus.HEALTHY


class TestCheckFlaresolverrHealth:
    """Tests for _check_flaresolverr_health."""

    @pytest.mark.asyncio
    async def test_flaresolverr_disabled_when_no_url(self, mock_config):
        """FlareSolverr check returns DISABLED when URL is None."""
        sv = ServiceValidator()
        sv.services['flaresolverr'].url = None
        result = await sv._check_flaresolverr_health()
        assert result.status == ServiceStatus.DISABLED

    @pytest.mark.asyncio
    async def test_flaresolverr_healthy_via_client(self, mock_config):
        """FlareSolverr is healthy when client health_check returns True."""
        sv = ServiceValidator()
        mock_client = AsyncMock()
        mock_client.health_check = AsyncMock(return_value=True)
        mock_client.get_version = AsyncMock(return_value="3.0.0")
        sv.service_clients['flaresolverr'] = mock_client

        result = await sv._check_flaresolverr_health()
        assert result.status == ServiceStatus.HEALTHY

    @pytest.mark.asyncio
    async def test_flaresolverr_unhealthy_via_client(self, mock_config):
        """FlareSolverr is unhealthy when client health_check returns False."""
        sv = ServiceValidator()
        mock_client = AsyncMock()
        mock_client.health_check = AsyncMock(return_value=False)
        sv.service_clients['flaresolverr'] = mock_client

        result = await sv._check_flaresolverr_health()
        assert result.status == ServiceStatus.UNHEALTHY


class TestCheckLlmHealth:
    """Tests for _check_llm_health."""

    @pytest.mark.asyncio
    async def test_llm_disabled_when_no_url(self, mock_config):
        """LLM check returns DISABLED when URL is None."""
        sv = ServiceValidator()
        sv.services['llm'].url = None
        result = await sv._check_llm_health()
        assert result.status == ServiceStatus.DISABLED

    @pytest.mark.asyncio
    async def test_llm_healthy_with_model(self, mock_config):
        """LLM is healthy when service is up and model is available."""
        sv = ServiceValidator()
        mock_client = AsyncMock()
        mock_client.health_check = AsyncMock(return_value=True)
        mock_client.list_models = AsyncMock(return_value=[{'name': 'llama3'}])
        sv.service_clients['llm'] = mock_client

        result = await sv._check_llm_health()
        assert result.status == ServiceStatus.HEALTHY
        assert result.metadata.get('model_available') is True

    @pytest.mark.asyncio
    async def test_llm_degraded_without_target_model(self, mock_config):
        """LLM is degraded when service is up but target model is missing."""
        sv = ServiceValidator()
        mock_client = AsyncMock()
        mock_client.health_check = AsyncMock(return_value=True)
        mock_client.list_models = AsyncMock(return_value=[{'name': 'mistral'}])
        sv.service_clients['llm'] = mock_client

        result = await sv._check_llm_health()
        assert result.status == ServiceStatus.DEGRADED


class TestCheckQdrantHealth:
    """Tests for _check_qdrant_health."""

    @pytest.mark.asyncio
    async def test_qdrant_disabled_when_no_url(self, mock_config):
        """Qdrant check returns DISABLED when URL is None."""
        sv = ServiceValidator()
        sv.services['qdrant'].url = None
        result = await sv._check_qdrant_health()
        assert result.status == ServiceStatus.DISABLED

    @pytest.mark.asyncio
    async def test_qdrant_healthy_on_200(self, mock_config):
        """Qdrant is healthy when cluster endpoint returns 200."""
        sv = ServiceValidator()

        mock_cluster_response = MagicMock()
        mock_cluster_response.status_code = 200
        mock_cluster_response.json = MagicMock(return_value={'result': {'peer_id': 1}})

        mock_collections_response = MagicMock()
        mock_collections_response.status_code = 200
        mock_collections_response.json = MagicMock(return_value={'result': {'collections': [{'name': 'boats'}]}})

        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=[mock_cluster_response, mock_collections_response])

        with patch("validators.service.checks.get_client", return_value=mock_client):
            result = await sv._check_qdrant_health()
            assert result.status == ServiceStatus.HEALTHY
            assert result.metadata.get('collections_count') == 1


class TestCheckRedisHealth:
    """Tests for _check_redis_health."""

    @pytest.mark.asyncio
    async def test_redis_disabled_when_no_url(self, mock_config):
        """Redis check returns DISABLED when URL is None."""
        sv = ServiceValidator()
        if 'redis' in sv.services:
            sv.services['redis'].url = None
            result = await sv._check_redis_health()
            assert result.status == ServiceStatus.DISABLED

    @pytest.mark.asyncio
    async def test_redis_healthy_when_port_accessible(self, mock_config):
        """Redis is healthy when TCP port is accessible."""
        sv = ServiceValidator()
        sv._check_tcp_port = AsyncMock(return_value=True)
        result = await sv._check_redis_health()
        assert result.status == ServiceStatus.HEALTHY

    @pytest.mark.asyncio
    async def test_redis_unhealthy_when_port_not_accessible(self, mock_config):
        """Redis is unhealthy when TCP port is not accessible."""
        sv = ServiceValidator()
        sv._check_tcp_port = AsyncMock(return_value=False)
        result = await sv._check_redis_health()
        assert result.status == ServiceStatus.UNHEALTHY


# Check TCP port

class TestCheckTcpPort:
    """Tests for _check_tcp_port."""

    @pytest.mark.asyncio
    async def test_localdb_format_returns_true(self, mock_config):
        """LocalDB-style host format returns True."""
        sv = ServiceValidator()
        result = await sv._check_tcp_port("(localdb)", 1433)
        assert result is True

    @pytest.mark.asyncio
    async def test_unreachable_host_returns_false(self, mock_config):
        """Unreachable host returns False."""
        sv = ServiceValidator()
        # Use a non-routable address with very short timeout
        result = await sv._check_tcp_port("192.0.2.1", 1, timeout=0.1)
        assert result is False


# Force health check

class TestForceHealthCheck:
    """Tests for force_health_check."""

    @pytest.mark.asyncio
    async def test_force_check_specific_service(self, mock_config):
        """Force check of a specific service clears cache and re-checks."""
        sv = ServiceValidator()

        async def mock_check(name):
            health = sv.services[name]
            health.status = ServiceStatus.HEALTHY
            return health

        sv._check_service_health = mock_check

        result = await sv.force_health_check('aspnet')
        assert 'aspnet' in result
        assert result['aspnet'].status == ServiceStatus.HEALTHY

    @pytest.mark.asyncio
    async def test_force_check_unknown_service_raises(self, mock_config):
        """Force check of unknown service raises ValueError."""
        sv = ServiceValidator()
        with pytest.raises(ValueError, match="Unknown service"):
            await sv.force_health_check('nonexistent')

    @pytest.mark.asyncio
    async def test_force_check_all_services(self, mock_config):
        """Force check of all services returns all results."""
        sv = ServiceValidator()

        async def mock_check(name):
            health = sv.services[name]
            health.status = ServiceStatus.HEALTHY
            return health

        sv._check_service_health = mock_check

        result = await sv.force_health_check()
        assert len(result) == len(sv.services)


# Runtime monitoring

class TestRuntimeMonitoring:
    """Tests for runtime monitoring start/stop."""

    @pytest.mark.asyncio
    async def test_start_monitoring(self, mock_config):
        """start_runtime_monitoring creates a background task."""
        sv = ServiceValidator(check_interval=1)

        # Mock _check_service_health to avoid real network calls
        async def mock_check(name):
            health = sv.services[name]
            health.status = ServiceStatus.HEALTHY
            return health

        sv._check_service_health = mock_check

        await sv.start_runtime_monitoring()
        assert sv.monitoring_task is not None
        assert sv.runtime_checks_enabled is True

        # Stop immediately
        await sv.stop_runtime_monitoring()
        assert sv.monitoring_task is None
        assert sv.runtime_checks_enabled is False

    @pytest.mark.asyncio
    async def test_stop_monitoring_when_not_started(self, mock_config):
        """stop_runtime_monitoring is safe when monitoring was not started."""
        sv = ServiceValidator()
        await sv.stop_runtime_monitoring()
        assert sv.monitoring_task is None


# Service recovery

class TestServiceRecovery:
    """Tests for _attempt_service_recovery."""

    @pytest.mark.asyncio
    async def test_recovery_increments_attempts(self, mock_config):
        """Recovery attempt increments recovery_attempts counter."""
        sv = ServiceValidator()

        async def mock_recovery():
            return False

        sv.recovery_strategies['aspnet'] = mock_recovery
        sv.services['aspnet'].status = ServiceStatus.UNHEALTHY

        await sv._attempt_service_recovery('aspnet')
        assert sv.services['aspnet'].recovery_attempts == 1

    @pytest.mark.asyncio
    async def test_recovery_sets_recovering_status(self, mock_config):
        """Recovery attempt sets status to RECOVERING during recovery."""
        sv = ServiceValidator()
        statuses_seen = []

        async def mock_recovery():
            statuses_seen.append(sv.services['aspnet'].status)
            return False

        sv.recovery_strategies['aspnet'] = mock_recovery
        sv.services['aspnet'].status = ServiceStatus.UNHEALTHY

        await sv._attempt_service_recovery('aspnet')
        assert ServiceStatus.RECOVERING in statuses_seen

    @pytest.mark.asyncio
    async def test_no_recovery_strategy_does_nothing(self, mock_config):
        """No recovery strategy for service does nothing."""
        sv = ServiceValidator()
        sv.recovery_strategies.pop('qdrant', None)
        original_attempts = sv.services['qdrant'].recovery_attempts
        await sv._attempt_service_recovery('qdrant')
        assert sv.services['qdrant'].recovery_attempts == original_attempts

    @pytest.mark.asyncio
    async def test_successful_recovery_re_checks(self, mock_config):
        """Successful recovery triggers re-check of service health."""
        sv = ServiceValidator()
        check_count = 0

        async def mock_recovery():
            return True

        async def mock_check(name):
            nonlocal check_count
            check_count += 1
            health = sv.services[name]
            health.status = ServiceStatus.HEALTHY
            return health

        sv.recovery_strategies['aspnet'] = mock_recovery
        sv._check_service_health = mock_check
        sv.services['aspnet'].status = ServiceStatus.UNHEALTHY

        await sv._attempt_service_recovery('aspnet')
        # Recovery should have triggered a health check
        assert check_count >= 1


# Global convenience functions

class TestGlobalFunctions:
    """Tests for module-level convenience functions."""

    def test_get_service_validator_returns_instance(self, mock_config):
        """get_service_validator returns a ServiceValidator."""
        import validators.service_validator as mod
        mod._service_validator = None  # Reset global

        sv = mod.get_service_validator()
        assert isinstance(sv, ServiceValidator)

        # Second call returns same instance
        sv2 = mod.get_service_validator()
        assert sv is sv2

        mod._service_validator = None  # Cleanup

    def test_is_system_ready_global(self, mock_config):
        """Module-level is_system_ready delegates to global validator."""
        import validators.service_validator as mod
        mod._service_validator = None

        sv = mod.get_service_validator()
        sv.services['aspnet'].status = ServiceStatus.HEALTHY
        assert mod.is_system_ready() is True

        mod._service_validator = None  # Cleanup

    def test_get_system_health_global(self, mock_config):
        """Module-level get_system_health returns SystemHealth."""
        import validators.service_validator as mod
        mod._service_validator = None

        health = mod.get_system_health()
        assert isinstance(health, SystemHealth)

        mod._service_validator = None  # Cleanup
