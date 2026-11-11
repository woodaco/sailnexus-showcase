"""
LLM Server Network Discovery

Automatically discovers LLM servers on the local network by scanning
for open ports and verifying LLM API availability.
"""
import asyncio
import ipaddress
import logging
import os
import socket
import time
from dataclasses import dataclass, field
from typing import List, Optional, Dict, Any, Set
from concurrent.futures import ThreadPoolExecutor

import httpx
from transport.http_pool import HttpClientKind, get_client

logger = logging.getLogger(__name__)

# Default LLM port
LLM_DEFAULT_PORT = 1234

# Common private network ranges to scan
PRIVATE_NETWORK_RANGES = [
    "192.168.0.0/16",
    "10.0.0.0/8",
    "172.16.0.0/12",
]

# Timeout settings
PORT_SCAN_TIMEOUT = 0.5  # seconds
API_CHECK_TIMEOUT = 3.0  # seconds


@dataclass
class DiscoveredServer:
    """Represents a discovered LLM server"""
    ip: str
    port: int = LLM_DEFAULT_PORT
    url: str = ""
    hostname: Optional[str] = None
    llm_version: Optional[str] = None
    available_models: List[str] = field(default_factory=list)
    response_time_ms: float = 0.0
    is_verified: bool = False

    def __post_init__(self):
        if not self.url:
            self.url = f"http://{self.ip}:{self.port}"


class LlmNetworkDiscovery:
    """
    Discovers LLM servers on the local network.

    Uses a multi-phase approach:
    1. Determine local network interfaces
    2. Scan for open ports on the network
    3. Verify LLM API on discovered hosts
    """

    def __init__(
        self,
        port: int = LLM_DEFAULT_PORT,
        scan_timeout: float = PORT_SCAN_TIMEOUT,
        api_timeout: float = API_CHECK_TIMEOUT,
        max_concurrent_scans: int = 100
    ):
        self.port = port
        self.scan_timeout = scan_timeout
        self.api_timeout = api_timeout
        self.max_concurrent_scans = max_concurrent_scans
        self._executor = ThreadPoolExecutor(max_workers=max_concurrent_scans)

    def get_local_networks(self) -> List[str]:
        """
        Get the local network ranges to scan based on the machine's IP addresses.
        Returns CIDR notation networks (e.g., "192.168.0.0/24")
        """
        networks = set()

        try:
            # Get all local IP addresses
            hostname = socket.gethostname()
            local_ips = socket.gethostbyname_ex(hostname)[2]

            for ip in local_ips:
                if ip.startswith("127."):
                    continue

                # Create /24 network from IP
                parts = ip.split(".")
                if len(parts) == 4:
                    network = f"{parts[0]}.{parts[1]}.{parts[2]}.0/24"
                    networks.add(network)
                    logger.debug(f"Found local network: {network}")

            # Also try to get IP from socket connection
            try:
                s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
                s.connect(("8.8.8.8", 80))
                ip = s.getsockname()[0]
                s.close()

                parts = ip.split(".")
                if len(parts) == 4:
                    network = f"{parts[0]}.{parts[1]}.{parts[2]}.0/24"
                    networks.add(network)
            except (OSError, socket.error) as e:
                logger.debug(f"Failed to get IP from socket connection: {e}")

        except Exception as e:
            logger.warning(f"Error getting local networks: {e}")
            # Fallback subnet when the host's own address cannot be read;
            # override with LLM_DISCOVERY_FALLBACK_CIDR.
            networks.add(os.environ.get("LLM_DISCOVERY_FALLBACK_CIDR", "192.168.0.0/24"))

        return list(networks)

    def _check_port_sync(self, ip: str) -> bool:
        """Synchronously check if port is open (for thread pool)"""
        try:
            sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
            sock.settimeout(self.scan_timeout)
            result = sock.connect_ex((ip, self.port))
            sock.close()
            return result == 0
        except (socket.error, OSError):
            return False

    async def scan_network(self, network_cidr: str) -> List[str]:
        """
        Scan a network for hosts with the LLM port open.
        Returns list of IP addresses with open port.
        """
        try:
            network = ipaddress.ip_network(network_cidr, strict=False)
        except ValueError as e:
            logger.error(f"Invalid network CIDR: {network_cidr} - {e}")
            return []

        # Get all hosts in network
        hosts = [str(ip) for ip in network.hosts()]

        logger.info(f"Scanning {len(hosts)} hosts in {network_cidr} for port {self.port}...")

        # Use thread pool for socket operations
        loop = asyncio.get_event_loop()

        open_hosts = []

        # Process in batches
        batch_size = self.max_concurrent_scans
        for i in range(0, len(hosts), batch_size):
            batch = hosts[i:i + batch_size]

            # Run port checks concurrently
            tasks = [
                loop.run_in_executor(self._executor, self._check_port_sync, ip)
                for ip in batch
            ]

            results = await asyncio.gather(*tasks, return_exceptions=True)

            for ip, result in zip(batch, results):
                if result is True:
                    logger.debug(f"Found open port on {ip}:{self.port}")
                    open_hosts.append(ip)

        logger.info(f"Found {len(open_hosts)} hosts with port {self.port} open")
        return open_hosts

    async def verify_llm(self, ip: str) -> Optional[DiscoveredServer]:
        """
        Verify that a host is running LLM and gather server info.
        """
        url = f"http://{ip}:{self.port}"
        server = DiscoveredServer(ip=ip, port=self.port, url=url)

        start_time = time.time()

        try:
            timeout = httpx.Timeout(
                connect=self.api_timeout,
                read=self.api_timeout,
                write=self.api_timeout,
                pool=2.0
            )

            client = get_client(HttpClientKind.Llm)
            # Check /v1/models
            try:
                response = await client.get(f"{url}/v1/models", timeout=timeout)
                if response.status_code == 200:
                    data = response.json()
                    models = data.get("data", [])
                    server.available_models = [m.get("id", "") for m in models]
                    server.is_verified = True
            except Exception as e:
                logger.debug(f"Models check failed for {ip}: {e}")
                return None

            # Try to resolve hostname
            try:
                hostname = socket.gethostbyaddr(ip)[0]
                server.hostname = hostname
            except (socket.herror, socket.gaierror) as e:
                logger.debug(f"Could not resolve hostname for {ip}: {e}")

            server.response_time_ms = (time.time() - start_time) * 1000

            logger.info(
                f"Verified LLM at {ip}: version={server.llm_version}, "
                f"models={len(server.available_models)}, "
                f"response_time={server.response_time_ms:.0f}ms"
            )

            return server

        except Exception as e:
            logger.debug(f"Failed to verify LLM at {ip}: {e}")
            return None

    async def discover(
        self,
        networks: Optional[List[str]] = None,
        include_localhost: bool = True
    ) -> List[DiscoveredServer]:
        """
        Discover LLM servers on the network.

        Args:
        networks: List of network CIDRs to scan. If None, auto-detects local networks.
        include_localhost: Whether to check localhost as well.

        Returns:
        List of discovered and verified LLM servers.
        """
        discovered: List[DiscoveredServer] = []

        # Check localhost first if requested
        if include_localhost:
            logger.info("Checking localhost for LLM...")
            localhost_server = await self.verify_llm("127.0.0.1")
            if localhost_server:
                localhost_server.hostname = "localhost"
                discovered.append(localhost_server)

        # Get networks to scan
        if networks is None:
            networks = self.get_local_networks()

        if not networks:
            logger.warning("No networks to scan")
            return discovered

        logger.info(f"Starting network discovery on: {networks}")

        # Scan each network for open ports
        all_open_hosts: Set[str] = set()
        for network in networks:
            hosts = await self.scan_network(network)
            all_open_hosts.update(hosts)

        # Remove localhost if already checked
        all_open_hosts.discard("127.0.0.1")

        # Verify each host in parallel
        if all_open_hosts:
            logger.info(f"Verifying {len(all_open_hosts)} potential LLM servers...")

            verification_tasks = [
                self.verify_llm(ip)
                for ip in all_open_hosts
            ]

            results = await asyncio.gather(*verification_tasks, return_exceptions=True)

            for result in results:
                if isinstance(result, DiscoveredServer) and result.is_verified:
                    discovered.append(result)

        logger.info(f"Discovery complete: found {len(discovered)} LLM servers")
        return discovered

    def to_server_configs(self, servers: List[DiscoveredServer]) -> List[Dict[str, Any]]:
        """
        Convert discovered servers to configuration dictionaries
        suitable for adding to the database.
        """
        configs = []

        for i, server in enumerate(servers):
            # Generate a name
            if server.hostname:
                name = f"Discovered: {server.hostname}"
            else:
                name = f"Discovered: {server.ip}"

            config = {
                "name": name,
                "url": server.url,
                "priority": 10 + i,  # Lower priority than manually configured
                "weight": 100,
                "maxConcurrentRequests": 5,
                "isEnabled": True,
                "tags": "discovered,auto",
                "notes": f"Auto-discovered on network scan. Version: {server.llm_version or 'unknown'}. Models: {', '.join(server.available_models) if server.available_models else 'none'}",
                "llmVersion": server.llm_version,
                "availableModels": server.available_models,
                "responseTimeMs": server.response_time_ms,
                "hostname": server.hostname
            }
            configs.append(config)

        return configs


# Global discovery instance
_discovery: Optional[LlmNetworkDiscovery] = None


def get_llm_discovery() -> LlmNetworkDiscovery:
    """Get or create the global discovery instance"""
    global _discovery
    if _discovery is None:
        _discovery = LlmNetworkDiscovery()
    return _discovery


async def discover_llm_servers(
    networks: Optional[List[str]] = None,
    include_localhost: bool = True
) -> List[Dict[str, Any]]:
    """
    Discover LLM servers and return as configuration dictionaries.

    Args:
    networks: Specific networks to scan (CIDR notation). Auto-detects if None.
    include_localhost: Whether to include localhost in discovery.

    Returns:
    List of server configurations ready to be added to the database.
    """
    discovery = get_llm_discovery()
    servers = await discovery.discover(networks, include_localhost)
    return discovery.to_server_configs(servers)
