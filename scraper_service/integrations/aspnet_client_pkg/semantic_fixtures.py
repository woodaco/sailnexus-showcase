"""Semantic / CF interactions, rejections, fixture seeding, anti-bot domain strategies, model-lab callbacks."""
from __future__ import annotations

import logging
from datetime import datetime, timedelta, timezone
from typing import Any, Dict, List, Optional

import httpx

from config.service_timeouts import get_service_timeouts
from constants.callback_endpoints import CallbackEndpoints

logger = logging.getLogger(__name__)

_HTTP_ERRORS = (httpx.HTTPError, OSError, ValueError)


class _SemanticFixturesMixin:
    # ── Semantic / CF ──────────────────────────────────────────────

    async def sync_interactions(
        self, since: Optional[datetime] = None, limit: int = 10000
    ) -> Optional[List[Dict[str, Any]]]:
        try:
            if since is None:
                since = datetime.now(timezone.utc) - timedelta(days=7)
            params = {"since": since.isoformat() + "Z", "limit": limit}
            client = await self._get_client()
            response = await client.get(
                f"{self.aspnet_base_url}/api/SemanticIntelligence/interactions/sync",
                params=params,
                timeout=get_service_timeouts().generic_request_seconds,
            )
            if response.status_code == 200:
                data = response.json()
                if data.get("success"):
                    return data.get("interactions", [])
                return []
            logger.error("Failed to sync interactions: HTTP %d", response.status_code)
            return None
        except _HTTP_ERRORS as e:
            logger.error("Error syncing interactions: %s", e)
            return None

    async def get_user_rejected_boats(
        self, user_id: str
    ) -> Optional[List[int]]:
        try:
            client = await self._get_client()
            response = await client.get(
                f"{self.aspnet_base_url}/api/SemanticIntelligence/rejections/user/{user_id}",
                timeout=get_service_timeouts().short_read_seconds,
            )
            if response.status_code == 200:
                data = response.json()
                if data.get("success"):
                    return data.get("rejectedBoatIds", [])
                return []
            if response.status_code == 401:
                return []
            logger.error(
                "Failed to get user rejections: HTTP %d", response.status_code
            )
            return None
        except _HTTP_ERRORS as e:
            logger.error("Error getting user rejections: %s", e)
            return None

    async def record_cf_interaction(
        self,
        user_id: str,
        boat_listing_id: int,
        interaction_type: str,
        interaction_score: Optional[float] = None,
        recommendation_item_id: Optional[int] = None,
        source: Optional[str] = None,
        session_id: Optional[str] = None,
    ) -> bool:
        try:
            payload: Dict[str, Any] = {
                "boatListingId": boat_listing_id,
                "interactionType": interaction_type,
                "source": source or "python_cf_engine",
            }
            if interaction_score is not None:
                payload["interactionScore"] = interaction_score
            if recommendation_item_id is not None:
                payload["recommendationItemId"] = recommendation_item_id
            if session_id is not None:
                payload["sessionId"] = session_id
            client = await self._get_client()
            response = await client.post(
                f"{self.aspnet_base_url}/api/SemanticIntelligence/interactions",
                json=payload,
                timeout=get_service_timeouts().short_read_seconds,
            )
            if response.status_code == 200:
                return response.json().get("success", False)
            return False
        except _HTTP_ERRORS as e:
            logger.error("Error recording CF interaction: %s", e)
            return False

    async def record_rejection(
        self,
        user_id: str,
        boat_listing_id: int,
        recommendation_item_id: Optional[int] = None,
        reason: Optional[str] = None,
        rejection_category: Optional[str] = None,
        source: Optional[str] = None,
    ) -> bool:
        try:
            payload: Dict[str, Any] = {
                "boatListingId": boat_listing_id,
                "source": source or "python_cf_engine",
            }
            if recommendation_item_id is not None:
                payload["recommendationItemId"] = recommendation_item_id
            if reason is not None:
                payload["reason"] = reason
            if rejection_category is not None:
                payload["rejectionCategory"] = rejection_category
            client = await self._get_client()
            response = await client.post(
                f"{self.aspnet_base_url}/api/SemanticIntelligence/rejections",
                json=payload,
                timeout=get_service_timeouts().short_read_seconds,
            )
            if response.status_code == 200:
                return response.json().get("success", False)
            return False
        except _HTTP_ERRORS as e:
            logger.error("Error recording rejection: %s", e)
            return False

    # ── Fixture seeding ────────────────────────────────────────────

    async def get_fixture_seed_completed(self) -> Dict[str, List[str]]:
        try:
            response = await self._make_request(
                "GET",
                CallbackEndpoints.FIXTURE_SEED_COMPLETED,
                timeout=get_service_timeouts().medium_read_seconds,
            )
            if response.status_code == 200:
                data = response.json()
                return {
                    "listing_urls": data.get("listingUrls") or [],
                    "model_keys": data.get("modelKeys") or [],
                }
            return {"listing_urls": [], "model_keys": []}
        except _HTTP_ERRORS as e:
            logger.warning("Failed to fetch fixture seed completed state: %s", e)
            return {"listing_urls": [], "model_keys": []}

    # ── Anti-bot domain strategies ─────────────────────────────────

    async def get_domain_strategies(self) -> List[Dict[str, Any]]:
        try:
            response = await self._make_request(
                "GET", "/api/antibotconfiguration/domain-strategies"
            )
            if response.status_code == 200:
                data = response.json()
                if isinstance(data, list):
                    return data
            return []
        except _HTTP_ERRORS as e:
            logger.debug("get_domain_strategies failed (non-fatal): %s", e)
            return []

    async def upsert_domain_strategy(
        self,
        *,
        domain: str,
        needs_flaresolverr: Optional[bool] = None,
        use_proxy: Optional[bool] = None,
        last_proxy_id: Optional[int] = None,
        success: bool = True,
    ) -> bool:
        payload = {
            "Domain": domain,
            "NeedsFlareSolverr": needs_flaresolverr,
            "UseProxy": use_proxy,
            "LastProxyId": last_proxy_id,
            "Success": success,
        }
        try:
            response = await self._make_request(
                "POST",
                "/api/antibotconfiguration/domain-strategies",
                json=payload,
            )
            return response.status_code == 200
        except _HTTP_ERRORS as e:
            logger.debug("upsert_domain_strategy failed (non-fatal): %s", e)
            return False

    # ── Model Lab ──────────────────────────────────────────────────

    async def get_capture_decompressed_html(
        self, capture_id: int
    ) -> Optional[Dict[str, Any]]:
        try:
            response = await self._make_request(
                "GET",
                f"/api/model-lab/sources/captures/{capture_id}/html",
            )
            if response.status_code != 200:
                logger.warning(
                    "get_capture_decompressed_html: status=%d",
                    response.status_code,
                )
                return None
            data = response.json()
            return {
                "html": data.get("html") or data.get("Html") or "",
                "url": data.get("url") or data.get("Url") or "",
                "page_title": data.get("pageTitle") or data.get("PageTitle"),
            }
        except _HTTP_ERRORS as exc:
            logger.warning("get_capture_decompressed_html failed: %s", exc)
            return None

    async def post_model_lab_report(self, report: Dict[str, Any]) -> bool:
        try:
            response = await self._make_request(
                "POST", "/api/model-lab/runs/callback", json=report
            )
            if response.status_code in (200, 201, 202, 204):
                return True
            logger.warning(
                "post_model_lab_report: status=%d", response.status_code
            )
            return False
        except _HTTP_ERRORS as exc:
            logger.warning("post_model_lab_report failed: %s", exc)
            return False
