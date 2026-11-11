"""Quality scorer — assigns a 0..1 score to an extraction result.

Replaces:

- ``LLMProcessor._evaluate_extraction_quality`` and
 ``LLMProcessor._evaluate_comprehensive_quality`` in
 ``scraper_service/extraction/llm_processor.py:1228-1304`` (the hardcoded
 weight constants and per-content-type assessor functions).
- The quality math sprinkled through
 ``scraper_service/services/sailboatdata_llm_extractor.py`` (which used
 Pydantic-model field counts as a proxy for quality).

Weights are now driven by the ``ExtractionTemplate.QualityWeightsJson``
column. The seed defaults are ``completeness=0.5``, ``density=0.3``,
``spam_penalty=0.2``.
"""

from __future__ import annotations

import json
import re
from typing import Any

import structlog

logger = structlog.get_logger(__name__)
from config.schema import ExtractionTemplateSchema


_DEFAULT_WEIGHTS: dict[str, float] = {
    "completeness": 0.5,
    "density": 0.3,
    "spam_penalty": 0.2,
}


class QualityScorer:
    """Score an extraction result against the template's quality weights."""

    def score(
        self,
        extracted_data: dict[str, Any],
        template: ExtractionTemplateSchema,
    ) -> float:
        """Return a quality score in ``[0.0, 1.0]``.

        Score components:

        - ``completeness``: fraction of all fields that have a non-null,
        non-empty value.
        - ``density``: fraction of *required* fields that have a non-null,
        non-empty value (penalizes missing required fields harder).
        - ``spam_penalty``: subtracted from the score when the extracted
        ``description`` field looks repetitive or low-quality. Returns
        a value in ``[0, 1]`` where higher means *less spammy* (so the
        weight multiplies a "cleanliness" rating, not a penalty).
        """
        if not extracted_data or not template.field_schemas:
            return 0.0

        weights = self._resolve_weights(template)

        total_fields = len(template.field_schemas)
        populated_fields = sum(
            1
            for field in template.field_schemas
            if self._is_populated(extracted_data.get(field.field_name))
        )
        completeness = populated_fields / total_fields if total_fields else 0.0

        required_fields = [f for f in template.field_schemas if f.required]
        if required_fields:
            populated_required = sum(
                1
                for field in required_fields
                if self._is_populated(extracted_data.get(field.field_name))
            )
            density = populated_required / len(required_fields)
        else:
            density = completeness

        cleanliness = self._cleanliness_rating(extracted_data)

        weighted_total = (
            weights["completeness"] * completeness
            + weights["density"] * density
            + weights["spam_penalty"] * cleanliness
        )
        # Clamp into [0, 1] to absorb any weight set that doesn't sum to 1.
        return max(0.0, min(1.0, weighted_total))

    # ── helpers ─────────────────────────────────────────────────────

    @staticmethod
    def _resolve_weights(template: ExtractionTemplateSchema) -> dict[str, float]:
        """Parse ``quality_weights_json`` or fall back to the seed defaults."""
        if not template.quality_weights_json:
            return dict(_DEFAULT_WEIGHTS)
        try:
            parsed = json.loads(template.quality_weights_json)
        except json.JSONDecodeError as exc:
            logger.warning(
                "QualityScorer: quality_weights_json is not valid JSON, using defaults",
                template_key=template.key,
                error=str(exc),
            )
            return dict(_DEFAULT_WEIGHTS)
        if not isinstance(parsed, dict):
            logger.warning(
                "QualityScorer: quality_weights_json must be a JSON object, using defaults",
                template_key=template.key,
            )
            return dict(_DEFAULT_WEIGHTS)

        # Merge with defaults so a partial override still produces a complete
        # weight set.
        merged = dict(_DEFAULT_WEIGHTS)
        for key in ("completeness", "density", "spam_penalty"):
            value = parsed.get(key)
            if isinstance(value, (int, float)):
                merged[key] = float(value)
        return merged

    @staticmethod
    def _is_populated(value: Any) -> bool:
        if value is None:
            return False
        if isinstance(value, str):
            return bool(value.strip())
        if isinstance(value, (list, dict)):
            return bool(value)
        return True

    @staticmethod
    def _cleanliness_rating(extracted_data: dict[str, Any]) -> float:
        """Return a 0..1 rating where higher means less spammy.

        The signal is the ``description`` field — that's the longest free-text
        field on most templates, and it's the easiest target for low-quality
        repetition. Other free-text fields could be added here later if the
        seed templates start carrying them.
        """
        description = extracted_data.get("description")
        if not isinstance(description, str) or not description.strip():
            # Missing description doesn't penalize cleanliness — that's what
            # the completeness component is for.
            return 1.0

        words = re.findall(r"\w+", description.lower())
        if len(words) < 10:
            # Very short descriptions can't be reliably scored for spam.
            return 1.0

        unique_ratio = len(set(words)) / len(words)
        # 0.5 unique ratio is a reasonable boat-listing baseline; below that
        # the text is unusually repetitive.
        if unique_ratio >= 0.5:
            return 1.0
        if unique_ratio >= 0.3:
            return 0.7
        return 0.3
