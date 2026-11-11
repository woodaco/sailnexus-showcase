"""
Thin FlareSolverr-/v1-compatible transport client (FlareSolverr OR Byparr).

Replaces the 2809-line scraper_service/integrations/flaresolverr.py with
ONLY what the FlareSolverr HTTP API requires: sessions.create, sessions.destroy,
sessions.list, request.get, request.post, health. No adaptive logic, no
retry loops, no circuit breaker, no strategy decisions, no error
classification. All of that lives in the sibling modules
(fetcher.py, circuit_breaker.py, strategy_learner.py, classifier.py).

This file's ONLY job: turn a call into a /v1 request and turn the response
into a typed FlareSolverrResponse dataclass.

BYPARR COMPATIBILITY (the solver we run now): Byparr is a Camoufox-based,
FlareSolverr-/v1-compatible solver. It supports `request.get` / `request.post`
(and tolerates/ignores the `session`, `proxy`, `cookies`, `userAgent` fields)
but does NOT implement the session-management RPCs — `sessions.create`,
`sessions.destroy`, `sessions.list` all return HTTP 500. Worse, a doomed
`sessions.create` POISONS Byparr's single Camoufox browser so the next
`request.get` also 500s (verified live). So this client **defaults to STATELESS**
mode: session ids are client-side synthetic uuids (never sent to a sessions.* RPC,
just threaded through request.get's tolerated `session` field), and the
SessionPool's own client-side cookie cache-back (request.get `cookies` preload)
provides the cf_clearance reuse that server-side sessions used to. Stateless mode
is also correct against a real FlareSolverr; pass ``use_server_sessions=True`` only
when you KNOW the backend is a real FlareSolverr and want server-side sessions
(that re-enables the legacy sessions.create/destroy path). Health-check probes the
root `/` (served by both) rather than `sessions.list` (500 on Byparr).

FlareSolverr/Byparr /v1 API reference:
 POST /v1 with body:
 {"cmd": "sessions.create", "session": "<id>", "proxy": {"url": "..."}}   # FlareSolverr only
 {"cmd": "sessions.destroy", "session": "<id>"}                            # FlareSolverr only
 {"cmd": "sessions.list"}                                                  # FlareSolverr only
 {"cmd": "request.get", "url": "...", "session": "<id>",
 "maxTimeout": 60000, "proxy": {"url": "..."}, "userAgent": "..."}
 {"cmd": "request.post", "url": "...", "postData": "...",...}
"""
from __future__ import annotations

import logging
import time
import uuid
from dataclasses import dataclass, field
from typing import Any, Dict, List, Mapping, Optional

import httpx

from transport.http_pool import HttpClientKind, get_client

logger = logging.getLogger(__name__)


class FlareSolverrError(Exception):
 """Raised on transport-level failures against FlareSolverr."""


class FlareSolverrUnavailable(FlareSolverrError):
 """FlareSolverr container is unreachable or unhealthy."""


@dataclass
class FlareSolverrResponse:
    """Typed response from FlareSolverr request.get / request.post.

    This is the narrow transport-level DTO. The fetcher translates it
    into a FetchResult (which adds classification, strategy_used, etc.).
    """
    success: bool
    status_code: int
    url: str
    html: str
    cookies: List[Dict[str, Any]]
    user_agent: str
    session_id: str
    response_time_ms: float
    error: Optional[str] = None
    headers: Dict[str, str] = field(default_factory=dict)


class FlareSolverrClient:
    """Thin async client for the FlareSolverr v1 HTTP API.

    Contract:
    - No hidden retries. The caller (AntiBotFetcher) owns retry strategy.
    - No circuit breaker. CircuitBreakerRegistry owns that.
    - No strategy decisions. StrategyLearner owns that.
    - One httpx.AsyncClient reused across calls for connection pooling.

    Timeouts (all DB-driven via :class:`AntiBotConfigSchema`):
    - `request_timeout_ms` passed per call is the FlareSolverr-internal
    browser timeout (the `maxTimeout` field in the payload).
    - The wrapping httpx client adds ``fetch_http_buffer_ms`` on top of
    that timeout so the HTTP call doesn't abort before FlareSolverr has
    a chance to reply.
    - Control-plane RPCs (sessions.create/destroy/list, health check)
    each have their own configurable timeout — see ``from_config``.
    """

    def __init__(
        self,
        base_url: str,
        *,
        create_session_timeout_ms: int = 30000,
        destroy_session_timeout_ms: int = 15000,
        list_sessions_timeout_ms: int = 10000,
        health_check_timeout_ms: int = 5000,
        http_buffer_ms: int = 30000,
        use_server_sessions: bool = False,
    ) -> None:
        if not base_url:
            raise ValueError("base_url is required")
        self._base_url = base_url.rstrip("/")
        self._v1_url = f"{self._base_url}/v1"
        self._client: Optional[httpx.AsyncClient] = None
        # Control-plane RPC timeouts (sessions.create/destroy/list, health).
        # The request.get fetch path uses max_timeout_ms + http_buffer_ms.
        self._create_session_timeout_s = create_session_timeout_ms / 1000.0
        self._destroy_session_timeout_s = destroy_session_timeout_ms / 1000.0
        self._list_sessions_timeout_s = list_sessions_timeout_ms / 1000.0
        self._health_check_timeout_s = health_check_timeout_ms / 1000.0
        self._http_buffer_s = http_buffer_ms / 1000.0
        # Session capability: None=probe-on-first-create, True=real FlareSolverr
        # sessions, False=STATELESS (synthetic client-side ids, no sessions.* RPC).
        #
        # We DEFAULT TO STATELESS because the solver is Byparr, which has no
        # session endpoints AND — critically — a doomed `sessions.create` POISONS
        # its single Camoufox browser: the very next `request.get` then 500s
        # (verified live). So we must NOT probe via sessions.create against Byparr.
        # Stateless mode is also fully correct against a real FlareSolverr
        # (request.get works without a server session; the SessionPool supplies
        # cf_clearance reuse via its client-side cookie cache-back). Pass
        # use_server_sessions=True ONLY when you know the backend is a real
        # FlareSolverr and want server-side session reuse.
        self._sessions_supported: Optional[bool] = None if use_server_sessions else False

    @classmethod
    def from_config(cls, base_url: str, config) -> "FlareSolverrClient":
        """Construct from an AntiBotConfig instance, pulling every transport
        timeout out of the config snapshot instead of hard-coding them."""
        return cls(
            base_url=base_url,
            create_session_timeout_ms=config.flare_solverr_create_session_timeout_ms,
            destroy_session_timeout_ms=config.flare_solverr_destroy_session_timeout_ms,
            list_sessions_timeout_ms=config.flare_solverr_list_sessions_timeout_ms,
            health_check_timeout_ms=config.flare_solverr_health_check_timeout_ms,
            http_buffer_ms=config.fetch_http_buffer_ms,
        )

    @property
    def base_url(self) -> str:
        return self._base_url

    async def _http(self) -> httpx.AsyncClient:
        # Use the shared Flaresolverr-tuned pool (240s timeout — matches
        # the largest `maxTimeout` we send). Lifecycle owned by
        # transport.http_pool.close_all().
        return get_client(HttpClientKind.Flaresolverr)

    async def close(self) -> None:
        # No-op: client is shared via transport.http_pool.
        self._client = None

    # -- Health --------------------------------------------------------------

    async def health_check(self) -> bool:
        """Ping the solver's root ``GET /`` (served by BOTH FlareSolverr and
        Byparr). Returns True iff the solver answers below HTTP 500.

        We deliberately do NOT probe ``sessions.list`` here: Byparr returns
        HTTP 500 for that RPC, so the old probe reported a perfectly healthy
        Byparr as down. The root path returns 200 (FlareSolverr landing) or
        301 -> /docs (Byparr/uvicorn); anything < 500 means the solver is up.
        Follows redirects so a 301 resolves cleanly."""
        try:
            client = await self._http()
            response = await client.get(
                self._base_url + "/",
                follow_redirects=True,
                timeout=httpx.Timeout(
                    connect=min(5.0, self._health_check_timeout_s),
                    read=self._health_check_timeout_s,
                    write=min(5.0, self._health_check_timeout_s),
                    pool=min(5.0, self._health_check_timeout_s),
                ),
            )
            if response.status_code >= 500:
                logger.warning(f"solver health check HTTP {response.status_code}")
                return False
            return True
        except Exception as e:
            logger.warning(f"solver health check failed: {e}")
            return False

    # -- Sessions ------------------------------------------------------------

    async def create_session(self, proxy_url: Optional[str] = None) -> str:
        """Create a FlareSolverr session, optionally pinned to a proxy.

        The session is a long-lived Chromium browser inside FlareSolverr
        that retains cookies (including cf_clearance) across multiple
        request.get calls. Creating a session with a proxy means every
        request through that session egresses through that proxy.

        Returns the session id (we generate it client-side to simplify
        coordinating with the SessionPool).

        STATELESS solvers (Byparr) have no sessions.create RPC, so once that is
        detected we return a synthetic client-side id WITHOUT any server call.
        The id is still threaded through request.get's `session` field (which
        Byparr tolerates/ignores) and through the SessionPool, whose own cookie
        cache-back supplies the cf_clearance reuse server sessions used to give.
        """
        session_id = str(uuid.uuid4())

        # Already known to be a stateless solver -> synthetic id, no RPC.
        if self._sessions_supported is False:
            return session_id

        payload: Dict[str, Any] = {
            "cmd": "sessions.create",
            "session": session_id,
        }
        if proxy_url:
            payload["proxy"] = {"url": proxy_url}

        client = await self._http()
        try:
            response = await client.post(
                self._v1_url,
                json=payload,
                timeout=httpx.Timeout(
                    connect=min(5.0, self._create_session_timeout_s),
                    read=self._create_session_timeout_s,
                    write=min(5.0, self._create_session_timeout_s),
                    pool=min(5.0, self._create_session_timeout_s),
                ),
            )
        except httpx.TimeoutException as e:
            raise FlareSolverrUnavailable(f"timeout creating session: {e}") from e
        except httpx.ConnectError as e:
            raise FlareSolverrUnavailable(f"connection error creating session: {e}") from e

        # A REACHABLE solver that rejects sessions.create (Byparr returns HTTP
        # 500, or a non-ok status) is STATELESS: latch the capability and degrade
        # to a synthetic id. Only genuine unreachability (caught above) raises —
        # a 500 here must NOT be treated as "solver down".
        ok = False
        if response.status_code == 200:
            try:
                ok = response.json().get("status") == "ok"
            except Exception:  # noqa: BLE001 — unparseable body -> not ok
                ok = False
        if not ok:
            if self._sessions_supported is None:
                logger.info(
                    "solver lacks FlareSolverr session endpoints "
                    f"(create HTTP {response.status_code}) — switching to STATELESS "
                    "mode: synthetic session ids + SessionPool cookie cache-back "
                    "(expected with Byparr)."
                )
            self._sessions_supported = False
            return session_id

        self._sessions_supported = True
        logger.info(f"FlareSolverr created session {session_id} proxy={'yes' if proxy_url else 'no'}")
        return session_id

    async def destroy_session(self, session_id: str) -> bool:
        """Destroy a FlareSolverr session. Returns True on ok, False on failure
        (logged, not raised, because destruction races are common and the
        caller shouldn't crash on them)."""
        if not session_id:
            return True
        # Stateless solver (Byparr): there is no server-side session to destroy.
        if self._sessions_supported is False:
            return True
        try:
            client = await self._http()
            response = await client.post(
                self._v1_url,
                json={"cmd": "sessions.destroy", "session": session_id},
                timeout=httpx.Timeout(
                    connect=min(5.0, self._destroy_session_timeout_s),
                    read=self._destroy_session_timeout_s,
                    write=min(5.0, self._destroy_session_timeout_s),
                    pool=min(5.0, self._destroy_session_timeout_s),
                ),
            )
            if response.status_code != 200:
                logger.warning(f"destroy_session HTTP {response.status_code}")
                return False
            result = response.json()
            ok = result.get("status") == "ok"
            if ok:
                logger.debug(f"FlareSolverr destroyed session {session_id}")
            else:
                logger.warning(f"destroy_session status={result.get('status')} msg={result.get('message')}")
            return ok
        except Exception as e:
            logger.warning(f"destroy_session failed for {session_id}: {e}")
            return False

    async def list_sessions(self) -> List[str]:
        """List currently active FlareSolverr session ids. Stateless solvers
        (Byparr) have no session registry, so return []."""
        if self._sessions_supported is False:
            return []
        try:
            client = await self._http()
            response = await client.post(
                self._v1_url,
                json={"cmd": "sessions.list"},
                timeout=httpx.Timeout(
                    connect=min(5.0, self._list_sessions_timeout_s),
                    read=self._list_sessions_timeout_s,
                    write=min(5.0, self._list_sessions_timeout_s),
                    pool=min(5.0, self._list_sessions_timeout_s),
                ),
            )
            if response.status_code != 200:
                return []
            result = response.json()
            return list(result.get("sessions", []) or [])
        except Exception as e:
            logger.warning(f"list_sessions failed: {e}")
            return []

    # -- Requests ------------------------------------------------------------

    async def request_get(
        self,
        url: str,
        session_id: str,
        max_timeout_ms: int,
        proxy_url: Optional[str] = None,
        user_agent: Optional[str] = None,
        cookies: Optional[List[Dict[str, Any]]] = None,
    ) -> FlareSolverrResponse:
        """Execute a request.get through FlareSolverr.

        Args:
        url: target URL
        session_id: FlareSolverr session id (must exist — caller
        should pull it from SessionPool)
        max_timeout_ms: FlareSolverr-internal browser timeout in ms.
        Must be <= the container's BROWSER_TIMEOUT env var
        (we set that to 120000 in docker-compose).
        proxy_url: optional proxy URL; when provided we send it per-request
        to override the session's default. Most callers should set
        the proxy at session creation time.
        user_agent: optional UA override (FlareSolverr's own Chromium UA
        is used if omitted). Supplying a UA that doesn't match
        FlareSolverr's internal Chromium version is a known bot
        signal — prefer None here and let FlareSolverr report
        its real UA back.
        cookies: optional cookies to preload before navigation.

        Returns a FlareSolverrResponse with the raw transport outcome.
        """
        payload: Dict[str, Any] = {
            "cmd": "request.get",
            "url": url,
            "session": session_id,
            "maxTimeout": int(max_timeout_ms),
            "returnOnlyCookies": False,
        }
        if proxy_url:
            payload["proxy"] = {"url": proxy_url}
        if user_agent:
            payload["userAgent"] = user_agent
        if cookies:
            payload["cookies"] = cookies

        return await self._execute_request(payload, url, session_id, max_timeout_ms, proxy_url)

    async def request_post(
        self,
        url: str,
        session_id: str,
        post_data: str,
        max_timeout_ms: int,
        proxy_url: Optional[str] = None,
        user_agent: Optional[str] = None,
    ) -> FlareSolverrResponse:
        """Execute a request.post through FlareSolverr.

        `post_data` is a URL-encoded form body (e.g. "key1=val1&key2=val2").
        FlareSolverr v3 only supports application/x-www-form-urlencoded.
        """
        payload: Dict[str, Any] = {
            "cmd": "request.post",
            "url": url,
            "session": session_id,
            "postData": post_data,
            "maxTimeout": int(max_timeout_ms),
            "returnOnlyCookies": False,
        }
        if proxy_url:
            payload["proxy"] = {"url": proxy_url}
        if user_agent:
            payload["userAgent"] = user_agent

        return await self._execute_request(payload, url, session_id, max_timeout_ms, proxy_url)

    async def _execute_request(
        self,
        payload: Mapping[str, Any],
        url: str,
        session_id: str,
        max_timeout_ms: int,
        proxy_url: Optional[str],
    ) -> FlareSolverrResponse:
        # httpx timeout must exceed FlareSolverr's internal browser timeout.
        # Buffer is config-driven via AntiBotConfig.fetch_http_buffer_ms.
        http_timeout = (max_timeout_ms / 1000.0) + self._http_buffer_s

        client = await self._http()
        started = time.monotonic()
        try:
            response = await client.post(
                self._v1_url,
                json=dict(payload),
                timeout=httpx.Timeout(
                    connect=min(10.0, http_timeout),
                    read=http_timeout,
                    write=min(10.0, http_timeout),
                    pool=min(10.0, http_timeout),
                ),
            )
        except httpx.TimeoutException as e:
            elapsed = (time.monotonic() - started) * 1000.0
            return FlareSolverrResponse(
                success=False,
                status_code=0,
                url=url,
                html="",
                cookies=[],
                user_agent="",
                session_id=session_id,
                response_time_ms=elapsed,
                error=f"timeout: {e}",
            )
        except httpx.ConnectError as e:
            elapsed = (time.monotonic() - started) * 1000.0
            raise FlareSolverrUnavailable(f"connection error: {e}") from e

        elapsed = (time.monotonic() - started) * 1000.0

        if response.status_code != 200:
            return FlareSolverrResponse(
                success=False,
                status_code=response.status_code,
                url=url,
                html="",
                cookies=[],
                user_agent="",
                session_id=session_id,
                response_time_ms=elapsed,
                error=f"HTTP {response.status_code}",
            )

        result = response.json()
        if result.get("status") != "ok":
            return FlareSolverrResponse(
                success=False,
                status_code=0,
                url=url,
                html="",
                cookies=[],
                user_agent="",
                session_id=session_id,
                response_time_ms=elapsed,
                error=str(result.get("message", "FlareSolverr reported non-ok status")),
            )

        solution = result.get("solution") or {}
        return FlareSolverrResponse(
            success=True,
            status_code=int(solution.get("status") or 200),
            url=solution.get("url") or url,
            html=solution.get("response") or "",
            cookies=list(solution.get("cookies") or []),
            user_agent=solution.get("userAgent") or "",
            session_id=session_id,
            response_time_ms=elapsed,
            headers=dict(solution.get("headers") or {}),
        )
