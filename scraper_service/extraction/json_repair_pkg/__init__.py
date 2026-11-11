"""JSON repair sub-package — leaf modules composed by json_repair.py."""

from .parser import (
    JsonRepairResult,
    JsonParser,
    sanitize_llm_json,
    parse_llm_json,
    extract_boat_data_from_malformed_json,
)
from .helpers import (
    _parse_tank_capacity,
    _parse_hp,
    _parse_dimension_ft,
    _parse_speed_knots,
    _is_empty,
    _map_nested_field_name,
)
from .mining import (
    _mine_arrays_for_fields,
    _mine_text_for_accommodations,
)
from .post_processing import (
    post_process_extracted_data,
    validate_boat_listing_data,
    repair_and_validate_boat_listing,
)

__all__ = [
    "JsonRepairResult",
    "JsonParser",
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
