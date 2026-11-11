"""Promoted-fixture routes — extracted from fixture_pipeline_api.py.

Sub-router for ``/promote`` and ``/invalidate`` endpoints. Mounted on the
parent router via ``include_router`` so the original
``/api/v1/fixtures/promote`` and ``/api/v1/fixtures/invalidate`` URLs are
unchanged.
"""
from __future__ import annotations

import json
import logging
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, Optional

from fastapi import APIRouter, HTTPException
from pydantic import BaseModel, Field

logger = logging.getLogger(__name__)
router = APIRouter(tags=["fixture-pipeline"])

SCRAPER_ROOT = Path(__file__).parent.parent.parent
TOOLS_DIR = SCRAPER_ROOT / "tools"
FIXTURES_DIR = SCRAPER_ROOT / "tests" / "integration" / "fixtures"

# Promoted Fixture Endpoints
#
# Promotion flow:
# 1. Moderator approves a review with PromoteToFixture=true.
# 2. Backend creates a PromotedFixture row (Pending) and enqueues
# FixturePromotionJob.
# 3. The Hangfire job reads the decompressed HTML from its own
# DomReplayCaptureService, the capture metadata, and the
# moderator-corrected BoatListing — all in-process, no HTTP — and
# POSTs a complete payload to /api/v1/fixtures/promote below.
# 4. This endpoint is therefore stateless: it writes files using only
# what's in the request body and returns success/failure. The
# backend interprets the HTTP response directly; there is no separate
# completion callback.
#
# Why no callbacks: the backend's extraction-captures and boat-listings
# read endpoints are locked behind admin role auth. Python only has an
# API key, so any callback to fetch data would 401. Pushing everything
# from the backend eliminates the round-trip and the auth mismatch.
#
# Invalidation flow (unchanged):
# - Any listing→inactive event enqueues FixtureInvalidationJob, which
# POSTs to /api/v1/fixtures/invalidate below. That endpoint just
# moves files on disk — no backend data needed.


class PromoteFixtureRequest(BaseModel):
    """Complete payload the backend sends in a single POST.

    Every field the on-disk fixture needs is here — Python does not call
    back into the backend for any additional data.
    """
    promoted_fixture_id: int = Field(ge=1)
    boat_listing_id: int = Field(ge=1)
    extraction_capture_id: int = Field(ge=1)
    site: str = Field(min_length=1, max_length=253)
    fixture_name: str = Field(min_length=1, max_length=256)
    source_url: str = Field(min_length=1, max_length=2048)
    html: str = Field(min_length=1, max_length=20_000_000)  # Raw UTF-8 HTML (already decompressed on the backend); cap ~20MB
    page_title: Optional[str] = Field(default=None, max_length=2_000)
    captured_at: Optional[str] = Field(default=None, max_length=64)  # ISO 8601 timestamp
    quality_score: Optional[float] = Field(default=None, ge=0.0, le=1.0)
    quality_level: Optional[str] = Field(default=None, max_length=32)
    # Ground truth dict built by the backend from the moderator-corrected
    # BoatListing. Keys match the curated capture_manifest.json schema
    # (year, make, model, price, loa_ft, etc.). Values may be null.
    ground_truth: Dict[str, Any] = {}


class InvalidateFixtureRequest(BaseModel):
    promoted_fixture_id: int = Field(ge=1)
    site: str = Field(min_length=1, max_length=253)
    fixture_name: str = Field(min_length=1, max_length=256)
    reason: str = Field(min_length=1, max_length=1_000)


ARCHIVE_DIR = FIXTURES_DIR / "archived"
PROMOTED_MANIFEST_PATH = TOOLS_DIR / "promoted_fixtures_manifest.json"


def _load_promoted_manifest() -> Dict[str, Any]:
    if not PROMOTED_MANIFEST_PATH.exists():
        return {"version": "1.0", "fixtures": {}}
    try:
        return json.loads(PROMOTED_MANIFEST_PATH.read_text(encoding="utf-8"))
    except Exception as e:
        logger.warning(f"Failed to read promoted fixtures manifest: {e}")
        return {"version": "1.0", "fixtures": {}}


def _save_promoted_manifest(manifest: Dict[str, Any]) -> None:
    try:
        PROMOTED_MANIFEST_PATH.parent.mkdir(parents=True, exist_ok=True)
        manifest["last_updated"] = datetime.now(timezone.utc).isoformat()
        PROMOTED_MANIFEST_PATH.write_text(
            json.dumps(manifest, indent=2), encoding="utf-8"
        )
    except Exception as e:
        logger.warning(f"Failed to write promoted fixtures manifest: {e}")


def _write_promoted_fixture(req: PromoteFixtureRequest) -> Dict[str, Any]:
    """Materialize a promoted fixture to disk from the request payload.

    Uses ``save_fixture_files`` for all file writing (same code path as the
    capture tool), adding promotion-specific metadata via ``metadata_extras``.
    Idempotent: overwrites existing files on re-run but preserves the
    original ``captured_at`` timestamp so promotion history is visible.

    Returns a dict with ``success``, ``fixture_path``, ``html_size_bytes``.
    Raises on any I/O or preprocessing error (caught by the wrapper).
    """
    from utils.fixture_file_writer import save_fixture_files

    html = req.html
    if not html:
        raise ValueError("Empty html in promote request body")

    fixture_dir = FIXTURES_DIR / req.site / req.fixture_name

    # Preserve first-promotion captured_at if the dir already exists.
    existing_captured_at = None
    existing_meta_path = fixture_dir / "metadata.json"
    if existing_meta_path.exists():
        try:
            existing_meta = json.loads(existing_meta_path.read_text(encoding="utf-8"))
            existing_captured_at = existing_meta.get("captured_at")
        except Exception:
            existing_captured_at = None

    captured_at = (
        existing_captured_at
        or req.captured_at
        or datetime.now(timezone.utc).isoformat()
    )

    promoted_at = datetime.now(timezone.utc).isoformat()

    metadata = save_fixture_files(
        fixture_dir=fixture_dir,
        html=html,
        url=req.source_url,
        site=req.site,
        name=req.fixture_name,
        capture_method="promoted_from_moderation",
        capture_tool_version="promotion-1.0",
        notes=f"Promoted from moderation — extraction capture id={req.extraction_capture_id}",
        page_title_override=req.page_title,
        captured_at_override=captured_at,
        metadata_extras={
            "origin": "moderation_promotion",
            "extraction_capture_id": req.extraction_capture_id,
            "boat_listing_id": req.boat_listing_id,
            "promoted_fixture_id": req.promoted_fixture_id,
            "promoted_at": promoted_at,
            "quality_score": req.quality_score,
            "quality_level": req.quality_level,
            "ground_truth": req.ground_truth or {},
        },
    )

    # Promoted-fixtures sidecar registry (fast lookup without scanning the fs).
    manifest = _load_promoted_manifest()
    manifest["fixtures"].setdefault(req.site, {})[req.fixture_name] = {
        "url": req.source_url,
        "promoted_at": promoted_at,
        "boat_listing_id": req.boat_listing_id,
        "extraction_capture_id": req.extraction_capture_id,
        "promoted_fixture_id": req.promoted_fixture_id,
        "html_size_bytes": metadata["html_size_bytes"],
        "page_title": metadata["page_title"],
    }
    _save_promoted_manifest(manifest)

    logger.info(
        "Promoted fixture written: %s/%s (%d bytes) for boat %s",
        req.site, req.fixture_name, metadata["html_size_bytes"], req.boat_listing_id,
    )
    return {
        "success": True,
        "fixture_path": str(fixture_dir),
        "html_size_bytes": metadata["html_size_bytes"],
    }


@router.post("/promote")
async def promote_fixture(req: PromoteFixtureRequest):
    """Materialize a promoted fixture on disk. Called by the backend's
    FixturePromotionJob after a moderator approves a scrape with
    PromoteToFixture=true. The backend interprets the response directly;
    there is no separate completion callback.
    """
    try:
        return _write_promoted_fixture(req)
    except Exception as e:
        logger.error(
            "Failed to promote fixture (id=%s, %s/%s): %s",
            req.promoted_fixture_id, req.site, req.fixture_name, e,
            exc_info=True,
        )
        raise HTTPException(status_code=500, detail="Internal server error")


@router.post("/invalidate")
async def invalidate_fixture(req: InvalidateFixtureRequest):
    """Archive a promoted fixture (move its directory under
    ``fixtures/archived/``) when the source listing has been removed or
    delisted. Idempotent — if the fixture is already archived, returns 200.
    """
    import shutil
    src = FIXTURES_DIR / req.site / req.fixture_name
    archive_parent = ARCHIVE_DIR / req.site

    if not src.exists() or not src.is_dir():
        # Either it's already archived or was never written. Check archived.
        archived_variants = list(archive_parent.glob(f"{req.fixture_name}*"))
        if archived_variants:
            logger.info(
                "Invalidate: fixture %s/%s already archived",
                req.site, req.fixture_name,
            )
            # Remove from promoted manifest just in case.
            manifest = _load_promoted_manifest()
            if req.site in manifest.get("fixtures", {}):
                manifest["fixtures"][req.site].pop(req.fixture_name, None)
                _save_promoted_manifest(manifest)
            return {"success": True, "status": "already_archived"}

        logger.warning(
            "Invalidate: fixture %s/%s does not exist on disk — idempotent no-op",
            req.site, req.fixture_name,
        )
        return {"success": True, "status": "not_found"}

    archive_parent.mkdir(parents=True, exist_ok=True)
    dest = archive_parent / req.fixture_name
    if dest.exists():
        # Collision — append a timestamp suffix.
        dest = archive_parent / f"{req.fixture_name}__{int(time.time())}"

    try:
        shutil.move(str(src), str(dest))
    except Exception as e:
        logger.error(
            "Failed to archive fixture %s/%s: %s", req.site, req.fixture_name, e,
        )
        raise HTTPException(status_code=500, detail="archive move failed.")

    # Sidecar describing the invalidation.
    try:
        (dest / "invalidation.json").write_text(
            json.dumps(
                {
                    "invalidated_at": datetime.now(timezone.utc).isoformat(),
                    "reason": req.reason,
                    "promoted_fixture_id": req.promoted_fixture_id,
                    "original_site": req.site,
                    "original_name": req.fixture_name,
                },
                indent=2,
            ),
            encoding="utf-8",
        )
    except Exception as e:
        logger.warning(f"Failed to write invalidation sidecar: {e}")

    # Remove from promoted manifest.
    manifest = _load_promoted_manifest()
    if req.site in manifest.get("fixtures", {}):
        manifest["fixtures"][req.site].pop(req.fixture_name, None)
        _save_promoted_manifest(manifest)

    logger.info(
        "Archived promoted fixture %s/%s → %s (reason: %s)",
        req.site, req.fixture_name, dest, req.reason,
    )
    return {"success": True, "status": "archived", "archived_path": str(dest)}
