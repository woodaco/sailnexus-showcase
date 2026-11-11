"""HTML expander: force_open_details, remove_content_display_none,
remove_css_truncation. Pure HTML transformation, no browser required.
"""
from __future__ import annotations

import os
import sys


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from utils.html_expander import (
    force_open_details,
    remove_content_display_none,
    remove_css_truncation,
)


def test_force_open_details_adds_open_attribute():
    html = "<html><body><details><summary>Specs</summary><p>Content</p></details></body></html>"
    modified, count = force_open_details(html)
    assert count == 1
    assert 'open=""' in modified or "open " in modified


def test_force_open_details_noop_when_already_open():
    html = '<details open><summary>S</summary><p>C</p></details>'
    _modified, count = force_open_details(html)
    assert count == 0


def test_force_open_details_opens_multiple():
    html = (
        "<details><summary>A</summary><p>a</p></details>"
        "<details><summary>B</summary><p>b</p></details>"
        "<details open><summary>C</summary><p>c</p></details>"
    )
    _modified, count = force_open_details(html)
    assert count == 2


def test_force_open_details_returns_original_when_no_details():
    html = "<html><body><p>Nothing here</p></body></html>"
    modified, count = force_open_details(html)
    assert count == 0
    assert modified == html


def test_remove_display_none_on_content_element():
    html = '<html><body><div style="display: none;">This is substantial content that describes boat features in detail.</div></body></html>'
    modified, count = remove_content_display_none(html)
    assert count == 1
    assert "display: none" not in modified.lower() or "display:none" not in modified.lower().replace(" ", "")


def test_remove_display_none_skips_cookie_banner():
    html = '<div class="cookie-banner" style="display:none">Accept our cookies please</div>'
    _modified, count = remove_content_display_none(html)
    assert count == 0


def test_remove_display_none_skips_modal():
    html = '<div class="modal-dialog" style="display:none">Modal content long enough to pass length filter</div>'
    _modified, count = remove_content_display_none(html)
    assert count == 0


def test_remove_display_none_skips_ad_element():
    html = '<div class="advertisement" style="display:none">Advertisement content long enough to pass filter</div>'
    _modified, count = remove_content_display_none(html)
    assert count == 0


def test_remove_display_none_skips_short_content():
    html = '<div style="display:none">short</div>'
    _modified, count = remove_content_display_none(html)
    assert count == 0


def test_remove_display_none_preserves_other_style_properties():
    html = '<div style="color: red; display:none; font-size: 14px;">This is a substantial hidden piece of descriptive text.</div>'
    modified, _count = remove_content_display_none(html)
    assert "color: red" in modified
    assert "font-size: 14px" in modified


def test_remove_display_none_noop_when_none_present():
    html = '<div>Visible content</div>'
    modified, count = remove_content_display_none(html)
    assert count == 0
    assert modified == html


def test_remove_truncation_strips_overflow_hidden():
    html = (
        '<div style="overflow: hidden; -webkit-line-clamp: 3;">'
        'A really substantial description of the boat with many details about the hull, '
        'rigging, engine, and interior appointments.</div>'
    )
    modified, count = remove_css_truncation(html)
    assert count == 1
    lower = modified.lower()
    assert "-webkit-line-clamp" not in lower


def test_remove_truncation_skips_nav():
    html = '<div class="nav" style="overflow:hidden; max-height:40px">menu items truncated here for display purposes</div>'
    _modified, count = remove_css_truncation(html)
    assert count == 0


def test_remove_truncation_noop_when_absent():
    html = '<div>Just visible content.</div>'
    modified, count = remove_css_truncation(html)
    assert count == 0
    assert modified == html


def test_remove_truncation_leaves_non_content_short_elements():
    html = '<div style="overflow:hidden">short</div>'
    _modified, count = remove_css_truncation(html)
    assert count == 0
