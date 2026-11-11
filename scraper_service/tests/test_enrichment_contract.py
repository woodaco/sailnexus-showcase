"""
Enrichment wire-contract smoke test.

Dumps the JSON schemas for :class:`EnrichmentRequestPayload` and
:class:`EnrichmentResultPayload` to ``tests/artifacts/`` so a reviewer can
diff them against the C# records when the contract changes.

Also locks in the core wire invariants that the .NET side depends on:
camelCase field names and int-valued enums.
"""
from __future__ import annotations

import json
import os
import sys
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
os.environ["PYTHON_TEST_MODE"] = "true"

from models.enrichment_dtos import (  # noqa: E402
    EnrichmentOutcome,
    EnrichmentRequestPayload,
    EnrichmentResultPayload,
    EnrichmentScope,
    SailboatDataMatchDto,
    SailboatDataSpecs,
)

ARTIFACTS_DIR = Path(__file__).parent / "artifacts"


def _write_schema() -> Path:
    ARTIFACTS_DIR.mkdir(parents=True, exist_ok=True)
    schema = {
        "EnrichmentRequestPayload": EnrichmentRequestPayload.model_json_schema(
            by_alias=True
        ),
        "EnrichmentResultPayload": EnrichmentResultPayload.model_json_schema(
            by_alias=True
        ),
    }
    out = ARTIFACTS_DIR / "enrichment_dtos.schema.json"
    out.write_text(json.dumps(schema, indent=2, sort_keys=True))
    return out


def test_schema_artifact_is_written() -> None:
    out = _write_schema()
    assert out.exists()
    data = json.loads(out.read_text())
    assert "EnrichmentRequestPayload" in data
    assert "EnrichmentResultPayload" in data


def test_request_serializes_in_camel_case_with_int_enum() -> None:
    req = EnrichmentRequestPayload(
        correlation_id="a" * 32,
        job_id=123,
        scope=EnrichmentScope.Listing,
        make="Catalina",
        model="27",
        year=1985,
        capture_dom=True,
    )
    payload = json.loads(req.model_dump_json(by_alias=True))
    assert payload == {
        "correlationId": "a" * 32,
        "jobId": 123,
        "scope": 2,
        "make": "Catalina",
        "model": "27",
        "year": 1985,
        "captureDom": True,
    }


def test_result_serializes_in_camel_case_with_int_enum() -> None:
    specs = SailboatDataSpecs(
        length_overall_ft=26.83,
        length_waterline_ft=21.92,
        beam_ft=8.83,
        draft_ft=4.0,
        displacement_lbs=6850,
        ballast_lbs=2700,
        sail_area_sq_ft=340,
        hull_type="Fin",
        rig_type="Masthead Sloop",
        designer="Frank Butler",
        builder="Catalina Yachts",
        first_year_built=1971,
        last_year_built=1991,
    )
    match = SailboatDataMatchDto(
        id=0,
        canonical_name="CATALINA 27",
        source_url="https://sailboatdata.com/sailboat/catalina-27/",
        source_slug="catalina-27",
        confidence=0.92,
        rank=1,
        specs=specs,
        dom_capture_id=None,
    )
    result = EnrichmentResultPayload(
        correlation_id="a" * 32,
        job_id=123,
        outcome=EnrichmentOutcome.Success,
        matches=[match],
        failure_reason=None,
    )
    payload = json.loads(result.model_dump_json(by_alias=True))
    assert payload["correlationId"] == "a" * 32
    assert payload["jobId"] == 123
    assert payload["outcome"] == 0
    assert payload["failureReason"] is None
    assert len(payload["matches"]) == 1
    m = payload["matches"][0]
    assert m["canonicalName"] == "CATALINA 27"
    assert m["sourceUrl"] == "https://sailboatdata.com/sailboat/catalina-27/"
    assert m["sourceSlug"] == "catalina-27"
    assert m["confidence"] == 0.92
    assert m["rank"] == 1
    assert m["domCaptureId"] is None
    s = m["specs"]
    assert s["lengthOverallFt"] == 26.83
    assert s["lengthWaterlineFt"] == 21.92
    assert s["beamFt"] == 8.83
    assert s["draftFt"] == 4.0
    assert s["displacementLbs"] == 6850
    assert s["ballastLbs"] == 2700
    assert s["sailAreaSqFt"] == 340
    assert s["hullType"] == "Fin"
    assert s["rigType"] == "Masthead Sloop"
    assert s["designer"] == "Frank Butler"
    assert s["builder"] == "Catalina Yachts"
    assert s["firstYearBuilt"] == 1971
    assert s["lastYearBuilt"] == 1991


def test_request_round_trips_from_camel_case_json() -> None:
    raw = json.dumps(
        {
            "correlationId": "c" * 32,
            "jobId": 99,
            "scope": 3,
            "make": "Hunter",
            "model": "33",
            "year": None,
            "captureDom": False,
        }
    )
    req = EnrichmentRequestPayload.model_validate_json(raw)
    assert req.correlation_id == "c" * 32
    assert req.job_id == 99
    assert req.scope == EnrichmentScope.Model
    assert req.year is None
    assert req.capture_dom is False


def test_outcome_and_scope_int_values_match_contract() -> None:
    assert EnrichmentOutcome.Success.value == 0
    assert EnrichmentOutcome.NoMatch.value == 1
    assert EnrichmentOutcome.Blocked.value == 2
    assert EnrichmentOutcome.Error.value == 3
    assert EnrichmentScope.SingleBoat.value == 1
    assert EnrichmentScope.Listing.value == 2
    assert EnrichmentScope.Model.value == 3
    assert EnrichmentScope.Fleet.value == 4
