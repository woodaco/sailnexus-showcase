"""
LLM Request Logger

Buffers and batches request/response logs for efficient transmission to ASP.NET backend.
Provides observability into all LLM operations.

Features:
- Circuit breaker pattern to handle backend unavailability gracefully
- Exponential backoff when backend is down
- Reduced log spam - only logs state changes
- Automatic recovery when backend comes back online
"""

import asyncio
import logging
import uuid
from dataclasses import dataclass, field
from datetime import datetime, timezone
from enum import Enum
from typing import List, Optional

logger = logging.getLogger(__name__)


class BackendState(Enum):
    """State of the ASP.NET backend connection"""
    UNKNOWN = "unknown"
    AVAILABLE = "available"
    UNAVAILABLE = "unavailable"


@dataclass
class LlmRequestLogEntry:
    """Represents a single LLM request/response log entry"""

    request_id: str
    server_id: Optional[int]
    server_url: str
    server_name: Optional[str]
    model: str
    operation_type: str  # generate, chat, extract, analyze, warmup, keep_alive

    # Request content
    prompt: Optional[str] = None
    system_prompt: Optional[str] = None

    # Model parameters
    temperature: Optional[float] = None
    top_k: Optional[int] = None
    top_p: Optional[float] = None
    max_tokens: Optional[int] = None
    context_window_size: Optional[int] = None

    # Response content
    response: Optional[str] = None

    # Token metrics
    prompt_tokens: Optional[int] = None
    completion_tokens: Optional[int] = None
    thinking_tokens: Optional[int] = None
    output_tokens: Optional[int] = None

    # Timing metrics (in milliseconds)
    queue_wait_ms: Optional[float] = None
    generation_ms: Optional[float] = None
    total_duration_ms: Optional[float] = None
    llm_total_duration_ns: Optional[int] = None

    # Status
    success: bool = False
    error_message: Optional[str] = None
    error_code: Optional[str] = None

    # Retry info
    retry_attempt: int = 1
    tried_servers: List[str] = field(default_factory=list)

    # Timestamp
    timestamp: datetime = field(default_factory=datetime.utcnow)

    # Timeout diagnostics - provides detailed info when errors occur
    timeout_phase: Optional[str] = None  # connect, read, write, pool, unknown
    elapsed_before_timeout_ms: Optional[float] = None  # how long until timeout
    configured_timeout_ms: Optional[float] = None  # what was the timeout setting
    model_loading_status: Optional[str] = None  # unknown, loading, loaded, not_found
    server_state: Optional[str] = None  # JSON string of what server was doing (from /api/ps)
    prompt_size_chars: Optional[int] = None  # size of prompt in characters
    error_details: Optional[str] = None  # additional diagnostic details

    def to_dict(self) -> dict:
        """Convert to dictionary for JSON serialization"""
        return {
            "requestId": self.request_id,
            "serverId": self.server_id,
            "serverUrl": self.server_url,
            "serverName": self.server_name,
            "model": self.model,
            "operationType": self.operation_type,
            "prompt": self.prompt,
            "systemPrompt": self.system_prompt,
            "temperature": self.temperature,
            "topK": self.top_k,
            "topP": self.top_p,
            "maxTokens": self.max_tokens,
            "contextWindowSize": self.context_window_size,
            "response": self.response,
            "promptTokens": self.prompt_tokens,
            "completionTokens": self.completion_tokens,
            "thinkingTokens": self.thinking_tokens,
            "outputTokens": self.output_tokens,
            "queueWaitMs": self.queue_wait_ms,
            "generationMs": self.generation_ms,
            "totalDurationMs": self.total_duration_ms,
            "llmTotalDurationNs": self.llm_total_duration_ns,
            "success": self.success,
            "errorMessage": self.error_message,
            "errorCode": self.error_code,
            "retryAttempt": self.retry_attempt,
            "triedServers": self.tried_servers,
            "timestamp": self.timestamp.isoformat() if self.timestamp else None,
            # Timeout diagnostics
            "timeoutPhase": self.timeout_phase,
            "elapsedBeforeTimeoutMs": self.elapsed_before_timeout_ms,
            "configuredTimeoutMs": self.configured_timeout_ms,
            "modelLoadingStatus": self.model_loading_status,
            "serverState": self.server_state,
            "promptSizeChars": self.prompt_size_chars,
            "errorDetails": self.error_details
        }


class LlmRequestLogger:
    """
    Buffers and batches LLM request/response logs for efficient transmission.

    Features:
    - Buffers logs in memory to reduce API calls
    - Flushes automatically when buffer reaches batch_size
    - Periodic flush to ensure logs are sent even with low traffic
    - Circuit breaker pattern - stops trying after consecutive failures
    - Exponential backoff when backend is unavailable
    - Reduced log spam - only logs state changes
    - Thread-safe with asyncio lock
    """

    # Circuit breaker settings
    CIRCUIT_BREAKER_THRESHOLD = 3  # Consecutive failures before opening circuit
    CIRCUIT_BREAKER_RESET_TIMEOUT = 60.0  # Seconds before trying again after circuit opens
    MAX_BACKOFF_INTERVAL = 300.0  # Maximum backoff interval (5 minutes)
    BACKOFF_MULTIPLIER = 2.0  # Exponential backoff multiplier

    def __init__(
        self,
        aspnet_client: "AspNetClient",
        batch_size: int = 50,
        flush_interval_seconds: float = 10.0,
        max_buffer_size: int = 1000,
        enabled: bool = True
    ):
        """
        Initialize the request logger.

        Args:
        aspnet_client: Client for communicating with ASP.NET backend
        batch_size: Number of logs to buffer before auto-flushing
        flush_interval_seconds: Seconds between periodic flushes
        max_buffer_size: Maximum buffer size before forced flush
        enabled: Whether logging is enabled
        """
        self._aspnet_client = aspnet_client
        self._batch_size = batch_size
        self._base_flush_interval = flush_interval_seconds
        self._current_flush_interval = flush_interval_seconds
        self._max_buffer_size = max_buffer_size
        self._enabled = enabled

        self._buffer: List[LlmRequestLogEntry] = []
        self._lock = asyncio.Lock()
        self._flush_task: Optional[asyncio.Task] = None
        self._running = False

        # Circuit breaker state
        self._backend_state = BackendState.UNKNOWN
        self._consecutive_failures = 0
        self._circuit_open_since: Optional[datetime] = None
        self._last_state_change: Optional[datetime] = None

        # Statistics
        self._total_logged = 0
        self._total_sent = 0
        self._total_dropped = 0
        self._flush_errors = 0
        self._successful_flushes = 0

        logger.info(
            f"LlmRequestLogger initialized: batch_size={batch_size}, "
            f"flush_interval={flush_interval_seconds}s, max_buffer={max_buffer_size}, enabled={enabled}"
        )

    @property
    def enabled(self) -> bool:
        return self._enabled

    @enabled.setter
    def enabled(self, value: bool):
        self._enabled = value
        logger.info(f"LlmRequestLogger enabled: {value}")

    @property
    def buffer_size(self) -> int:
        return len(self._buffer)

    @property
    def backend_available(self) -> bool:
        """Check if backend is considered available"""
        if self._backend_state == BackendState.UNAVAILABLE:
            # Check if circuit breaker reset timeout has elapsed
            if self._circuit_open_since:
                elapsed = (datetime.now(timezone.utc) - self._circuit_open_since).total_seconds()
                return elapsed >= self.CIRCUIT_BREAKER_RESET_TIMEOUT
            return False
        return True

    @property
    def stats(self) -> dict:
        """Get logger statistics"""
        return {
            "enabled": self._enabled,
            "running": self._running,
            "buffer_size": len(self._buffer),
            "total_logged": self._total_logged,
            "total_sent": self._total_sent,
            "total_dropped": self._total_dropped,
            "flush_errors": self._flush_errors,
            "successful_flushes": self._successful_flushes,
            "backend_state": self._backend_state.value,
            "consecutive_failures": self._consecutive_failures,
            "current_flush_interval": self._current_flush_interval
        }

    def _set_backend_state(self, new_state: BackendState) -> None:
        """Update backend state and log only on changes"""
        if self._backend_state != new_state:
            old_state = self._backend_state
            self._backend_state = new_state
            self._last_state_change = datetime.now(timezone.utc)

            if new_state == BackendState.AVAILABLE:
                logger.info(
                    f"✅ ASP.NET backend is now AVAILABLE (was {old_state.value}). "
                    f"Buffer has {len(self._buffer)} pending logs."
                )
                # Reset backoff interval
                self._current_flush_interval = self._base_flush_interval
                self._circuit_open_since = None
            elif new_state == BackendState.UNAVAILABLE:
                logger.warning(
                    f"⚠️ ASP.NET backend is now UNAVAILABLE after {self._consecutive_failures} consecutive failures. "
                    f"Will retry in {self.CIRCUIT_BREAKER_RESET_TIMEOUT}s. Buffer has {len(self._buffer)} logs."
                )
                self._circuit_open_since = datetime.now(timezone.utc)

    def _record_success(self) -> None:
        """Record a successful flush"""
        self._consecutive_failures = 0
        self._successful_flushes += 1
        self._set_backend_state(BackendState.AVAILABLE)

    def _record_failure(self) -> None:
        """Record a failed flush"""
        self._consecutive_failures += 1
        self._flush_errors += 1

        if self._consecutive_failures >= self.CIRCUIT_BREAKER_THRESHOLD:
            self._set_backend_state(BackendState.UNAVAILABLE)
            # Apply exponential backoff
            self._current_flush_interval = min(
                self._current_flush_interval * self.BACKOFF_MULTIPLIER,
                self.MAX_BACKOFF_INTERVAL
            )

    async def log_request(self, entry: LlmRequestLogEntry) -> None:
        """
        Add a log entry to the buffer.

        Args:
        entry: The log entry to add
        """
        if not self._enabled:
            return

        async with self._lock:
            self._buffer.append(entry)
            self._total_logged += 1

            # Auto-flush if buffer is full and backend is available
            if len(self._buffer) >= self._batch_size and self.backend_available:
                await self._flush_internal()
            # Handle buffer overflow - drop oldest logs
            elif len(self._buffer) > self._max_buffer_size:
                dropped = len(self._buffer) - self._max_buffer_size
                self._buffer = self._buffer[-self._max_buffer_size:]
                self._total_dropped += dropped
                # Only log occasionally to avoid spam
                if self._total_dropped % 100 == dropped:
                    logger.warning(
                        f"Buffer overflow: dropped {dropped} oldest logs (total dropped: {self._total_dropped}). "
                        f"Backend state: {self._backend_state.value}"
                    )

    async def log_request_simple(
        self,
        request_id: str,
        server_id: Optional[int],
        server_url: str,
        model: str,
        operation_type: str,
        prompt: Optional[str] = None,
        system_prompt: Optional[str] = None,
        response: Optional[str] = None,
        prompt_tokens: Optional[int] = None,
        completion_tokens: Optional[int] = None,
        thinking_tokens: Optional[int] = None,
        output_tokens: Optional[int] = None,
        queue_wait_ms: Optional[float] = None,
        generation_ms: Optional[float] = None,
        total_duration_ms: Optional[float] = None,
        success: bool = True,
        error_message: Optional[str] = None,
        error_code: Optional[str] = None,
        retry_attempt: int = 1,
        tried_servers: Optional[List[str]] = None,
        temperature: Optional[float] = None,
        top_k: Optional[int] = None,
        top_p: Optional[float] = None,
        max_tokens: Optional[int] = None,
        llm_total_duration_ns: Optional[int] = None,
        server_name: Optional[str] = None,
        context_window_size: Optional[int] = None,
        # Timeout diagnostics
        timeout_phase: Optional[str] = None,
        elapsed_before_timeout_ms: Optional[float] = None,
        configured_timeout_ms: Optional[float] = None,
        model_loading_status: Optional[str] = None,
        server_state: Optional[str] = None,
        prompt_size_chars: Optional[int] = None,
        error_details: Optional[str] = None,
        # Router-level observability (populated by LoggingMiddleware when
        # available; callers may set directly when they bypass middleware).
        chosen_workers: Optional[List[int]] = None,
        total_attempts: Optional[int] = None,
        failover_count: Optional[int] = None,
        router_outcome: Optional[str] = None,
    ) -> None:
        """
        Convenience method to log a request with individual parameters.
        """
        # Fold router fields into the existing shape: ``tried_servers``
        # becomes a string list of server IDs; ``retry_attempt`` records
        # the total number of worker attempts; the raw metadata lives in
        # ``error_details`` when present so dashboards can see it without
        # a schema migration.
        if chosen_workers is not None:
            tried_servers = [str(s) for s in chosen_workers]
        if total_attempts is not None and total_attempts > 0:
            retry_attempt = total_attempts
        if (failover_count is not None or router_outcome is not None) and not error_details:
            bits = []
            if router_outcome:
                bits.append(f"outcome={router_outcome}")
            if failover_count is not None:
                bits.append(f"failover_count={failover_count}")
            if bits:
                error_details = "; ".join(bits)
        entry = LlmRequestLogEntry(
            request_id=request_id,
            server_id=server_id,
            server_url=server_url,
            server_name=server_name,
            model=model,
            operation_type=operation_type,
            prompt=prompt,
            system_prompt=system_prompt,
            response=response,
            prompt_tokens=prompt_tokens,
            completion_tokens=completion_tokens,
            thinking_tokens=thinking_tokens,
            output_tokens=output_tokens,
            queue_wait_ms=queue_wait_ms,
            generation_ms=generation_ms,
            total_duration_ms=total_duration_ms,
            llm_total_duration_ns=llm_total_duration_ns,
            success=success,
            error_message=error_message,
            error_code=error_code,
            retry_attempt=retry_attempt,
            tried_servers=tried_servers or [],
            temperature=temperature,
            top_k=top_k,
            top_p=top_p,
            max_tokens=max_tokens,
            context_window_size=context_window_size,
            timeout_phase=timeout_phase,
            elapsed_before_timeout_ms=elapsed_before_timeout_ms,
            configured_timeout_ms=configured_timeout_ms,
            model_loading_status=model_loading_status,
            server_state=server_state,
            prompt_size_chars=prompt_size_chars,
            error_details=error_details
        )
        await self.log_request(entry)

    async def flush(self) -> int:
        """
        Manually flush the buffer.

        Returns:
        Number of logs sent
        """
        async with self._lock:
            return await self._flush_internal()

    async def _flush_internal(self) -> int:
        """
        Internal flush method (must be called with lock held).

        Returns:
        Number of logs sent
        """
        if not self._buffer:
            return 0

        # Check circuit breaker
        if not self.backend_available:
            # Circuit is open, skip this flush
            return 0

        logs_to_send = self._buffer.copy()
        self._buffer.clear()

        try:
            success = await self._aspnet_client.post_llm_request_logs(logs_to_send)
            if success:
                self._total_sent += len(logs_to_send)
                self._record_success()
                logger.info(
                    f"✅ Flushed {len(logs_to_send)} LLM request logs to backend "
                    f"(total sent: {self._total_sent})"
                )
                return len(logs_to_send)
            else:
                # POST returned False (e.g., 401 Unauthorized, 500 error)
                # Put logs back in buffer
                self._buffer = logs_to_send + self._buffer
                self._record_failure()

                # Trim buffer if too large
                if len(self._buffer) > self._max_buffer_size:
                    dropped = len(self._buffer) - self._max_buffer_size
                    self._buffer = self._buffer[-self._max_buffer_size:]
                    self._total_dropped += dropped

                return 0

        except Exception as e:
            # Put logs back in buffer on failure
            self._buffer = logs_to_send + self._buffer
            self._record_failure()

            # Trim buffer if too large
            if len(self._buffer) > self._max_buffer_size:
                dropped = len(self._buffer) - self._max_buffer_size
                self._buffer = self._buffer[-self._max_buffer_size:]
                self._total_dropped += dropped

            # Only log the exception if this is the first failure or state just changed
            if self._consecutive_failures <= 1:
                logger.error(f" Failed to flush LLM request logs: {e}")

            return 0

    async def start_flush_loop(self) -> None:
        """Start the periodic flush loop."""
        if self._running:
            logger.warning("Flush loop already running")
            return

        self._running = True
        self._flush_task = asyncio.create_task(self._flush_loop())
        logger.info("LlmRequestLogger flush loop started")

    async def stop_flush_loop(self) -> None:
        """Stop the periodic flush loop and flush remaining logs."""
        self._running = False

        if self._flush_task:
            self._flush_task.cancel()
            try:
                await self._flush_task
            except asyncio.CancelledError:
                pass
            self._flush_task = None

        # Final flush attempt
        if self._buffer:
            logger.info(f"Attempting final flush of {len(self._buffer)} logs...")
            await self.flush()

        logger.info(
            f"LlmRequestLogger stopped. Stats: sent={self._total_sent}, "
            f"dropped={self._total_dropped}, errors={self._flush_errors}"
        )

    async def _flush_loop(self) -> None:
        """Periodic flush loop with adaptive interval based on backend availability."""
        while self._running:
            try:
                # Use current (possibly backed-off) interval
                await asyncio.sleep(self._current_flush_interval)

                if not self._buffer:
                    continue

                # Check if circuit breaker allows us to try
                if self.backend_available:
                    async with self._lock:
                        sent = await self._flush_internal()
                        if sent > 0 and self._current_flush_interval != self._base_flush_interval:
                            # Reset to base interval after successful flush
                            logger.info(
                                f"Resetting flush interval from {self._current_flush_interval}s "
                                f"to {self._base_flush_interval}s after successful flush"
                            )
                            self._current_flush_interval = self._base_flush_interval
                else:
                    # Backend unavailable, check if we should reset circuit breaker
                    if self._circuit_open_since:
                        elapsed = (datetime.now(timezone.utc) - self._circuit_open_since).total_seconds()
                        if elapsed >= self.CIRCUIT_BREAKER_RESET_TIMEOUT:
                            logger.info(
                                f"Circuit breaker timeout elapsed ({elapsed:.1f}s), "
                                f"attempting to reconnect to backend..."
                            )
                            # Allow one retry
                            self._backend_state = BackendState.UNKNOWN
                            async with self._lock:
                                await self._flush_internal()

            except asyncio.CancelledError:
                break
            except Exception as e:
                logger.error(f"Error in flush loop: {e}")


def generate_request_id() -> str:
    """Generate a unique request ID."""
    return str(uuid.uuid4())


# ── Module-level singleton ────────────────────────────────────────────
# Callers (transport middleware, api/llm_endpoints.py) import
# ``get_llm_request_logger`` and expect to get the *same* instance the
# main process initialized during lifespan. Without this singleton,
# every caller ends up with ``None`` and LLM observability is silently
# disabled — the symptom is an empty "LLM Request Logs" panel in the
# admin UI despite the middleware firing for every call.

_singleton: Optional["LlmRequestLogger"] = None


def get_llm_request_logger() -> Optional["LlmRequestLogger"]:
    """Return the process-wide logger, or ``None`` if not yet set.

    Middleware should call this lazily on each request so it picks up
    the instance once lifespan finishes initializing it — lifespan
    order is: build transport → construct logger → ``set_llm_request_logger``.
    """
    return _singleton


def set_llm_request_logger(inst: Optional["LlmRequestLogger"]) -> None:
    """Install (or clear) the process-wide logger singleton.

    Called once during FastAPI lifespan startup and once during
    shutdown (with ``None``). Subprocesses (extract_fixtures.py) call
    this too so their own middleware sees a real logger.
    """
    global _singleton
    _singleton = inst
