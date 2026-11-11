"""
URL template normalization for cross-run pattern learning.

Collapses URLs to stable, per-domain templates by replacing volatile tokens
(numeric IDs, UUIDs, year-make-model-id slugs) with placeholders. The
template is then hashable so the URL pattern store can key on it and reuse
prior LLM classifications for any URL matching the same template.

Pure module — zero dependencies beyond the Python stdlib. Used by:
- UrlScoringService (tier-1 cache lookup before LLM calls)
- UrlPatternLearningService (outcome persistence keyed by template)

Examples:
 >>> normalize("https://yachtworld.com/yacht/1979-formosa-51-10000871/")
 ('yachtworld.com|/yacht/{year-make-model-id}/|[]', '<hash>', '<canonical>')

 >>> normalize("https://sailboatlistings.com/view/12345?type=monohull&_=1234")
 ('sailboatlistings.com|/view/{id}|[type]', '<hash>', '<canonical>')
"""
from __future__ import annotations

import hashlib
import re
from typing import NamedTuple
from urllib.parse import parse_qsl, urlparse, urlunparse

# Query keys that carry semantic meaning and must NOT be wildcarded.
# Everything else has its value replaced with '*'.
SEMANTIC_QUERY_KEYS: frozenset[str] = frozenset(
    {"type", "category", "make", "model", "condition", "class"}
)

# Query keys that are always noise (tracking, cache-busters, session) and
# must be dropped entirely so two URLs that differ only in these params
# collapse to the same template.
NOISE_QUERY_KEYS: frozenset[str] = frozenset(
    {
        "_",
        "utm_source",
        "utm_medium",
        "utm_campaign",
        "utm_term",
        "utm_content",
        "fbclid",
        "gclid",
        "msclkid",
        "ref",
        "referrer",
        "session",
        "sessionid",
        "sid",
    }
)

# Regex patterns used for segment classification. Compiled once at import.
_RE_PURE_DIGITS = re.compile(r"^\d{3,}$")
_RE_YEAR_MAKE_MODEL_ID = re.compile(
    r"^(?P<year>\d{4})-(?P<slug>[a-z][a-z0-9]*(?:-[a-z0-9]+)*?)-(?P<id>\d{4,})$",
    re.IGNORECASE,
)
_RE_UUID = re.compile(
    r"^[0-9a-f]{8}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{12}$",
    re.IGNORECASE,
)
_RE_LONG_HEX = re.compile(r"^[0-9a-f]{16,}$", re.IGNORECASE)
# Trailing numeric ID embedded in an alphanumeric slug, e.g. "boat-listing-10000871"
_RE_TRAILING_ID = re.compile(r"^(?P<slug>.+?)-(?P<id>\d{4,})$")


class NormalizedUrl(NamedTuple):
    """Structured result of URL template normalization.

    Attributes:
    template: Human-readable template key, e.g.
    "yachtworld.com|/yacht/{year-make-model-id}/|[type]".
    template_hash: 32-char hex SHA256 of the template — the stable
    primary key used by the pattern store.
    canonical_url: The normalized URL with host lowercased, noise query
    params stripped, and trailing-slash behavior preserved. Used for
    deduplication inside the crawl frontier.
    """

    template: str
    template_hash: str
    canonical_url: str


def _classify_segment(segment: str) -> str:
    """Classify a single path segment into a literal or placeholder token.

    Order matters — more specific patterns win over more general ones.
    """
    if not segment:
        return segment

    # Pure numeric IDs (>=3 digits) → {id}
    if _RE_PURE_DIGITS.match(segment):
        return "{id}"

    # UUIDs (with or without dashes)
    if _RE_UUID.match(segment):
        return "{uuid}"

    # Long hex strings (commit hashes, database row hashes)
    if _RE_LONG_HEX.match(segment):
        return "{uuid}"

    # Year-make-model-id pattern (YachtWorld's canonical detail URL shape)
    if _RE_YEAR_MAKE_MODEL_ID.match(segment):
        return "{year-make-model-id}"

    # Slug with a trailing numeric id, e.g. "catalina-30-1987-12345"
    trailing = _RE_TRAILING_ID.match(segment)
    if trailing and len(trailing.group("id")) >= 4:
        return f"{trailing.group('slug')}-{{id}}"

    # Literal otherwise — leave untouched.
    return segment


def _normalize_path(path: str) -> str:
    """Template-ize a URL path by classifying each segment."""
    if not path:
        return "/"

    # Preserve leading / and trailing / so two URLs that differ only in
    # trailing slash don't collide. Split on '/' keeping empties so the
    # original shape is recoverable.
    parts = path.split("/")
    normalized = [_classify_segment(p) for p in parts]
    return "/".join(normalized)


def _filter_and_sort_query_keys(query: str) -> tuple[list[str], list[tuple[str, str]]]:
    """Split query into (template-contributing keys, kept key/value pairs).

    Returns:
    (sorted_template_keys, kept_pairs):
    sorted_template_keys: The keys that become part of the template —
    sorted, noise keys dropped, semantic keys included.
    kept_pairs: The (key, value) pairs to keep in the canonical URL.
    For semantic keys the real value is kept; for other keys the
    value is replaced with '*'.
    """
    if not query:
        return ([], [])

    pairs = parse_qsl(query, keep_blank_values=True)
    template_keys: list[str] = []
    kept_pairs: list[tuple[str, str]] = []
    for key, value in pairs:
        lower_key = key.lower()
        if lower_key in NOISE_QUERY_KEYS:
            continue
        template_keys.append(lower_key)
        if lower_key in SEMANTIC_QUERY_KEYS:
            kept_pairs.append((key, value))
        else:
            kept_pairs.append((key, "*"))

    # Deduplicate and sort the template keys so the template is stable
    # regardless of query-string ordering.
    template_keys = sorted(set(template_keys))
    return (template_keys, kept_pairs)


def normalize(url: str) -> NormalizedUrl:
    """Normalize a URL to a stable template + hash + canonical form.

    Args:
    url: The raw URL to normalize. May include scheme, host, path, query,
    fragment. Non-HTTP(S) URLs are returned with a null-ish template
    (caller should treat them as un-normalizable).

    Returns:
    A NormalizedUrl with template, template_hash, and canonical_url.
    """
    if not url:
        return NormalizedUrl(template="", template_hash="", canonical_url="")

    parsed = urlparse(url.strip())
    scheme = (parsed.scheme or "https").lower()
    host = (parsed.hostname or "").lower()

    # Strip www. prefix so www.yachtworld.com and yachtworld.com share a
    # template. Leading subdomains other than www are kept — they often host
    # meaningfully different sites.
    if host.startswith("www."):
        host = host[4:]

    path = _normalize_path(parsed.path or "/")
    template_keys, kept_pairs = _filter_and_sort_query_keys(parsed.query or "")

    template = f"{host}|{path}|[{','.join(template_keys)}]"
    template_hash = hashlib.sha256(template.encode("utf-8")).hexdigest()[:32]

    # Canonical URL: lowercased host, noise params dropped, non-semantic
    # param values replaced with '*'. Fragments are always dropped (they
    # never identify a distinct server resource).
    canonical_query = "&".join(f"{k}={v}" for k, v in kept_pairs)
    canonical_url = urlunparse(
        (
            scheme,
            host,
            parsed.path or "/",
            "",
            canonical_query,
            "",
        )
    )

    return NormalizedUrl(
        template=template,
        template_hash=template_hash,
        canonical_url=canonical_url,
    )


def template_hash_for(url: str) -> str:
    """Convenience: return only the template hash for a URL.

    Use this on the hot path inside the frontier where the full template
    string is not needed — avoids the dataclass allocation.
    """
    return normalize(url).template_hash
