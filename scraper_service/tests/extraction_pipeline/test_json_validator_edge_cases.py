"""JsonValidator edge cases: alias lookup, coercion paths per data_type,
enum normalization via DB-seeded groups, range enforcement, and
required-field missing reporting.
"""
from __future__ import annotations

import os
import sys
from dataclasses import dataclass, field
from typing import Optional
from unittest.mock import patch


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from extraction_pipeline.json_validator import JsonValidator


@dataclass
class _FieldSchema:
    id: int
    field_name: str
    data_type: str = "string"
    required: bool = False
    aliases_json: Optional[str] = None
    min_value: Optional[float] = None
    max_value: Optional[float] = None
    enum_mapping_group_id: Optional[int] = None
    description: Optional[str] = None
    display_order: int = 0


@dataclass
class _Template:
    id: int
    key: str
    field_schemas: list


@dataclass
class _EnumMapping:
    raw_value: str
    canonical_value: str
    confidence: float = 1.0


@dataclass
class _EnumGroup:
    id: int
    name: str
    canonical_values_json: str
    mappings: list = field(default_factory=list)


class _FakeExtraction:
    def __init__(self, groups=None):
        self._groups = {g.id: g for g in (groups or [])}

    def get_enum_group(self, gid):
        return self._groups.get(gid)


class _FakeConfig:
    def __init__(self, extraction):
        self.extraction = extraction


def test_lookup_by_canonical_name():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="title", required=True),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"title": "X"}', tpl)
    assert data == {"title": "X"}
    assert errors == []


def test_lookup_by_alias_via_aliases_json():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="title", required=True,
                     aliases_json='["headline", "listing_title"]'),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"headline": "X"}', tpl)
    assert data["title"] == "X"
    assert errors == []


def test_lookup_case_insensitive_and_separator_insensitive():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="length_overall", data_type="float"),
    ])
    for wire in ["Length Overall", "length-overall", "LENGTH_OVERALL", "length.overall"]:
        data, _err = JsonValidator().parse_and_coerce(
            f'{{"{wire}": 41.5}}', tpl,
        )
        assert data["length_overall"] == 41.5, f"failed for {wire!r}"


def test_malformed_aliases_json_is_logged_not_raised():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="title", required=True, aliases_json='not json'),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"title": "X"}', tpl)
    assert data["title"] == "X"


def test_int_coercion_strips_commas_and_decimals():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="hp", data_type="int"),
    ])
    data, _ = JsonValidator().parse_and_coerce('{"hp": "1,250.5"}', tpl)
    assert data["hp"] == 1250


def test_float_coercion_strips_commas():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="price", data_type="float"),
    ])
    data, _ = JsonValidator().parse_and_coerce('{"price": "125,000.50"}', tpl)
    assert data["price"] == 125000.50


def test_bool_from_string():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="survey_avail", data_type="bool"),
    ])
    for truthy in ["true", "TRUE", "yes", "Y", "1"]:
        data, _ = JsonValidator().parse_and_coerce(
            f'{{"survey_avail": "{truthy}"}}', tpl,
        )
        assert data["survey_avail"] is True, truthy
    for falsy in ["false", "no", "N", "0"]:
        data, _ = JsonValidator().parse_and_coerce(
            f'{{"survey_avail": "{falsy}"}}', tpl,
        )
        assert data["survey_avail"] is False, falsy


def test_bool_subclass_of_int_rejected_for_int_field():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="hp", data_type="int"),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"hp": true}', tpl)
    assert data["hp"] is None
    assert any("expected int but got bool" in e for e in errors)


def test_array_from_csv_string():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="equipment", data_type="array"),
    ])
    data, _ = JsonValidator().parse_and_coerce(
        '{"equipment": "GPS, Autopilot,  Radar , Liferaft"}', tpl,
    )
    assert data["equipment"] == ["GPS", "Autopilot", "Radar", "Liferaft"]


def test_type_coercion_failure_emits_structured_error():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="year", data_type="int"),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"year": "unknown"}', tpl)
    assert data["year"] is None
    assert any("type_coercion_failed" in e for e in errors)


def test_unknown_type_passes_value_through():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="meta", data_type="custom_blob"),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"meta": {"nested": 1}}', tpl)
    assert data["meta"] == {"nested": 1}


def test_enum_normalization_via_canonical_exact_match():
    group = _EnumGroup(
        id=7, name="hull_material",
        canonical_values_json='["Fiberglass","Steel","Wood","Aluminum"]',
        mappings=[],
    )
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="hull_material", data_type="string",
                     enum_mapping_group_id=7),
    ])
    cfg = _FakeConfig(_FakeExtraction(groups=[group]))
    with patch("extraction_pipeline.json_validator.get_config", return_value=cfg):
        data, errors = JsonValidator().parse_and_coerce(
            '{"hull_material": "Fiberglass"}', tpl,
        )
    assert data["hull_material"] == "Fiberglass"
    assert errors == []


def test_enum_normalization_case_insensitive_match():
    group = _EnumGroup(
        id=7, name="hull_material",
        canonical_values_json='["Fiberglass"]',
        mappings=[],
    )
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="hull_material", data_type="string",
                     enum_mapping_group_id=7),
    ])
    cfg = _FakeConfig(_FakeExtraction(groups=[group]))
    with patch("extraction_pipeline.json_validator.get_config", return_value=cfg):
        data, _ = JsonValidator().parse_and_coerce(
            '{"hull_material": "fiberglass"}', tpl,
        )
    assert data["hull_material"] == "Fiberglass"


def test_enum_normalization_via_mapping_row():
    group = _EnumGroup(
        id=7, name="hull_material",
        canonical_values_json='["Fiberglass"]',
        mappings=[_EnumMapping(raw_value="grp", canonical_value="Fiberglass"),
                  _EnumMapping(raw_value="FRP", canonical_value="Fiberglass")],
    )
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="hull_material", data_type="string",
                     enum_mapping_group_id=7),
    ])
    cfg = _FakeConfig(_FakeExtraction(groups=[group]))
    with patch("extraction_pipeline.json_validator.get_config", return_value=cfg):
        for raw in ["grp", "GRP", "frp"]:
            data, _ = JsonValidator().parse_and_coerce(
                f'{{"hull_material": "{raw}"}}', tpl,
            )
            assert data["hull_material"] == "Fiberglass", raw


def test_enum_unknown_value_records_error():
    group = _EnumGroup(
        id=7, name="hull_material",
        canonical_values_json='["Fiberglass"]',
        mappings=[],
    )
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="hull_material", data_type="string",
                     enum_mapping_group_id=7),
    ])
    cfg = _FakeConfig(_FakeExtraction(groups=[group]))
    with patch("extraction_pipeline.json_validator.get_config", return_value=cfg):
        data, errors = JsonValidator().parse_and_coerce(
            '{"hull_material": "unobtainium"}', tpl,
        )
    assert data["hull_material"] is None
    assert any("enum_normalization_failed" in e for e in errors)


def test_range_below_min_records_error():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="year", data_type="int",
                     min_value=1800, max_value=2030),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"year": 1500}', tpl)
    assert data["year"] is None
    assert any("range_violation" in e for e in errors)


def test_range_above_max_records_error():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="price", data_type="float",
                     min_value=0, max_value=100_000_000),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"price": 200000000.0}', tpl)
    assert data["price"] is None
    assert any("range_violation" in e for e in errors)


def test_range_enforcement_noop_when_bounds_unset():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="free_value", data_type="int"),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"free_value": 999999}', tpl)
    assert data["free_value"] == 999999
    assert errors == []


def test_required_field_missing_reports_error():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="title", data_type="string", required=True),
    ])
    data, errors = JsonValidator().parse_and_coerce('{}', tpl)
    assert data["title"] is None
    assert any("required_field_missing" in e for e in errors)
    assert any("title" in e for e in errors)


def test_required_field_empty_string_reports_missing():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="title", data_type="string", required=True),
    ])
    data, errors = JsonValidator().parse_and_coerce('{"title": ""}', tpl)
    assert data["title"] is None
    assert any("required_field_missing" in e for e in errors)


def test_malformed_json_returns_empty_and_error():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="title", required=True),
    ])
    data, errors = JsonValidator().parse_and_coerce(
        "this is not JSON at all just prose", tpl,
    )
    assert data == {}
    assert any("json_repair_failed" in e for e in errors)


def test_json_returning_array_not_object_fails_cleanly():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="title", required=True),
    ])
    data, errors = JsonValidator().parse_and_coerce("[1, 2, 3]", tpl)
    assert data == {}
    assert errors


def test_integer_string_inside_larger_payload_still_coerced():
    tpl = _Template(id=1, key="k", field_schemas=[
        _FieldSchema(id=1, field_name="year", data_type="int"),
        _FieldSchema(id=2, field_name="title", data_type="string"),
    ])
    data, _ = JsonValidator().parse_and_coerce(
        '{"year": "2013", "title": "Beneteau", "extra": "ignored"}', tpl,
    )
    assert data["year"] == 2013
    assert data["title"] == "Beneteau"
