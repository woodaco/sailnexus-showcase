"""String cleaning + per-field standardization helpers

Auto-extracted from spec_normalization.py during the P5 large-file split.
Behavior is unchanged; this module is a mixin consumed by
DataEnrichmentPipeline so the orchestrator stays under 1500 LOC.
"""

from __future__ import annotations

import re
from typing import Any, Dict

import structlog

logger = structlog.get_logger(__name__)

from ..spec_normalization import (
    _coerce_float,
    _is_null_sentinel,
    normalize_length_feet,
    normalize_weight_lbs,
)


class EnrichmentStandardizersMixin:
    """Pattern-based cleaning, generic string cleaning, and field-specific standardizers (boat type, condition, hull, make/model, numeric)."""

    
    # Helper methods
    
    def _apply_cleaning_patterns(self, field: str, value: str) -> str:
        """Apply field-specific cleaning patterns"""
        patterns = self.enrichment_rules['cleaning_patterns'].get(field, [])
        
        cleaned_value = value
        for pattern, replacement in patterns:
            cleaned_value = re.sub(pattern, replacement, cleaned_value)
        
        return cleaned_value.strip()
    

    
    def _general_string_cleaning(self, value: str) -> str:
        """Apply general string cleaning"""
        # Remove excessive whitespace
        cleaned = re.sub(r'\s+', ' ', value)
        
        # Remove leading/trailing whitespace
        cleaned = cleaned.strip()
        
        # Remove control characters
        cleaned = ''.join(char for char in cleaned if ord(char) >= 32 or char in '\t\n\r')
        
        return cleaned
    

    
    def _standardize_boat_type(self, boat_type: str) -> str:
        """Standardize boat type"""
        boat_type_lower = boat_type.lower().strip()
        
        for standard_type, variations in self.standardization_mappings['boat_types'].items():
            for variation in variations:
                if variation in boat_type_lower:
                    return str(standard_type)
        
        return boat_type  # Return original if no match
    

    
    def _standardize_condition(self, condition: str) -> str:
        """Standardize condition to canonical grades: new, excellent, good, fair, poor.
        Returns empty string for listing statuses (used/brokerage) and unmappable values."""
        condition_lower = condition.lower().strip()

        # Reject listing statuses - not condition grades
        if condition_lower in ('used', 'brokerage', 'pre-owned', 'preowned',
                               'second hand', 'secondhand', 'second-hand'):
            return ""

        for standard_condition, variations in self.standardization_mappings['conditions'].items():
            for variation in variations:
                if variation in condition_lower:
                    return str(standard_condition)

        # Reject long descriptive text that didn't match any keywords
        if len(condition_lower) > 30:
            return ""

        return ""  # Return empty for unmappable values
    

    
    def _standardize_hull_material(self, hull_material: str) -> str:
        """Standardize hull material"""
        material_lower = hull_material.lower().strip()
        
        for standard_material, variations in self.standardization_mappings['hull_materials'].items():
            for variation in variations:
                if variation in material_lower:
                    return str(standard_material).replace('_', ' ')
        
        return hull_material  # Return original if no match
    
    # T-0425: Curated brand-case map. Keys lowercased for lookup; values are
    # canonical strings. Preserves non-title-case brands (BABA, C&C, MJM, etc.)
    # while collapsing case-only duplicates (CAL/Cal/cal -> Cal).
    _MAKE_CANONICAL_OVERRIDES: Dict[str, str] = {
        'cal': 'Cal',
        'baba': 'BABA',
        'c&c': 'C&C',
        'c & c': 'C&C',
        'cc': 'C&C',
        's2': 'S2',
        'j/boats': 'J/Boats',
        'j boats': 'J/Boats',
        'j-boats': 'J/Boats',
        'mjm': 'MJM',
        'tpi': 'TPI',
        'cnb': 'CNB',
        'x': 'X',
        'x-yachts': 'X-Yachts',
        'x yachts': 'X-Yachts',
    }



    def _standardize_make_or_model(self, field: str, value: str) -> str:
        """Normalize manufacturer / model string casing.

        - Trim + collapse whitespace.
        - Use curated override map for non-title-case brands.
        - Otherwise lowercase + title-case so 'CAL' and 'Cal' collapse.
        - Models pass through trimmed (we don't want to title-case '380' or
          'MkII' — only the make-side case-folding causes T-0425's split).
        """
        cleaned = re.sub(r'\s+', ' ', value).strip()
        if not cleaned:
            return cleaned
        if field == 'model':
            return cleaned
        override = self._MAKE_CANONICAL_OVERRIDES.get(cleaned.lower())
        if override is not None:
            return override
        return cleaned.lower().title()



    def _standardize_numeric_field(self, field: str, value: Any) -> Any:
        """Standardize numeric field using unit-aware parsers.

        Length-like fields go through `normalize_length_feet`; weight-like
        fields through `normalize_weight_lbs`. This guarantees:
          - sentinels ("Unknown", "N/A", whitespace) -> None
          - negatives -> None
          - out-of-range values -> None + warning
          - mixed unit strings ("12'6\"", "5.4k lbs") parse correctly
        """
        # Sentinels short-circuit before any numeric parsing.
        if _is_null_sentinel(value):
            return None

        length_fields = {"length", "loa", "lwl", "beam", "draft", "draught", "headroom"}
        weight_fields = {"weight", "displacement", "ballast", "dry_weight", "wet_weight"}

        if field in length_fields:
            normalized = normalize_length_feet(value)
            return normalized if normalized is not None else None

        if field in weight_fields:
            normalized = normalize_weight_lbs(value)
            return normalized if normalized is not None else None

        # Generic numeric (price, year, etc.) — preserve original behaviour
        # but reject sentinels and negatives.
        if isinstance(value, (int, float)) and not isinstance(value, bool):
            return value if value >= 0 else None

        if isinstance(value, str):
            numeric_value = _coerce_float(value.strip())
            if numeric_value is None:
                return value
            return numeric_value if numeric_value >= 0 else None

        return value
    
