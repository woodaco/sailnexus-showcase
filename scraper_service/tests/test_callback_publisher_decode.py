"""Tests for ``_decode_entities`` — the wire-boundary HTML-entity decoder.

Backstop for T-0429: HTML-encoded extracted text (``S&amp;S 46``) was
landing in storage and being re-escaped by Svelte to ``&amp;`` on render.
The fix is a single decode pass at the Python → .NET wire boundary in
``integrations.callback_publisher``.
"""
from __future__ import annotations

import sys
from pathlib import Path

# Ensure scraper_service root is importable when pytest is launched from repo root.
SCRAPER_ROOT = Path(__file__).resolve().parent.parent
if str(SCRAPER_ROOT) not in sys.path:
    sys.path.insert(0, str(SCRAPER_ROOT))

from integrations.callback_publisher import _decode_entities  # noqa: E402


class TestDecodeEntities:
    def test_named_entity_amp(self) -> None:
        assert _decode_entities("S&amp;S 46") == "S&S 46"

    def test_named_entity_quot(self) -> None:
        assert _decode_entities("Cyane &quot;Beauty&quot;") == 'Cyane "Beauty"'

    def test_numeric_entity(self) -> None:
        assert _decode_entities("early 60&#39;s") == "early 60's"

    def test_double_encoded_collapses_in_two_passes(self) -> None:
        # ``&amp;amp;`` → ``&amp;`` → ``&`` — caller serves it once, we
        # absorb up to two passes.
        assert _decode_entities("&amp;amp;") == "&"

    def test_idempotent_on_bare_ampersand(self) -> None:
        # A bare ``&`` is not an entity and must be left alone — otherwise
        # round-tripping a clean string through us would lose meaning.
        assert _decode_entities("S&S 46") == "S&S 46"

    def test_idempotent_on_already_decoded(self) -> None:
        # Running on output of a prior call must be a no-op.
        once = _decode_entities("S&amp;S 46")
        twice = _decode_entities(once)
        assert once == twice == "S&S 46"

    def test_none_passthrough(self) -> None:
        assert _decode_entities(None) is None

    def test_empty_string(self) -> None:
        assert _decode_entities("") == ""

    def test_non_string_passthrough(self) -> None:
        # Defensive: caller may pass an int/float price by accident.
        assert _decode_entities(12345) == 12345  # type: ignore[arg-type]
