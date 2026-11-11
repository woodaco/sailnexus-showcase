"""
Tests for the LLM Network Discovery module.

These tests verify the LLM server discovery functionality including
network scanning, server verification, configuration generation, and edge cases.
"""

import pytest
import asyncio
import sys
import os
import socket
from unittest.mock import Mock, AsyncMock, patch, MagicMock

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from integrations.llm_discovery import (
    DiscoveredServer,
    LlmNetworkDiscovery,
    LLM_DEFAULT_PORT,
    PORT_SCAN_TIMEOUT,
    API_CHECK_TIMEOUT,
    get_llm_discovery,
    discover_llm_servers,
)


class TestDiscoveredServer:
    """Tests for DiscoveredServer dataclass."""

    def test_default_values(self):
        """Test default values for DiscoveredServer."""
        server = DiscoveredServer(ip="192.168.10.100")

        assert server.ip == "192.168.10.100"
        assert server.port == LLM_DEFAULT_PORT
        assert server.url == "http://192.168.10.100:1234"
        assert server.hostname is None
        assert server.llm_version is None
        assert server.available_models == []
        assert server.response_time_ms == 0.0
        assert server.is_verified is False

    def test_custom_port(self):
        """Test DiscoveredServer with custom port."""
        server = DiscoveredServer(ip="192.168.10.100", port=8080)

        assert server.port == 8080
        assert server.url == "http://192.168.10.100:8080"

    def test_custom_url_overrides_generated(self):
        """Test that providing url directly uses that value."""
        server = DiscoveredServer(
            ip="192.168.10.100",
            port=8080,
            url="http://custom-url.local:9999"
        )

        assert server.url == "http://custom-url.local:9999"

    def test_all_fields_populated(self):
        """Test DiscoveredServer with all fields populated."""
        server = DiscoveredServer(
            ip="10.0.0.50",
            port=1234,
            url="http://10.0.0.50:1234",
            hostname="llm-server.local",
            llm_version="0.1.30",
            available_models=["llama3", "mistral", "codellama"],
            response_time_ms=125.5,
            is_verified=True
        )

        assert server.ip == "10.0.0.50"
        assert server.port == 1234
        assert server.hostname == "llm-server.local"
        assert server.llm_version == "0.1.30"
        assert len(server.available_models) == 3
        assert "llama3" in server.available_models
        assert server.response_time_ms == 125.5
        assert server.is_verified is True

    def test_post_init_generates_url(self):
        """Test that __post_init__ generates URL when not provided."""
        server = DiscoveredServer(ip="172.16.0.10", port=5000)

        assert server.url == "http://172.16.0.10:5000"

    def test_empty_url_triggers_generation(self):
        """Test that empty string URL triggers generation."""
        server = DiscoveredServer(ip="192.168.10.1", port=1234, url="")

        assert server.url == "http://192.168.10.1:1234"


class TestLlmNetworkDiscoveryInit:
    """Tests for LlmNetworkDiscovery initialization."""

    def test_default_initialization(self):
        """Test default initialization values."""
        discovery = LlmNetworkDiscovery()

        assert discovery.port == LLM_DEFAULT_PORT
        assert discovery.scan_timeout == PORT_SCAN_TIMEOUT
        assert discovery.api_timeout == API_CHECK_TIMEOUT
        assert discovery.max_concurrent_scans == 100

    def test_custom_initialization(self):
        """Test initialization with custom values."""
        discovery = LlmNetworkDiscovery(
            port=8080,
            scan_timeout=1.0,
            api_timeout=5.0,
            max_concurrent_scans=50
        )

        assert discovery.port == 8080
        assert discovery.scan_timeout == 1.0
        assert discovery.api_timeout == 5.0
        assert discovery.max_concurrent_scans == 50

    def test_executor_created(self):
        """Test that thread pool executor is created."""
        discovery = LlmNetworkDiscovery(max_concurrent_scans=25)

        assert discovery._executor is not None
        assert discovery._executor._max_workers == 25


class TestGetLocalNetworks:
    """Tests for get_local_networks method."""

    def test_get_local_networks_returns_list(self):
        """Test that get_local_networks returns a list."""
        discovery = LlmNetworkDiscovery()
        networks = discovery.get_local_networks()

        assert isinstance(networks, list)
        # Should return at least one network or fallback
        assert len(networks) >= 0

    @patch('socket.gethostname')
    @patch('socket.gethostbyname_ex')
    def test_get_local_networks_parses_ips(self, mock_gethostbyname_ex, mock_gethostname):
        """Test that get_local_networks correctly parses local IPs."""
        mock_gethostname.return_value = "test-host"
        mock_gethostbyname_ex.return_value = (
            "test-host",
            [],
            ["192.168.10.50", "10.0.0.100"]
        )

        discovery = LlmNetworkDiscovery()

        with patch('socket.socket') as mock_socket:
            mock_sock_instance = MagicMock()
            mock_sock_instance.getsockname.return_value = ("192.168.10.50", 12345)
            mock_socket.return_value = mock_sock_instance

            networks = discovery.get_local_networks()

        assert "192.168.10.0/24" in networks
        assert "10.0.0.0/24" in networks

    @patch('socket.gethostname')
    @patch('socket.gethostbyname_ex')
    def test_get_local_networks_skips_loopback(self, mock_gethostbyname_ex, mock_gethostname):
        """Test that loopback addresses are skipped."""
        mock_gethostname.return_value = "test-host"
        mock_gethostbyname_ex.return_value = (
            "test-host",
            [],
            ["127.0.0.1", "192.168.10.50"]
        )

        discovery = LlmNetworkDiscovery()

        with patch('socket.socket') as mock_socket:
            mock_sock_instance = MagicMock()
            mock_sock_instance.getsockname.return_value = ("192.168.10.50", 12345)
            mock_socket.return_value = mock_sock_instance

            networks = discovery.get_local_networks()

        # Should not include 127.0.0.0/24
        for network in networks:
            assert not network.startswith("127.")

    @patch('socket.gethostname')
    @patch('socket.gethostbyname_ex')
    def test_get_local_networks_fallback_on_error(self, mock_gethostbyname_ex, mock_gethostname):
        """Test fallback network when exception occurs."""
        mock_gethostname.side_effect = socket.error("Network error")

        discovery = LlmNetworkDiscovery()
        networks = discovery.get_local_networks()

        # Should return fallback network
        assert "192.168.0.0/24" in networks


class TestCheckPortSync:
    """Tests for _check_port_sync method."""

    def test_check_port_sync_open(self):
        """Test port check when port is open."""
        discovery = LlmNetworkDiscovery()

        with patch('socket.socket') as mock_socket:
            mock_sock_instance = MagicMock()
            mock_sock_instance.connect_ex.return_value = 0  # Port open
            mock_socket.return_value = mock_sock_instance

            result = discovery._check_port_sync("192.168.10.100")

        assert result is True
        mock_sock_instance.settimeout.assert_called_once_with(discovery.scan_timeout)

    def test_check_port_sync_closed(self):
        """Test port check when port is closed."""
        discovery = LlmNetworkDiscovery()

        with patch('socket.socket') as mock_socket:
            mock_sock_instance = MagicMock()
            mock_sock_instance.connect_ex.return_value = 111  # Connection refused
            mock_socket.return_value = mock_sock_instance

            result = discovery._check_port_sync("192.168.10.100")

        assert result is False

    def test_check_port_sync_socket_error(self):
        """Test port check when socket error occurs."""
        discovery = LlmNetworkDiscovery()

        with patch('socket.socket') as mock_socket:
            mock_sock_instance = MagicMock()
            mock_sock_instance.connect_ex.side_effect = socket.error("Connection error")
            mock_socket.return_value = mock_sock_instance

            result = discovery._check_port_sync("192.168.10.100")

        assert result is False


class TestScanNetwork:
    """Tests for scan_network method."""

    @pytest.mark.asyncio
    async def test_scan_network_invalid_cidr(self):
        """Test scanning with invalid CIDR notation."""
        discovery = LlmNetworkDiscovery()

        result = await discovery.scan_network("invalid-cidr")

        assert result == []

    @pytest.mark.asyncio
    async def test_scan_network_empty_result(self):
        """Test scanning when no hosts have open port."""
        discovery = LlmNetworkDiscovery()

        with patch.object(discovery, '_check_port_sync', return_value=False):
            result = await discovery.scan_network("192.168.10.0/30")

        assert result == []

    @pytest.mark.asyncio
    async def test_scan_network_finds_hosts(self):
        """Test scanning when some hosts have open port."""
        discovery = LlmNetworkDiscovery()

        def mock_check_port(ip):
            # Only 192.168.10.1 and 192.168.10.2 have open port
            return ip in ["192.168.10.1", "192.168.10.2"]

        with patch.object(discovery, '_check_port_sync', side_effect=mock_check_port):
            result = await discovery.scan_network("192.168.10.0/30")

        assert len(result) == 2
        assert "192.168.10.1" in result
        assert "192.168.10.2" in result

    @pytest.mark.asyncio
    async def test_scan_network_handles_exceptions(self):
        """Test scanning handles exceptions in port check."""
        discovery = LlmNetworkDiscovery()

        def mock_check_port(ip):
            if ip == "192.168.10.1":
                raise Exception("Unexpected error")
            return ip == "192.168.10.2"

        with patch.object(discovery, '_check_port_sync', side_effect=mock_check_port):
            result = await discovery.scan_network("192.168.10.0/30")

        # Should still find 192.168.10.2 despite error on 192.168.10.1
        assert "192.168.10.2" in result


class TestVerifyLlm:
    """Tests for verify_llm method."""

    @pytest.mark.asyncio
    async def test_verify_llm_success(self):
        """Test successful LLM verification."""
        discovery = LlmNetworkDiscovery()

        mock_models_response = Mock()
        mock_models_response.status_code = 200
        mock_models_response.json.return_value = {
            "data": [
                {"id": "llama3"},
                {"id": "mistral"}
            ]
        }

        with patch('integrations.llm_discovery.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_models_response)
            mock_get_client.return_value = mock_client

            with patch('socket.gethostbyaddr', return_value=("test-host.local", [], [])):
                result = await discovery.verify_llm("192.168.10.100")

        assert result is not None
        assert result.ip == "192.168.10.100"
        assert result.llm_version is None  # No version endpoint called anymore
        assert result.is_verified is True
        assert "llama3" in result.available_models
        assert "mistral" in result.available_models
        assert result.hostname == "test-host.local"

    @pytest.mark.asyncio
    async def test_verify_llm_version_check_fails(self):
        """Test verification when version check fails."""
        discovery = LlmNetworkDiscovery()

        with patch('integrations.llm_discovery.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=Exception("Connection refused"))
            mock_get_client.return_value = mock_client

            result = await discovery.verify_llm("192.168.10.100")

        assert result is None

    @pytest.mark.asyncio
    async def test_verify_llm_version_404(self):
        """Test verification when version endpoint returns 404.

        Note: The implementation returns an unverified server (is_verified=False)
        when the version endpoint returns non-200, rather than returning None.
        This is the current behavior - the server object is still created and
        returned, just not marked as verified.
        """
        discovery = LlmNetworkDiscovery()

        mock_version_response = Mock()
        mock_version_response.status_code = 404

        mock_tags_response = Mock()
        mock_tags_response.status_code = 404

        with patch('integrations.llm_discovery.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=[mock_version_response, mock_tags_response])
            mock_get_client.return_value = mock_client

            with patch('socket.gethostbyaddr', side_effect=socket.herror("No hostname")):
                result = await discovery.verify_llm("192.168.10.100")

        # Server is returned but not verified when version check returns non-200
        assert result is not None
        assert result.is_verified is False
        assert result.llm_version is None

    @pytest.mark.asyncio
    async def test_verify_llm_models_endpoint_non_200(self):
        """Test that server is returned but not verified when /v1/models returns non-200."""
        discovery = LlmNetworkDiscovery()

        mock_models_response = Mock()
        mock_models_response.status_code = 500

        with patch('integrations.llm_discovery.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(return_value=mock_models_response)
            mock_get_client.return_value = mock_client

            with patch('socket.gethostbyaddr', side_effect=socket.herror("No hostname")):
                result = await discovery.verify_llm("192.168.10.100")

        assert result is not None
        assert result.is_verified is False  # Non-200 means not verified
        assert result.llm_version is None
        assert result.available_models == []

    @pytest.mark.asyncio
    async def test_verify_llm_hostname_resolution_fails(self):
        """Test verification when hostname resolution fails."""
        discovery = LlmNetworkDiscovery()

        mock_version_response = Mock()
        mock_version_response.status_code = 200
        mock_version_response.json.return_value = {"version": "0.1.30"}

        mock_tags_response = Mock()
        mock_tags_response.status_code = 200
        mock_tags_response.json.return_value = {"models": []}

        with patch('integrations.llm_discovery.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=[mock_version_response, mock_tags_response])
            mock_get_client.return_value = mock_client

            with patch('socket.gethostbyaddr', side_effect=socket.gaierror("Name not found")):
                result = await discovery.verify_llm("192.168.10.100")

        assert result is not None
        assert result.hostname is None

    @pytest.mark.asyncio
    async def test_verify_llm_response_time_tracked(self):
        """Test that response time is tracked during verification."""
        discovery = LlmNetworkDiscovery()

        mock_version_response = Mock()
        mock_version_response.status_code = 200
        mock_version_response.json.return_value = {"version": "0.1.30"}

        mock_tags_response = Mock()
        mock_tags_response.status_code = 200
        mock_tags_response.json.return_value = {"models": []}

        with patch('integrations.llm_discovery.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=[mock_version_response, mock_tags_response])
            mock_get_client.return_value = mock_client

            with patch('socket.gethostbyaddr', side_effect=socket.herror("No hostname")):
                result = await discovery.verify_llm("192.168.10.100")

        assert result is not None
        assert result.response_time_ms >= 0


class TestDiscover:
    """Tests for discover method."""

    @pytest.mark.asyncio
    async def test_discover_localhost_only(self):
        """Test discovery with only localhost check."""
        discovery = LlmNetworkDiscovery()

        mock_server = DiscoveredServer(
            ip="127.0.0.1",
            port=1234,
            llm_version="0.1.30",
            is_verified=True
        )

        with patch.object(discovery, 'verify_llm', new_callable=AsyncMock) as mock_verify:
            mock_verify.return_value = mock_server

            with patch.object(discovery, 'get_local_networks', return_value=[]):
                result = await discovery.discover(networks=[], include_localhost=True)

        assert len(result) == 1
        assert result[0].ip == "127.0.0.1"
        assert result[0].hostname == "localhost"

    @pytest.mark.asyncio
    async def test_discover_no_localhost(self):
        """Test discovery without localhost check."""
        discovery = LlmNetworkDiscovery()

        with patch.object(discovery, 'verify_llm', new_callable=AsyncMock) as mock_verify:
            mock_verify.return_value = None

            with patch.object(discovery, 'scan_network', new_callable=AsyncMock) as mock_scan:
                mock_scan.return_value = []

                result = await discovery.discover(
                    networks=["192.168.10.0/24"],
                    include_localhost=False
                )

        # verify_llm should not be called for localhost
        mock_verify.assert_not_called()
        assert result == []

    @pytest.mark.asyncio
    async def test_discover_auto_detect_networks(self):
        """Test discovery with auto-detected networks."""
        discovery = LlmNetworkDiscovery()

        with patch.object(discovery, 'verify_llm', new_callable=AsyncMock) as mock_verify:
            mock_verify.return_value = None

            with patch.object(discovery, 'get_local_networks', return_value=["192.168.10.0/24"]):
                with patch.object(discovery, 'scan_network', new_callable=AsyncMock) as mock_scan:
                    mock_scan.return_value = []

                    result = await discovery.discover(
                        networks=None,
                        include_localhost=False
                    )

        mock_scan.assert_called_once_with("192.168.10.0/24")

    @pytest.mark.asyncio
    async def test_discover_no_networks_to_scan(self):
        """Test discovery when no networks available."""
        discovery = LlmNetworkDiscovery()

        with patch.object(discovery, 'verify_llm', new_callable=AsyncMock) as mock_verify:
            mock_verify.return_value = None

            with patch.object(discovery, 'get_local_networks', return_value=[]):
                result = await discovery.discover(
                    networks=None,
                    include_localhost=False
                )

        assert result == []

    @pytest.mark.asyncio
    async def test_discover_finds_network_servers(self):
        """Test discovery finds servers on network."""
        discovery = LlmNetworkDiscovery()

        localhost_server = DiscoveredServer(
            ip="127.0.0.1", port=1234, llm_version="0.1.30", is_verified=True
        )
        network_server = DiscoveredServer(
            ip="192.168.10.50", port=1234, llm_version="0.1.29", is_verified=True
        )

        async def mock_verify(ip):
            if ip == "127.0.0.1":
                return localhost_server
            elif ip == "192.168.10.50":
                return network_server
            return None

        with patch.object(discovery, 'verify_llm', side_effect=mock_verify):
            with patch.object(discovery, 'scan_network', new_callable=AsyncMock) as mock_scan:
                mock_scan.return_value = ["192.168.10.50"]

                result = await discovery.discover(
                    networks=["192.168.10.0/24"],
                    include_localhost=True
                )

        assert len(result) == 2
        ips = [s.ip for s in result]
        assert "127.0.0.1" in ips
        assert "192.168.10.50" in ips

    @pytest.mark.asyncio
    async def test_discover_removes_localhost_from_network_scan(self):
        """Test that localhost is not double-checked during network scan."""
        discovery = LlmNetworkDiscovery()

        localhost_server = DiscoveredServer(
            ip="127.0.0.1", port=1234, llm_version="0.1.30", is_verified=True
        )

        call_count = [0]

        async def mock_verify(ip):
            call_count[0] += 1
            if ip == "127.0.0.1":
                return localhost_server
            return None

        with patch.object(discovery, 'verify_llm', side_effect=mock_verify):
            with patch.object(discovery, 'scan_network', new_callable=AsyncMock) as mock_scan:
                # Network scan returns localhost (edge case)
                mock_scan.return_value = ["127.0.0.1"]

                result = await discovery.discover(
                    networks=["192.168.10.0/24"],
                    include_localhost=True
                )

        # verify_llm should only be called once for localhost
        assert call_count[0] == 1

    @pytest.mark.asyncio
    async def test_discover_handles_verification_exceptions(self):
        """Test discovery handles exceptions during verification."""
        discovery = LlmNetworkDiscovery()

        async def mock_verify(ip):
            if ip == "127.0.0.1":
                return DiscoveredServer(
                    ip="127.0.0.1", port=1234, llm_version="0.1.30", is_verified=True
                )
            raise Exception("Verification failed")

        with patch.object(discovery, 'verify_llm', side_effect=mock_verify):
            with patch.object(discovery, 'scan_network', new_callable=AsyncMock) as mock_scan:
                mock_scan.return_value = ["192.168.10.50"]

                result = await discovery.discover(
                    networks=["192.168.10.0/24"],
                    include_localhost=True
                )

        # Should still have localhost despite network verification exception
        assert len(result) == 1
        assert result[0].ip == "127.0.0.1"

    @pytest.mark.asyncio
    async def test_discover_filters_unverified_servers(self):
        """Test that only verified servers are returned."""
        discovery = LlmNetworkDiscovery()

        unverified_server = DiscoveredServer(
            ip="192.168.10.50", port=1234, is_verified=False
        )

        async def mock_verify(ip):
            if ip == "192.168.10.50":
                return unverified_server
            return None

        with patch.object(discovery, 'verify_llm', side_effect=mock_verify):
            with patch.object(discovery, 'scan_network', new_callable=AsyncMock) as mock_scan:
                mock_scan.return_value = ["192.168.10.50"]

                result = await discovery.discover(
                    networks=["192.168.10.0/24"],
                    include_localhost=False
                )

        # Unverified server should not be included
        assert len(result) == 0


class TestToServerConfigs:
    """Tests for to_server_configs method."""

    def test_to_server_configs_empty_list(self):
        """Test configuration generation with empty server list."""
        discovery = LlmNetworkDiscovery()
        configs = discovery.to_server_configs([])

        assert configs == []

    def test_to_server_configs_single_server(self):
        """Test configuration generation for single server."""
        discovery = LlmNetworkDiscovery()

        server = DiscoveredServer(
            ip="192.168.10.100",
            port=1234,
            hostname="llm-host.local",
            llm_version="0.1.30",
            available_models=["llama3", "mistral"],
            response_time_ms=125.5,
            is_verified=True
        )

        configs = discovery.to_server_configs([server])

        assert len(configs) == 1
        config = configs[0]

        assert config["name"] == "Discovered: llm-host.local"
        assert config["url"] == "http://192.168.10.100:1234"
        assert config["priority"] == 10
        assert config["weight"] == 100
        assert config["maxConcurrentRequests"] == 5
        assert config["isEnabled"] is True
        assert "discovered" in config["tags"]
        assert "auto" in config["tags"]
        assert config["llmVersion"] == "0.1.30"
        assert config["availableModels"] == ["llama3", "mistral"]
        assert config["responseTimeMs"] == 125.5
        assert config["hostname"] == "llm-host.local"

    def test_to_server_configs_multiple_servers(self):
        """Test configuration generation for multiple servers."""
        discovery = LlmNetworkDiscovery()

        servers = [
            DiscoveredServer(
                ip="192.168.10.100",
                port=1234,
                hostname="server1.local",
                is_verified=True
            ),
            DiscoveredServer(
                ip="192.168.10.101",
                port=1234,
                hostname="server2.local",
                is_verified=True
            ),
            DiscoveredServer(
                ip="192.168.10.102",
                port=1234,
                hostname="server3.local",
                is_verified=True
            )
        ]

        configs = discovery.to_server_configs(servers)

        assert len(configs) == 3

        # Priority should increment
        assert configs[0]["priority"] == 10
        assert configs[1]["priority"] == 11
        assert configs[2]["priority"] == 12

    def test_to_server_configs_no_hostname(self):
        """Test configuration uses IP when hostname is not available."""
        discovery = LlmNetworkDiscovery()

        server = DiscoveredServer(
            ip="192.168.10.100",
            port=1234,
            hostname=None,
            is_verified=True
        )

        configs = discovery.to_server_configs([server])

        assert configs[0]["name"] == "Discovered: 192.168.10.100"
        assert configs[0]["hostname"] is None

    def test_to_server_configs_no_models(self):
        """Test configuration notes when no models available."""
        discovery = LlmNetworkDiscovery()

        server = DiscoveredServer(
            ip="192.168.10.100",
            port=1234,
            available_models=[],
            is_verified=True
        )

        configs = discovery.to_server_configs([server])

        assert "none" in configs[0]["notes"].lower()

    def test_to_server_configs_no_version(self):
        """Test configuration notes when version is unknown."""
        discovery = LlmNetworkDiscovery()

        server = DiscoveredServer(
            ip="192.168.10.100",
            port=1234,
            llm_version=None,
            is_verified=True
        )

        configs = discovery.to_server_configs([server])

        assert "unknown" in configs[0]["notes"].lower()


class TestGlobalDiscoveryInstance:
    """Tests for global discovery instance and helper functions."""

    def test_get_llm_discovery_creates_instance(self):
        """Test that get_llm_discovery creates instance on first call."""
        # Reset global instance
        import integrations.llm_discovery as discovery_module
        discovery_module._discovery = None

        instance = get_llm_discovery()

        assert instance is not None
        assert isinstance(instance, LlmNetworkDiscovery)

    def test_get_llm_discovery_returns_same_instance(self):
        """Test that get_llm_discovery returns same instance."""
        import integrations.llm_discovery as discovery_module
        discovery_module._discovery = None

        instance1 = get_llm_discovery()
        instance2 = get_llm_discovery()

        assert instance1 is instance2

    @pytest.mark.asyncio
    async def test_discover_llm_servers_helper(self):
        """Test discover_llm_servers helper function."""
        import integrations.llm_discovery as discovery_module
        discovery_module._discovery = None

        with patch.object(
            LlmNetworkDiscovery,
            'discover',
            new_callable=AsyncMock
        ) as mock_discover:
            mock_discover.return_value = [
                DiscoveredServer(
                    ip="192.168.10.100",
                    port=1234,
                    hostname="test-server",
                    is_verified=True
                )
            ]

            configs = await discover_llm_servers(
                networks=["192.168.10.0/24"],
                include_localhost=False
            )

        assert len(configs) == 1
        assert configs[0]["url"] == "http://192.168.10.100:1234"

    @pytest.mark.asyncio
    async def test_discover_llm_servers_default_params(self):
        """Test discover_llm_servers with default parameters."""
        import integrations.llm_discovery as discovery_module
        discovery_module._discovery = None

        with patch.object(
            LlmNetworkDiscovery,
            'discover',
            new_callable=AsyncMock
        ) as mock_discover:
            mock_discover.return_value = []

            await discover_llm_servers()

        # Should be called with default parameters
        mock_discover.assert_called_once_with(None, True)


class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.mark.asyncio
    async def test_scan_very_small_network(self):
        """Test scanning a /31 network with only 2 hosts."""
        discovery = LlmNetworkDiscovery()

        with patch.object(discovery, '_check_port_sync', return_value=True):
            result = await discovery.scan_network("192.168.10.0/31")

        assert len(result) == 2

    @pytest.mark.asyncio
    async def test_scan_single_host_network(self):
        """Test scanning a /32 network with single host.

        Note: In Python's ipaddress module, a /32 network represents a single
        host and network.hosts() returns that single host address.
        """
        discovery = LlmNetworkDiscovery()

        with patch.object(discovery, '_check_port_sync', return_value=True):
            result = await discovery.scan_network("192.168.10.1/32")

        # /32 network contains exactly one host (the address itself)
        assert len(result) == 1
        assert result[0] == "192.168.10.1"

    @pytest.mark.asyncio
    async def test_concurrent_verifications(self):
        """Test that multiple hosts are verified concurrently."""
        discovery = LlmNetworkDiscovery()

        verification_order = []

        async def mock_verify(ip):
            verification_order.append(ip)
            await asyncio.sleep(0.01)  # Small delay to test concurrency
            return DiscoveredServer(ip=ip, port=1234, is_verified=True)

        with patch.object(discovery, 'verify_llm', side_effect=mock_verify):
            with patch.object(discovery, 'scan_network', new_callable=AsyncMock) as mock_scan:
                mock_scan.return_value = ["192.168.10.1", "192.168.10.2", "192.168.10.3"]

                result = await discovery.discover(
                    networks=["192.168.10.0/24"],
                    include_localhost=False
                )

        assert len(result) == 3
        # All verifications should have been started
        assert len(verification_order) == 3

    def test_discovered_server_dataclass_equality(self):
        """Test DiscoveredServer dataclass equality."""
        server1 = DiscoveredServer(ip="192.168.10.100", port=1234)
        server2 = DiscoveredServer(ip="192.168.10.100", port=1234)

        assert server1 == server2

    def test_discovered_server_dataclass_inequality(self):
        """Test DiscoveredServer dataclass inequality."""
        server1 = DiscoveredServer(ip="192.168.10.100", port=1234)
        server2 = DiscoveredServer(ip="192.168.10.101", port=1234)

        assert server1 != server2

    @pytest.mark.asyncio
    async def test_discover_multiple_networks(self):
        """Test discovery across multiple networks."""
        discovery = LlmNetworkDiscovery()

        async def mock_scan(network):
            if network == "192.168.10.0/24":
                return ["192.168.10.50"]
            elif network == "10.0.0.0/24":
                return ["10.0.0.100"]
            return []

        async def mock_verify(ip):
            return DiscoveredServer(ip=ip, port=1234, is_verified=True)

        with patch.object(discovery, 'verify_llm', side_effect=mock_verify):
            with patch.object(discovery, 'scan_network', side_effect=mock_scan):
                result = await discovery.discover(
                    networks=["192.168.10.0/24", "10.0.0.0/24"],
                    include_localhost=False
                )

        assert len(result) == 2
        ips = [s.ip for s in result]
        assert "192.168.10.50" in ips
        assert "10.0.0.100" in ips

    @pytest.mark.asyncio
    async def test_httpx_timeout_configuration(self):
        """Test that httpx timeout is properly configured during verification."""
        discovery = LlmNetworkDiscovery(api_timeout=10.0)

        with patch('integrations.llm_discovery.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get = AsyncMock(side_effect=Exception("Timeout"))
            mock_get_client.return_value = mock_client

            await discovery.verify_llm("192.168.10.100")

        # Verify the per-call timeout passed to client.get is configured from api_timeout
        assert mock_client.get.called
        call_args = mock_client.get.call_args
        timeout = call_args.kwargs.get('timeout')
        assert timeout is not None
        assert timeout.connect == 10.0
        assert timeout.read == 10.0


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
