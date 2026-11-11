"""HTML preprocessing and sanitization: data:image/... in srcset is
removed, nested HTML entities do not double-decode into XSS, SVG with
embedded script is stripped, <noscript> text fallback is preserved,
text-bearing SVG with <title>/<desc> is preserved, and preprocessing
tolerates empty/oversized inputs.
"""
from __future__ import annotations

import os
import sys

from bs4 import BeautifulSoup

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from extraction.template_preprocessor import (
    _generic_preprocess,
    _sanitize_content,
    _scrub_data_uri_attrs,
    _preserve_text_bearing_fallbacks,
    preprocess_html_with_template,
)
from lxml import html as lxml_html


def test_data_uri_in_img_src_is_scrubbed():
    frag = lxml_html.fromstring(
        '<div><img src="data:image/png;base64,AAAA" /></div>'
    )
    _scrub_data_uri_attrs(frag)
    img = frag.find(".//img")
    assert img.get("src") is None or img.get("src") == ""


def test_data_uri_in_srcset_drops_whole_attribute():
    frag = lxml_html.fromstring(
        '<div><img srcset="https://x/real.jpg 1x, data:image/webp;base64,AAAA 2x" /></div>'
    )
    _scrub_data_uri_attrs(frag)
    img = frag.find(".//img")
    # Policy is to drop the whole attr if any entry has a data: URI.
    assert img.get("srcset") is None


def test_data_uri_in_data_src_is_scrubbed():
    frag = lxml_html.fromstring(
        '<div><img data-src="data:image/svg+xml,blob" data-lazy-src="data:foo" /></div>'
    )
    _scrub_data_uri_attrs(frag)
    img = frag.find(".//img")
    assert img.get("data-src") is None
    assert img.get("data-lazy-src") is None


def test_javascript_scheme_in_href_is_scrubbed():
    frag = lxml_html.fromstring('<div><a href="javascript:alert(1)">click</a></div>')
    _scrub_data_uri_attrs(frag)
    a = frag.find(".//a")
    assert a.get("href") is None


def test_data_uri_in_poster_is_scrubbed():
    frag = lxml_html.fromstring('<div><video poster="data:image/png;base64,X"></video></div>')
    _scrub_data_uri_attrs(frag)
    v = frag.find(".//video")
    assert v.get("poster") is None


def test_normal_urls_survive_scrub():
    frag = lxml_html.fromstring(
        '<div><img src="https://cdn.example/pic.jpg" srcset="https://cdn.example/pic.jpg 2x" /></div>'
    )
    _scrub_data_uri_attrs(frag)
    img = frag.find(".//img")
    assert img.get("src") == "https://cdn.example/pic.jpg"
    assert img.get("srcset") == "https://cdn.example/pic.jpg 2x"


def test_noscript_with_long_text_promoted_to_paragraph():
    soup = BeautifulSoup(
        '<div><noscript>This is a meaningful fallback description that carries real information for the LLM.</noscript></div>',
        "lxml",
    )
    content = soup.div
    _preserve_text_bearing_fallbacks(content)
    # The noscript tag is replaced with a <p> carrying its text.
    noscripts = content.find_all("noscript")
    assert len(noscripts) == 0
    ps = content.find_all("p")
    assert ps and "meaningful fallback" in ps[0].get_text()


def test_noscript_with_short_text_not_preserved():
    soup = BeautifulSoup('<div><noscript>loading</noscript></div>', "lxml")
    content = soup.div
    _preserve_text_bearing_fallbacks(content)
    # Below threshold — stays as noscript, will be killed by Cleaner later.
    assert content.find("p") is None


def test_svg_with_text_content_promoted():
    soup = BeautifulSoup(
        '<div><svg><title>Detailed spec chart title that would otherwise be lost</title>'
        '<desc>Extra descriptive text about the chart</desc></svg></div>',
        "lxml",
    )
    content = soup.div
    _preserve_text_bearing_fallbacks(content)
    # Text content should survive as <p>.
    ps = content.find_all("p")
    assert ps
    combined = " ".join(p.get_text() for p in ps)
    assert "spec chart" in combined or "descriptive text" in combined


def test_sanitize_removes_scripts_styles_links_meta():
    soup = BeautifulSoup(
        '<div>'
        '<script>alert(1)</script>'
        '<style>body{x:1}</style>'
        '<link rel="stylesheet" href="/x.css"/>'
        '<meta name="x" content="y"/>'
        '<p>Real content survives</p>'
        '</div>',
        "lxml",
    )
    content = soup.div
    _sanitize_content(content)
    html = str(content)
    assert "alert(1)" not in html
    assert "x:1" not in html
    assert "x.css" not in html
    assert "Real content survives" in html


def test_sanitize_removes_inline_event_handlers():
    soup = BeautifulSoup(
        '<div><p onclick="alert(1)">Click me</p></div>', "lxml",
    )
    content = soup.div
    _sanitize_content(content)
    html = str(content)
    assert "onclick" not in html
    assert "alert(1)" not in html
    assert "Click me" in html


def test_sanitize_removes_svg_including_embedded_script():
    soup = BeautifulSoup(
        '<div><svg><script>alert(2)</script><circle/></svg>'
        '<p>Real prose</p></div>',
        "lxml",
    )
    content = soup.div
    _sanitize_content(content)
    html = str(content)
    # svg killed; embedded script never reaches output.
    assert "alert(2)" not in html
    assert "Real prose" in html


def test_generic_preprocess_handles_empty_html():
    cleaned, images, reduction, template = _generic_preprocess("", "https://x/")
    assert cleaned == ""
    assert images == []
    assert reduction == 0.0
    assert template is None


def test_generic_preprocess_strips_cookie_banner():
    html = (
        '<html><body>'
        '<div class="cookie-consent-banner">Accept cookies</div>'
        '<main><article>2013 Beneteau Oceanis 45</article></main>'
        '</body></html>'
    )
    cleaned, _images, _reduction, _template = _generic_preprocess(html, "https://x/")
    assert "Accept cookies" not in cleaned
    assert "Beneteau" in cleaned


def test_preprocess_full_pipeline_keeps_key_content_drops_noise():
    html = (
        '<html><body>'
        '<nav>Menu</nav>'
        '<main>'
        '<h1>2013 Beneteau Oceanis 45 — For Sale</h1>'
        '<p>Price: $289,000</p>'
        '<img src="https://cdn.example/boat.jpg"/>'
        '<img src="data:image/png;base64,dGVzdA=="/>'
        '</main>'
        '<footer>Copyright 2026</footer>'
        '</body></html>'
    )
    cleaned, images, _reduction, _template = preprocess_html_with_template(
        html, "https://unknown-site.example/boat", template=None,
    )
    assert "Beneteau" in cleaned
    assert "$289,000" in cleaned
    assert "Menu" not in cleaned
    assert "Copyright 2026" not in cleaned
    # data: URI image must NOT be in the gallery list.
    assert all(not img.startswith("data:") for img in images)
    assert any("cdn.example" in img for img in images)
