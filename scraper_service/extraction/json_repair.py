"""
 JSON Repair and Sanitization Module

Handles malformed JSON from LLM outputs with multiple repair strategies:
1. Control character sanitization (newlines, tabs, etc.)
2. Truncation repair (incomplete JSON)
3. String value extraction via regex
4. Field-by-field reconstruction
5. Post-parse cleanup

This module is designed to handle the specific issues from LLM JSON generation:
- Literal newlines in string values (not escaped as \\n)
- Truncated output (LLM runs out of tokens)
- Missing closing braces/brackets
- Invalid control characters
"""

from extraction.json_repair_pkg.parser import (
    JsonRepairResult,
    JsonParser,
    HAS_JSON5,
    sanitize_llm_json,
    parse_llm_json,
    extract_boat_data_from_malformed_json,
)
from extraction.json_repair_pkg.helpers import (
    _parse_tank_capacity,
    _parse_hp,
    _parse_dimension_ft,
    _parse_speed_knots,
    _is_empty,
    _map_nested_field_name,
)
from extraction.json_repair_pkg.mining import (
    _mine_arrays_for_fields,
    _mine_text_for_accommodations,
)
from extraction.json_repair_pkg.post_processing import (
    post_process_extracted_data,
    validate_boat_listing_data,
    repair_and_validate_boat_listing,
)

__all__ = [
    "JsonRepairResult",
    "JsonParser",
    "HAS_JSON5",
    "sanitize_llm_json",
    "parse_llm_json",
    "extract_boat_data_from_malformed_json",
    "_parse_tank_capacity",
    "_parse_hp",
    "_parse_dimension_ft",
    "_parse_speed_knots",
    "_is_empty",
    "_map_nested_field_name",
    "_mine_arrays_for_fields",
    "_mine_text_for_accommodations",
    "post_process_extracted_data",
    "validate_boat_listing_data",
    "repair_and_validate_boat_listing",
]
