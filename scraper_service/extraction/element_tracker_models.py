"""Dataclasses and shared constants/helpers for ElementTracker.

Split out of ``extraction/element_tracker.py``. Re-exported from there
so existing import paths continue to work.
"""

from __future__ import annotations

import html as _htmllib
import re
from dataclasses import dataclass, field
from typing import Any, Dict, Optional


# Tags that contain non-visible content - never match elements inside these
INVISIBLE_TAGS = frozenset({
    'script', 'style', 'noscript', 'meta', 'link', 'head', 'template', 'svg', 'path'
})

# Tags that typically contain visible text values we want to track
VISIBLE_CONTAINER_TAGS = [
    'td', 'th', 'span', 'font', 'div', 'p', 'li', 'b', 'strong', 'em', 'a',
    'h1', 'h2', 'h3', 'h4', 'h5', 'h6', 'dt', 'dd', 'label', 'figcaption'
]

# Punctuation / currency / whitespace stripped before comparison so values
# like "$174,900" and "174900" compare equal.
_NORMALIZE_STRIP_RE = re.compile(r"[\s,_$€£¥']+")
_UNIT_SUFFIX_RE = re.compile(r"\b(ft|feet|foot|m|meters|metres|hp|kw|kg|lbs?|%)\b", re.IGNORECASE)


def normalize_for_match(raw: Optional[str]) -> str:
    """
    Canonicalise a display string for fuzzy comparison: decode HTML entities,
    lowercase, strip whitespace and common punctuation, remove trailing unit
    suffixes. Mirrors the normalisation used by the frontend highlightManager
    so LLM-extracted "174900" matches the rendered "$174,900" in source HTML.
    """
    if not raw:
        return ""
    decoded = _htmllib.unescape(str(raw)).lower()
    decoded = _UNIT_SUFFIX_RE.sub("", decoded)
    decoded = _NORMALIZE_STRIP_RE.sub("", decoded)
    return decoded.strip()


@dataclass
class BoundingBox:
    """Represents element position on page."""
    x: float = 0
    y: float = 0
    width: float = 0
    height: float = 0

    def to_dict(self) -> Dict[str, float]:
        return {
            "x": self.x,
            "y": self.y,
            "width": self.width,
            "height": self.height
        }

    @classmethod
    def from_dict(cls, data: Dict[str, Any]) -> "BoundingBox":
        return cls(
            x=data.get("x", 0),
            y=data.get("y", 0),
            width=data.get("width", 0),
            height=data.get("height", 0)
        )


@dataclass
class TrackedElement:
    """Represents a DOM element that was used for extraction."""
    xpath: str
    css_selector: Optional[str] = None
    element_id: Optional[str] = None
    bounding_box: BoundingBox = field(default_factory=BoundingBox)
    field_name: str = ""
    extracted_value: Optional[str] = None
    confidence: float = 0.0
    inner_html: Optional[str] = None
    outer_html: Optional[str] = None
    text_content: Optional[str] = None
    extracted_at_stage: str = ""
    step_number: int = 0
    is_flagged: bool = False
    flag_reason: Optional[str] = None

    def to_dict(self) -> Dict[str, Any]:
        # Use camelCase keys to match C# ExtractedElementDto and frontend TypeScript types
        return {
            "xpath": self.xpath,
            "cssSelector": self.css_selector,
            "elementId": self.element_id,
            "boundingBox": self.bounding_box.to_dict(),
            "fieldName": self.field_name,
            "extractedValue": self.extracted_value,
            "confidence": self.confidence,
            "innerHtml": self._truncate(self.inner_html, 10000),
            "outerHtml": self._truncate(self.outer_html, 15000),
            "textContent": self._truncate(self.text_content, 5000),
            "extractedAtStage": self.extracted_at_stage,
            "stepNumber": self.step_number,
            "isFlagged": self.is_flagged,
            "flagReason": self.flag_reason
        }

    def _truncate(self, text: Optional[str], max_len: int) -> Optional[str]:
        if text is None:
            return None
        if len(text) <= max_len:
            return text
        return text[:max_len] + f"... [truncated, {len(text)} total chars]"
