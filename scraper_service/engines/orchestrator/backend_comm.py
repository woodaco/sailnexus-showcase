"""Backend (ASP.NET) communication: listing submission, dedup, DOM capture POST.

Auto-extracted from scraping_orchestrator.py during the orchestrator split.
Behavior unchanged. State (self.* attributes) lives on ScrapingOrchestrator.
"""

import hashlib
import json
from typing import Dict, List, TYPE_CHECKING
from urllib.parse import urlparse

if TYPE_CHECKING:
    from engines.scraping_orchestrator import ScrapingRequest

import structlog

logger = structlog.get_logger(__name__)

from engines.listing_processor import ListingProcessor

# SimilarityMethod is re-exported here for downstream callers that import
# it via ``engines.orchestrator.backend_comm``; the try/except gives a
# usable fallback if quality.duplicate_detector is unimportable.
try:
    from quality.duplicate_detector import SimilarityMethod  # noqa: F401
except ImportError:
    from enum import Enum
    class SimilarityMethod(Enum):  # noqa: F811
        COSINE = "cosine"
        JACCARD = "jaccard"
        COMPOSITE = "composite"


def __getattr__(name):
    # Forward attribute lookup to engines.scraping_orchestrator so
    # mock.patch('engines.scraping_orchestrator.NAME', ...) reaches
    # mixin call sites (config, get_component, ...). Falls back to
    # ImportError-equivalent AttributeError for unknown names.
    if name in ('config', 'get_component'):
        from engines import scraping_orchestrator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class BackendCommMixin:
    async def _send_listings_to_backend(self, high_quality_items: List[Dict], url: str, request: "ScrapingRequest") -> None:
        """Send extracted listings to ASP.NET backend."""
        try:
            items_with_url = []
            run_key = str(self.session.current_run_id or request.run_id)
            submitted_ids = self.session.get_submitted_ids_for_run(run_key)
            run_level_duplicates = 0

            for item in high_quality_items:
                item_copy = item.copy()
                item_copy["page_url"] = url

                external_id = item_copy.get("external_listing_id") or item_copy.get("external_id") or item_copy.get("source_id")
                listing_url = item_copy.get("source_url") or item_copy.get("listing_url") or item_copy.get("detail_url") or item_copy.get("url")
                canonical_listing_url = ListingProcessor.canonicalize_url(listing_url) if listing_url else ""

                source = item_copy.get("source")
                if not source and canonical_listing_url:
                    try:
                        source = urlparse(canonical_listing_url).netloc.replace("www.", "")
                    except Exception:
                        source = None

                if external_id and source:
                    stable_id = f"{str(source).lower()}:{str(external_id).strip()}"
                elif canonical_listing_url:
                    stable_id = canonical_listing_url
                else:
                    signature = {
                        "title": item_copy.get("title"), "make": item_copy.get("make"),
                        "model": item_copy.get("model"), "year": item_copy.get("year"),
                        "price": item_copy.get("price"),
                        "location": item_copy.get("location") or item_copy.get("city") or item_copy.get("state"),
                        "source": source,
                    }
                    stable_id = f"sig:{hashlib.md5(json.dumps(signature, sort_keys=True, default=str).encode('utf-8')).hexdigest()}"

                item_copy["id"] = stable_id

                if stable_id in submitted_ids:
                    run_level_duplicates += 1
                    continue
                submitted_ids.add(stable_id)
                items_with_url.append(item_copy)

            if not items_with_url:
                return

            # Batch dedup
            if self.duplicate_detector and len(items_with_url) > 1:
                try:
                    unique_items, duplicates = await self.duplicate_detector.deduplicate_batch(items_with_url)
                    if duplicates:
                        items_with_url = unique_items
                except Exception as exc:
                    logger.debug("batch-dedup failed; submitting full batch: %s", exc)

            # Pop DOM capture (don't embed in listings anymore). A missing or
            # unlinked DOM capture here means the fixture promotion feature
            # cannot use this scrape — we log at ERROR so operators see
            # coverage regressions, not just the old silent warning.
            dom_capture = await self.session.pop_dom_capture(url)
            if dom_capture is None:
                logger.error(
                    "DOM capture MISSING from session for URL: %s "
                    "— fixture promotion unavailable (element highlighting lost)",
                    url[:80],
                )
                self._bump_dom_drop_counter()
            elif not dom_capture.extraction_capture_id:
                logger.error(
                    "DOM capture has no extraction_capture_id for URL: %s "
                    "— pipeline capture POST failed after retries, fixture promotion unavailable",
                    url[:80],
                )
                self._bump_dom_drop_counter()
            else:
                logger.info(f"DOM capture retrieved: {dom_capture.get_element_count()} elements "
                            f"for capture {dom_capture.extraction_capture_id}")

            await self.aspnet_client.report_listings_found(request.run_id, items_with_url)
            logger.info(f"Sent {len(items_with_url)} listings to ASP.NET")

            # Send DOM capture via dedicated endpoint (needs pipeline capture to exist first)
            if dom_capture and dom_capture.extraction_capture_id:
                try:
                    dom_payload = dom_capture.to_api_payload()
                    dom_id = await self.aspnet_client.report_dom_capture(
                        dom_payload, queue_on_failure=True
                    )
                    if dom_id:
                        logger.info(f"DOM capture sent: ID={dom_id} for capture {dom_capture.extraction_capture_id}")
                    else:
                        logger.error(
                            "DOM capture POST returned no id for extraction %s url=%s "
                            "— HasVisualCapture will stay false, promotion blocked",
                            dom_capture.extraction_capture_id, url[:80],
                        )
                        self._bump_dom_drop_counter()
                except Exception as dom_err:
                    logger.error(
                        "Failed to send DOM capture for extraction %s url=%s: %s",
                        dom_capture.extraction_capture_id, url[:80], dom_err,
                    )
                    self._bump_dom_drop_counter()

        except Exception as e:
            logger.error(f"Failed to send listings to ASP.NET: {e}")
