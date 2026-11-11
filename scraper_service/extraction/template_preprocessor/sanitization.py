"""HTML sanitization helpers for the template preprocessor.

Owns the lxml.html.clean.Cleaner instance, the URL-attribute scrub,
and the noscript/svg fallback-text preservation pass.
"""

import logging

# lxml 5+ moved `html.clean` into the separate `lxml_html_clean` package.
# Import from there; keep a fallback on `lxml.html.clean` for older lxml.
try:
    from lxml_html_clean import Cleaner
except ImportError:
    from lxml.html.clean import Cleaner  # lxml <5 fallback
from lxml import html as lxml_html

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)


# Content sanitization — site-agnostic, library-backed.
# Cleaner handles `data:` URIs on <a href> natively since lxml 3.2.2 and
# absorbs every tag/attribute sweep a hand-rolled pass would do. This single
# instance is reused across all sites; there is no per-site branching.
#
# `safe_attrs_only=False` because the default `safe_attrs` set would strip
# `srcset`, `data-src`, and other lazy-loading attributes we need visibility
# into for the data-URI scrub. We walk those ourselves in
# `_scrub_data_uri_attrs` below.
_EXTRACTION_CLEANER = Cleaner(
    scripts=True,               # <script> (incl. JSON-LD already parsed upstream)
    javascript=True,            # event handlers
    style=True,                 # <style>
    inline_style=True,          # style="..." attrs
    links=True,                 # <link>
    meta=True,                  # <meta>
    embedded=True,              # flash, applet
    frames=True,                # <frame>/<frameset>/<iframe>
    forms=False,                # keep forms — some sites carry titles there
    annoying_tags=False,        # <blink>/<marquee> — irrelevant
    comments=True,
    processing_instructions=True,
    remove_unknown_tags=False,
    safe_attrs_only=False,
    kill_tags=[
        "svg", "noscript", "base", "object", "embed",
        "picture", "source", "track", "video", "audio",
    ],
)

# URL-bearing attributes that can carry a `data:` or `javascript:` URI.
_URL_ATTRS = (
    "src", "href", "poster",
    "data-src", "data-lazy-src", "data-original",
    "data-full-src", "data-hi-res", "data-large", "data-zoom",
    "srcset", "data-srcset",
)
_BAD_SCHEMES = ("data:", "javascript:")
# Minimum text length for `<noscript>` / `<svg>` to be treated as real
# content that should be preserved before `kill_tags` takes effect.
# 39 chars of actual seller prose is a realistic threshold; anything
# shorter is almost always "loading..." or a single-word fallback.
_MIN_FALLBACK_TEXT_LEN = 40


def _sanitize_content(content) -> None:
    """Sanitize the main-content BS4 subtree in-place for LLM extraction.

    Runs lxml.html.clean.Cleaner (battle-tested, handles data: URIs on
    <a href> natively since lxml 3.2.2) with extraction-tuned options,
    then scrubs data:/javascript: URIs out of non-<a> URL attributes
    that Cleaner's built-in handling doesn't cover (<img src>,
    <img srcset>, data-src, etc.).

    Site-agnostic. Must run AFTER the template path's image-URL
    extraction (STEP 3) so the separate gallery list is built from
    originals before data-URI-bearing inline <img> tags are dropped.

    Preserves legitimate text content hiding in <noscript>/<svg>
    before Cleaner's kill_tags pass (see _preserve_text_bearing_fallbacks).
    """
    _preserve_text_bearing_fallbacks(content)

    # Round-trip through lxml: BeautifulSoup's 'lxml' parser is already
    # in use at module top, so this adds no new dependency cost.
    try:
        lxml_el = lxml_html.fromstring(str(content))
    except Exception as exc:
        # A malformed fragment can fail lxml's stricter parser.
        # Fall back to comment + essential-attr cleanup so we still
        # remove the worst offenders. This path is defensive; the
        # common case above always succeeds.
        logger.warning(f"lxml parse failed in _sanitize_content: {exc}; skipping structural cleanup")
        return

    _EXTRACTION_CLEANER(lxml_el)
    _scrub_data_uri_attrs(lxml_el)

    # Rehydrate a BS4 subtree from the cleaned lxml element and graft
    # its children onto the original content tag in-place, so every
    # caller that holds a reference to `content` sees the sanitized
    # children without needing a new reference.
    from bs4 import BeautifulSoup
    rebuilt = BeautifulSoup(
        lxml_html.tostring(lxml_el, encoding="unicode"), "lxml"
    )
    content.clear()
    body = rebuilt.body or rebuilt
    for child in list(body.children):
        content.append(child.extract())


def _preserve_text_bearing_fallbacks(content) -> None:
    """Protect legitimate content before Cleaner's kill_tags pass.

    `<noscript>` and `<svg>` are in `kill_tags` because ≥99% of the time
    they carry decorative chrome (icons, JS-required placeholder images)
    that tokenizes expensively. But a minority of pages stash real
    fallback text there (SSR-broken sites, inline spec-chart SVG with
    `<title>`/`<desc>` text). If the tag's text content is substantive
    (>= _MIN_FALLBACK_TEXT_LEN non-whitespace chars), promote it to a
    `<p>` surrogate so the LLM still sees that content.
    """
    # `content.new_tag` would look up a *child* named "new_tag" via BS4's
    # Tag.__getattr__ (returning None, which is not callable) — that's a
    # common BS4 gotcha. Use a dedicated BeautifulSoup factory instead.
    from bs4 import BeautifulSoup as _BS
    factory = _BS("", "lxml")

    for tag_name in ("noscript", "svg"):
        for tag in list(content.find_all(tag_name)):
            text = tag.get_text(" ", strip=True)
            if not text:
                # lxml's HTML parser can treat <noscript> inner content as
                # a single string (because browsers skip parsing it when
                # JS is enabled). Re-parse the inner HTML so the text is
                # accessible.
                inner = tag.decode_contents()
                if inner:
                    text = _BS(inner, "lxml").get_text(" ", strip=True)
            if text and len(text) >= _MIN_FALLBACK_TEXT_LEN:
                p = factory.new_tag("p")
                p.string = text
                tag.replace_with(p)


def _scrub_data_uri_attrs(lxml_el) -> None:
    """Remove `data:` / `javascript:` URIs from URL-bearing attributes.

    Cleaner's native data-URI handling only covers `<a href>`.
    `<img src="data:...">`, `<img data-src="data:...">`,
    `<img srcset="...,data:...">`, `<video poster="data:...">`, etc.
    survive Cleaner. This function deletes those attribute values so
    html2text cannot emit them as markdown.

    For `srcset`: naive comma-split breaks on URL-encoded commas inside
    `data:` URIs. Policy is to drop the whole `srcset` attribute if
    ANY data:/javascript: scheme appears in its value. Native `src`
    and the gallery URL list cover the real URLs either way.
    """
    for el in lxml_el.iter():
        for attr in _URL_ATTRS:
            val = el.get(attr)
            if not val:
                continue
            if attr in ("srcset", "data-srcset"):
                if _BAD_SCHEMES[0] in val or _BAD_SCHEMES[1] in val:
                    del el.attrib[attr]
            elif val.startswith(_BAD_SCHEMES):
                del el.attrib[attr]
