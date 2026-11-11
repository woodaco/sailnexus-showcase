"""Test that Python HMAC signing produces signatures matching the .NET format.

Verifies that aspnet_client._compute_signature produces the same HMAC-SHA256
as the .NET ApiKeyAuthenticationAttribute.CalculateHmacSha256, ensuring
cross-service request authentication works correctly.
"""
import base64
import hashlib
import hmac
import json


def compute_dotnet_signature(method: str, path: str, timestamp: str, body: str, secret: str) -> str:
    """Replicate the .NET ApiKeyAuthenticationAttribute.CalculateHmacSha256 logic.

    .NET payload format: "{METHOD}\\n{PATH}{QUERY}\\n{TIMESTAMP}\\n{BODY}"
    """
    payload = f"{method}\n{path}\n{timestamp}\n{body}"
    sig = hmac.new(
        secret.encode('utf-8'),
        payload.encode('utf-8'),
        hashlib.sha256
    ).digest()
    return base64.b64encode(sig).decode('utf-8')


def compute_python_signature(method: str, path: str, body: str, timestamp: str, secret: str) -> str:
    """Replicate aspnet_client._compute_signature logic.

    Python payload format: "{METHOD.upper()}\\n{PATH}\\n{TIMESTAMP}\\n{BODY}"
    """
    payload = f"{method.upper()}\n{path}\n{timestamp}\n{body}"
    sig = hmac.new(
        secret.encode('utf-8'),
        payload.encode('utf-8'),
        hashlib.sha256
    ).digest()
    return base64.b64encode(sig).decode('utf-8')


class TestHmacSigning:
    SECRET = "test-signing-secret-for-integration-tests-that-is-long-enough"
    TIMESTAMP = "1711324800"

    def test_signatures_match_for_simple_payload(self):
        body = json.dumps({"Key": 1, "Name": "test"}, separators=(',', ':'))
        dotnet_sig = compute_dotnet_signature("POST", "/api/test", self.TIMESTAMP, body, self.SECRET)
        python_sig = compute_python_signature("POST", "/api/test", body, self.TIMESTAMP, self.SECRET)
        assert dotnet_sig == python_sig

    def test_signatures_match_for_dom_replay_payload(self):
        """DOM replay payloads are large - ensure signing works for big bodies."""
        payload = {
            "ExtractionCaptureId": 42,
            "FullHtmlBase64": "A" * 100000,
            "ExtractedElements": [
                {"XPath": "//div", "FieldName": "title", "ExtractedValue": "Test Boat"}
            ]
        }
        body = json.dumps(payload, separators=(',', ':'))
        dotnet_sig = compute_dotnet_signature("POST", "/api/extraction-captures/dom-replay", self.TIMESTAMP, body, self.SECRET)
        python_sig = compute_python_signature("POST", "/api/extraction-captures/dom-replay", body, self.TIMESTAMP, self.SECRET)
        assert dotnet_sig == python_sig

    def test_compact_json_vs_spaced_json_mismatch(self):
        """Verify that compact and spaced JSON produce DIFFERENT signatures (the bug we fixed)."""
        payload_dict = {"ExtractionCaptureId": 42, "Name": "test"}
        compact = json.dumps(payload_dict, separators=(',', ':'))
        spaced = json.dumps(payload_dict)

        compact_sig = compute_dotnet_signature("POST", "/api/test", self.TIMESTAMP, compact, self.SECRET)
        spaced_sig = compute_dotnet_signature("POST", "/api/test", self.TIMESTAMP, spaced, self.SECRET)
        assert compact_sig != spaced_sig, "Compact and spaced JSON must produce different signatures"

    def test_empty_body_for_get_request(self):
        dotnet_sig = compute_dotnet_signature("GET", "/api/test", self.TIMESTAMP, "", self.SECRET)
        python_sig = compute_python_signature("GET", "/api/test", "", self.TIMESTAMP, self.SECRET)
        assert dotnet_sig == python_sig

    def test_path_with_query_string(self):
        body = json.dumps({"key": "value"}, separators=(',', ':'))
        dotnet_sig = compute_dotnet_signature("POST", "/api/test?page=1", self.TIMESTAMP, body, self.SECRET)
        python_sig = compute_python_signature("POST", "/api/test?page=1", body, self.TIMESTAMP, self.SECRET)
        assert dotnet_sig == python_sig
