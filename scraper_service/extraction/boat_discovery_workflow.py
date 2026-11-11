"""
Boat Discovery Workflow — Job tracking for boat discovery and specifications.

In Phase 2e the old Pydantic-heavy validation path was removed along
with the deleted ``schemas/boat_extraction_schema.py``. The DB-driven
:mod:`extraction_pipeline` is now the single source of truth for
extracted field schemas, enum coercion, and quality scoring. What
remains in this module is the thin job-tracking layer that the
``/api/v1/boat-extraction`` endpoints still use to queue background
work and forward validated results to the .NET backend.

The two ``process_*_data`` entry points used to run a Pydantic
``BoatSpecifications`` / ``BoatDiscoveryResult`` validator before
reporting. Now they do a light structural check (is it a dict, does it
contain the expected top-level key, are the entries dicts) and hand
the raw data to the ASP.NET client. Any real validation must already
have happened upstream — either inside the LLM extraction path via
``ExtractionPipeline`` or against the DB-driven ``FieldSchema`` rows.
"""

import logging
from typing import Dict, Any, List, Optional, Union
from datetime import datetime, timezone

from pydantic import BaseModel

from integrations._callback_proxy import LazyCallbackProxy

logger = logging.getLogger(__name__)


class BoatDiscoveryJobStatus(BaseModel):
    """Status tracking for boat discovery jobs."""
    job_id: str
    status: str  # pending, running, completed, failed
    total_urls: int = 0
    processed_urls: int = 0
    discovered_boats: int = 0
    extracted_specifications: int = 0
    errors: List[str] = []
    started_at: Optional[datetime] = None
    completed_at: Optional[datetime] = None


def _coerce_discovery_boats(extracted_data: Dict[str, Any]) -> List[Dict[str, Any]]:
    """Pull a ``boats`` list out of raw discovery data.

    The old ``BoatExtractionWorkflow.validate_discovery_data`` ran a
    Pydantic validator and returned a list of ``BoatDiscoveryResult``
    objects. This helper is the minimal structural replacement: it
    accepts both ``{"boats": [...]}`` and a bare ``[...]``, and drops
    any non-dict entries. Real field-level validation now happens
    inside ``ExtractionPipeline`` against the DB-driven ``FieldSchema``
    rows, so there's no point duplicating it here.
    """
    if not extracted_data:
        return []
    if isinstance(extracted_data, list):
        return [boat for boat in extracted_data if isinstance(boat, dict)]
    if isinstance(extracted_data, dict):
        boats = extracted_data.get("boats")
        if isinstance(boats, list):
            return [boat for boat in boats if isinstance(boat, dict)]
        # Some discovery payloads arrive as a single-boat dict without a
        # wrapper key. Treat it as a one-item list if it looks like a
        # boat (has at least a make or model key).
        if any(key in extracted_data for key in ("make", "model", "detail_url")):
            return [extracted_data]
    return []


def _coerce_specifications(extracted_data: Dict[str, Any]) -> Optional[Dict[str, Any]]:
    """Return a single specifications dict from raw LLM output.

    Accepts both a bare spec dict and a ``{"specifications": {...}}``
    wrapper. Anything else returns None so the caller can short-circuit
    the ASP.NET report step.
    """
    if not extracted_data or not isinstance(extracted_data, dict):
        return None
    if "specifications" in extracted_data and isinstance(
        extracted_data["specifications"], dict
    ):
        return dict(extracted_data["specifications"])
    # If the payload already looks like a flat spec dict, use it as-is.
    if any(key in extracted_data for key in ("make", "model", "length_overall")):
        return dict(extracted_data)
    return None


class BoatDiscoveryWorkflowOrchestrator:
    """Tracks boat discovery / specifications background jobs.

    The class is intentionally shallow: it owns a ``Dict[str, BoatDiscoveryJobStatus]``
    of active jobs, exposes CRUD-style helpers the API layer uses, and
    forwards validated payloads to the ASP.NET backend via
    :class:`AspNetClient`. All heavy lifting (content extraction,
    schema validation, quality scoring) now happens inside
    :class:`extraction_pipeline.ExtractionPipeline` before data ever
    reaches this class.
    """

    def __init__(self):
        self.aspnet_client = LazyCallbackProxy()
        self.active_jobs: Dict[str, BoatDiscoveryJobStatus] = {}

    async def start_boat_discovery_job(
        self,
        run_id: Union[int, str],
        scraper_id: int,
        urls: List[str],
        job_type: str = "boat_discovery",
    ) -> str:
        """Start a new boat discovery job and return its job id."""
        job_id = f"{run_id}_{scraper_id}_{job_type}_{datetime.now(timezone.utc).timestamp()}"

        job_status = BoatDiscoveryJobStatus(
            job_id=job_id,
            status="pending",
            total_urls=len(urls),
            started_at=datetime.now(timezone.utc),
        )

        self.active_jobs[job_id] = job_status
        logger.info(f"Started boat discovery job {job_id} with {len(urls)} URLs")
        return job_id

    async def process_boat_discovery_data(
        self,
        run_id: Union[int, str],
        scraper_id: int,
        extracted_data: Dict[str, Any],
        source_url: str = "",
    ) -> Dict[str, Any]:
        """Normalize + forward boat discovery data to the .NET backend."""
        try:
            logger.info(f"Processing boat discovery data for run {run_id}")

            boats = _coerce_discovery_boats(extracted_data)

            if not boats:
                logger.warning(f"No valid boats discovered from {source_url}")
                return {
                    "success": False,
                    "boats_count": 0,
                    "message": "No valid boats found in extracted data",
                }

            boats_data = {"boats": boats}

            # Stamp every boat with source + run metadata.
            for boat in boats_data["boats"]:
                if not boat.get("source_url"):
                    boat["source_url"] = source_url
                boat["discovered_at"] = datetime.now(timezone.utc).isoformat()
                boat["scraper_run_id"] = str(run_id)
                boat["scraper_id"] = scraper_id

            logger.info(f"Forwarding {len(boats)} boats from discovery to .NET")

            await self.aspnet_client.report_boat_discovery_results(
                run_id=run_id,
                scraper_id=scraper_id,
                discovered_boats=boats_data,
            )

            return {
                "success": True,
                "boats_count": len(boats),
                "boats": boats_data["boats"],
                "message": f"Successfully processed {len(boats)} boat discoveries",
            }

        except Exception as e:
            logger.error(f"Failed to process boat discovery data: {e}")
            return {
                "success": False,
                "boats_count": 0,
                "error": str(e),
                "message": "Failed to process boat discovery data",
            }

    async def process_boat_specifications_data(
        self,
        run_id: Union[int, str],
        scraper_id: int,
        extracted_data: Dict[str, Any],
        source_url: str = "",
        enrichment_job_id: Optional[int] = None,
        make: Optional[str] = None,
        model: Optional[str] = None,
    ) -> Dict[str, Any]:
        """Normalize + forward boat specifications to the .NET backend."""
        try:
            logger.info(
                f"Processing boat specifications for run {run_id}, "
                f"job {enrichment_job_id}"
            )

            specs_data = _coerce_specifications(extracted_data)

            if not specs_data:
                logger.warning(f"No valid specifications extracted from {source_url}")
                return {
                    "success": False,
                    "message": "No valid specifications found in extracted data",
                }

            specs_data["source_url"] = source_url
            specs_data["extracted_at"] = datetime.now(timezone.utc).isoformat()
            specs_data["scraper_run_id"] = str(run_id)
            specs_data["scraper_id"] = scraper_id

            actual_make = specs_data.get("make") or make
            actual_model = specs_data.get("model") or model

            logger.info(
                f"Processed specifications for {actual_make} {actual_model} "
                "(forwarding handled by enrichment stream pipeline)"
            )

            return {
                "success": True,
                "specifications": specs_data,
                "message": (
                    "Successfully processed specifications for "
                    f"{specs_data.get('make')} {specs_data.get('model')}"
                ),
            }

        except Exception as e:
            logger.error(f"Failed to process boat specifications: {e}")
            return {
                "success": False,
                "error": str(e),
                "message": "Failed to process boat specifications",
            }

    def create_discovery_extraction_config(self, url: str) -> Dict[str, Any]:
        """Return a minimal crawl config for discovery extraction.

        Schema + instruction are resolved at runtime by
        :class:`ExtractionPipeline` from ``ExtractionTemplate`` /
        ``PromptTemplate`` rows, so this helper returns only the
        transport-level config and flags the request as
        ``boat_discovery`` so the navigator picks the right template key.
        """
        return {
            "url": url,
            "extraction_strategy": "llm",
            "data_type": "boat_discovery",
            "template_key": "boat_discovery",
            "crawler_config": {
                "headless": True,
                "page_timeout": 30,
                "user_agent": "SailNexus Bot 1.0",
                "wait_for": "css:body",
                "delay_before_return_html": 2.0,
            },
            "cache_mode": "bypass",
            "verbose": True,
        }

    def create_specifications_extraction_config(self, url: str) -> Dict[str, Any]:
        """Return a minimal crawl config for specifications extraction."""
        return {
            "url": url,
            "extraction_strategy": "llm",
            "data_type": "boat_specifications",
            "template_key": "sailboat_specs",
            "crawler_config": {
                "headless": True,
                "page_timeout": 45,
                "user_agent": "SailNexus Bot 1.0",
                "wait_for": "css:body",
                "delay_before_return_html": 3.0,
            },
            "cache_mode": "bypass",
            "verbose": True,
        }

    def get_job_status(self, job_id: str) -> Optional[BoatDiscoveryJobStatus]:
        """Get status of a boat discovery job."""
        return self.active_jobs.get(job_id)

    def list_active_jobs(self) -> List[BoatDiscoveryJobStatus]:
        """List all active boat discovery jobs."""
        return list(self.active_jobs.values())

    async def cleanup_completed_jobs(self, max_age_hours: int = 24):
        """Clean up completed jobs older than specified age."""
        try:
            current_time = datetime.now(timezone.utc)
            jobs_to_remove = []

            for job_id, job_status in self.active_jobs.items():
                if job_status.completed_at:
                    age_hours = (current_time - job_status.completed_at).total_seconds() / 3600
                    if age_hours > max_age_hours:
                        jobs_to_remove.append(job_id)

            for job_id in jobs_to_remove:
                del self.active_jobs[job_id]
                logger.info(f"Cleaned up completed job {job_id}")

            if jobs_to_remove:
                logger.info(f"Cleaned up {len(jobs_to_remove)} completed jobs")

        except Exception as e:
            logger.error(f"Failed to cleanup completed jobs: {e}")


# Global instance
_workflow_orchestrator: Optional[BoatDiscoveryWorkflowOrchestrator] = None


def get_boat_discovery_orchestrator() -> BoatDiscoveryWorkflowOrchestrator:
    """Get the global boat discovery workflow orchestrator."""
    global _workflow_orchestrator
    if _workflow_orchestrator is None:
        _workflow_orchestrator = BoatDiscoveryWorkflowOrchestrator()
        logger.info("Initialized boat discovery workflow orchestrator")
    return _workflow_orchestrator


# ── Convenience functions for direct use ────────────────────────────
async def process_boat_discovery(
    run_id: Union[int, str],
    scraper_id: int,
    extracted_data: Dict[str, Any],
    source_url: str = "",
) -> Dict[str, Any]:
    """Process boat discovery data — convenience function."""
    orchestrator = get_boat_discovery_orchestrator()
    return await orchestrator.process_boat_discovery_data(
        run_id=run_id,
        scraper_id=scraper_id,
        extracted_data=extracted_data,
        source_url=source_url,
    )


async def process_boat_specifications(
    run_id: Union[int, str],
    scraper_id: int,
    extracted_data: Dict[str, Any],
    source_url: str = "",
    enrichment_job_id: Optional[int] = None,
    make: Optional[str] = None,
    model: Optional[str] = None,
) -> Dict[str, Any]:
    """Process boat specifications data — convenience function."""
    orchestrator = get_boat_discovery_orchestrator()
    return await orchestrator.process_boat_specifications_data(
        run_id=run_id,
        scraper_id=scraper_id,
        extracted_data=extracted_data,
        source_url=source_url,
        enrichment_job_id=enrichment_job_id,
        make=make,
        model=model,
    )
