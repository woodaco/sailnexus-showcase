"""Integration proof that ``--parallel N`` slots are real and saturate.

Skipped unless ``SAILNEXUS_LLM_INTEGRATION_URL`` points at a running
OpenAI-compatible llama-server launched with ``--parallel >= 4`` (the dev managed
"concurrency-test" instance). Fires 8 cheap completions concurrently and asserts
the wall-clock is ~2× a single request (4 run in parallel, then the next 4), not
8× — i.e. the slots are genuinely concurrent, not serialized.

Run it explicitly, never in the unit lane:

    SAILNEXUS_LLM_INTEGRATION_URL=http://127.0.0.1:<port> \
    SAILNEXUS_LLM_INTEGRATION_KEY=<api-key> \
    ./scripts/dev.sh pytest tests/transport/test_real_parallel_server_integration.py -q
"""

from __future__ import annotations

import asyncio
import os
import time

import httpx
import pytest

_URL = os.environ.get("SAILNEXUS_LLM_INTEGRATION_URL")
_KEY = os.environ.get("SAILNEXUS_LLM_INTEGRATION_KEY", "")
_MODEL = os.environ.get("SAILNEXUS_LLM_INTEGRATION_MODEL", "")

pytestmark = [
    pytest.mark.integration,
    pytest.mark.skipif(not _URL, reason="set SAILNEXUS_LLM_INTEGRATION_URL to run"),
]


def _headers() -> dict[str, str]:
    h = {"Content-Type": "application/json"}
    if _KEY:
        h["Authorization"] = f"Bearer {_KEY}"
    return h


async def _one_completion(client: httpx.AsyncClient) -> float:
    body = {
        "model": _MODEL or "default",
        "messages": [{"role": "user", "content": "Reply with the single word: ok"}],
        "max_tokens": 1,
        "temperature": 0,
    }
    start = time.monotonic()
    r = await client.post(f"{_URL}/v1/chat/completions", json=body, headers=_headers())
    r.raise_for_status()
    return time.monotonic() - start


@pytest.mark.asyncio
async def test_slots_endpoint_reports_at_least_four() -> None:
    async with httpx.AsyncClient(timeout=30) as client:
        r = await client.get(f"{_URL}/slots", headers=_headers())
        if r.status_code == 404:
            pytest.skip("server does not expose /slots")
        r.raise_for_status()
        slots = r.json()
        assert isinstance(slots, list) and len(slots) >= 4, (
            f"expected >=4 parallel slots, got {len(slots) if isinstance(slots, list) else slots}"
        )


@pytest.mark.asyncio
async def test_eight_requests_saturate_four_slots() -> None:
    async with httpx.AsyncClient(timeout=60) as client:
        # Warm + measure a single-request baseline.
        baseline = await _one_completion(client)

        start = time.monotonic()
        durations = await asyncio.gather(*[_one_completion(client) for _ in range(8)])
        wall = time.monotonic() - start

        assert all(d > 0 for d in durations)
        # 8 requests over 4 slots => ~2 waves. Allow generous headroom for
        # scheduling/jitter but assert it's clearly NOT serialized (which would
        # be ~8× baseline).
        assert wall < baseline * 5, (
            f"8 requests took {wall:.2f}s vs baseline {baseline:.2f}s — slots look "
            f"serialized (expected ~2-wave concurrency, not 8x)"
        )
