"""
Enrichment Service — stream-request handler.

Consumes an :class:`EnrichmentRequestPayload` (as delivered on the
``enrichment:requests`` Redis stream) and produces an
:class:`EnrichmentResultPayload` which the stream consumer publishes on
``enrichment:results``.

All sailboatdata.com access goes through the existing
:class:`SailboatDataNavigator`, which itself fetches pages through the
single anti-bot pipeline (``AntiBotFetcher`` inside the Crawl4AI engine).
We do not build a second fetch path here.

DOM capture round-tripping is deliberately dropped from this transport:
the wire schema is fixed and ``dom_capture_id`` is always ``None``. The
.NET side persists its own moderation artifacts if it needs them.
"""
from __future__ import annotations

from typing import List, Optional

import structlog

logger = structlog.get_logger(__name__)
from integrations.anti_bot import ResponseClass
from models.enrichment_dtos import (
    EnrichmentOutcome,
    EnrichmentRequestPayload,
    EnrichmentResultPayload,
    SailboatDataMatchDto,
    SailboatDataSpecs,
)
from services.sailboatdata_navigator import (
    EnrichmentSearchResult,
    SailboatDataMatch,
    get_sailboatdata_navigator,
)


def _to_float(value: object) -> Optional[float]:
    if value is None:
        return None
    try:
        return float(value)  # type: ignore[arg-type]
    except (TypeError, ValueError):
        return None


def _to_int(value: object) -> Optional[int]:
    if value is None:
        return None
    try:
        return int(value)  # type: ignore[call-overload,no-any-return]
    except (TypeError, ValueError):
        return None


def _build_specs(match: SailboatDataMatch) -> SailboatDataSpecs:
    """Project the navigator's rich dataclass onto the wire schema."""
    return SailboatDataSpecs(
        length_overall_ft=_to_float(match.loa),
        length_waterline_ft=_to_float(match.lwl),
        beam_ft=_to_float(match.beam),
        draft_ft=_to_float(match.draft),
        displacement_lbs=_to_float(match.displacement),
        ballast_lbs=_to_float(match.ballast),
        sail_area_sq_ft=_to_float(match.sail_area),
        hull_type=match.hull_type,
        rig_type=match.rig_type,
        designer=match.designer,
        builder=match.builder,
        first_year_built=_to_int(match.year_introduced),
        last_year_built=_to_int(match.year_discontinued),
    )


def _build_match_dto(match: SailboatDataMatch) -> SailboatDataMatchDto:
    return SailboatDataMatchDto(
        id=0,
        canonical_name=match.boat_name,
        source_url=match.sailboatdata_url,
        source_slug=match.sailboatdata_slug,
        confidence=float(match.confidence_score),
        rank=int(match.rank),
        specs=_build_specs(match),
        dom_capture_id=None,
    )


def _classify_search_error(
    search_result: EnrichmentSearchResult,
) -> EnrichmentOutcome:
    """Map a failed :class:`EnrichmentSearchResult` onto an outcome.

    The navigator doesn't raise for anti-bot blocks — it returns
    ``success=False`` with an error message. We inspect the message to
    distinguish ``Blocked`` from ``Error``.
    """
    msg = (search_result.error_message or "").lower()
    if any(
        token in msg
        for token in (
            ResponseClass.CLOUDFLARE.value.lower(),
            ResponseClass.BOT_DETECTION.value.lower(),
            ResponseClass.GEO_BLOCK.value.lower(),
            ResponseClass.RATE_LIMIT.value.lower(),
            "blocked",
            "challenge",
            "forbidden",
            "403",
        )
    ):
        return EnrichmentOutcome.Blocked
    return EnrichmentOutcome.Error


async def handle(request: EnrichmentRequestPayload) -> EnrichmentResultPayload:
    """Execute an enrichment request and build a result payload.

    This function never raises — every failure path produces a structured
    :class:`EnrichmentResultPayload` so the stream consumer can always
    publish + ack.
    """
    correlation_id = request.correlation_id
    job_id = request.job_id

    logger.info(
        "enrichment.handle.start",
        correlation_id=correlation_id,
        job_id=job_id,
        make=request.make,
        model=request.model,
        year=request.year,
    )

    try:
        navigator = await get_sailboatdata_navigator()
    except Exception as exc:  # noqa: BLE001 — any init failure is a hard error
        logger.error(
            "enrichment.handle.navigator_unavailable",
            correlation_id=correlation_id,
            error=str(exc),
        )
        return EnrichmentResultPayload(
            correlation_id=correlation_id,
            job_id=job_id,
            outcome=EnrichmentOutcome.Error,
            matches=[],
            failure_reason=f"navigator unavailable: {exc}",
        )

    try:
        search_result = await navigator.search_and_match(
            make=request.make,
            model=request.model,
            year=request.year,
            capture_dom=False,
        )
    except Exception as exc:  # noqa: BLE001 — surface as Error outcome
        logger.error(
            "enrichment.handle.search_exception",
            correlation_id=correlation_id,
            error=str(exc),
        )
        return EnrichmentResultPayload(
            correlation_id=correlation_id,
            job_id=job_id,
            outcome=EnrichmentOutcome.Error,
            matches=[],
            failure_reason=str(exc),
        )

    if not search_result.success:
        outcome = _classify_search_error(search_result)
        reason = search_result.error_message or outcome.name.lower()
        logger.warning(
            "enrichment.handle.search_failed",
            correlation_id=correlation_id,
            outcome=outcome.name,
            reason=reason,
        )
        return EnrichmentResultPayload(
            correlation_id=correlation_id,
            job_id=job_id,
            outcome=outcome,
            matches=[],
            failure_reason=reason,
        )

    if not search_result.matches:
        logger.info(
            "enrichment.handle.no_matches",
            correlation_id=correlation_id,
            make=request.make,
            model=request.model,
        )
        return EnrichmentResultPayload(
            correlation_id=correlation_id,
            job_id=job_id,
            outcome=EnrichmentOutcome.NoMatch,
            matches=[],
            failure_reason=None,
        )

    sorted_matches = sorted(
        search_result.matches,
        key=lambda m: float(m.confidence_score),
        reverse=True,
    )
    dtos: List[SailboatDataMatchDto] = [_build_match_dto(m) for m in sorted_matches]

    logger.info(
        "enrichment.handle.success",
        correlation_id=correlation_id,
        match_count=len(dtos),
        top_confidence=dtos[0].confidence if dtos else None,
    )

    return EnrichmentResultPayload(
        correlation_id=correlation_id,
        job_id=job_id,
        outcome=EnrichmentOutcome.Success,
        matches=dtos,
        failure_reason=None,
    )
