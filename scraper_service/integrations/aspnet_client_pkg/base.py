"""Base + plumbing: circuit breaker, signing, _make_request, _execute_with_circuit_breaker."""
from __future__ import annotations

import asyncio
import base64
import hashlib
import hmac as hmac_mod
import json
import logging
import os
import random
import time
import traceback
from enum import Enum
from typing import Any, Dict, Optional, Union

import httpx

from constants.config_keys import ConfigKeys
from constants.http_headers import HttpHeaders
from utils.resilience import RequestContext

logger = logging.getLogger(__name__)


def _get_ssl_verify_setting() -> bool:
    """Return whether httpx should verify SSL certs based on environment."""
    environment = os.environ.get("ENVIRONMENT", "development").lower()
    is_development = environment in ("development", "dev", "local")
    if not is_development:
        return True
    ssl_verify_override = os.environ.get("SSL_VERIFY", "").lower()
    if ssl_verify_override in ("true", "1", "yes"):
        return True
    return False


def _coerce_run_id(run_id: Union[int, str]) -> int:
    """Coerce a run_id into an integer suitable for .NET APIs."""
    if isinstance(run_id, (int, str)) and str(run_id).isdigit():
        return int(run_id)
    return abs(hash(str(run_id))) % (10 ** 8)


class CircuitState(Enum):
    CLOSED = "closed"
    OPEN = "open"
    HALF_OPEN = "half_open"


class CircuitBreaker:
    """Simple per-client circuit breaker for ASP.NET HTTP calls."""

    def __init__(
        self,
        failure_threshold: int = 5,
        recovery_timeout: int = 60,
        success_threshold: int = 2,
    ) -> None:
        self.failure_threshold = failure_threshold
        self.recovery_timeout = recovery_timeout
        self.success_threshold = success_threshold
        self.failure_count = 0
        self.success_count = 0
        self.last_failure_time: Optional[float] = None
        self.state = CircuitState.CLOSED

    def record_success(self) -> None:
        if self.state == CircuitState.HALF_OPEN:
            self.success_count += 1
            if self.success_count >= self.success_threshold:
                self.state = CircuitState.CLOSED
                self.failure_count = 0
                self.success_count = 0
                logger.debug("Circuit breaker closed - service recovered")
        elif self.state == CircuitState.CLOSED:
            self.failure_count = max(0, self.failure_count - 1)

    def record_failure(self) -> None:
        self.failure_count += 1
        self.last_failure_time = time.time()
        self.success_count = 0
        if self.failure_count >= self.failure_threshold:
            self.state = CircuitState.OPEN
            logger.warning(
                "Circuit breaker opened - %d failures", self.failure_count
            )

    def can_attempt_request(self) -> bool:
        if self.state == CircuitState.CLOSED:
            return True
        if self.state == CircuitState.OPEN:
            if (
                self.last_failure_time
                and time.time() - self.last_failure_time > self.recovery_timeout
            ):
                self.state = CircuitState.HALF_OPEN
                self.success_count = 0
                logger.debug("Circuit breaker half-open - testing recovery")
                return True
            return False
        return True

    def get_status(self) -> Dict[str, Any]:
        return {
            "state": self.state.value,
            "failure_count": self.failure_count,
            "success_count": self.success_count,
            "last_failure_time": self.last_failure_time,
        }


from config import config


class _AspNetClientBase:
    """Init, request signing, low-level HTTP + retry plumbing."""

    def __init__(
        self,
        aspnet_base_url: Optional[str] = None,
        api_key: Optional[str] = None,
    ) -> None:
        self.aspnet_base_url = (
            aspnet_base_url or config.get(ConfigKeys.ASPNET_BASE_URL)
        ).rstrip("/")
        self.api_key = api_key or config.get(ConfigKeys.PYTHON_SCRAPER_API_KEY)
        self.signing_secret = os.environ.get("REQUEST_SIGNING_SECRET", "")
        self.client: Optional[httpx.AsyncClient] = None

        (
            cb_failure_threshold,
            cb_recovery_seconds,
            max_retries,
            base_retry_delay,
            max_retry_delay,
            request_timeout,
        ) = self._resolve_resilience_knobs()

        self.circuit_breaker = CircuitBreaker(
            failure_threshold=cb_failure_threshold,
            recovery_timeout=cb_recovery_seconds,
            success_threshold=2,
        )

        self.max_retries = max_retries
        self.retry_delay = 1
        self.base_retry_delay = base_retry_delay
        self.max_retry_delay = max_retry_delay

        self.connection_timeout = max(5.0, min(10.0, float(request_timeout) / 6.0))
        self.read_timeout = float(request_timeout)
        self.pool_timeout = max(2.0, min(5.0, float(request_timeout) / 12.0))

        self.metrics: Dict[str, Any] = {
            "total_requests": 0,
            "successful_requests": 0,
            "failed_requests": 0,
            "retried_requests": 0,
            "connection_errors": 0,
            "validation_errors": 0,
        }

        logger.debug("AspNetHttpClient initialized: %s", self.aspnet_base_url)
        if not self.api_key:
            logger.error(
                "No API key configured for ASP.NET HTTP client! Check "
                "PYTHON_SCRAPER_API_KEY environment variable."
            )

    @staticmethod
    def _resolve_resilience_knobs() -> tuple[int, int, int, int, int, int]:
        try:
            from config import get_config
            cfg = get_config()
            r = cfg.resilience
            return (
                int(r.circuit_breaker_failure_threshold),
                int(r.circuit_breaker_duration_seconds),
                int(r.python_scraper_max_retries),
                int(r.python_scraper_base_delay),
                int(r.python_scraper_max_delay),
                int(r.python_scraper_timeout),
            )
        except (ImportError, AttributeError, KeyError, ValueError) as exc:
            logger.debug(
                "Resilience config unavailable, using defaults: %s", exc
            )
            return (5, 60, 3, 2, 60, 30)

    # ── Request signing ────────────────────────────────────────────

    async def _sign_request(self, request: httpx.Request) -> None:
        timestamp = str(int(time.time()))
        body_str = request.content.decode("utf-8") if request.content else ""
        sign_path = request.url.raw_path.decode("utf-8")
        signature = self._compute_signature(
            request.method, sign_path, body_str, timestamp
        )
        request.headers["X-Signature"] = signature
        request.headers["X-Timestamp"] = timestamp

    def _compute_signature(
        self, method: str, path: str, body: str, timestamp: str
    ) -> str:
        payload = f"{method.upper()}\n{path}\n{timestamp}\n{body}"
        signature_bytes = hmac_mod.new(
            self.signing_secret.encode("utf-8"),
            payload.encode("utf-8"),
            hashlib.sha256,
        ).digest()
        return base64.b64encode(signature_bytes).decode("utf-8")

    # ── Client + make_request plumbing ─────────────────────────────

    async def _get_client(self) -> httpx.AsyncClient:
        if self.client is None:
            timeout_config = httpx.Timeout(
                connect=self.connection_timeout,
                read=self.read_timeout,
                write=self.connection_timeout,
                pool=self.pool_timeout,
            )
            limits = httpx.Limits(
                max_keepalive_connections=20,
                max_connections=100,
                keepalive_expiry=30.0,
            )
            ssl_verify = _get_ssl_verify_setting()
            try:
                import h2  # noqa: F401

                _http2_enabled = True
            except ImportError:
                _http2_enabled = False

            self.client = httpx.AsyncClient(
                verify=ssl_verify,
                timeout=timeout_config,
                limits=limits,
                headers={
                    HttpHeaders.API_KEY: self.api_key,
                    HttpHeaders.ACCEPT_ENCODING: "gzip",
                    HttpHeaders.USER_AGENT: "SailNexus-Python-Scraper/1.0",
                    HttpHeaders.ACCEPT: "application/json",
                },
                http2=_http2_enabled,
                event_hooks=(
                    {"request": [self._sign_request]}
                    if self.signing_secret
                    else {}
                ),
            )
            logger.info(
                "HTTP client created",
                extra={
                    "connection_timeout": self.connection_timeout,
                    "read_timeout": self.read_timeout,
                    "max_connections": 100,
                    "ssl_verify": ssl_verify,
                },
            )
        return self.client

    async def _make_request(
        self, method: str, path: str, **kwargs: Any
    ) -> httpx.Response:
        """Low-level request with circuit breaker + HMAC signing."""
        if not self.circuit_breaker.can_attempt_request():
            raise ConnectionError(
                f"Circuit breaker open - skipping {method} {path}"
            )

        client = await self._get_client()
        url = f"{self.aspnet_base_url}{path}"

        correlation_id = RequestContext.get_correlation_id()
        request_headers = kwargs.pop("headers", {})
        request_headers["X-Correlation-ID"] = correlation_id

        if self.signing_secret and "json" in kwargs:
            body_str = json.dumps(kwargs.pop("json"), separators=(",", ":"))
            kwargs["content"] = body_str.encode("utf-8")
            request_headers[HttpHeaders.CONTENT_TYPE] = "application/json"

        try:
            response = await client.request(
                method, url, headers=request_headers, **kwargs
            )
            self.circuit_breaker.record_success()
            return response
        except httpx.ConnectError as e:
            self.circuit_breaker.record_failure()
            logger.error("Connection error: %s %s: %s", method, path, e)
            raise
        except httpx.TimeoutException as e:
            self.circuit_breaker.record_failure()
            logger.error("Timeout: %s %s: %s", method, path, e)
            raise
        except httpx.HTTPStatusError as e:
            self.circuit_breaker.record_failure()
            logger.error("HTTP error: %s %s: %s", method, path, e)
            raise

    async def _execute_with_circuit_breaker(self, func, *args, **kwargs):
        """Run ``func`` with circuit breaker + exponential-backoff retry."""
        if not self.circuit_breaker.can_attempt_request():
            logger.warning(
                "Circuit breaker is open - skipping request to %s",
                self.aspnet_base_url,
            )
            return None

        self.metrics["total_requests"] += 1

        for attempt in range(self.max_retries):
            try:
                result = await func(*args, **kwargs)
                self.circuit_breaker.record_success()
                self.metrics["successful_requests"] += 1
                return result
            except httpx.ConnectError as e:
                self.circuit_breaker.record_failure()
                self.metrics["connection_errors"] += 1
                if attempt < self.max_retries - 1:
                    base_delay = self.retry_delay * (2 ** attempt)
                    jitter = random.uniform(0, base_delay * 0.3)
                    delay = min(base_delay + jitter, self.max_retry_delay)
                    logger.warning(
                        "Connection error (attempt %d/%d), retrying in %.2fs: %s",
                        attempt + 1, self.max_retries, delay, e,
                    )
                    await asyncio.sleep(delay)
                else:
                    logger.error(
                        "Connection failed after %d attempts: %s",
                        self.max_retries, e,
                    )
                    self.metrics["failed_requests"] += 1
                    return None
            except httpx.TimeoutException as e:
                self.circuit_breaker.record_failure()
                if attempt < self.max_retries - 1:
                    base_delay = self.retry_delay * (2 ** attempt)
                    jitter = random.uniform(0, base_delay * 0.3)
                    delay = min(base_delay + jitter, self.max_retry_delay)
                    logger.warning(
                        "Timeout (attempt %d/%d), retrying in %.2fs: %s",
                        attempt + 1, self.max_retries, delay, e,
                    )
                    await asyncio.sleep(delay)
                else:
                    logger.error("Timeout after %d attempts: %s", self.max_retries, e)
                    self.metrics["failed_requests"] += 1
                    return None
            except httpx.HTTPStatusError as e:
                status_code = e.response.status_code
                if status_code >= 500 and attempt < self.max_retries - 1:
                    self.circuit_breaker.record_failure()
                    base_delay = self.retry_delay * (2 ** attempt)
                    jitter = random.uniform(0, base_delay * 0.3)
                    delay = min(base_delay + jitter, self.max_retry_delay)
                    logger.warning(
                        "Server error %d (attempt %d/%d), retrying in %.2fs",
                        status_code, attempt + 1, self.max_retries, delay,
                    )
                    await asyncio.sleep(delay)
                else:
                    logger.error(
                        "HTTP %d after %d attempts", status_code, attempt + 1
                    )
                    self.metrics["failed_requests"] += 1
                    return None
            except Exception as e:  # noqa: BLE001 — top-level retry boundary
                self.circuit_breaker.record_failure()
                logger.exception(
                    "Unexpected error: %s\n%s",
                    e,
                    traceback.format_exc()[:500],
                )
                if attempt == self.max_retries - 1:
                    self.metrics["failed_requests"] += 1
                    return None

        return None
