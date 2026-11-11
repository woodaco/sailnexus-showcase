"""Shared data utility functions for the scraper service."""
import re
from typing import Any, Dict, List, Optional
from urllib.parse import urlparse

# Pre-compiled once at module import — these helpers are called per-listing
# in extraction hot paths (text_similarity / extract_numeric_value run inside
# tight loops in duplicate_detector and quality scorers).
_NUMERIC_STRIP_RE = re.compile(r"[^\d.]")

# Sentinel returned by extract_domain when the URL cannot be parsed.
UNKNOWN_DOMAIN = "unknown"

# Common prefix to strip from extracted domains.
_WWW_PREFIX = "www."


def extract_numeric_value(value: Any) -> Optional[float]:
    """Extract a numeric value from various input types."""
    if isinstance(value, (int, float)):
        return float(value)
    if isinstance(value, str):
        numeric_str = _NUMERIC_STRIP_RE.sub("", value)
        try:
            return float(numeric_str) if numeric_str else None
        except (ValueError, TypeError):
            return None
    return None


def text_similarity(text1: str, text2: str) -> float:
    """Calculate Jaccard word-overlap similarity between two texts."""
    if not text1 or not text2:
        return 0.0
    words1 = set(text1.lower().split())
    words2 = set(text2.lower().split())
    if not words1 or not words2:
        return 0.0
    intersection = len(words1 & words2)
    union = len(words1 | words2)
    return intersection / union if union > 0 else 0.0


def extract_numeric_from_dict(item: Dict[str, Any], fields: List[str]) -> Optional[float]:
    """Extract numeric value from a dictionary using a field priority list.

    Tries each field name in order, returning the first successfully
    parsed numeric value.
    """
    for field in fields:
        value = item.get(field)
        if value is not None:
            result = extract_numeric_value(value)
            if result is not None:
                return result
    return None


def extract_domain(url: str, strip_www: bool = True, default: str = UNKNOWN_DOMAIN) -> str:
    """Extract domain from a URL string."""
    try:
        parsed = urlparse(url)
        domain = parsed.netloc.lower()
        if strip_www and domain.startswith(_WWW_PREFIX):
            domain = domain[len(_WWW_PREFIX):]
        return domain or default
    except Exception:
        return default
