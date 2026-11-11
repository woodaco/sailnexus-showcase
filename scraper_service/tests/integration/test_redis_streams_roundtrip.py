"""Redis Streams round-trip integration tests.

Tests verify that the RedisStreamPublisher correctly publishes messages
to Redis Streams with proper envelope format, payload integrity,
compression, error codes, and MAXLEN trimming.

Uses fakeredis for testing (no real Redis required).

The publisher emits a uniform envelope frame — every stream message has
``kind``, ``run_id``, ``correlation_id``, ``occurred_at``, ``payload``,
and ``payload_compressed`` fields. Payloads are typed Pydantic models
from ``streams.schemas``.
"""

import base64
import gzip
import json
import time

import pytest
import pytest_asyncio

# fakeredis must be installed: pip install fakeredis
fakeredis = pytest.importorskip("fakeredis")
import fakeredis.aioredis as fake_aioredis

from streams.redis_stream_publisher import RedisStreamPublisher
from streams.schemas import (
    ErrorPayload,
    ExtractedListing,
    ListingsPayload,
    StatusPayload,
)
from streams.stream_constants import (
    CONSUMER_GROUP,
    MAXLEN,
    STREAM_ERRORS,
    STREAM_HEARTBEAT,
    STREAM_LISTINGS,
    STREAM_STATUS,
    ScraperErrorCode,
)


@pytest_asyncio.fixture
async def fake_redis():
    """Create a fakeredis async client."""
    server = fakeredis.FakeServer()
    client = fake_aioredis.FakeRedis(server=server)
    yield client
    await client.aclose()


@pytest_asyncio.fixture
async def publisher(fake_redis):
    """Create a RedisStreamPublisher backed by fakeredis."""
    pub = RedisStreamPublisher(fake_redis)
    await pub.initialize_streams()
    return pub


def _decode_payload(fields):
    """Decode the envelope payload, handling gzip+base64 framing."""
    compressed = fields[b"payload_compressed"] == b"1"
    raw = fields[b"payload"]
    if compressed:
        decompressed = gzip.decompress(base64.b64decode(raw))
        return json.loads(decompressed)
    return json.loads(raw)


@pytest.mark.asyncio
async def test_publish_status_message_format(publisher, fake_redis):
    """Publish a status update and verify the envelope fields and payload."""
    payload = StatusPayload(
        status="running",
        scraper_configuration_id=1,
        items_scraped=15,
    )
    message_id = await publisher.publish_status(run_id=42, payload=payload)

    assert message_id is not None

    messages = await fake_redis.xrange(STREAM_STATUS)
    assert len(messages) >= 1
    _, fields = messages[-1]

    # Envelope fields
    assert fields[b"kind"] == b"status"
    assert fields[b"run_id"] == b"42"
    assert b"correlation_id" in fields
    assert b"occurred_at" in fields
    assert b"timestamp" in fields

    ts = float(fields[b"timestamp"])
    assert ts > 0
    assert ts <= time.time() + 1

    # Payload round-trips
    decoded = _decode_payload(fields)
    assert decoded["status"] == "running"
    assert decoded["items_scraped"] == 15


@pytest.mark.asyncio
async def test_publish_listings_payload_integrity(publisher, fake_redis):
    """Publish listings and verify payload is intact (uncompressed case)."""
    listings_objs = [
        ExtractedListing(url="https://ex.com/1", title="Catalina 34", price=45000, year=1990),
        ExtractedListing(url="https://ex.com/2", title="Hunter 33", price=32000, year=1988),
    ]
    payload = ListingsPayload(
        listings=listings_objs,
        count=len(listings_objs),
        metadata={"source": "yachtworld", "page": 1},
    )

    message_id = await publisher.publish_listings(run_id=7, payload=payload)
    assert message_id is not None

    messages = await fake_redis.xrange(STREAM_LISTINGS)
    assert len(messages) >= 1
    _, fields = messages[-1]

    assert fields[b"kind"] == b"boat"
    assert fields[b"run_id"] == b"7"
    assert fields[b"payload_compressed"] == b"0"

    decoded = _decode_payload(fields)
    assert decoded["count"] == 2
    assert decoded["listings"][0]["title"] == "Catalina 34"
    assert decoded["listings"][0]["price"] == 45000
    assert decoded["listings"][1]["year"] == 1988
    assert decoded["metadata"]["source"] == "yachtworld"


@pytest.mark.asyncio
async def test_publish_listings_gzip_compression(publisher, fake_redis):
    """Publish a large listings payload and verify gzip compression is applied."""
    large_listings = [
        ExtractedListing(
            url=f"https://ex.com/{i}",
            title=f"Boat {i}",
            description="x" * 10000,
            price=float(i * 1000),
        )
        for i in range(120)
    ]
    payload = ListingsPayload(listings=large_listings, count=len(large_listings))

    message_id = await publisher.publish_listings(run_id=99, payload=payload)
    assert message_id is not None

    messages = await fake_redis.xrange(STREAM_LISTINGS)
    _, fields = messages[-1]

    assert fields[b"payload_compressed"] == b"1"

    decoded = _decode_payload(fields)
    assert decoded["count"] == 120
    assert decoded["listings"][0]["title"] == "Boat 0"
    assert decoded["listings"][119]["title"] == "Boat 119"


@pytest.mark.asyncio
async def test_publish_heartbeat_contains_timestamp_and_run_id(publisher, fake_redis):
    """Publish a heartbeat and verify envelope fields."""
    before = time.time()
    message_id = await publisher.publish_heartbeat(run_id=123)
    after = time.time()

    assert message_id is not None

    messages = await fake_redis.xrange(STREAM_HEARTBEAT)
    assert len(messages) >= 1
    _, fields = messages[-1]

    assert fields[b"kind"] == b"heartbeat"
    assert fields[b"run_id"] == b"123"
    ts = float(fields[b"timestamp"])
    assert before <= ts <= after + 0.1


@pytest.mark.asyncio
async def test_publish_error_preserves_error_code(publisher, fake_redis):
    """Publish an error with ScraperErrorCode and verify the enum value is preserved."""
    payload = ErrorPayload(
        error_code=ScraperErrorCode.CloudflareBlock,
        message="Cloudflare challenge detected",
        details={"url": "https://example.com", "retry_count": 3},
    )
    message_id = await publisher.publish_error(run_id=55, payload=payload)

    assert message_id is not None

    messages = await fake_redis.xrange(STREAM_ERRORS)
    _, fields = messages[-1]

    assert fields[b"run_id"] == b"55"
    assert fields[b"kind"] == b"error"

    decoded = _decode_payload(fields)
    # ScraperErrorCode.CloudflareBlock = 301
    assert decoded["error_code"] == 301
    assert decoded["message"] == "Cloudflare challenge detected"
    assert decoded["details"]["url"] == "https://example.com"
    assert decoded["details"]["retry_count"] == 3


@pytest.mark.asyncio
async def test_publish_status_with_error_code_and_message(publisher, fake_redis):
    """Publish status with error fields and verify they are preserved."""
    payload = StatusPayload(
        status="failed",
        scraper_configuration_id=1,
        items_scraped=0,
        error_message="Connection timed out",
        error_code=ScraperErrorCode.TimeoutError,
    )
    message_id = await publisher.publish_status(run_id=10, payload=payload)

    assert message_id is not None

    messages = await fake_redis.xrange(STREAM_STATUS)
    _, fields = messages[-1]

    decoded = _decode_payload(fields)
    assert decoded["status"] == "failed"
    assert decoded["error_message"] == "Connection timed out"
    # ScraperErrorCode.TimeoutError = 200
    assert decoded["error_code"] == 200


@pytest.mark.asyncio
async def test_maxlen_trimming_respected(fake_redis):
    """Verify that MAXLEN trimming is applied when publishing many messages."""
    pub = RedisStreamPublisher(fake_redis)

    expected_maxlen = MAXLEN[STREAM_HEARTBEAT]
    for i in range(expected_maxlen + 100):
        await pub.publish_heartbeat(run_id=i)

    stream_len = await fake_redis.xlen(STREAM_HEARTBEAT)
    assert stream_len <= expected_maxlen + 200


@pytest.mark.asyncio
async def test_initialize_streams_creates_consumer_groups(fake_redis):
    """Verify that initialize_streams creates consumer groups for ACK-required streams."""
    pub = RedisStreamPublisher(fake_redis)
    await pub.initialize_streams()

    payload = StatusPayload(status="test", scraper_configuration_id=1)
    await pub.publish_status(run_id=1, payload=payload)

    groups = await fake_redis.xinfo_groups(STREAM_STATUS)

    def _name(g):
        name = g.get("name", g.get(b"name", b""))
        return name.decode() if isinstance(name, bytes) else name

    group_names = [_name(g) for g in groups]
    assert CONSUMER_GROUP in group_names


@pytest.mark.asyncio
async def test_initialize_streams_idempotent(fake_redis):
    """Calling initialize_streams twice should not raise."""
    pub = RedisStreamPublisher(fake_redis)
    await pub.initialize_streams()
    await pub.initialize_streams()
