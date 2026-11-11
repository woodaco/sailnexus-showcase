"""
Tests for :mod:`streams.enrichment_stream_consumer`.

Uses fakeredis to exercise the real XREADGROUP / XADD / XACK paths. We
mock :func:`services.enrichment_service.handle` — the outcome-mapping is
already covered in ``test_enrichment_service.py``.
"""
from __future__ import annotations

import asyncio
import os
import sys
from typing import Any, Dict, List
from unittest.mock import AsyncMock, patch

import fakeredis.aioredis
import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
os.environ["PYTHON_TEST_MODE"] = "true"

from models.enrichment_dtos import (  # noqa: E402
    EnrichmentOutcome,
    EnrichmentRequestPayload,
    EnrichmentResultPayload,
    EnrichmentScope,
)
from streams import enrichment_stream_consumer  # noqa: E402
from streams.enrichment_stream_consumer import (  # noqa: E402
    DLQ_STREAM,
    PYTHON_CONSUMER_GROUP,
    REQUESTS_STREAM,
    RESULTS_STREAM,
    run,
)

# fakeredis's async simulation deadlocks on XREADGROUP with a non-zero
# `block` value (it shares the event loop with the producer). Drop the
# block window to a small value so the consumer loop polls instead.
enrichment_stream_consumer._BLOCK_MS = 0


def _build_request(correlation_id: str = "b" * 32, job_id: int = 7) -> EnrichmentRequestPayload:
    return EnrichmentRequestPayload(
        correlation_id=correlation_id,
        job_id=job_id,
        scope=EnrichmentScope.Listing,
        make="Catalina",
        model="27",
        year=1985,
        capture_dom=False,
    )


async def _drain(
    redis: Any,
    shutdown: asyncio.Event,
    handle_mock: AsyncMock,
    *,
    expected_messages: int,
    timeout: float = 5.0,
) -> None:
    """Start the consumer, wait for N handler invocations, then stop."""
    task = asyncio.create_task(run(redis, shutdown))

    async def _wait_for_handled() -> None:
        while handle_mock.await_count < expected_messages:
            await asyncio.sleep(0.02)

    try:
        await asyncio.wait_for(_wait_for_handled(), timeout=timeout)
    finally:
        shutdown.set()
        await asyncio.wait_for(task, timeout=5.0)


def _decode_fields(fields: Dict[Any, Any]) -> Dict[str, str]:
    out: Dict[str, str] = {}
    for k, v in fields.items():
        key = k.decode() if isinstance(k, bytes) else str(k)
        val = v.decode() if isinstance(v, bytes) else str(v)
        out[key] = val
    return out


async def _read_stream(redis: Any, stream: str) -> List[Dict[str, str]]:
    entries = await redis.xrange(stream, min="-", max="+")
    return [_decode_fields(fields) for _mid, fields in entries]


@pytest.fixture
async def redis_client() -> Any:
    client = fakeredis.aioredis.FakeRedis()
    # Pre-create the consumer group so _ensure_group() returns immediately
    # on BUSYGROUP instead of doing a slow `xgroup_create(mkstream=True)`
    # that starves the event loop under xdist load. Without this the
    # enrichment stream tests hang in _drain's 5s window when the machine
    # is hot from a preceding gate (the battery observed a 21s group_created
    # under 4-worker contention -> TimeoutError).
    try:
        await client.xgroup_create(
            name=REQUESTS_STREAM,
            groupname=PYTHON_CONSUMER_GROUP,
            id="0",
            mkstream=True,
        )
    except Exception:  # BUSYGROUP or any other — safe to ignore
        pass
    try:
        yield client
    finally:
        await client.aclose()


@pytest.mark.asyncio
async def test_happy_path_publishes_result_and_acks(redis_client: Any) -> None:
    req = _build_request()
    await redis_client.xadd(
        REQUESTS_STREAM, {"payload": req.model_dump_json(by_alias=True)}
    )

    result = EnrichmentResultPayload(
        correlation_id=req.correlation_id,
        job_id=req.job_id,
        outcome=EnrichmentOutcome.Success,
        matches=[],
        failure_reason=None,
    )
    handle_mock = AsyncMock(return_value=result)
    shutdown = asyncio.Event()

    with patch("streams.enrichment_stream_consumer.handle", new=handle_mock):
        await _drain(redis_client, shutdown, handle_mock, expected_messages=1)

    results = await _read_stream(redis_client, RESULTS_STREAM)
    assert len(results) == 1
    assert req.correlation_id in results[0]["payload"]

    # Pending entries list should be empty — message was acked.
    pending = await redis_client.xpending(REQUESTS_STREAM, PYTHON_CONSUMER_GROUP)
    assert pending["pending"] == 0


@pytest.mark.asyncio
async def test_handler_exception_publishes_error_result_and_acks(
    redis_client: Any,
) -> None:
    req = _build_request()
    await redis_client.xadd(
        REQUESTS_STREAM, {"payload": req.model_dump_json(by_alias=True)}
    )

    handle_mock = AsyncMock(side_effect=RuntimeError("sailboatdata on fire"))
    shutdown = asyncio.Event()

    with patch("streams.enrichment_stream_consumer.handle", new=handle_mock):
        await _drain(redis_client, shutdown, handle_mock, expected_messages=1)

    results = await _read_stream(redis_client, RESULTS_STREAM)
    assert len(results) == 1
    payload = results[0]["payload"]
    assert req.correlation_id in payload
    # Outcome enum serialized as int 3 == Error
    assert '"outcome":3' in payload.replace(" ", "")
    assert "sailboatdata on fire" in payload

    pending = await redis_client.xpending(REQUESTS_STREAM, PYTHON_CONSUMER_GROUP)
    assert pending["pending"] == 0


@pytest.mark.asyncio
async def test_malformed_payload_goes_to_dlq_and_is_acked(redis_client: Any) -> None:
    await redis_client.xadd(
        REQUESTS_STREAM, {"payload": "{not valid json"}
    )

    handle_mock = AsyncMock()  # must NOT be called
    shutdown = asyncio.Event()

    async def _run_briefly() -> None:
        task = asyncio.create_task(run(redis_client, shutdown))
        # Wait for the DLQ to receive an entry.
        for _ in range(200):
            dlq = await redis_client.xlen(DLQ_STREAM)
            if dlq >= 1:
                break
            await asyncio.sleep(0.02)
        shutdown.set()
        await asyncio.wait_for(task, timeout=5.0)

    with patch("streams.enrichment_stream_consumer.handle", new=handle_mock):
        await _run_briefly()

    handle_mock.assert_not_awaited()
    dlq_entries = await _read_stream(redis_client, DLQ_STREAM)
    assert len(dlq_entries) == 1
    assert dlq_entries[0]["payload"] == "{not valid json"
    assert "validation" in dlq_entries[0]["reason"].lower()

    pending = await redis_client.xpending(REQUESTS_STREAM, PYTHON_CONSUMER_GROUP)
    assert pending["pending"] == 0


@pytest.mark.asyncio
async def test_graceful_shutdown_without_messages(redis_client: Any) -> None:
    shutdown = asyncio.Event()
    task = asyncio.create_task(run(redis_client, shutdown))
    # Give the loop a chance to enter XREADGROUP with block=2000.
    await asyncio.sleep(0.1)
    shutdown.set()
    await asyncio.wait_for(task, timeout=5.0)
    assert task.done()
    assert task.exception() is None
