"""
Enrichment DTOs — Pydantic v2 wire models that mirror the C# records in
``SailNexus/DTOs/Enrichment/`` one-to-one. These are the only types
exchanged over the ``enrichment:requests`` and ``enrichment:results``
Redis Streams.

Contract source of truth:
- ``SailNexus/DTOs/Enrichment/EnrichmentRequestPayload.cs``
- ``SailNexus/DTOs/Enrichment/EnrichmentResultPayload.cs``
- ``SailNexus/DTOs/Enrichment/SailboatDataMatchDto.cs``
- ``SailNexus/DTOs/Enrichment/SailboatDataSpecs.cs``
- ``SailNexus/DTOs/Enrichment/EnrichmentOutcome.cs``
- ``SailNexus/Models/Enrichment/BoatEnrichmentJob.cs`` (``EnrichmentScope``)

The .NET side does NOT apply ``JsonStringEnumConverter``, so enums
serialize as ints. All property names are camelCase on the wire.
"""
from __future__ import annotations

from enum import IntEnum
from typing import List, Optional

from pydantic import BaseModel, ConfigDict
from pydantic.alias_generators import to_camel


class EnrichmentScope(IntEnum):
    """Mirror of ``SailNexus.Models.Enrichment.EnrichmentScope`` (C# int enum)."""

    SingleBoat = 1
    Listing = 2
    Model = 3
    Fleet = 4


class EnrichmentOutcome(IntEnum):
    """Mirror of ``SailNexus.DTOs.Enrichment.EnrichmentOutcome`` (C# int enum)."""

    Success = 0
    NoMatch = 1
    Blocked = 2
    Error = 3


class _CamelModel(BaseModel):
    """Base with camelCase aliases matching the C# wire format."""

    model_config = ConfigDict(
        alias_generator=to_camel,
        populate_by_name=True,
        use_enum_values=True,
        protected_namespaces=(),
    )


class SailboatDataSpecs(_CamelModel):
    """Mirror of ``SailboatDataSpecs`` record. US units (feet / lbs / sq ft)."""

    length_overall_ft: Optional[float] = None
    length_waterline_ft: Optional[float] = None
    beam_ft: Optional[float] = None
    draft_ft: Optional[float] = None
    displacement_lbs: Optional[float] = None
    ballast_lbs: Optional[float] = None
    sail_area_sq_ft: Optional[float] = None
    hull_type: Optional[str] = None
    rig_type: Optional[str] = None
    designer: Optional[str] = None
    builder: Optional[str] = None
    first_year_built: Optional[int] = None
    last_year_built: Optional[int] = None


class SailboatDataMatchDto(_CamelModel):
    """Mirror of ``SailboatDataMatchDto`` record.

    ``id`` is always 0 on the Python side — .NET generates its own PKs
    when persisting. ``dom_capture_id`` is always None in this transport
    (DOM capture persistence goes through .NET).
    """

    id: int = 0
    canonical_name: str
    source_url: str
    source_slug: str
    confidence: float
    rank: int
    specs: SailboatDataSpecs
    dom_capture_id: Optional[int] = None


class EnrichmentRequestPayload(_CamelModel):
    """Mirror of ``EnrichmentRequestPayload`` record."""

    correlation_id: str
    job_id: int
    scope: EnrichmentScope
    make: str
    model: str
    year: Optional[int] = None
    capture_dom: bool = False


class EnrichmentResultPayload(_CamelModel):
    """Mirror of ``EnrichmentResultPayload`` record."""

    correlation_id: str
    job_id: int
    outcome: EnrichmentOutcome
    matches: List[SailboatDataMatchDto]
    failure_reason: Optional[str] = None
