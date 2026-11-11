"""Lifecycle (close), metrics, circuit-breaker status, health check."""
from __future__ import annotations

import logging
from typing import Any, Dict

import httpx

logger = logging.getLogger(__name__)


class _MonitoringMixin:
    async def close(self) -> None:
        try:
            if self.client:
                await self.client.aclose()
                self.client = None
            logger.info(
                "AspNetHttpClient closed",
                extra={
                    "final_metrics": self.metrics,
                    "circuit_breaker_state": self.circuit_breaker.state.value,
                },
            )
        except (httpx.HTTPError, OSError, RuntimeError) as e:
            logger.error("Error during AspNetHttpClient close: %s", e)

    def get_metrics(self) -> Dict[str, Any]:
        return {
            **self.metrics,
            "circuit_breaker": self.circuit_breaker.get_status(),
            "client_connected": self.client is not None,
        }

    def get_circuit_breaker_status(self) -> Dict[str, Any]:
        return self.circuit_breaker.get_status()

    async def health_check(self) -> Dict[str, Any]:
        try:
            if not self.circuit_breaker.can_attempt_request():
                return {
                    "healthy": False,
                    "reason": "circuit_breaker_open",
                    "circuit_breaker_state": self.circuit_breaker.state.value,
                }
            client = await self._get_client()
            try:
                from config.service_timeouts import get_service_timeouts

                response = await client.get(
                    f"{self.aspnet_base_url}/health",
                    timeout=get_service_timeouts().short_probe_seconds,
                )
                healthy = response.status_code == 200
            except httpx.HTTPStatusError as e:
                healthy = e.response.status_code == 404
            return {
                "healthy": healthy,
                "metrics": self.get_metrics(),
                "base_url": self.aspnet_base_url,
                "api_key_configured": bool(self.api_key),
            }
        except (httpx.HTTPError, OSError, AttributeError) as e:
            return {
                "healthy": False,
                "reason": str(e),
                "error_type": type(e).__name__,
            }
