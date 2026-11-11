"""
Unit tests for StrategyLearner.

Invariants:
    - record_success flips the learned flags
    - record_failure does NOT erase learned flags (transient failures
      shouldn't lose hard-won learning)
    - TTL expiry makes get() return None
    - clear_for_proxy removes only entries under that proxy
    - Backend persist is fire-and-forget (never blocks)
"""
import asyncio
from unittest.mock import AsyncMock, Mock

import pytest

from integrations.anti_bot.strategy_learner import StrategyLearner


@pytest.mark.asyncio
async def test_fresh_learner_returns_none():
    learner = StrategyLearner(ttl_seconds=3600)
    assert await learner.get("yachtworld.com") is None
    assert await learner.needs_flaresolverr("yachtworld.com") is None
    assert await learner.should_use_proxy("yachtworld.com") is None


@pytest.mark.asyncio
async def test_record_success_flips_flags():
    learner = StrategyLearner(ttl_seconds=3600)
    await learner.record_success(
        "yachtworld.com",
        needs_flaresolverr=True,
        use_proxy=False,
        proxy_id=42,
    )

    entry = await learner.get("yachtworld.com")
    assert entry is not None
    assert entry.needs_flaresolverr is True
    assert entry.use_proxy is False
    assert entry.last_proxy_id == 42
    assert entry.success_count == 1


@pytest.mark.asyncio
async def test_url_normalizes_to_domain():
    """Normalization: `www.yachtworld.com` and `yachtworld.com` share one
    cache entry. Learnings from `https://www.yachtworld.com/path` are
    visible via `yachtworld.com`, `https://yachtworld.com/other`, and
    `www.yachtworld.com`."""
    learner = StrategyLearner(ttl_seconds=3600)
    await learner.record_success(
        "https://www.yachtworld.com/boats/2020/beneteau/",
        needs_flaresolverr=True,
    )

    entry_url_www = await learner.get("https://www.yachtworld.com/different/path")
    entry_url_bare = await learner.get("https://yachtworld.com/other")
    entry_bare_www = await learner.get("www.yachtworld.com")
    entry_bare = await learner.get("yachtworld.com")

    for entry in (entry_url_www, entry_url_bare, entry_bare_www, entry_bare):
        assert entry is not None
        assert entry.domain == "yachtworld.com"  # www. stripped


@pytest.mark.asyncio
async def test_record_failure_does_not_erase_learned_flags():
    learner = StrategyLearner(ttl_seconds=3600)
    await learner.record_success("yachtworld.com", needs_flaresolverr=True, use_proxy=False)

    await learner.record_failure("yachtworld.com")

    entry = await learner.get("yachtworld.com")
    assert entry.needs_flaresolverr is True  # preserved
    assert entry.use_proxy is False  # preserved
    assert entry.success_count == 1
    assert entry.failure_count == 1


@pytest.mark.asyncio
async def test_ttl_expiry_returns_none():
    learner = StrategyLearner(ttl_seconds=1)
    await learner.record_success("yachtworld.com", needs_flaresolverr=True)
    # Immediately queryable
    assert await learner.get("yachtworld.com") is not None
    # After TTL
    await asyncio.sleep(1.1)
    assert await learner.get("yachtworld.com") is None


@pytest.mark.asyncio
async def test_clear_for_proxy_removes_only_tagged():
    learner = StrategyLearner(ttl_seconds=3600)
    await learner.record_success("a.com", needs_flaresolverr=True, use_proxy=True, proxy_id=1)
    await learner.record_success("b.com", needs_flaresolverr=True, use_proxy=True, proxy_id=2)
    await learner.record_success("c.com", needs_flaresolverr=True, use_proxy=True, proxy_id=1)

    removed = await learner.clear_for_proxy(1)
    assert removed == 2

    assert await learner.get("a.com") is None
    assert await learner.get("c.com") is None
    assert await learner.get("b.com") is not None  # different proxy, untouched


@pytest.mark.asyncio
async def test_clear_all():
    learner = StrategyLearner(ttl_seconds=3600)
    await learner.record_success("a.com", needs_flaresolverr=True)
    await learner.record_success("b.com", needs_flaresolverr=False)

    count = await learner.clear_all()
    assert count == 2
    assert await learner.get("a.com") is None
    assert await learner.get("b.com") is None


@pytest.mark.asyncio
async def test_persist_fires_on_success():
    aspnet = Mock()
    aspnet.upsert_domain_strategy = AsyncMock()

    learner = StrategyLearner(ttl_seconds=3600, aspnet_client=aspnet)
    await learner.record_success(
        "yachtworld.com",
        needs_flaresolverr=True,
        use_proxy=False,
        proxy_id=42,
    )

    # Persist is fire-and-forget via asyncio.create_task — give the loop a tick
    await asyncio.sleep(0.01)

    aspnet.upsert_domain_strategy.assert_awaited_once()
    call_kwargs = aspnet.upsert_domain_strategy.call_args.kwargs
    assert call_kwargs["domain"] == "yachtworld.com"
    assert call_kwargs["needs_flaresolverr"] is True
    assert call_kwargs["success"] is True


@pytest.mark.asyncio
async def test_persist_failure_is_non_fatal():
    aspnet = Mock()
    aspnet.upsert_domain_strategy = AsyncMock(side_effect=Exception("backend down"))

    learner = StrategyLearner(ttl_seconds=3600, aspnet_client=aspnet)
    # Should not raise even though the persist fails
    await learner.record_success("a.com", needs_flaresolverr=True)
    await asyncio.sleep(0.01)

    # Entry still in the in-memory cache despite the persist failure
    entry = await learner.get("a.com")
    assert entry is not None


@pytest.mark.asyncio
async def test_preload_from_backend():
    # Use current-time timestamps so the preloaded entries are fresh
    # under the default 3600s TTL.
    from datetime import datetime, timezone

    now_iso = datetime.now(timezone.utc).isoformat()

    aspnet = Mock()
    aspnet.get_domain_strategies = AsyncMock(return_value=[
        {
            "domain": "yachtworld.com",
            "needsFlareSolverr": True,
            "useProxy": False,
            "lastProxyId": 1,
            "successCount": 5,
            "failureCount": 0,
            "lastSuccessAt": now_iso,
            "updatedAt": now_iso,
        },
        {
            "domain": "boats.com",
            "needsFlareSolverr": True,
            "useProxy": True,
            "lastProxyId": 2,
            "successCount": 3,
            "failureCount": 1,
            "lastSuccessAt": now_iso,
            "updatedAt": now_iso,
        },
    ])

    learner = StrategyLearner(ttl_seconds=3600, aspnet_client=aspnet)
    loaded = await learner.preload_from_backend()
    assert loaded == 2

    yw = await learner.get("yachtworld.com")
    assert yw is not None
    assert yw.needs_flaresolverr is True
    assert yw.use_proxy is False
    assert yw.success_count == 5


@pytest.mark.asyncio
async def test_preload_tolerates_backend_failure():
    aspnet = Mock()
    aspnet.get_domain_strategies = AsyncMock(side_effect=Exception("no backend"))
    learner = StrategyLearner(ttl_seconds=3600, aspnet_client=aspnet)
    loaded = await learner.preload_from_backend()
    assert loaded == 0  # but doesn't raise


@pytest.mark.asyncio
async def test_from_config():
    from config.test_fixtures import _anti_bot_fixture

    cfg = _anti_bot_fixture().model_copy(update={"strategy_learner_ttl_seconds": 1800})
    learner = StrategyLearner.from_config(cfg)
    await learner.record_success("a.com", needs_flaresolverr=False)
    entry = await learner.get("a.com")
    assert entry is not None
