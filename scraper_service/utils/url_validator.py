"""
URL Validator - Blocks SSRF attacks by rejecting private IPs, loopback, and metadata endpoints.

Used to validate outbound URLs before making HTTP requests to prevent
Server-Side Request Forgery (SSRF) attacks.
"""

import ipaddress
import socket
from urllib.parse import urlparse

# Cloud metadata endpoints that must always be blocked
_BLOCKED_HOSTS = {
    "metadata.google.internal",
    "metadata.google",
    "169.254.169.254",  # AWS/GCP/Azure metadata
    "fd00:ec2::254",    # AWS IMDSv2 IPv6
}

# Blocked URL path prefixes (cloud metadata paths)
_BLOCKED_PATH_PREFIXES = (
    "/latest/meta-data",
    "/latest/user-data",
    "/latest/api/token",
    "/metadata/",
    "/computeMetadata/",
    "/opc/v2/",           # Oracle Cloud
)


class SSRFError(Exception):
    """Raised when a URL targets a disallowed destination."""
    pass


def _is_private_or_loopback(ip_str: str) -> bool:
    """Check if an IP address is private, loopback, link-local, or reserved."""
    try:
        addr = ipaddress.ip_address(ip_str)
        return (
            addr.is_private
            or addr.is_loopback
            or addr.is_link_local
            or addr.is_reserved
            or addr.is_multicast
            or addr.is_unspecified
        )
    except ValueError:
        return False


def validate_url(url: str, *, allow_private: bool = False) -> str:
    """
    Validate a URL for safe outbound requests.

    Checks:
    - URL scheme must be http or https
    - Hostname must not resolve to a private/loopback/link-local IP
    - Hostname must not be a known cloud metadata endpoint
    - Path must not target cloud metadata paths
    - No bare IP addresses in private ranges (unless allow_private is True)

    Args:
    url: The URL to validate.
    allow_private: If True, skip the private IP check (for internal service calls).

    Returns:
    The original URL if it passes all checks.

    Raises:
    SSRFError: If the URL is disallowed.
    """
    try:
        parsed = urlparse(url)
    except Exception as e:
        raise SSRFError(f"Malformed URL: {e}")

    # Scheme check
    if parsed.scheme not in ("http", "https"):
        raise SSRFError(f"Disallowed URL scheme: {parsed.scheme!r}")

    hostname = parsed.hostname
    if not hostname:
        raise SSRFError("URL has no hostname")

    # Normalize hostname
    hostname_lower = hostname.lower().rstrip(".")

    # Block known metadata hosts
    if hostname_lower in _BLOCKED_HOSTS:
        raise SSRFError(f"Blocked metadata host: {hostname_lower}")

    # Block metadata paths regardless of host
    path_lower = (parsed.path or "").lower()
    for prefix in _BLOCKED_PATH_PREFIXES:
        if path_lower.startswith(prefix):
            raise SSRFError(f"Blocked metadata path: {parsed.path}")

    if not allow_private:
        # Check if hostname is already an IP address
        try:
            addr = ipaddress.ip_address(hostname_lower)
            if _is_private_or_loopback(hostname_lower):
                raise SSRFError(f"URL resolves to disallowed IP: {addr}")
        except ValueError:
            # Not an IP literal, resolve the hostname
            try:
                addrinfos = socket.getaddrinfo(hostname_lower, None, socket.AF_UNSPEC, socket.SOCK_STREAM)
                for _family, _type, _proto, _canon, sockaddr in addrinfos:
                    ip_str = sockaddr[0]
                    if _is_private_or_loopback(ip_str):
                        raise SSRFError(
                            f"Hostname {hostname_lower!r} resolves to disallowed IP: {ip_str}"
                        )
            except socket.gaierror as e:
                raise SSRFError(f"Cannot resolve hostname {hostname_lower!r}: {e}")

    return url


def is_safe_url(url: str, *, allow_private: bool = False) -> bool:
    """
    Non-raising variant of validate_url. Returns True if the URL is safe.
    """
    try:
        validate_url(url, allow_private=allow_private)
        return True
    except SSRFError:
        return False
