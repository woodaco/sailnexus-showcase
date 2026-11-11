"""
Tests for :func:`services.enrichment_service.handle`.

One test per :class:`EnrichmentOutcome`: Success, NoMatch, Blocked, Error.
The navigator is mocked — we are testing the handler's outcome mapping,
not sailboatdata.com itself.
"""
from __future__ import annotations

import os
import sys
from types import SimpleNamespace
from typing import Any, List, Optional
from unittest.mock import AsyncMock, patch

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
os.environ["PYTHON_TEST_MODE"] = "true"

from models.enrichment_dtos import (  # noqa: E402
    EnrichmentOutcome,
    EnrichmentRequestPayload,
    EnrichmentScope,
)
from services.enrichment_service import handle  # noqa: E402


def _make_request(
    *,
    make: str = "Catalina",
    model: str = "27",
    year: Optional[int] = 1985,
) -> EnrichmentRequestPayload:
    return EnrichmentRequestPayload(
        correlation_id="a" * 32,
        job_id=123,
        scope=EnrichmentScope.Listing,
        make=make,
        model=model,
        year=year,
        capture_dom=False,
    )


def _match(**overrides: Any) -> SimpleNamespace:
    """Build a minimal SailboatDataMatch-shaped object for the navigator mock."""
    defaults: dict[str, Any] = {
        "boat_name": "CATALINA 27",
        "sailboatdata_url": "https://sailboatdata.com/sailboat/catalina-27/",
        "sailboatdata_slug": "catalina-27",
        "confidence_score": 0.92,
        "rank": 1,
        "loa": 26.83,
        "lwl": 21.92,
        "beam": 8.83,
        "draft": 4.0,
        "displacement": 6850,
        "ballast": 2700,
        "sail_area": 340,
        "hull_type": "Fin",
        "rig_type": "Masthead Sloop",
        "designer": "Frank Butler",
        "builder": "Catalina Yachts",
        "year_introduced": 1971,
        "year_discontinued": 1991,
    }
    defaults.update(overrides)
    return SimpleNamespace(**defaults)


def _search_result(
    *,
    success: bool,
    matches: Optional[List[SimpleNamespace]] = None,
    error_message: Optional[str] = None,
) -> SimpleNamespace:
    return SimpleNamespace(
        success=success,
        matches=matches or [],
        error_message=error_message,
    )


@pytest.mark.asyncio
async def test_handle_success_outcome() -> None:
    navigator = AsyncMock()
    navigator.search_and_match = AsyncMock(
        return_value=_search_result(success=True, matches=[_match()])
    )

    with patch(
        "services.enrichment_service.get_sailboatdata_navigator",
        new=AsyncMock(return_value=navigator),
    ):
        result = await handle(_make_request())

    assert result.outcome == EnrichmentOutcome.Success
    assert len(result.matches) == 1
    dto = result.matches[0]
    assert dto.canonical_name == "CATALINA 27"
    assert dto.source_slug == "catalina-27"
    assert dto.confidence == pytest.approx(0.92)
    assert dto.specs.length_overall_ft == pytest.approx(26.83)
    assert dto.specs.first_year_built == 1971
    assert dto.dom_capture_id is None
    assert result.failure_reason is None


@pytest.mark.asyncio
async def test_handle_no_match_outcome() -> None:
    navigator = AsyncMock()
    navigator.search_and_match = AsyncMock(
        return_value=_search_result(success=True, matches=[])
    )

    with patch(
        "services.enrichment_service.get_sailboatdata_navigator",
        new=AsyncMock(return_value=navigator),
    ):
        result = await handle(_make_request(make="Nonexistent", model="Model"))

    assert result.outcome == EnrichmentOutcome.NoMatch
    assert result.matches == []
    assert result.failure_reason is None


@pytest.mark.asyncio
async def test_handle_blocked_outcome() -> None:
    navigator = AsyncMock()
    navigator.search_and_match = AsyncMock(
        return_value=_search_result(
            success=False,
            error_message="Request blocked by Cloudflare challenge page",
        )
    )

    with patch(
        "services.enrichment_service.get_sailboatdata_navigator",
        new=AsyncMock(return_value=navigator),
    ):
        result = await handle(_make_request())

    assert result.outcome == EnrichmentOutcome.Blocked
    assert result.matches == []
    assert result.failure_reason is not None


@pytest.mark.asyncio
async def test_handle_error_outcome_from_generic_failure() -> None:
    navigator = AsyncMock()
    navigator.search_and_match = AsyncMock(
        return_value=_search_result(
            success=False,
            error_message="unexpected parser failure",
        )
    )

    with patch(
        "services.enrichment_service.get_sailboatdata_navigator",
        new=AsyncMock(return_value=navigator),
    ):
        result = await handle(_make_request())

    assert result.outcome == EnrichmentOutcome.Error
    assert result.matches == []
    assert result.failure_reason == "unexpected parser failure"


@pytest.mark.asyncio
async def test_handle_error_outcome_from_exception() -> None:
    navigator = AsyncMock()
    navigator.search_and_match = AsyncMock(side_effect=RuntimeError("db exploded"))

    with patch(
        "services.enrichment_service.get_sailboatdata_navigator",
        new=AsyncMock(return_value=navigator),
    ):
        result = await handle(_make_request())

    assert result.outcome == EnrichmentOutcome.Error
    assert result.matches == []
    assert result.failure_reason == "db exploded"


@pytest.mark.asyncio
async def test_handle_error_outcome_when_navigator_init_fails() -> None:
    with patch(
        "services.enrichment_service.get_sailboatdata_navigator",
        new=AsyncMock(side_effect=RuntimeError("no config")),
    ):
        result = await handle(_make_request())

    assert result.outcome == EnrichmentOutcome.Error
    assert result.failure_reason is not None
    assert "navigator unavailable" in result.failure_reason
