"""Central factory for resilient Redis clients.

Before this module, every consumer called ``redis.from_url(url)`` (or
``redis.asyncio.from_url(url)``) directly with no resilience options. When the
scraper process saturated its CPU (e.g. a long CPU-bound LLM generation pinned
all cores), the event loop could not service Redis sockets within the default
read timeout, so EVERY queue poll / stream read raised
``Timeout reading from redis:6379`` at once — there was no per-connection
health check or automatic retry to ride through the stall, so the failures
surfaced to callers and (via the health monitor) cascaded into a fleet-wide
OFFLINE flap.

These helpers centralize sane resilience defaults so a transient stall
self-heals instead of erroring:

* ``socket_timeout`` — bound each blocking read so a wedged connection can't
  hang a worker indefinitely, while staying well above normal latency.
* ``socket_connect_timeout`` — bound connection establishment.
* ``socket_keepalive`` — detect dead peers promptly.
* ``health_check_interval`` — redis-py pings idle connections before reuse and
  transparently reconnects a stale one.
* ``retry_on_timeout`` — a single transient read timeout retries once on the
  same command instead of bubbling up.
* bounded ``max_connections`` — cap the pool so a burst can't open unbounded
  sockets.

Callers that need a different read budget (e.g. a long ``BLPOP``/``XREADGROUP``
block) pass ``socket_timeout`` explicitly; it overrides the default.
"""

from __future__ import annotations

from typing import Any, Dict

# Conservative defaults. socket_timeout is generous (a healthy round-trip is
# sub-millisecond) so it only trips on a genuine stall, not normal load.
_DEFAULT_SOCKET_TIMEOUT_S = 15.0
_DEFAULT_CONNECT_TIMEOUT_S = 5.0
_DEFAULT_HEALTH_CHECK_INTERVAL_S = 30
_DEFAULT_MAX_CONNECTIONS = 50


def resilient_redis_kwargs(**overrides: Any) -> Dict[str, Any]:
    """Return the hardened keyword arguments for ``redis.from_url``.

    Pass ``**overrides`` to tune per-caller (e.g. ``decode_responses=True``,
    or a larger ``socket_timeout`` for long blocking reads). Overrides win.
    """
    kwargs: Dict[str, Any] = {
        "socket_timeout": _DEFAULT_SOCKET_TIMEOUT_S,
        "socket_connect_timeout": _DEFAULT_CONNECT_TIMEOUT_S,
        "socket_keepalive": True,
        "health_check_interval": _DEFAULT_HEALTH_CHECK_INTERVAL_S,
        "retry_on_timeout": True,
        "max_connections": _DEFAULT_MAX_CONNECTIONS,
    }
    kwargs.update(overrides)
    return kwargs


def create_async_redis(url: str, **overrides: Any):
    """Create a resilient ``redis.asyncio`` client from ``url``."""
    import redis.asyncio as aioredis

    return aioredis.from_url(url, **resilient_redis_kwargs(**overrides))


def create_sync_redis(url: str, **overrides: Any):
    """Create a resilient synchronous ``redis`` client from ``url``."""
    import redis

    return redis.from_url(url, **resilient_redis_kwargs(**overrides))
