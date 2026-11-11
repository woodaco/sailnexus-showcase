"""LLM router observability — activity stream.

Public surface:

* ``RouterObserver`` — Protocol every observer implements.
* ``NullObserver`` — no-op default; the router always calls into an
  observer, so dispatch is one branchless attribute lookup when nothing
  is plugged in.
* ``InMemoryObserver`` — captures events to a deque for tests.
* ``RedisStreamObserver`` — production observer; publishes typed events
  to the ``llm:activity`` Redis stream for the .NET consumer.
* ``TokenBatcher`` — per-request 100 ms windowed token counter.
* ``ActivityEventKind`` — string enum of every event kind on the wire.
* ``set_observer`` / ``get_observer`` — process-wide observer registry.

The router and worker only know about ``RouterObserver``. The choice
of implementation is wired in ``main.py``'s lifespan after Redis is up.
"""

from .llm_cancellation import (
    LlmCancellationSignal,
    get_llm_cancellation_signal,
    set_llm_cancellation_signal,
)
from .router_observer import (
    ActivityEventKind,
    InMemoryObserver,
    NullObserver,
    RouterObserver,
    ServerLoadSnapshot,
    get_observer,
    set_observer,
)
from .token_batcher import TokenBatcher

__all__ = [
    "ActivityEventKind",
    "InMemoryObserver",
    "LlmCancellationSignal",
    "NullObserver",
    "RouterObserver",
    "ServerLoadSnapshot",
    "TokenBatcher",
    "get_llm_cancellation_signal",
    "get_observer",
    "set_llm_cancellation_signal",
    "set_observer",
]
