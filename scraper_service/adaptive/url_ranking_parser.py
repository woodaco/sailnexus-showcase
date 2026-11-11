"""
Single-path parser for LLM URL ranking responses.

Replaces the 7-strategy JSON fallback logic that used to live in
``llm_link_selector.py::_parse_response``. The premise of the rewrite is
that grammar-constrained output (``response_format={"type": "json_schema",
"strict": True,...}``) means invalid JSON cannot be produced by the LLM,
so the parser does exactly one thing: ``json.loads`` then schema validate.
If validation fails, that is a server misconfiguration and should raise
loudly — we do not try to repair, regex-extract, or wrap incomplete
payloads. Per ``feedback_no_fallbacks``.

The schema is defined by ``build_url_ranking_schema`` below.
"""
from __future__ import annotations

import json
import logging
from dataclasses import dataclass
from typing import List, Sequence

logger = logging.getLogger(__name__)

# Canonical set of category labels. Must match
# SailNexus.Constants.UrlClassificationDefaults.Category on the .NET side
# (and the enum in URL_RANKING_JSON_SCHEMA).
VALID_CATEGORIES: frozenset[str] = frozenset(
    {"detail", "listing", "pagination", "navigation", "excluded", "unknown"}
)


class UrlRankingParseError(ValueError):
 """Raised when the LLM response cannot be parsed or does not match the schema."""


@dataclass(frozen=True)
class RankedUrl:
    """One parsed entry from the LLM ranking response."""
    url: str
    category: str
    score: float
    reason: str


def parse_url_ranking_response(
    raw_response: str,
    expected_urls: Sequence[str],
) -> List[RankedUrl]:
    """Parse an LLM URL ranking response into :class:`RankedUrl` entries.

    Args:
    raw_response: The raw text the LLM returned. With JSON Schema mode
    enabled this is guaranteed to be valid JSON.
    expected_urls: The URLs that were submitted to the LLM, in the
    order they were numbered. Used to resolve each ``url_index``
    back to the original URL.

    Returns:
    A list of :class:`RankedUrl` in the order the LLM emitted them.
    Entries whose ``url_index`` is out of range for ``expected_urls``
    are skipped with a warning — treating them as hard errors would
    throw away the whole batch for a single spurious index, which is
    not worth it.

    Raises:
    UrlRankingParseError: If the response is not valid JSON, is not a
    dict, or is missing the required ``rankings`` array. These are
    all signs that the server is not honoring the JSON Schema
    response format and the operator should investigate.
    """
    if not raw_response or not raw_response.strip():
        raise UrlRankingParseError("LLM returned an empty response")

    try:
        payload = json.loads(raw_response)
    except json.JSONDecodeError as exc:
        raise UrlRankingParseError(
            f"LLM response is not valid JSON (first 200 chars: {raw_response[:200]!r})"
        ) from exc

    if not isinstance(payload, dict):
        raise UrlRankingParseError(
            f"LLM response must be a JSON object, got {type(payload).__name__}"
        )

    rankings = payload.get("rankings")
    if not isinstance(rankings, list):
        raise UrlRankingParseError(
            "LLM response missing required 'rankings' array"
        )

    parsed: List[RankedUrl] = []
    for i, entry in enumerate(rankings):
        if not isinstance(entry, dict):
            logger.warning("Skipping non-dict ranking entry at index %d: %r", i, entry)
            continue

        url_index = entry.get("url_index")
        category = entry.get("category")
        score = entry.get("score")
        reason = entry.get("reason", "")

        if not isinstance(url_index, int) or url_index < 1:
            logger.warning(
                "Skipping ranking entry with invalid url_index: %r", entry
            )
            continue

        # Schema uses 1-based indices; expected_urls is 0-based.
        zero_based = url_index - 1
        if zero_based >= len(expected_urls):
            logger.warning(
                "Skipping ranking entry with out-of-range url_index %d (have %d urls)",
                url_index, len(expected_urls),
            )
            continue

        if not isinstance(category, str) or category not in VALID_CATEGORIES:
            logger.warning(
                "Skipping ranking entry with invalid category %r (url_index=%d)",
                category, url_index,
            )
            continue

        if not isinstance(score, (int, float)):
            logger.warning(
                "Skipping ranking entry with non-numeric score %r (url_index=%d)",
                score, url_index,
            )
            continue

        # Clamp score to [0, 1] — the schema already constrains this but
        # clamping is cheap insurance against rounding glitches.
        clamped = max(0.0, min(1.0, float(score)))

        parsed.append(RankedUrl(
            url=expected_urls[zero_based],
            category=category,
            score=clamped,
            reason=str(reason)[:200] if reason else "",
        ))

    return parsed


# ── URL ranking prompt (tier-2 scoring in the crawl frontier) ───────────
# Moved here from the deleted ``extraction/prompt_builder.py`` in Phase 2e.
# The parser and its prompt builder now live together so the contract
# between the two (category set, score range, reason length) stays in one
# file.

URL_RANKING_SYSTEM_PROMPT = (
    "You are an expert web-crawl URL classifier. For each URL you receive, "
    "decide which category best fits its likely content and assign a relevance "
    "score from 0.0 to 1.0 for finding sailboat listings. Output JSON only — "
    "the response format is constrained by a JSON schema, any deviation will "
    "be rejected."
)


def build_url_ranking_prompt(
    urls: List[dict],
    domain_context: str | None = None,
    learned_hints: List[str] | None = None,
) -> str:
    """Build the tier-2 URL-ranking user prompt.

    Each entry in ``urls`` must be a dict with ``url`` (required), plus any
    of ``anchor_text``, ``parent_url``, ``depth`` — the fields the LLM
    can use to judge a URL's likely content. URLs are numbered 1..N to match
    the ``url_index`` field in the JSON schema response.

    Args:
    urls: List of dicts with URL metadata.
    domain_context: Optional one-line summary of the site being crawled
    (e.g. "sailboat listings on yachtworld.com"). Helps the LLM
    calibrate its scoring against the goal of the crawl.
    learned_hints: Optional list of hints derived from past runs
    (e.g. "URLs matching /yacht/*/ are detail pages"). Appended to
    the prompt verbatim so they influence scoring without requiring
    retraining.

    Returns:
    The fully-formatted user prompt string. The caller supplies the
    system prompt (``URL_RANKING_SYSTEM_PROMPT``) and the response
    format JSON schema (``build_url_ranking_schema``) separately.
    """
    lines: List[str] = []
    if domain_context:
        lines.append(f"Crawl goal: {domain_context}")
        lines.append("")

    lines.append("Score each URL on a 0.0–1.0 scale and pick a category:")
    lines.append("  - detail     (0.9–1.0): shows ONE specific boat listing (has an ID or slug)")
    lines.append("  - listing    (0.5–0.7): shows MULTIPLE boats (search / category / filter page)")
    lines.append("  - pagination (0.3–0.5): page 2+ of a listing view")
    lines.append("  - navigation (0.1–0.3): generic site navigation, not a listing or detail")
    lines.append("  - excluded   (0.0–0.1): login, legal, account, blog, etc. — no listings")
    lines.append("  - unknown    (0.0):     genuinely cannot judge from the URL alone")
    lines.append("")

    if learned_hints:
        lines.append("Learned domain hints (apply these first when they match):")
        for hint in learned_hints:
            lines.append(f"  - {hint}")
        lines.append("")

    lines.append(f"URLs to classify ({len(urls)} total, numbered 1..{len(urls)}):")
    for i, entry in enumerate(urls, start=1):
        url = entry.get("url", "")
        parts = [f"{i}. {url}"]
        anchor = entry.get("anchor_text")
        if anchor:
            trimmed_anchor = str(anchor).strip().replace("\n", " ")[:100]
            if trimmed_anchor:
                parts.append(f'   anchor: "{trimmed_anchor}"')
        parent = entry.get("parent_url")
        if parent:
            parts.append(f"   parent: {parent}")
        depth = entry.get("depth")
        if depth is not None:
            parts.append(f"   depth: {depth}")
        lines.extend(parts)

    lines.append("")
    lines.append(
        "Respond with a JSON object that has a 'rankings' array. Each array "
        "entry must include url_index (1-based, matching the numbers above), "
        "category, score, and a short reason (<= 200 chars)."
    )
    return "\n".join(lines)


def build_url_ranking_schema(strict: bool = True) -> dict:
    """Return the OpenAI-style ``response_format.json_schema`` payload for
    URL ranking. Exposed as a function (not a constant) so callers can
    toggle ``strict`` for older server builds that don't honor it.
    """
    return {
        "name": "url_ranking",
        "strict": strict,
        "schema": {
            "type": "object",
            "additionalProperties": False,
            "required": ["rankings"],
            "properties": {
                "rankings": {
                    "type": "array",
                    "minItems": 1,
                    "items": {
                        "type": "object",
                        "additionalProperties": False,
                        "required": ["url_index", "category", "score", "reason"],
                        "properties": {
                            "url_index": {"type": "integer", "minimum": 1},
                            "category": {
                                "type": "string",
                                "enum": sorted(VALID_CATEGORIES),
                            },
                            "score": {
                                "type": "number",
                                "minimum": 0,
                                "maximum": 1,
                            },
                            "reason": {
                                "type": "string",
                                "maxLength": 200,
                            },
                        },
                    },
                }
            },
        },
    }
