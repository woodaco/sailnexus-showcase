"""The shared concurrency contract for LLM dispatch.

Both legs of the transport gate concurrent work, but with mechanisms honest to
what they're limiting:

* **Local** servers are slot-limited — ``QueuedServerWorker`` is the realization
  (a fixed ``asyncio.Semaphore`` of ``--parallel`` slots + a distributed slot
  semaphore). It is intentionally NOT refactored to inherit this ABC (load-bearing,
  well-tested); it satisfies the same "admit → run → release" contract informally.
* **Cloud** providers are rate-limited (RPM/TPM over a sliding window) plus an
  instantaneous concurrency ceiling — ``ProviderGate`` is the realization.

This ABC is the cloud-side formalization so both paths can be reasoned about with
one contract: gate a call, retrying transient failures, never exceeding the limit.
"""

from __future__ import annotations

from abc import ABC, abstractmethod
from typing import Awaitable, Callable, Optional, TypeVar

T = TypeVar("T")


class ConcurrencyGate(ABC):
    """Admit a call under a concurrency/rate limit, run it, release."""

    @abstractmethod
    async def run(
        self,
        call: Callable[[], Awaitable[T]],
        *,
        est_tokens: int = 0,
        deadline_s: Optional[float] = None,
    ) -> T:
        """Run ``call`` (a zero-arg coroutine factory) under this gate.

        ``call`` may be invoked more than once if the gate's retry policy
        re-attempts a transient failure. ``est_tokens`` feeds token-rate
        admission (ignored by gates without a token budget). ``deadline_s``
        bounds total retry backoff so a gate never blows past the op timeout.
        """
        raise NotImplementedError


__all__ = ["ConcurrencyGate"]
