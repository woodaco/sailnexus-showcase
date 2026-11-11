"""Listings + discovery + pipeline / DOM capture callbacks."""
from __future__ import annotations

from typing import Any, Dict, List, Optional, Union

from streams.schemas import (
    DiscoveredBoat,
    DiscoveryPayload,
    DomCapturePayload,
    ExtractedListing,
    ListingsPayload,
)

from ._helpers import PUBLISH_ERRORS, _coerce_run_id, _decode_entities, logger


class ListingsCapturesMixin:
    """Listings + discovery + pipeline / DOM capture publishers."""

    # ── listings ──────────────────────────────────────────────────

    async def report_listings_found(
        self, run_id: Union[int, str], listings: list
    ) -> Optional[str]:
        if not isinstance(listings, list):
            logger.error("report_listings_found: listings must be a list")
            return None
        try:
            extracted: List[ExtractedListing] = []
            for l in listings:
                d = l if isinstance(l, dict) else {}
                url = (
                    d.get("url")
                    or d.get("Url")
                    or d.get("source_url")
                    or d.get("sourceUrl")
                    or ""
                )
                raw = {k: v for k, v in d.items() if k not in (
                    "url", "Url", "title", "price", "currency", "year",
                    "make", "model", "length_ft", "location",
                    "description", "image_urls", "_dom_capture",
                    "_DomCapture",
                )}
                try:
                    extracted.append(ExtractedListing(
                        url=url,
                        title=_decode_entities(d.get("title")),
                        price=d.get("price"),
                        currency=d.get("currency"),
                        year=d.get("year"),
                        make=_decode_entities(d.get("make")),
                        model=_decode_entities(d.get("model")),
                        length_ft=d.get("length_ft") or d.get("length"),
                        location=_decode_entities(d.get("location")),
                        description=_decode_entities(d.get("description")),
                        image_urls=d.get("image_urls") or [],
                        raw_fields=raw,
                    ))
                except PUBLISH_ERRORS:
                    extracted.append(ExtractedListing(url=url or "", raw_fields=d))
            payload = ListingsPayload(
                listings=extracted,
                count=len(extracted),
            )
            return await self._publisher.publish_listings(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_listings_found failed: %s", e)
            return None

    async def report_boat_discovery_results(
        self,
        run_id: Union[int, str],
        scraper_id: int,
        discovered_boats: Dict[str, Any],
    ) -> Optional[str]:
        try:
            raw = discovered_boats or {}
            items = raw.get("boats") or raw.get("discovered_boats") or raw.get("items") or []
            boats: List[DiscoveredBoat] = []
            for b in items:
                if isinstance(b, dict):
                    try:
                        boats.append(DiscoveredBoat(**{
                            "url": b.get("url") or "",
                            "title": b.get("title"),
                            "snippet": b.get("snippet"),
                            "quality_score": b.get("quality_score"),
                        }))
                    except PUBLISH_ERRORS:
                        boats.append(DiscoveredBoat(url=b.get("url") or ""))
            payload = DiscoveryPayload(
                scraper_id=int(scraper_id),
                discovered_boats=boats,
                source_url=raw.get("source_url"),
                metadata={k: v for k, v in raw.items() if k not in (
                    "boats", "discovered_boats", "items", "source_url",
                )},
            )
            return await self._publisher.publish_discovery(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_boat_discovery_results failed: %s", e)
            return None

    # ── captures (pipeline + dom) ─────────────────────────────────

    async def report_pipeline_capture(
        self,
        capture_payload: Dict[str, Any],
        queue_on_failure: bool = True,
    ) -> Optional[str]:
        """Publish a pipeline capture as an enrichment-stream DOM event.

        Pipeline captures and DOM captures now share one stream because
        the .NET side derives both via stream kind.
        """
        try:
            cp = capture_payload or {}
            payload = DomCapturePayload(
                scraper_id=int(cp.get("scraper_configuration_id") or 0),
                url=cp.get("source_url") or "",
                capture_id=str(cp.get("capture_id") or cp.get("id") or ""),
                metadata={
                    "kind": "pipeline",
                    "final_stage": cp.get("final_stage"),
                    "extraction_success": cp.get("extraction_success"),
                    "quality_score": cp.get("quality_score"),
                    "quality_level": cp.get("quality_level"),
                    "total_duration_ms": cp.get("total_duration_ms"),
                    "overall_error": cp.get("overall_error"),
                    "steps": cp.get("steps") or [],
                    "applied_learning_rules": cp.get("applied_learning_rules") or [],
                    "frontier_score": cp.get("frontier_score"),
                    "frontier_category": cp.get("frontier_category"),
                    "frontier_score_tier": cp.get("frontier_score_tier"),
                    "frontier_template_hash": cp.get("frontier_template_hash"),
                    "extracted_data": cp.get("extracted_data"),
                },
            )
            run_id = cp.get("scraper_run_id") or 0
            return await self._publisher.publish_dom_capture(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_pipeline_capture failed: %s", e)
            return None

    async def report_dom_capture(
        self,
        dom_capture_payload: Dict[str, Any],
        queue_on_failure: bool = True,
    ) -> Optional[str]:
        try:
            dp = dom_capture_payload or {}
            payload = DomCapturePayload(
                scraper_id=int(dp.get("scraper_configuration_id") or dp.get("scraper_id") or 0),
                url=dp.get("url") or dp.get("source_url") or "",
                capture_id=str(
                    dp.get("extraction_capture_id")
                    or dp.get("capture_id")
                    or ""
                ),
                full_html_base64=dp.get("full_html_base64"),
                screenshot_base64=dp.get("screenshot_base64"),
                metadata={
                    "kind": "dom",
                    "page_title": dp.get("page_title"),
                    "viewport_width": dp.get("viewport_width"),
                    "viewport_height": dp.get("viewport_height"),
                    "compression_type": dp.get("compression_type"),
                    "original_size": dp.get("original_size"),
                    "compressed_size": dp.get("compressed_size"),
                    "thumbnail_base64": dp.get("thumbnail_base64"),
                    "computed_styles_base64": dp.get("computed_styles_base64"),
                    "scroll_position_json": dp.get("scroll_position_json"),
                    "user_agent": dp.get("user_agent"),
                    "captured_at": dp.get("captured_at"),
                    "extracted_elements": dp.get("extracted_elements") or [],
                },
            )
            run_id = dp.get("scraper_run_id") or dp.get("run_id") or 0
            return await self._publisher.publish_dom_capture(
                run_id=_coerce_run_id(run_id),
                payload=payload,
            )
        except PUBLISH_ERRORS as e:
            logger.error("report_dom_capture failed: %s", e)
            return None
