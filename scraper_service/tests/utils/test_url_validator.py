"""SSRF guard: ``utils.url_validator``.

Covers the full contract of ``validate_url`` / ``is_safe_url`` /
``_is_private_or_loopback``: scheme gate, hostname gate, cloud-metadata host
and path gates, the private/loopback IP branch (literal and resolved), and the
``allow_private`` escape hatch.

No test in this module performs real DNS: every case either uses an IP literal,
passes ``allow_private=True``, or monkeypatches ``socket.getaddrinfo``.
"""
from __future__ import annotations

import os
import socket
import sys

import pytest


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from utils.url_validator import (  # noqa: E402
    SSRFError,
    _is_private_or_loopback,
    is_safe_url,
    validate_url,
)


# --------------------------------------------------------------------------
# Scheme gate
# --------------------------------------------------------------------------

@pytest.mark.parametrize(
    "url,scheme_repr",
    [
        ("file:///etc/passwd", "'file'"),
        ("gopher://x/", "'gopher'"),
        ("ftp://example.com/x", "'ftp'"),
        ("javascript:alert(1)", "'javascript'"),
        ("data:text/plain,hi", "'data'"),
        ("//example.com/no-scheme", "''"),
    ],
)
def test_validate_url_rejects_non_http_schemes(url, scheme_repr):
    with pytest.raises(SSRFError) as exc:
        validate_url(url)
    assert str(exc.value) == f"Disallowed URL scheme: {scheme_repr}"


@pytest.mark.parametrize("url", ["http://8.8.8.8/ok", "https://8.8.8.8/ok"])
def test_validate_url_accepts_http_and_https(url):
    assert validate_url(url, allow_private=True) == url


def test_validate_url_returns_the_input_string_identity_unchanged():
    """The contract is 'returns the original URL', not a normalised copy."""
    url = "http://8.8.8.8/ok?a=B#Frag"
    assert validate_url(url, allow_private=True) is url


# --------------------------------------------------------------------------
# Hostname gate
# --------------------------------------------------------------------------

def test_validate_url_rejects_url_with_no_hostname():
    with pytest.raises(SSRFError) as exc:
        validate_url("http:///path")
    assert str(exc.value) == "URL has no hostname"


def test_validate_url_wraps_malformed_url_as_ssrf_error():
    with pytest.raises(SSRFError) as exc:
        validate_url("http://[::1")
    assert str(exc.value).startswith("Malformed URL: ")


# --------------------------------------------------------------------------
# Blocked metadata hosts — refused even under allow_private=True
# --------------------------------------------------------------------------

@pytest.mark.parametrize(
    "url,expected_host",
    [
        ("http://169.254.169.254/", "169.254.169.254"),
        ("http://metadata.google.internal/", "metadata.google.internal"),
        ("http://metadata.google/", "metadata.google"),
        ("http://[fd00:ec2::254]/", "fd00:ec2::254"),
    ],
)
@pytest.mark.parametrize("allow_private", [True, False])
def test_blocked_metadata_hosts_are_refused_regardless_of_allow_private(
    url, expected_host, allow_private
):
    with pytest.raises(SSRFError) as exc:
        validate_url(url, allow_private=allow_private)
    assert str(exc.value) == f"Blocked metadata host: {expected_host}"


@pytest.mark.parametrize(
    "url",
    [
        "http://Metadata.Google.Internal./",
        "http://METADATA.GOOGLE.INTERNAL/",
        "http://metadata.google.internal./x",
        "http://Metadata.Google./",
    ],
)
def test_blocked_host_lookup_normalises_case_and_trailing_dot(url):
    with pytest.raises(SSRFError) as exc:
        validate_url(url, allow_private=True)
    assert "Blocked metadata host" in str(exc.value)


def test_host_that_merely_contains_a_blocked_host_is_not_refused_as_host():
    """The lookup is an exact set membership, not a substring match."""
    assert validate_url(
        "http://metadata.google.internal.evil.com/", allow_private=True
    ) == "http://metadata.google.internal.evil.com/"


# --------------------------------------------------------------------------
# Blocked metadata paths — apply to ANY host, before the allow_private guard
# --------------------------------------------------------------------------

_WORKING_METADATA_PATHS = [
    "/latest/meta-data/iam/",
    "/latest/meta-data",
    "/latest/user-data",
    "/latest/api/token",
    "/metadata/instance",
    "/metadata/",
    "/opc/v2/instance/",
]


@pytest.mark.parametrize("path", _WORKING_METADATA_PATHS)
@pytest.mark.parametrize("allow_private", [True, False])
def test_metadata_paths_are_blocked_on_a_public_host(path, allow_private):
    """Path blocking runs before the allow_private guard, so it fires either way.

    ``8.8.8.8`` is a public IP literal, so with allow_private=False the private
    IP branch would let it through — only the path gate can reject it.
    """
    url = f"http://8.8.8.8{path}"
    with pytest.raises(SSRFError) as exc:
        validate_url(url, allow_private=allow_private)
    assert str(exc.value) == f"Blocked metadata path: {path}"


@pytest.mark.parametrize("path", _WORKING_METADATA_PATHS)
def test_metadata_paths_are_blocked_on_an_arbitrary_dns_host(path):
    with pytest.raises(SSRFError) as exc:
        validate_url(f"http://example.com{path}", allow_private=True)
    assert "Blocked metadata path" in str(exc.value)


def test_blocked_metadata_path_message_reports_the_original_casing():
    with pytest.raises(SSRFError) as exc:
        validate_url("http://example.com/LATEST/Meta-Data/IAM", allow_private=True)
    assert str(exc.value) == "Blocked metadata path: /LATEST/Meta-Data/IAM"


@pytest.mark.parametrize(
    "path",
    ["/LATEST/META-DATA/", "/Latest/User-Data", "/METADATA/instance", "/OPC/V2/instance"],
)
def test_metadata_path_matching_is_case_insensitive(path):
    with pytest.raises(SSRFError) as exc:
        validate_url(f"http://example.com{path}", allow_private=True)
    assert "Blocked metadata path" in str(exc.value)


@pytest.mark.parametrize(
    "path",
    [
        "/latestmeta-data",
        "/meta-data/iam",
        "/x/latest/meta-data",
        "/opc/v1/instance",
        "/metadataX/instance",
        "",
        "/",
    ],
)
def test_non_metadata_paths_are_allowed(path):
    url = f"http://example.com{path}"
    assert validate_url(url, allow_private=True) is url


@pytest.mark.xfail(
    strict=True,
    reason=(
        "PRODUCTION BUG: _BLOCKED_PATH_PREFIXES contains the mixed-case literal "
        "'/computeMetadata/', but validate_url compares it against a lowercased "
        "path, so the GCP metadata path can never match. Fix is to lowercase the "
        "prefix in scraper_service/utils/url_validator.py; then drop this xfail."
    ),
)
@pytest.mark.parametrize(
    "path", ["/computeMetadata/v1/instance", "/ComputeMetadata/V1/", "/computemetadata/v1/"]
)
def test_gcp_compute_metadata_path_is_blocked(path):
    with pytest.raises(SSRFError) as exc:
        validate_url(f"http://example.com{path}", allow_private=True)
    assert "Blocked metadata path" in str(exc.value)


@pytest.mark.xfail(
    strict=True,
    reason="Same production bug as test_gcp_compute_metadata_path_is_blocked.",
)
def test_is_safe_url_rejects_gcp_compute_metadata_path():
    assert (
        is_safe_url("http://example.com/computeMetadata/v1/instance", allow_private=True)
        is False
    )


# --------------------------------------------------------------------------
# IP-literal branch (allow_private=False)
# --------------------------------------------------------------------------

_PRIVATE_IP_URLS = [
    ("http://127.0.0.1/", "127.0.0.1"),
    ("http://10.0.0.1/", "10.0.0.1"),
    ("http://192.168.10.1/", "192.168.10.1"),
    ("http://172.16.0.1/", "172.16.0.1"),
    ("http://0.0.0.0/", "0.0.0.0"),
    ("http://[::1]/", "::1"),
    ("http://169.254.1.1/", "169.254.1.1"),
    ("http://224.0.0.1/", "224.0.0.1"),
    ("http://240.0.0.1/", "240.0.0.1"),
]


@pytest.mark.parametrize("url,ip", _PRIVATE_IP_URLS)
def test_private_ip_literals_are_refused_when_allow_private_is_false(url, ip):
    with pytest.raises(SSRFError) as exc:
        validate_url(url)
    assert str(exc.value) == f"URL resolves to disallowed IP: {ip}"


@pytest.mark.parametrize("url,_ip", _PRIVATE_IP_URLS)
def test_the_same_private_ip_literals_pass_when_allow_private_is_true(url, _ip):
    assert validate_url(url, allow_private=True) is url


@pytest.mark.parametrize("url", ["http://8.8.8.8/", "http://1.1.1.1/x", "http://[2001:4860:4860::8888]/"])
def test_public_ip_literals_pass_without_allow_private(url):
    assert validate_url(url) is url


# --------------------------------------------------------------------------
# DNS-resolution branch — getaddrinfo is always monkeypatched
# --------------------------------------------------------------------------

def _fake_getaddrinfo(*ips):
    def _inner(host, port, family=0, socktype=0, *args, **kwargs):
        return [(socket.AF_INET, socket.SOCK_STREAM, 6, "", (ip, 0)) for ip in ips]

    return _inner


def test_hostname_resolving_to_a_private_ip_is_refused(monkeypatch):
    monkeypatch.setattr(socket, "getaddrinfo", _fake_getaddrinfo("10.1.2.3"))
    with pytest.raises(SSRFError) as exc:
        validate_url("http://intranet.example.com/x")
    assert str(exc.value) == (
        "Hostname 'intranet.example.com' resolves to disallowed IP: 10.1.2.3"
    )


def test_hostname_is_refused_when_any_resolved_address_is_private(monkeypatch):
    """DNS-rebinding style multi-A record: one public, one private."""
    monkeypatch.setattr(socket, "getaddrinfo", _fake_getaddrinfo("8.8.8.8", "127.0.0.1"))
    with pytest.raises(SSRFError) as exc:
        validate_url("http://rebind.example.com/x")
    assert "resolves to disallowed IP: 127.0.0.1" in str(exc.value)


def test_hostname_resolving_only_to_public_ips_passes(monkeypatch):
    monkeypatch.setattr(socket, "getaddrinfo", _fake_getaddrinfo("8.8.8.8", "1.1.1.1"))
    url = "http://example.com/x"
    assert validate_url(url) is url


def test_unresolvable_hostname_is_refused(monkeypatch):
    def _boom(*args, **kwargs):
        raise socket.gaierror("Name or service not known")

    monkeypatch.setattr(socket, "getaddrinfo", _boom)
    with pytest.raises(SSRFError) as exc:
        validate_url("http://nope.invalid/x")
    assert str(exc.value) == (
        "Cannot resolve hostname 'nope.invalid': Name or service not known"
    )


def test_dns_is_not_consulted_when_allow_private_is_true(monkeypatch):
    def _boom(*args, **kwargs):
        raise AssertionError("getaddrinfo must not be called under allow_private=True")

    monkeypatch.setattr(socket, "getaddrinfo", _boom)
    assert validate_url("http://example.com/x", allow_private=True) == "http://example.com/x"


def test_resolution_lowercases_the_hostname_it_looks_up(monkeypatch):
    seen: list[str] = []

    def _record(host, port, family=0, socktype=0, *args, **kwargs):
        seen.append(host)
        return [(socket.AF_INET, socket.SOCK_STREAM, 6, "", ("8.8.8.8", 0))]

    monkeypatch.setattr(socket, "getaddrinfo", _record)
    validate_url("http://EXAMPLE.COM./x")
    assert seen == ["example.com"]


# --------------------------------------------------------------------------
# _is_private_or_loopback
# --------------------------------------------------------------------------

@pytest.mark.parametrize(
    "ip",
    [
        "127.0.0.1", "127.255.255.255", "10.0.0.0", "10.255.255.255",
        "172.16.0.0", "172.31.255.255", "192.168.0.0", "192.168.255.255",
        "169.254.0.1", "0.0.0.0", "224.0.0.1", "240.0.0.1",
        "::1", "::", "fe80::1", "fc00::1", "ff02::1",
    ],
)
def test_is_private_or_loopback_true(ip):
    assert _is_private_or_loopback(ip) is True


@pytest.mark.parametrize(
    "ip", ["8.8.8.8", "1.1.1.1", "172.15.255.255", "172.32.0.0", "9.255.255.255", "2001:4860:4860::8888"]
)
def test_is_private_or_loopback_false_for_public(ip):
    assert _is_private_or_loopback(ip) is False


@pytest.mark.parametrize("value", ["", "not-an-ip", "999.999.999.999", "example.com", "10.0.0", "::gg"])
def test_is_private_or_loopback_returns_false_for_non_ip_strings(value):
    assert _is_private_or_loopback(value) is False


# --------------------------------------------------------------------------
# is_safe_url mirrors validate_url exactly
# --------------------------------------------------------------------------

@pytest.mark.parametrize(
    "url,allow_private,expected",
    [
        ("http://8.8.8.8/ok", False, True),
        ("http://127.0.0.1/", False, False),
        ("http://127.0.0.1/", True, True),
        ("http://169.254.169.254/", True, False),
        ("http://example.com/latest/meta-data", True, False),
        ("file:///etc/passwd", True, False),
        ("http:///path", True, False),
    ],
)
def test_is_safe_url_matches_validate_url(url, allow_private, expected):
    assert is_safe_url(url, allow_private=allow_private) is expected


def test_is_safe_url_does_not_swallow_non_ssrf_errors(monkeypatch):
    """Only SSRFError is caught; a programming error must still surface."""
    def _boom(*args, **kwargs):
        raise RuntimeError("resolver exploded")

    monkeypatch.setattr(socket, "getaddrinfo", _boom)
    with pytest.raises(RuntimeError, match="resolver exploded"):
        is_safe_url("http://example.com/x")


# --------------------------------------------------------------------------
# Properties: determinism and idempotency over a seeded corpus
# --------------------------------------------------------------------------

_SEEDED_CORPUS = [
    "http://8.8.8.8/ok",
    "https://example.com/a/b?c=d",
    "http://127.0.0.1/",
    "http://169.254.169.254/latest/meta-data",
    "http://metadata.google.internal/",
    "http://example.com/opc/v2/instance",
    "ftp://example.com/",
    "http:///nohost",
    "http://[::1]/",
    "http://172.16.0.1/latest/api/token",
]


@pytest.mark.parametrize("url", _SEEDED_CORPUS)
@pytest.mark.parametrize("allow_private", [True, False])
def test_validate_url_is_deterministic_and_idempotent(url, allow_private, monkeypatch):
    monkeypatch.setattr(socket, "getaddrinfo", _fake_getaddrinfo("8.8.8.8"))

    def _run():
        try:
            return ("ok", validate_url(url, allow_private=allow_private))
        except SSRFError as e:
            return ("err", str(e))

    first = _run()
    assert _run() == first
    assert _run() == first

    # is_safe_url agrees with the raising form on every corpus entry.
    assert is_safe_url(url, allow_private=allow_private) is (first[0] == "ok")

    # Idempotency of the value contract: revalidating the returned URL is a no-op.
    if first[0] == "ok":
        assert validate_url(first[1], allow_private=allow_private) is url
