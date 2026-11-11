"""
Unit tests for SessionPool.

Invariants:
    - acquire() reuses a compatible pooled session (same domain + proxy)
    - acquire() creates a new session when none is compatible
    - acquire() evicts the oldest when the per-domain cap is reached
    - cleanup_for_proxy() removes only sessions tied to that proxy
    - update_cookies() caches cookies on the pooled session for reuse
    - Cleanup loop evicts sessions idle > TTL
"""
import asyncio
from unittest.mock import AsyncMock, MagicMock

import pytest

from integrations.anti_bot.session_pool import Cookie, SessionPool


@pytest.fixture
def mock_flaresolverr():
    """Mock FlareSolverrClient with create/destroy returning unique session ids."""
    fs = MagicMock()
    counter = {"n": 0}

    async def fake_create(proxy_url=None):
        counter["n"] += 1
        return f"session-{counter['n']}"

    fs.create_session = AsyncMock(side_effect=fake_create)
    fs.destroy_session = AsyncMock(return_value=True)
    return fs


@pytest.mark.asyncio
async def test_acquire_creates_new_session(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=3)
    session = await pool.acquire("yachtworld.com", proxy_url=None)
    assert session.session_id == "session-1"
    assert session.domain == "yachtworld.com"
    assert session.proxy_url is None
    mock_flaresolverr.create_session.assert_awaited_once()


@pytest.mark.asyncio
async def test_acquire_reuses_compatible_session(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=3)
    s1 = await pool.acquire("yachtworld.com", proxy_url=None)
    s2 = await pool.acquire("yachtworld.com", proxy_url=None)
    assert s1 is s2
    mock_flaresolverr.create_session.assert_awaited_once()  # only once total


@pytest.mark.asyncio
async def test_acquire_creates_new_session_for_different_proxy(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=3)
    s1 = await pool.acquire("yachtworld.com", proxy_url=None)
    s2 = await pool.acquire("yachtworld.com", proxy_url="http://proxy-a:8080")
    assert s1.session_id != s2.session_id
    assert mock_flaresolverr.create_session.await_count == 2


@pytest.mark.asyncio
async def test_acquire_creates_new_session_for_different_domain(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=3)
    await pool.acquire("yachtworld.com", proxy_url=None)
    await pool.acquire("boats.com", proxy_url=None)
    assert mock_flaresolverr.create_session.await_count == 2


@pytest.mark.asyncio
async def test_acquire_evicts_oldest_when_at_cap(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=2)

    # Different proxies so each creates a new session under the same domain
    s1 = await pool.acquire("yachtworld.com", proxy_url="http://a")
    await asyncio.sleep(0.01)
    s2 = await pool.acquire("yachtworld.com", proxy_url="http://b")
    await asyncio.sleep(0.01)
    s3 = await pool.acquire("yachtworld.com", proxy_url="http://c")

    # s1 was oldest → evicted
    mock_flaresolverr.destroy_session.assert_any_await("session-1")
    snap = pool.snapshot()
    assert snap["total_sessions"] == 2


@pytest.mark.asyncio
async def test_update_cookies_caches_on_session(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=3)
    session = await pool.acquire("yachtworld.com", proxy_url=None)

    cookies = [
        Cookie(name="cf_clearance", value="abc", domain=".yachtworld.com"),
        Cookie(name="session_id", value="xyz", domain=".yachtworld.com"),
    ]
    await pool.update_cookies(session.session_id, cookies, user_agent="Chrome/130")

    # Re-acquire should return the SAME session with cookies attached
    reused = await pool.acquire("yachtworld.com", proxy_url=None)
    assert reused.session_id == session.session_id
    assert len(reused.cookies) == 2
    assert reused.cookies[0].name == "cf_clearance"
    assert reused.user_agent == "Chrome/130"


@pytest.mark.asyncio
async def test_invalidate_destroys_session(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=3)
    session = await pool.acquire("yachtworld.com", proxy_url=None)
    await pool.invalidate(session.session_id)

    mock_flaresolverr.destroy_session.assert_awaited_with(session.session_id)
    # Next acquire creates a fresh session
    new_session = await pool.acquire("yachtworld.com", proxy_url=None)
    assert new_session.session_id != session.session_id


@pytest.mark.asyncio
async def test_cleanup_for_proxy_removes_only_tagged(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=5)
    s_a = await pool.acquire("yachtworld.com", proxy_url="http://proxy-a")
    s_b = await pool.acquire("yachtworld.com", proxy_url="http://proxy-b")
    s_c = await pool.acquire("boats.com", proxy_url="http://proxy-a")

    removed = await pool.cleanup_for_proxy("http://proxy-a")
    assert removed == 2

    snap = pool.snapshot()
    assert snap["total_sessions"] == 1
    # Only proxy-b session for yachtworld remains
    assert "yachtworld.com" in snap["sessions_by_domain"]


@pytest.mark.asyncio
async def test_cleanup_expired_respects_ttl(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1, max_per_domain=3)
    session = await pool.acquire("yachtworld.com", proxy_url=None)

    # Force last_used_at into the past (simulates long idle)
    import time
    session.last_used_at = time.time() - 10

    removed = await pool.cleanup_expired()
    assert removed == 1
    mock_flaresolverr.destroy_session.assert_awaited()


@pytest.mark.asyncio
async def test_cleanup_all_destroys_everything(mock_flaresolverr):
    pool = SessionPool(mock_flaresolverr, ttl_seconds=1500, max_per_domain=3)
    await pool.acquire("yachtworld.com", proxy_url=None)
    await pool.acquire("boats.com", proxy_url=None)

    removed = await pool.cleanup_all()
    assert removed == 2
    snap = pool.snapshot()
    assert snap["total_sessions"] == 0


class TestCookieConversion:
    def test_from_flaresolverr(self):
        raw = {
            "name": "cf_clearance",
            "value": "abc123",
            "domain": ".yachtworld.com",
            "path": "/",
            "secure": True,
            "httpOnly": True,
            "sameSite": "None",
            "expiry": 1754321000.0,
        }
        cookie = Cookie.from_flaresolverr(raw)
        assert cookie.name == "cf_clearance"
        assert cookie.domain == ".yachtworld.com"
        assert cookie.secure is True
        assert cookie.http_only is True
        assert cookie.expires == 1754321000.0

    def test_to_playwright(self):
        cookie = Cookie(
            name="cf_clearance",
            value="abc",
            domain=".yachtworld.com",
            expires=1754321000.0,
        )
        pw = cookie.to_playwright()
        assert pw["expires"] == 1754321000.0
        assert pw["sameSite"] == "None"

    def test_to_playwright_session_cookie(self):
        cookie = Cookie(name="session", value="x", domain=".example.com")
        pw = cookie.to_playwright()
        assert pw["expires"] == -1

    def test_to_flaresolverr(self):
        cookie = Cookie(
            name="cf_clearance",
            value="abc",
            domain=".yachtworld.com",
            http_only=True,
            expires=1754321000.0,
        )
        fs = cookie.to_flaresolverr()
        assert fs["name"] == "cf_clearance"
        assert fs["httpOnly"] is True
        assert fs["expiry"] == 1754321000.0
