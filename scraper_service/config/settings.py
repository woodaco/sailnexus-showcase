"""Environment detection, bootstrap defaults, and dotenv loading.

This module contains the foundation settings that are needed before any
other configuration can be loaded: Docker detection, URL adjustment for
Docker networking, Redis password injection, and .env file loading.
"""

import logging
import os
import re

from constants.config_keys import ConfigKeys
import socket
import urllib.parse

logger = logging.getLogger(__name__)


# Docker environment detection and URL adjustment

def is_running_in_docker() -> bool:
    """Detect if the Python service is running inside a Docker container.

    Uses multiple indicators for reliable detection.
    """
    if os.path.exists('/.dockerenv'):
        return True

    try:
        with open('/proc/1/cgroup', 'r') as f:
            content = f.read()
            if 'docker' in content or 'kubepods' in content:
                return True
    except (FileNotFoundError, PermissionError):
        pass

    if os.environ.get('DOTNET_RUNNING_IN_CONTAINER') == 'true':
        return True

    try:
        hostname = socket.gethostname()
        if len(hostname) >= 12 and all(c in '0123456789abcdef' for c in hostname):
            return True
    except (OSError, ValueError):
        pass

    return False


def adjust_url_for_docker(url: str, service_name: str) -> str:
    """Adjust a URL if running in Docker and the URL points to localhost.

    In Docker:
    - localhost:6379 -> redis:6379
    - localhost:6333 -> qdrant:6333
    - localhost:8191 -> flaresolverr:8191
    - localhost:1234 -> host.docker.internal:1234 (LM Studio)
    - localhost:11434 -> host.docker.internal:11434 (Ollama)
    """
    if not is_running_in_docker():
        return url

    if not url:
        return url

    localhost_patterns = [
        r'localhost',
        r'127\.0\.0\.1',
        r'0\.0\.0\.0',
    ]

    is_localhost = any(re.search(pattern, url, re.IGNORECASE) for pattern in localhost_patterns)

    if not is_localhost:
        return url

    docker_hosts = {
        'redis': 'redis',
        'qdrant': 'qdrant',
        'flaresolverr': 'flaresolverr',
        'llm': 'host.docker.internal',
    }

    docker_host = docker_hosts.get(service_name.lower())
    if not docker_host:
        return url

    adjusted_url = url
    for pattern in localhost_patterns:
        adjusted_url = re.sub(pattern, docker_host, adjusted_url, flags=re.IGNORECASE)

    if adjusted_url != url:
        logger.debug("Adjusted %s URL for Docker: %s -> %s", service_name, url, adjusted_url)

    return adjusted_url


def apply_redis_password_from_env(redis_url: str) -> str:
    """Inject Redis password from ``REDIS_PASSWORD`` env var into a redis:// URL.

    Only modifies the URL when:
    - ``REDIS_PASSWORD`` is set
    - The URL uses the ``redis://`` or ``rediss://`` scheme
    - The URL does not already contain credentials
    """
    if not redis_url:
        return redis_url

    password = os.environ.get('REDIS_PASSWORD')
    if not password:
        return redis_url

    lower = redis_url.lower()
    if not (lower.startswith('redis://') or lower.startswith('rediss://')):
        return redis_url

    parts = urllib.parse.urlsplit(redis_url)

    if parts.username or parts.password:
        return redis_url

    safe_pw = urllib.parse.quote(password, safe='')
    netloc_with_auth = f":{safe_pw}@{parts.netloc}"
    updated = urllib.parse.urlunsplit(
        (parts.scheme, netloc_with_auth, parts.path, parts.query, parts.fragment)
    )

    logger.info("Injected Redis password from environment into REDIS_URL")
    return updated


#.env loading

def safe_load_dotenv() -> bool:
    """Safely load .env file with error handling."""
    try:
        from dotenv import load_dotenv
        load_dotenv(dotenv_path='.env')
        return True
    except ImportError:
        try:
            if os.path.exists('.env'):
                with open('.env', 'r') as env_file:
                    for line in env_file:
                        line = line.strip()
                        if line and not line.startswith('#') and '=' in line:
                            key, value = line.split('=', 1)
                            key = key.strip()
                            value = value.strip().strip('"').strip("'")
                            if key and not os.getenv(key):
                                os.environ[key] = value
            return True
        except (OSError, IOError, UnicodeDecodeError) as e:
            logging.debug("[CONFIG] Failed to manually parse .env file: %s", e)
    except Exception as e:
        logging.debug("[CONFIG] Failed to load .env file: %s", e)

    return False


# Load environment variables at import time
safe_load_dotenv()


# Bootstrap defaults

DEFAULT_CONFIG = {
    # --- BOOTSTRAP (required to connect to .NET backend) ---
    ConfigKeys.PYTHON_SCRAPER_API_KEY: '',
    'REQUEST_SIGNING_SECRET': '',
    ConfigKeys.ASPNET_BASE_URL: '',

    # --- RUNTIME SETTINGS (not stored in database) ---
    'LOG_LEVEL': 'INFO',
    'DEBUG': 'False',
    'ENVIRONMENT': 'development',

    # --- TEST MODE ---
    ConfigKeys.PYTHON_TEST_MODE: 'false',
}

# Test-mode config is defined in defaults.py (single source of truth)
from defaults import build_test_mode_config  # noqa: E402
TEST_MODE_CONFIG = build_test_mode_config()


class ConfigurationError(Exception):
    """Raised when configuration is invalid (not used for missing services)."""
    pass
