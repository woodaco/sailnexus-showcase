"""End-to-end pipeline: preprocessor, prompt assembler, JsonValidator.

Walks raw HTML through the extraction chain with fakes for config and
LLM, with no network or DB access.
"""
from __future__ import annotations

import json
import os
import sys
from dataclasses import dataclass, field as dataclass_field
from typing import Optional
from unittest.mock import patch


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.template_preprocessor import (
    html_to_markdown,
    preprocess_html_with_template,
)
from extraction_pipeline.json_validator import JsonValidator
from extraction_pipeline.prompt_assembler import PromptAssembler


_RICH_LISTING_HTML = """
<!DOCTYPE html>
<html lang="en">
<head>
<title>1976 Westsail 32 Ketch - Newport, RI - $65,000</title>
<meta charset="utf-8">
<script type="application/ld+json">
{
  "@type": "Product",
  "name": "1976 Westsail 32 Ketch",
  "offers": {"price": 65000, "priceCurrency": "USD"},
  "image": "https://cdn.example.com/boat-main.jpg"
}
</script>
<style>.hide{display:none}</style>
</head>
<body>
<nav>Menu</nav>
<main>
  <h1>1976 Westsail 32 Ketch — Cruising Sailboat</h1>
  <p>Price: <b>$65,000</b></p>
  <div class="specs">
    <dl>
      <dt>Length overall</dt><dd>32 ft</dd>
      <dt>Beam</dt><dd>11 ft</dd>
      <dt>Draft</dt><dd>5 ft</dd>
      <dt>Hull material</dt><dd>Fiberglass</dd>
      <dt>Keel type</dt><dd>Full Keel</dd>
      <dt>Engine</dt><dd>Perkins 4-108 diesel, 50 HP</dd>
      <dt>Fuel capacity</dt><dd>80 gallons</dd>
      <dt>Water capacity</dt><dd>140 gallons</dd>
      <dt>Year</dt><dd>1976</dd>
    </dl>
  </div>
  <div class="description">
    <p>Classic blue-water cruiser with teak trim throughout and a wide, stable hull.
    Rig updated 2018. Electronics include chartplotter, radar, AIS transceiver.
    Life raft, EPIRB, and full set of safety equipment included in sale.</p>
  </div>
  <img src="https://cdn.example.com/boat-main.jpg" alt="Main"/>
  <img src="https://cdn.example.com/boat-side.jpg" alt="Side"/>
  <img src="data:image/png;base64,ABC123" alt="loading"/>
  <noscript>
    This listing shows a detailed teak-trimmed cruising sailboat with long
    history and thorough owner maintenance over the years.
  </noscript>
</main>
<footer>Copyright 2026</footer>
</body>
</html>
"""

_SIMULATED_LLM_RESPONSE = """
{
  "title": "1976 Westsail 32 Ketch",
  "make": "Westsail",
  "model": "32",
  "year": 1976,
  "price": "65000",
  "length_overall": "32",
  "beam": 11,
  "draft": 5.0,
  "hull_material": "fiberglass",
  "keel_type": "Full Keel",
  "engine_make": "Perkins",
  "engine_horsepower": 50,
  "fuel_type": "Diesel",
  "fuel_capacity": "80",
  "water_capacity": "140",
  "city": "Newport",
  "state": "RI",
  "country": "United States",
  "location": "Newport, RI",
  "equipment": ["Life raft", "EPIRB"],
  "electronics": ["Chartplotter", "Radar", "AIS"],
  "safety_equipment": ["Life raft", "EPIRB"],
  "source_url": "https://marina.example/westsail-32-ketch",
  "description": "Classic blue-water cruiser with teak trim throughout and a wide stable hull. Rig updated 2018. Electronics include chartplotter, radar, AIS transceiver. Life raft, EPIRB, and full safety gear included."
}
""".strip()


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
class _PromptTemplate:
    id: int
    name: str = "boat_listing_v1"
    system_prompt: str = "Extract the following fields:\n{{field_list}}"
    user_prompt_template: str = (
        "URL: {{url}}\n\nContent:\n{{content}}\n\n"
        "Learned rules:\n{{learned_rules}}\n\nJSON:\n{{schema_text}}"
    )
    schema_text: str = ""
    is_active: bool = True
    measured_overhead_tokens: int = 0


@dataclass
class _Template:
    id: int
    key: str
    prompt_template_id: int
    field_schemas: list = dataclass_field(default_factory=list)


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
    mappings: list = dataclass_field(default_factory=list)


class _FakeExtraction:
    def __init__(self, prompts, groups):
        self._prompts = {p.id: p for p in prompts}
        self._groups = {g.id: g for g in groups}

    def get_prompt_template(self, pid):
        return self._prompts.get(pid)

    def get_enum_group(self, gid):
        return self._groups.get(gid)


class _FakeConfig:
    def __init__(self, extraction):
        self.extraction = extraction


def _boat_listing_template():
    """Mirror of the seeded `boat_listing` template's field catalog."""
    prompt = _PromptTemplate(id=1)
    groups = [
        _EnumGroup(
            id=1, name="hull_material",
            canonical_values_json='["Fiberglass","Wood","Steel","Aluminum"]',
            mappings=[_EnumMapping("fiberglass", "Fiberglass"),
                      _EnumMapping("frp", "Fiberglass")],
        ),
        _EnumGroup(
            id=2, name="keel_type",
            canonical_values_json='["Full Keel","Fin Keel","Wing Keel"]',
            mappings=[],
        ),
    ]
    fields = [
        _FieldSchema(id=1, field_name="title", data_type="string", required=True,
                     description="Full listing title"),
        _FieldSchema(id=2, field_name="make", data_type="string", required=True),
        _FieldSchema(id=3, field_name="model", data_type="string", required=True),
        _FieldSchema(id=4, field_name="year", data_type="integer",
                     min_value=1800, max_value=2030),
        _FieldSchema(id=5, field_name="price", data_type="float",
                     min_value=0, max_value=100_000_000),
        _FieldSchema(id=6, field_name="length_overall", data_type="float",
                     min_value=0, max_value=1000),
        _FieldSchema(id=7, field_name="beam", data_type="float"),
        _FieldSchema(id=8, field_name="draft", data_type="float"),
        _FieldSchema(id=9, field_name="hull_material", data_type="string",
                     enum_mapping_group_id=1),
        _FieldSchema(id=10, field_name="keel_type", data_type="string",
                      enum_mapping_group_id=2),
        _FieldSchema(id=11, field_name="engine_make", data_type="string"),
        _FieldSchema(id=12, field_name="engine_horsepower", data_type="integer"),
        _FieldSchema(id=13, field_name="fuel_type", data_type="string"),
        _FieldSchema(id=14, field_name="fuel_capacity", data_type="float"),
        _FieldSchema(id=15, field_name="water_capacity", data_type="float"),
        _FieldSchema(id=16, field_name="city", data_type="string"),
        _FieldSchema(id=17, field_name="state", data_type="string"),
        _FieldSchema(id=18, field_name="country", data_type="string"),
        _FieldSchema(id=19, field_name="location", data_type="string"),
        _FieldSchema(id=20, field_name="equipment", data_type="array"),
        _FieldSchema(id=21, field_name="electronics", data_type="array"),
        _FieldSchema(id=22, field_name="safety_equipment", data_type="array"),
        _FieldSchema(id=23, field_name="source_url", data_type="string"),
        _FieldSchema(id=24, field_name="description", data_type="string"),
    ]
    template = _Template(id=1, key="boat_listing", prompt_template_id=1,
                         field_schemas=fields)
    cfg = _FakeConfig(_FakeExtraction(prompts=[prompt], groups=groups))
    return template, cfg


def test_full_pipeline_preprocesses_builds_prompt_parses_response():
    template, cfg = _boat_listing_template()

    # (1) Preprocess — generic pass, no site template registered.
    cleaned_html, image_urls, reduction, _tpl = preprocess_html_with_template(
        _RICH_LISTING_HTML, "https://marina.example/westsail-32-ketch", template=None,
    )

    # Structural asserts on the preprocessing stage.
    assert "Westsail" in cleaned_html
    assert "$65,000" in cleaned_html
    assert "Copyright 2026" not in cleaned_html, "footer must be stripped"
    assert "Menu" not in cleaned_html, "nav must be stripped"
    assert "display:none" not in cleaned_html, "inline style must be stripped"
    # data: URI image must NOT leak into the gallery list.
    assert all(not img.startswith("data:") for img in image_urls)
    # CDN images preserved.
    assert any("boat-main.jpg" in img for img in image_urls)
    assert reduction >= 0  # preprocessing cannot make the HTML larger
    # Sanitization killed the <noscript> raw but preserved the text via
    # the _preserve_text_bearing_fallbacks fallback — look for its prose.
    # Use the markdown form since the sanitised HTML goes through html2text.
    markdown = html_to_markdown(cleaned_html)
    assert "Westsail" in markdown
    assert "teak" in markdown.lower()

    # (2) Prompt assembly.
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        messages, overhead = PromptAssembler().build_messages(
            template=template,
            content=markdown,
            url="https://marina.example/westsail-32-ketch",
            learned_rules=[{"hint": "prefer length_overall"}],
        )
    assert len(messages) == 2
    assert messages[0]["role"] == "system"
    assert messages[1]["role"] == "user"
    # Field list is in the system prompt — every required field must appear.
    for required_name in ("title", "make", "model"):
        assert required_name in messages[0]["content"]
    # Learned rules rendered in the user prompt.
    assert '"hint":"prefer length_overall"' in messages[1]["content"]
    # URL rendered.
    assert "https://marina.example/westsail-32-ketch" in messages[1]["content"]
    # Overhead is a positive integer.
    assert overhead > 0

    # (3) Simulated LLM response + JsonValidator + enum normalize + coerce.
    with patch("extraction_pipeline.json_validator.get_config", return_value=cfg):
        data, validation_errors = JsonValidator().parse_and_coerce(
            _SIMULATED_LLM_RESPONSE, template,
        )

    # (4) Structural asserts on the final extraction dict.
    # No validation errors — the simulated response is clean enough.
    assert validation_errors == [], f"unexpected validation errors: {validation_errors}"

    # Required fields populated.
    assert data["title"] == "1976 Westsail 32 Ketch"
    assert data["make"] == "Westsail"
    assert data["model"] == "32"

    # Coerced numerics.
    assert data["year"] == 1976
    assert data["price"] == 65000.0
    assert data["length_overall"] == 32.0
    assert data["beam"] == 11.0
    assert data["draft"] == 5.0

    # Enum normalised to canonical values.
    assert data["hull_material"] == "Fiberglass"  # input was lowercase
    assert data["keel_type"] == "Full Keel"

    # Engine + capacity fields.
    assert data["engine_make"] == "Perkins"
    assert data["engine_horsepower"] == 50
    assert data["fuel_capacity"] == 80.0
    assert data["water_capacity"] == 140.0

    # Location spread.
    assert data["city"] == "Newport"
    assert data["state"] == "RI"
    assert data["country"] == "United States"

    # Arrays coerced correctly.
    assert "Life raft" in data["equipment"]
    assert "Chartplotter" in data["electronics"]
    assert "Life raft" in data["safety_equipment"]

    # Description preserved as clean prose.
    assert "teak trim" in data["description"]


def test_full_pipeline_fails_gracefully_on_unparseable_llm_response():
    """The exact production bug the pipeline tries to prevent — LLM
    returns garbage, validator returns empty + structured error."""
    template, _cfg = _boat_listing_template()
    data, errors = JsonValidator().parse_and_coerce(
        "I don't know how to respond to that. Sorry!", template,
    )
    assert data == {}
    assert errors
    assert any("json_repair_failed" in e for e in errors)


def test_full_pipeline_enum_drift_marks_field_none_and_records_error():
    """Seeded canonical values are the source of truth. An LLM emitting
    a value that doesn't match — and has no mapping row — should null
    out that field and surface a structured error."""
    template, cfg = _boat_listing_template()
    bad_response = json.dumps({
        "title": "Test", "make": "X", "model": "Y",
        "hull_material": "unobtainium",  # not in canonical, no mapping
    })
    with patch("extraction_pipeline.json_validator.get_config", return_value=cfg):
        data, errors = JsonValidator().parse_and_coerce(bad_response, template)
    assert data["hull_material"] is None
    assert any("enum_normalization_failed" in e for e in errors)


def test_full_pipeline_range_violation_drops_bad_value():
    template, cfg = _boat_listing_template()
    bad_response = json.dumps({
        "title": "Test", "make": "X", "model": "Y",
        "year": 9999,  # way above max 2030
    })
    with patch("extraction_pipeline.json_validator.get_config", return_value=cfg):
        data, errors = JsonValidator().parse_and_coerce(bad_response, template)
    assert data["year"] is None
    assert any("range_violation" in e for e in errors)
