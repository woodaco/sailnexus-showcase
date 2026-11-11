"""Scraper config, cancellation ack, managed-instance lifecycle, LLM logs/usage/health."""
from __future__ import annotations

import logging
from typing import Any, Dict, List, Optional

import httpx

from config.service_timeouts import get_service_timeouts
from constants.callback_endpoints import CallbackEndpoints
from constants.http_headers import HttpHeaders

logger = logging.getLogger(__name__)

_HTTP_ERRORS = (httpx.HTTPError, OSError, ValueError)


class _ScraperLifecycleMixin:
    async def get_scraper_config(self, scraper_id: int) -> Optional[Dict[str, Any]]:
        try:
            client = await self._get_client()
            response = await client.get(
                f"{self.aspnet_base_url}/api/scrapers/{scraper_id}"
            )
            if response.status_code == 200:
                return response.json()
            logger.warning(
                "Failed to get scraper config for %d: %d",
                scraper_id, response.status_code,
            )
            return None
        except _HTTP_ERRORS as e:
            logger.error("Error getting scraper config for %d: %s", scraper_id, e)
            return None

    async def acknowledge_cancellation(self, run_id: int) -> bool:
        """Tell .NET that Python has wound down after a cancellation."""
        try:
            client = await self._get_client()
            response = await client.post(
                f"{self.aspnet_base_url}"
                f"{CallbackEndpoints.ACKNOWLEDGE_CANCEL.format(run_id=run_id)}",
                headers={HttpHeaders.API_KEY: self.api_key},
                timeout=get_service_timeouts().short_read_seconds,
            )
            if response.status_code == 200:
                return True
            logger.warning(
                "Failed to acknowledge cancellation for run %d: %d",
                run_id, response.status_code,
            )
            return False
        except _HTTP_ERRORS as e:
            logger.error(
                "Error acknowledging cancellation for run %d: %s", run_id, e
            )
            return False

    async def ensure_managed_instance_running(
        self, instance_id: int, timeout: float = 120.0
    ) -> bool:
        if instance_id <= 0:
            return False
        try:
            client = await self._get_client()
            url = (
                f"{self.aspnet_base_url}"
                f"/api/managed-llm/instances/{instance_id}/ensure-running"
            )
            response = await client.post(url, timeout=timeout)
            if response.status_code == 200:
                return True
            if response.status_code == 503:
                logger.warning(
                    "ensure_managed_instance_running %d: backend returned 503 — instance failed to start",
                    instance_id,
                )
                return False
            logger.warning(
                "ensure_managed_instance_running %d: HTTP %d",
                instance_id,
                response.status_code,
            )
            return False
        except _HTTP_ERRORS as exc:
            logger.warning(
                "ensure_managed_instance_running %d failed: %s",
                instance_id,
                exc,
            )
            return False

    async def touch_managed_instance(self, instance_id: int) -> bool:
        if instance_id <= 0:
            return False
        try:
            client = await self._get_client()
            url = f"{self.aspnet_base_url}/api/managed-llm/instances/{instance_id}/touch"
            response = await client.post(url)
            if response.status_code in (200, 204):
                return True
            logger.debug(
                "touch_managed_instance %d: HTTP %d", instance_id, response.status_code
            )
            return False
        except _HTTP_ERRORS as exc:
            logger.debug("touch_managed_instance %d failed: %s", instance_id, exc)
            return False

    async def post_llm_request_logs(self, logs: list) -> bool:
        try:
            client = await self._get_client()
            payload: Dict[str, Any] = {"logs": []}
            for log in logs:
                payload["logs"].append(
                    log.to_dict() if hasattr(log, "to_dict") else log
                )
            url = f"{self.aspnet_base_url}/api/llmrequestlog/batch"
            response = await client.post(url, json=payload)
            if response.status_code in (200, 204):
                return True
            if response.status_code == 401:
                logger.error(
                    "UNAUTHORIZED posting LLM request logs to %s", url
                )
            else:
                logger.warning(
                    "Failed to post LLM request logs: HTTP %d",
                    response.status_code,
                )
            return False
        except _HTTP_ERRORS as e:
            logger.error("Exception posting LLM request logs: %s", e)
            return False

    async def post_llm_server_health_logs(self, logs: list) -> bool:
        try:
            client = await self._get_client()
            payload: Dict[str, Any] = {"logs": []}
            for log in logs:
                if hasattr(log, "to_dict"):
                    payload["logs"].append(log.to_dict())
                elif isinstance(log, dict):
                    payload["logs"].append({
                        "serverId": log.get("server_id"),
                        "healthStatus": log.get("health_status", 0),
                        "cpuPercent": log.get("cpu_percent"),
                        "memoryPercent": log.get("memory_percent"),
                        "gpuMemoryPercent": log.get("gpu_memory_percent"),
                        "queueDepth": log.get("queue_depth", 0),
                        "activeRequests": log.get("active_requests", 0),
                        "loadScore": log.get("load_score", 0.0),
                        "responseTimeMs": log.get("response_time_ms", 0.0),
                        "successRate": log.get("success_rate", 100.0),
                        "loadedModels": log.get("loaded_models", []),
                        "isModelLoading": log.get("is_model_loading", False),
                    })
            url = f"{self.aspnet_base_url}/api/llmrequestlog/health-logs/batch"
            response = await client.post(url, json=payload)
            if response.status_code in (200, 204):
                return True
            logger.warning(
                "Failed to post LLM server health logs: HTTP %d",
                response.status_code,
            )
            return False
        except _HTTP_ERRORS as e:
            logger.error("Exception posting LLM server health logs: %s", e)
            return False

    async def report_llm_usage(self, usage_data: Dict[str, Any]) -> bool:
        try:
            client = await self._get_client()
            response = await client.post(
                f"{self.aspnet_base_url}/api/llmprovider/usage",
                json=usage_data,
            )
            return response.status_code in (200, 201, 204)
        except _HTTP_ERRORS as e:
            logger.warning("Error reporting LLM usage: %s", e)
            return False

    async def report_llm_server_health(
        self, metrics_data: List[Dict[str, Any]]
    ) -> bool:
        try:
            client = await self._get_client()
            payload = []
            for metrics in metrics_data:
                response_time = max(0.0, metrics.get("response_time_ms", 0.0))
                avg_response_time = max(0.0, metrics.get("avg_response_time", 0.0))
                payload.append({
                    "ServerId": metrics.get("server_id"),
                    "Url": metrics.get("url", ""),
                    "IsReachable": metrics.get("is_reachable", False),
                    "ResponseTimeMs": response_time,
                    "CpuPercent": metrics.get("cpu_percent"),
                    "MemoryPercent": metrics.get("memory_percent"),
                    "GpuMemoryPercent": metrics.get("gpu_memory_percent"),
                    "ActiveRequests": metrics.get("active_requests", 0),
                    "QueueDepth": metrics.get("queue_depth", 0),
                    "LoadedModels": metrics.get("loaded_models", []),
                    "ModelLoading": metrics.get("model_loading", False),
                    "HealthStatus": metrics.get("health_status_value", 0),
                    "ConsecutiveFailures": metrics.get("consecutive_failures", 0),
                    "SuccessRate": metrics.get("success_rate", 1.0),
                    "AvgResponseTime": avg_response_time,
                    "LoadScore": metrics.get("load_score", 0.0),
                    "LastSuccess": metrics.get("last_success"),
                    "LastFailure": metrics.get("last_failure"),
                    "LastCheck": metrics.get("last_check"),
                    "DetectedContextWindow": metrics.get("detected_context_window"),
                    "ContextWindowSource": metrics.get("context_window_source"),
                    "ServerVersion": metrics.get("server_version"),
                    "ServerName": metrics.get("server_name"),
                    "Tags": metrics.get("tags", []),
                })
            response = await client.post(
                f"{self.aspnet_base_url}/api/llmserver/health", json=payload
            )
            return response.status_code in (200, 204)
        except _HTTP_ERRORS as e:
            logger.warning("Error reporting LLM server health: %s", e)
            return False
