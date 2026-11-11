"""External service availability checking and health monitoring.

Tracks availability of Redis, Qdrant, FlareSolverr, and LLM services
via socket-level and HTTP-level health checks.
"""

import logging
import socket
import time
from typing import Any, Dict, Optional, Tuple

logger = logging.getLogger(__name__)


class ServiceAvailability:
    """Tracks availability of external services for graceful degradation with retry mechanisms."""

    def __init__(self, initial_timeout: int = 3, max_retries: int = 2, defer_check: bool = False) -> None:
        self.services: Dict[str, bool] = {}
        self.service_metadata: Dict[str, Dict[str, Any]] = {}
        self.initial_timeout = initial_timeout
        self.max_retries = max_retries
        if not defer_check:
            self._check_all_services()

    def _check_service_url(self, url: str, timeout: int = None, retries: int = None) -> Tuple[bool, str]:
        """Check if a service URL is reachable with retry logic.

        Returns:
        Tuple of (is_available, status_message)
        """
        if not url:
            return False, "URL not configured"

        timeout = timeout or self.initial_timeout
        retries = retries if retries is not None else self.max_retries

        try:
            from urllib.parse import urlparse
            parsed = urlparse(url)
            host = parsed.hostname or 'localhost'
            port = parsed.port

            if not port:
                port = 80 if parsed.scheme == 'http' else 443

        except Exception as e:
            return False, f"Invalid URL format: {e}"

        last_error = None

        for attempt in range(retries + 1):
            try:
                with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as sock:
                    sock.settimeout(timeout)
                    sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)

                    start_time = time.time()
                    result = sock.connect_ex((host, port))
                    end_time = time.time()

                    if result == 0:
                        response_time = end_time - start_time
                        return True, f"Connected in {response_time:.3f}s"
                    else:
                        last_error = f"Connection failed (error code: {result})"

            except socket.timeout:
                last_error = f"Connection timeout after {timeout}s"
            except socket.gaierror as e:
                last_error = f"DNS resolution failed: {e}"
            except Exception as e:
                last_error = f"Connection error: {e}"

            if attempt < retries:
                wait_time = 0.5 * (2 ** attempt)
                time.sleep(wait_time)

        return False, last_error or "Unknown connection failure"

    def _check_all_services(self, db_config: Optional[Dict[str, Any]] = None) -> None:
        """Check availability of all external services with detailed status tracking.

        Args:
        db_config: Configuration dictionary from database. If None, service check is skipped
        since URLs come from the database, not environment variables.
        """
        if db_config is None:
            for service in ['llm', 'qdrant', 'redis', 'flaresolverr']:
                self.services[service] = False
                self.service_metadata[service] = {
                    'url': None,
                    'status': 'Pending database configuration',
                    'last_checked': time.time(),
                    'configured': False,
                }
            return

        service_configs = {
            'llm': db_config.get('LLM_URL', ''),
            'qdrant': db_config.get('QDRANT_URL', ''),
            'redis': db_config.get('REDIS_URL', ''),
            'flaresolverr': db_config.get('FLARESOLVERR_URL', ''),
        }

        for service, url in service_configs.items():
            if url:
                is_available, status_message = self._check_service_url(url)
                self.services[service] = is_available
                self.service_metadata[service] = {
                    'url': url,
                    'status': status_message,
                    'last_checked': time.time(),
                    'configured': True,
                }
            else:
                self.services[service] = False
                self.service_metadata[service] = {
                    'url': None,
                    'status': 'Not configured in database',
                    'last_checked': time.time(),
                    'configured': False,
                }

        if not self.services.get('flaresolverr', False) and not service_configs['flaresolverr']:
            self._auto_detect_flaresolverr()

    def _auto_detect_flaresolverr(self) -> None:
        """Auto-detect FlareSolverr on common ports with enhanced detection."""
        common_ports = [8191, 8192, 8080, 8181, 9191]
        common_hosts = ['localhost', '127.0.0.1']

        for host in common_hosts:
            for port in common_ports:
                test_url = f'http://{host}:{port}'
                is_available, status_message = self._check_service_url(test_url, timeout=1, retries=0)

                if is_available:
                    self.services['flaresolverr'] = True
                    self.service_metadata['flaresolverr'] = {
                        'url': test_url,
                        'status': f'Auto-detected: {status_message}',
                        'last_checked': time.time(),
                        'configured': False,
                        'auto_detected': True,
                    }
                    return

    def is_available(self, service: str) -> bool:
        """Check if a service is available."""
        return self.services.get(service, False)

    def get_available_services(self) -> Dict[str, bool]:
        """Get status of all services."""
        return self.services.copy()

    def get_service_details(self) -> Dict[str, Dict[str, Any]]:
        """Get detailed information about all services including metadata."""
        return self.service_metadata.copy()

    def get_service_status(self, service: str) -> Optional[Dict[str, Any]]:
        """Get detailed status for a specific service."""
        return self.service_metadata.get(service)

    def refresh(self, force_recheck: bool = False, db_config: Optional[Dict[str, Any]] = None):
        """Re-check service availability.

        Args:
        force_recheck: If True, bypass any caching and force fresh checks
        db_config: Configuration dictionary from database with service URLs
        """
        if force_recheck:
            self.services.clear()
            self.service_metadata.clear()

        self._check_all_services(db_config)

    def check_specific_service(self, service: str, url: str = None) -> Tuple[bool, str]:
        """Check a specific service availability on-demand.

        Args:
        service: Service name
        url: Optional URL override

        Returns:
        Tuple of (is_available, status_message)
        """
        if url:
            return self._check_service_url(url)
        elif service in self.service_metadata and self.service_metadata[service]['url']:
            return self._check_service_url(self.service_metadata[service]['url'])
        else:
            return False, "Service not configured"
