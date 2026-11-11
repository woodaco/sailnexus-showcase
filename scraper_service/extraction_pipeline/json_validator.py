"""JSON validator — parse + repair + coerce + enum-normalize the LLM response.

Replaces:

- ``scraper_service/extraction/response_parser.py`` and the
 ``_parse_extraction_result`` / ``_validate_against_schema`` /
 ``_validate_field_type`` helpers in
 ``scraper_service/extraction/llm_processor.py:414-440``.
- ``scraper_service/extraction/field_normalizer.py`` and the per-field
 enum normalizers baked into
 ``scraper_service/services/sailboatdata_llm_extractor.py``.
- ``scraper_service/schemas/boat_extraction_schema.py`` Pydantic
 ``BoatSpecifications`` validation. The DB ``FieldSchema`` rows now
 carry the type/min/max/required metadata that the Pydantic model used
 to enforce in code.

Repair logic delegates to ``extraction.json_repair.JsonParser``,
which already does the heavy lifting (cleanup, control-char repair,
truncation recovery, etc.). The validator on top of it just walks the
``FieldSchema`` rows and coerces.
"""

from __future__ import annotations

import json
from typing import Any, Optional

import structlog

logger = structlog.get_logger(__name__)
from config import get_config
from config.schema import (
    EnumMappingGroupSchema,
    ExtractionTemplateSchema,
    FieldSchemaSchema,
)
from extraction.json_repair import JsonParser


class JsonValidator:
    """Parse + coerce + enum-normalize an LLM response into a typed dict."""

    def __init__(self) -> None:
        # JsonParser is stateless apart from per-call ``repair_notes``
        # which we don't surface here; one instance is reused across every
        # parse call on this validator.
        self._parser = JsonParser()

    def parse_and_coerce(
        self,
        raw_response: str,
        template: ExtractionTemplateSchema,
    ) -> tuple[dict[str, Any], list[str]]:
        """Run the full validation pipeline on a raw LLM string.

        Steps:

        1. Parse + repair the JSON via ``JsonParser``.
        2. Build a field map keyed by ``field_name`` and by every alias in
        ``aliases_json``. The LLM is allowed to emit either the canonical
        name or any alias.
        3. For each field in the template:
        - Look up the value (canonical name first, then aliases).
        - Coerce the value to the declared ``data_type``.
        - Normalize against the linked enum group if any.
        - Enforce min/max bounds.
        - Record an error if a required field is null/missing.

        Returns:
        ``(extracted_dict, validation_errors)``. ``extracted_dict`` is
        keyed by canonical field names; values that failed coercion are
        set to None and the failure is appended to ``validation_errors``.
        """
        errors: list[str] = []

        repair_result = self._parser.parse(raw_response)
        if not repair_result.success or repair_result.data is None:
            errors.append(
                f"json_repair_failed: {repair_result.original_error or 'unknown error'}"
            )
            return {}, errors

        raw_data = repair_result.data
        if not isinstance(raw_data, dict):
            errors.append(
                f"json_repair_returned_non_dict: type={type(raw_data).__name__}"
            )
            return {}, errors

        # Build a normalized lookup so we can find values by alias too.
        normalized_input = {self._normalize_key(k): v for k, v in raw_data.items()}

        result: dict[str, Any] = {}
        for field in template.field_schemas:
            value = self._lookup_field_value(field, normalized_input)
            if value is None or value == "":
                if field.required:
                    errors.append(
                        f"required_field_missing: {field.field_name!r}"
                    )
                result[field.field_name] = None
                continue

            coerced, coerce_error = self._coerce_value(field, value)
            if coerce_error is not None:
                errors.append(coerce_error)
                result[field.field_name] = None
                continue

            if field.enum_mapping_group_id is not None:
                normalized, enum_error = self._normalize_enum(field, coerced)
                if enum_error is not None:
                    errors.append(enum_error)
                    result[field.field_name] = None
                    continue
                coerced = normalized

            range_error = self._enforce_range(field, coerced)
            if range_error is not None:
                errors.append(range_error)
                result[field.field_name] = None
                continue

            result[field.field_name] = coerced

        return result, errors

    # ── lookup ──────────────────────────────────────────────────────

    @staticmethod
    def _normalize_key(key: str) -> str:
        """Lowercase + strip + collapse separators so ``Length Overall``,
        ``length_overall``, and ``LengthOverall`` all collide.
        """
        if not isinstance(key, str):
            return ""
        return (
            key.strip()
            .lower()
            .replace("-", "_")
            .replace(" ", "_")
            .replace(".", "_")
        )

    def _lookup_field_value(
        self,
        field: FieldSchemaSchema,
        normalized_input: dict[str, Any],
    ) -> Any:
        """Find the value for a field by its canonical name or any alias."""
        candidates: list[str] = [field.field_name]
        if field.aliases_json:
            try:
                aliases = json.loads(field.aliases_json)
                if isinstance(aliases, list):
                    candidates.extend(str(a) for a in aliases)
            except json.JSONDecodeError as exc:
                logger.warning(
                    "JsonValidator: aliases_json is not valid JSON",
                    field_name=field.field_name,
                    error=str(exc),
                )

        for candidate in candidates:
            normalized = self._normalize_key(candidate)
            if normalized in normalized_input:
                return normalized_input[normalized]
        return None

    # ── coercion ────────────────────────────────────────────────────

    @staticmethod
    def _coerce_value(
        field: FieldSchemaSchema,
        value: Any,
    ) -> tuple[Any, Optional[str]]:
        """Coerce ``value`` to the field's declared data type.

        Returns ``(coerced_value, None)`` on success or ``(None, error_msg)``
        on failure. Strings are stripped before numeric coercion.
        """
        data_type = (field.data_type or "string").lower()

        try:
            if data_type in ("string", "str", "text"):
                return str(value).strip(), None

            if data_type in ("int", "integer", "long"):
                if isinstance(value, bool):
                    # bool is a subclass of int but the LLM almost never
                    # means "true == 1" for a boat-spec field — flag it.
                    return None, (
                        f"type_coercion_failed: {field.field_name!r} expected int "
                        "but got bool"
                    )
                if isinstance(value, str):
                    cleaned = value.strip().replace(",", "")
                    return int(float(cleaned)), None
                return int(value), None

            if data_type in ("float", "decimal", "double", "number"):
                if isinstance(value, bool):
                    return None, (
                        f"type_coercion_failed: {field.field_name!r} expected "
                        f"{data_type} but got bool"
                    )
                if isinstance(value, str):
                    cleaned = value.strip().replace(",", "")
                    return float(cleaned), None
                return float(value), None

            if data_type in ("bool", "boolean"):
                if isinstance(value, bool):
                    return value, None
                if isinstance(value, (int, float)):
                    return bool(value), None
                if isinstance(value, str):
                    lowered = value.strip().lower()
                    if lowered in ("true", "yes", "y", "1"):
                        return True, None
                    if lowered in ("false", "no", "n", "0"):
                        return False, None
                return None, (
                    f"type_coercion_failed: {field.field_name!r} expected bool "
                    f"but got {type(value).__name__}"
                )

            if data_type in ("array", "list"):
                if isinstance(value, list):
                    return value, None
                if isinstance(value, str):
                    return [s.strip() for s in value.split(",") if s.strip()], None
                return None, (
                    f"type_coercion_failed: {field.field_name!r} expected list "
                    f"but got {type(value).__name__}"
                )

            if data_type in ("object", "dict"):
                if isinstance(value, dict):
                    return value, None
                return None, (
                    f"type_coercion_failed: {field.field_name!r} expected dict "
                    f"but got {type(value).__name__}"
                )

            # Unknown type — leave the value as-is and let the caller decide.
            return value, None
        except (TypeError, ValueError) as exc:
            return None, (
                f"type_coercion_failed: {field.field_name!r} ({data_type}) "
                f"could not coerce {value!r}: {exc}"
            )

    # ── enum normalization ──────────────────────────────────────────

    @staticmethod
    def _normalize_enum(
        field: FieldSchemaSchema,
        value: Any,
    ) -> tuple[Any, Optional[str]]:
        """Map the LLM's raw enum string to the canonical value via the
        ``EnumMappingGroup`` linked from the field schema.

        Match strategy:

        1. Exact match against any canonical value (case-sensitive).
        2. Case-insensitive match against any canonical value.
        3. Case-insensitive match against any ``raw_value`` mapping row.
        4. Failure → return an error.
        """
        cfg = get_config()
        group: Optional[EnumMappingGroupSchema] = cfg.extraction.get_enum_group(
            field.enum_mapping_group_id  # type: ignore[arg-type]
        )
        if group is None:
            return value, None  # No group seeded — pass through.

        try:
            canonical_values = json.loads(group.canonical_values_json or "[]")
        except json.JSONDecodeError:
            canonical_values = []
        if not isinstance(canonical_values, list):
            canonical_values = []
        canonical_values = [str(v) for v in canonical_values]

        candidate = str(value).strip()
        if not candidate:
            return None, (
                f"enum_normalization_failed: {field.field_name!r} got empty value"
            )

        # 1. Exact match.
        if candidate in canonical_values:
            return candidate, None

        # 2. Case-insensitive canonical match.
        candidate_lower = candidate.lower()
        for canon in canonical_values:
            if canon.lower() == candidate_lower:
                return canon, None

        # 3. Mapping table lookup.
        for mapping in group.mappings:
            if mapping.raw_value.lower() == candidate_lower:
                return mapping.canonical_value, None

        return None, (
            f"enum_normalization_failed: {field.field_name!r} value {candidate!r} "
            f"is not in enum group {group.name!r}"
        )

    # ── range enforcement ───────────────────────────────────────────

    @staticmethod
    def _enforce_range(
        field: FieldSchemaSchema,
        value: Any,
    ) -> Optional[str]:
        """Reject values outside ``min_value`` / ``max_value`` for numeric
        fields. No-op for non-numeric values or when the bounds are unset.
        """
        if not isinstance(value, (int, float)) or isinstance(value, bool):
            return None
        if field.min_value is not None and value < field.min_value:
            return (
                f"range_violation: {field.field_name!r} value {value} below "
                f"min {field.min_value}"
            )
        if field.max_value is not None and value > field.max_value:
            return (
                f"range_violation: {field.field_name!r} value {value} above "
                f"max {field.max_value}"
            )
        return None
