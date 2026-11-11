"""Redis-backed cross-process per-server slot counter.

Main FastAPI process and the ``extract_fixtures.py`` subprocess each run
their own :class:`LlmRouter` with process-local
:class:`asyncio.Semaphore` worker slots. Semaphores are process-local,
so both processes can simultaneously believe they hold "the one slot"
on llama-server when the real HTTP endpoint only accepts one parallel
request. This over-subscribes the server and causes queue collisions.

:class:`DistributedServerSemaphore` is invoked per-request from
:meth:`QueuedServerWorker._acquire_slot_for_request`, always ahead of
the local asyncio semaphore. Slot ownership (index + heartbeat task)
is kept as a local in the worker's ``_run_one`` task — never on the
worker instance — so concurrent in-flight requests on the same worker
cannot clobber each other's slot tracking. It uses numbered slot keys
(``llm_slot:{server_id}:{0..N-1}``) with atomic ``SET NX PX``. The
acquire iterates slot indices until one succeeds or the deadline
passes; a per-slot heartbeat task re-extends the TTL while the slot is
held; crash-safety comes from the TTL expiring automatically if the
owning process dies without releasing.

Wire-up: :func:`transport_lifecycle.ensure_transport_ready` constructs
one instance and passes it to :class:`LlmRouter`, which forwards it to
every :class:`QueuedServerWorker` via kwarg. The same singleton spans
both main process and subprocess because both run the same
``ensure_transport_ready`` with the same ``REDIS_URL`` env var.

The interface :class:`QueuedServerWorker` expects
(see ``queued_server_worker.py:486-500, 515-518, 535-538``):

* ``async acquire(server_id: int, max_concurrent: int, timeout_ms: int) -> Optional[int]``
* ``async release(server_id: int, slot_index: int) -> None``
* ``async extend(server_id: int, slot_index: int) -> None``
* ``heartbeat_interval_seconds() -> float`` (optional)
"""

from __future__ import annotations

import asyncio
import logging
import os
import random
import time
from typing import Any, Optional

logger = logging.getLogger(__name__)


# Key template. A process's slot holder is identified by a random token
# stored as the value, so releases can double-check they're releasing
# their own slot (defensive — we never want to release a peer's slot).
# ``prefix`` is ``llm_slot`` for per-server slots and ``llm_group`` for
# cross-server resource-group slots — the two share the same acquire/release
# machinery, keyed on a string identity (server id or group name).
_KEY = "{prefix}:{ident}:{slot_index}"
_SERVER_PREFIX = "llm_slot"
_GROUP_PREFIX = "llm_group"


class DistributedServerSemaphore:
    """Cross-process slot counter backed by Redis.

    Construct from :func:`transport_lifecycle.ensure_transport_ready`
    using the same ``REDIS_URL`` as the rest of the service. Methods
    are process-local fast paths — Redis does the actual coordination.
    """

    def __init__(
        self,
        redis_client: Any,
        *,
        default_ttl_seconds: int = 600,
        heartbeat_seconds: int = 30,
        acquire_retry_sleep_seconds: float = 0.05,
    ) -> None:
        """
        Args:
        redis_client: An ``aioredis.Redis`` instance. Must support
        ``set(key, value, nx=True, px=int)``, ``delete(key)``,
        ``get(key)``, and ``pexpire(key, int)``. Both ``decode_responses=True``
        and ``decode_responses=False`` are supported.
        default_ttl_seconds: How long a held slot key lives before
        Redis evicts it automatically. Chosen to be longer than
        the longest realistic single LLM request so a healthy
        holder doesn't lose its slot between heartbeats.
        heartbeat_seconds: Interval for :meth:`extend` calls from
        the owner's heartbeat task. Should be ~TTL / 3 so two
        missed heartbeats still leave the slot alive.
        acquire_retry_sleep_seconds: How long to sleep between
        :meth:`acquire` retry rounds when no slot is free. Small
        enough to feel responsive, large enough to avoid
        hammering Redis.
        """
        self._redis = redis_client
        self._ttl_seconds = default_ttl_seconds
        self._heartbeat_seconds = heartbeat_seconds
        self._retry_sleep = acquire_retry_sleep_seconds
        # Per-process holder token. Stored as the Redis slot value so we
        # can prove ownership before releasing / extending.
        self._owner_token = f"{os.getpid()}-{int(time.time() * 1000)}-{random.randint(0, 0xFFFF):04x}"

    # ── public API consumed by QueuedServerWorker ────────────────────

    async def acquire(
        self,
        *,
        server_id: int,
        max_concurrent: int,
        timeout_ms: int,
    ) -> Optional[int]:
        """Acquire one of ``max_concurrent`` per-server slots for ``server_id``."""
        return await self._acquire_core(
            prefix=_SERVER_PREFIX, ident=str(server_id), label=f"server_id={server_id}",
            max_concurrent=max_concurrent, timeout_ms=timeout_ms,
        )

    async def acquire_group(
        self,
        *,
        group: str,
        max_concurrent: int,
        timeout_ms: int,
    ) -> Optional[int]:
        """Acquire one of ``max_concurrent`` shared slots for a resource group.

        Servers in the same resource group (e.g. two CPU-bound llama-servers
        that thrash the same cores/RAM) hold a single set of group slots, so the
        group's total in-flight requests can be capped below the sum of the
        members' per-server caps. Acquired OUTERMOST (before the per-server slot).
        """
        return await self._acquire_core(
            prefix=_GROUP_PREFIX, ident=group, label=f"group={group}",
            max_concurrent=max_concurrent, timeout_ms=timeout_ms,
        )

    async def _acquire_core(
        self,
        *,
        prefix: str,
        ident: str,
        label: str,
        max_concurrent: int,
        timeout_ms: int,
    ) -> Optional[int]:
        """Shared NX/TTL slot acquire for both per-server and group slots.

        Returns the slot index on success, ``None`` if no slot became free
        within ``timeout_ms``. Iteration order is randomized per-call to avoid
        two processes always hammering slot 0 first under light load.
        """
        if max_concurrent <= 0:
            logger.warning(
                "DistributedServerSemaphore.acquire(%s) called with max_concurrent=%d; "
                "treating as unbounded (no slot held)",
                label, max_concurrent,
            )
            return None

        deadline = time.monotonic() + (timeout_ms / 1000.0)
        ttl_ms = self._ttl_seconds * 1000
        attempts = 0
        start_monotonic = time.monotonic()
        WAIT_LOG_INTERVAL_S = 5.0
        next_wait_log = start_monotonic + WAIT_LOG_INTERVAL_S

        while True:
            attempts += 1
            indices = list(range(max_concurrent))
            random.shuffle(indices)

            for idx in indices:
                key = _KEY.format(prefix=prefix, ident=ident, slot_index=idx)
                try:
                    ok = await self._redis.set(
                        key, self._owner_token, nx=True, px=ttl_ms,
                    )
                except Exception as exc:
                    logger.warning(
                        "DistributedServerSemaphore.acquire Redis error on %s: %s",
                        key, exc,
                    )
                    ok = None

                if ok:
                    waited = time.monotonic() - start_monotonic
                    if waited >= WAIT_LOG_INTERVAL_S:
                        logger.info(
                            "DistributedServerSemaphore.acquire: got slot %d on "
                            "%s after %.1fs wait (attempts=%d)",
                            idx, label, waited, attempts,
                        )
                    return idx

            remaining = deadline - time.monotonic()
            if remaining <= 0:
                logger.warning(
                    "DistributedServerSemaphore.acquire TIMEOUT for %s "
                    "(max_concurrent=%d, attempts=%d, timeout_ms=%d, waited=%.1fs)",
                    label, max_concurrent, attempts, timeout_ms,
                    time.monotonic() - start_monotonic,
                )
                return None

            now = time.monotonic()
            if now >= next_wait_log:
                holders: list[str] = []
                for idx in range(max_concurrent):
                    key = _KEY.format(prefix=prefix, ident=ident, slot_index=idx)
                    try:
                        current = await self._redis.get(key)
                    except Exception:
                        current = None
                    if current is None:
                        holders.append(f"[{idx}]=free")
                        continue
                    if isinstance(current, (bytes, bytearray)):
                        try:
                            current = current.decode("utf-8")
                        except Exception:
                            current = "<bytes>"
                    mine = "*" if current == self._owner_token else ""
                    holders.append(f"[{idx}]={current}{mine}")
                logger.info(
                    "DistributedServerSemaphore.acquire: waiting for slot on "
                    "%s (attempts=%d, waited=%.1fs, remaining=%.1fs, "
                    "max_concurrent=%d, holders=%s, our_token=%s)",
                    label, attempts, now - start_monotonic, remaining,
                    max_concurrent, holders, self._owner_token,
                )
                next_wait_log = now + WAIT_LOG_INTERVAL_S

            await asyncio.sleep(min(self._retry_sleep, remaining))

    async def release(self, *, server_id: int, slot_index: int) -> None:
        """Release a per-server slot previously acquired by this process."""
        await self._release_core(prefix=_SERVER_PREFIX, ident=str(server_id), slot_index=slot_index)

    async def release_group(self, *, group: str, slot_index: int) -> None:
        """Release a resource-group slot previously acquired by this process."""
        await self._release_core(prefix=_GROUP_PREFIX, ident=group, slot_index=slot_index)

    async def _release_core(
        self,
        *,
        prefix: str,
        ident: str,
        slot_index: int,
    ) -> None:
        """Compare-and-delete release shared by server + group slots.

        If the slot TTL already expired and was re-acquired by a peer, we don't
        accidentally delete their lock. Silent no-op on missing key / foreign owner.
        """
        key = _KEY.format(prefix=prefix, ident=ident, slot_index=slot_index)
        try:
            current = await self._redis.get(key)
        except Exception as exc:
            logger.warning(
                "DistributedServerSemaphore.release get-error on %s: %s",
                key, exc,
            )
            return

        if current is None:
            return  # already expired, nothing to do

        # Normalize bytes → str for comparison when decode_responses=False.
        if isinstance(current, (bytes, bytearray)):
            try:
                current = current.decode("utf-8")
            except Exception:
                current = ""

        if current != self._owner_token:
            # Lock rolled over to a peer (very long call vs. TTL).
            # Don't clobber their lock.
            logger.warning(
                "DistributedServerSemaphore.release: slot %s owned by %r, not our "
                "token %r — skipping delete",
                key, current, self._owner_token,
            )
            return

        try:
            await self._redis.delete(key)
        except Exception as exc:
            logger.warning(
                "DistributedServerSemaphore.release delete-error on %s: %s",
                key, exc,
            )

    async def extend(self, *, server_id: int, slot_index: int) -> None:
        """Re-extend the TTL on a held per-server slot."""
        await self._extend_core(prefix=_SERVER_PREFIX, ident=str(server_id), slot_index=slot_index)

    async def extend_group(self, *, group: str, slot_index: int) -> None:
        """Re-extend the TTL on a held resource-group slot."""
        await self._extend_core(prefix=_GROUP_PREFIX, ident=group, slot_index=slot_index)

    async def _extend_core(
        self,
        *,
        prefix: str,
        ident: str,
        slot_index: int,
    ) -> None:
        """Ownership-checked PEXPIRE shared by server + group slots.

        Called from the per-request heartbeat while a request is in flight. Uses
        PEXPIRE so we don't replace the owner token. Verifies ownership before
        extending — if the TTL lapsed and a peer took the slot, don't extend it.
        """
        key = _KEY.format(prefix=prefix, ident=ident, slot_index=slot_index)
        try:
            current = await self._redis.get(key)
            if current is None:
                # TTL lapsed. Don't recreate the lock here — the caller
                # should notice via the next call path.
                logger.debug(
                    "DistributedServerSemaphore.extend: slot %s already expired; "
                    "caller should re-acquire",
                    key,
                )
                return
            if isinstance(current, (bytes, bytearray)):
                try:
                    current = current.decode("utf-8")
                except Exception:
                    current = ""
            if current != self._owner_token:
                # Peer now owns it. Don't touch.
                return
            await self._redis.pexpire(key, self._ttl_seconds * 1000)
        except Exception as exc:
            logger.warning(
                "DistributedServerSemaphore.extend error on %s: %s",
                key, exc,
            )

    def heartbeat_interval_seconds(self) -> float:
        """Return the heartbeat cadence for :meth:`QueuedServerWorker._heartbeat_loop`."""
        return float(self._heartbeat_seconds)

    @property
    def owner_token(self) -> str:
        """This process's owner token. Exposed for logging / tests."""
        return self._owner_token

    # ── cleanup helpers ─────────────────────────────────────────────

    async def _scan_both(self):
        """Yield every slot key across both the server and group namespaces."""
        for pattern in (f"{_SERVER_PREFIX}:*", f"{_GROUP_PREFIX}:*"):
            async for key in self._redis.scan_iter(match=pattern):
                yield key

    async def release_all_owned(self) -> int:
        """Delete every slot key in Redis whose value matches our owner token.

        Called from the subprocess SIGTERM/shutdown path so a cleanly-killed
        process releases its slots immediately instead of waiting for TTL.
        Also safe to call on main-process shutdown.

        Returns the number of keys actually deleted. Silently no-ops when
        Redis is unavailable.
        """
        if self._redis is None:
            return 0
        released = 0
        try:
            async for key in self._scan_both():
                try:
                    current = await self._redis.get(key)
                except Exception:
                    continue
                if current is None:
                    continue
                if isinstance(current, (bytes, bytearray)):
                    try:
                        current = current.decode("utf-8")
                    except Exception:
                        continue
                if current != self._owner_token:
                    continue
                try:
                    if await self._redis.delete(key):
                        released += 1
                except Exception:
                    continue
        except Exception as exc:
            logger.warning(
                "DistributedServerSemaphore.release_all_owned scan error: %s", exc,
            )
            return released
        if released:
            logger.info(
                "DistributedServerSemaphore.release_all_owned: released %d slot(s) "
                "owned by %s",
                released, self._owner_token,
            )
        return released

    async def force_release(self, server_id: int) -> int:
        """Delete every slot key for ``server_id`` regardless of owner token.

        Admin-only recovery path for the "stuck holder" case: a previous
        task acquired the slot, then became unresponsive (hung HTTP call,
        unhandled exception before the release, etc.). Normal TTL expiry
        takes up to ``slot_ttl_seconds`` (1200s default) which stalls
        production for 20 minutes.

        Returns the number of slot keys actually deleted. Caller should
        surface this count so operators know whether anything was cleared.
        """
        if self._redis is None:
            return 0
        pattern = f"llm_slot:{server_id}:*"
        released = 0
        try:
            async for key in self._redis.scan_iter(match=pattern):
                try:
                    if await self._redis.delete(key):
                        released += 1
                except Exception:
                    continue
        except Exception as exc:
            logger.warning(
                "DistributedServerSemaphore.force_release server_id=%d scan error: %s",
                server_id, exc,
            )
            return released
        if released:
            logger.warning(
                "DistributedServerSemaphore.force_release: forcibly released %d "
                "slot(s) on server_id=%d (admin override)",
                released, server_id,
            )
        return released

    async def reap_dead_owners(self) -> int:
        """Reclaim slot keys whose owner-token PID is no longer alive on this host.

        Called from :func:`transport_lifecycle.ensure_transport_ready` at startup
        so a SIGKILL'd / OOM'd / crashed previous subprocess's leases don't
        block a fresh subprocess for up to the full TTL (20 min).

        Owner tokens are formatted as ``{pid}-{monotonic_ms}-{hex}``. PID is
        probed with ``os.kill(pid, 0)``; ``ProcessLookupError`` means dead →
        reclaim. We never reap our own slots or slots whose owner format we
        don't recognise. Returns the number of keys deleted.
        """
        if self._redis is None:
            return 0
        reaped = 0
        our_pid = os.getpid()
        dead_pids: set[int] = set()
        try:
            async for key in self._scan_both():
                try:
                    current = await self._redis.get(key)
                except Exception:
                    continue
                if current is None:
                    continue
                if isinstance(current, (bytes, bytearray)):
                    try:
                        current = current.decode("utf-8")
                    except Exception:
                        continue
                # Token shape: {pid}-{monotonic_ms}-{hex}
                try:
                    pid_str = current.split("-", 1)[0]
                    pid = int(pid_str)
                except (ValueError, AttributeError, IndexError):
                    continue
                if pid == our_pid:
                    continue  # our own lease — never reap
                try:
                    os.kill(pid, 0)
                except ProcessLookupError:
                    # Dead PID — reclaim the slot.
                    try:
                        if await self._redis.delete(key):
                            reaped += 1
                            dead_pids.add(pid)
                    except Exception:
                        continue
                except (PermissionError, OSError):
                    # Alive under a different user, or probe blocked — leave it.
                    continue
        except Exception as exc:
            logger.warning(
                "DistributedServerSemaphore.reap_dead_owners scan error: %s", exc,
            )
            return reaped
        if reaped:
            logger.info(
                "DistributedServerSemaphore.reap_dead_owners: reclaimed %d stale "
                "slot(s) from dead PID(s) %s",
                reaped, sorted(dead_pids),
            )
        return reaped

    # ── lifecycle ───────────────────────────────────────────────────

    async def close(self) -> None:
        """Nothing to clean up — the Redis client is owned by the caller."""
        return


async def build_distributed_semaphore(
    redis_url: Optional[str],
    *,
    default_ttl_seconds: int = 600,
    heartbeat_seconds: int = 30,
) -> Optional[DistributedServerSemaphore]:
    """Factory for :class:`DistributedServerSemaphore` given a URL.

    Returns ``None`` (no distributed coordination; local semaphores
    only) when Redis is unreachable or ``redis_url`` is empty. Callers
    pass the returned instance to :class:`LlmRouter` via kwarg; when
    ``None`` is passed the router falls back to pure local semaphores —
    functionally correct for a single-process deployment.

    Failure semantics: if Redis is up at startup and goes down later,
    :meth:`acquire` returns ``None`` (causing the worker to raise
    :class:`DistributedSlotUnavailable` → router moves to next worker).
    If Redis was never reachable, we return ``None`` here and the
    router uses local semaphores only.
    """
    if not redis_url:
        logger.info(
            "DistributedServerSemaphore: no REDIS_URL configured; "
            "cross-process slot coordination disabled"
        )
        return None

    try:
        import redis.asyncio as aioredis
        client = aioredis.from_url(
            redis_url,
            decode_responses=False,  # we compare tokens as bytes/str both work
            socket_connect_timeout=5,
        )
        await client.ping()
    except Exception as exc:
        logger.warning(
            "DistributedServerSemaphore: Redis unreachable at startup (%s); "
            "cross-process slot coordination disabled",
            exc,
        )
        return None

    sem = DistributedServerSemaphore(
        client,
        default_ttl_seconds=default_ttl_seconds,
        heartbeat_seconds=heartbeat_seconds,
    )
    logger.info(
        "DistributedServerSemaphore: active (TTL=%ds, heartbeat=%ds, owner=%s)",
        default_ttl_seconds, heartbeat_seconds, sem._owner_token,
    )
    return sem


__all__ = [
    "DistributedServerSemaphore",
    "build_distributed_semaphore",
]
