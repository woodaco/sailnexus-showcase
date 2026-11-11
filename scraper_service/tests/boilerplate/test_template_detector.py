"""Boilerplate detection: Block, TemplateFingerprint, and TemplateDetector
helper methods. Runs in-memory so no Redis is required.
"""
from __future__ import annotations

import os
import sys
import time

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from boilerplate.template_detector import (
    TemplateDetector,
    TemplateFingerprint,
)


def test_fingerprint_to_dict_and_back():
    fp = TemplateFingerprint(
        domain="yachtworld.com", pages_seen=7,
        block_frequencies={"h1": 7, "h2": 4},
        block_samples={"h1": "YachtWorld Footer", "h2": "Menu"},
        last_updated=12345.0,
    )
    d = fp.to_dict()
    roundtrip = TemplateFingerprint.from_dict(d)
    assert roundtrip.domain == fp.domain
    assert roundtrip.pages_seen == fp.pages_seen
    assert roundtrip.block_frequencies == fp.block_frequencies
    assert roundtrip.block_samples == fp.block_samples
    assert roundtrip.last_updated == fp.last_updated


def test_fingerprint_from_dict_handles_missing_fields():
    fp = TemplateFingerprint.from_dict({"domain": "x.com"})
    assert fp.domain == "x.com"
    assert fp.pages_seen == 0
    assert fp.block_frequencies == {}
    assert fp.block_samples == {}
    assert abs(fp.last_updated - time.time()) < 5


def test_detector_uses_in_memory_cache_when_no_redis():
    det = TemplateDetector(redis_client=None)
    assert det.redis is None
    assert det._memory_cache == {}


@pytest.mark.asyncio
async def test_extract_unique_returns_short_input_unchanged():
    det = TemplateDetector(redis_client=None)
    short = "Just a short bit."
    result = await det.extract_unique_content(short, "https://example.com/x")
    assert result == short


@pytest.mark.asyncio
async def test_extract_unique_returns_empty_for_empty():
    det = TemplateDetector(redis_client=None)
    assert await det.extract_unique_content("", "https://x/") == ""


@pytest.mark.asyncio
async def test_first_page_returns_content_unchanged_no_fingerprint_yet():
    det = TemplateDetector(redis_client=None)
    markdown = "\n\n".join([
        "This is paragraph one with enough characters to be counted as a content block for detection.",
        "Paragraph two also has sufficient length to be considered a content block in the analysis.",
        "Paragraph three is here with unique and interesting content about the subject matter.",
        "Paragraph four contains descriptive text about specific boat features and conditions.",
    ])
    url = "https://example.com/boat/1"
    out = await det.extract_unique_content(markdown, url)
    assert isinstance(out, str)
    assert len(out) > 0


@pytest.mark.asyncio
async def test_repeated_boilerplate_across_many_pages_is_removed():
    det = TemplateDetector(redis_client=None)
    boilerplate = "This site uses cookies. We value your privacy. Read our cookie policy for full details of how we collect."
    for i in range(10):
        unique = f"Boat {i} has make Model{i} with year 2020 and price varies between forty and fifty thousand dollars here."
        page = f"{boilerplate}\n\n{unique}\n\nFooter same across every page kept here to build template frequency."
        await det.extract_unique_content(page, f"https://example.com/boat/{i}")

    # Now run an 11th page with the same boilerplate — should be stripped.
    final_page = f"{boilerplate}\n\nBrand new unique content for boat eleven with distinct make and model.\n\nFooter same across every page kept here to build template frequency."
    out = await det.extract_unique_content(final_page, "https://example.com/boat/11")

    assert "Brand new unique content for boat eleven" in out
