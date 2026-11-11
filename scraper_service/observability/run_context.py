"""Contextvars-backed run context for log correlation.

Every log line emitted while a scraper run is active should carry the
``run_id`` (and optionally ``worker_id``) so that downstream log
aggregators can correlate the noisy chain of fetcher / extractor /
pipeline messages back to a single run.

Use :func:`set_run_context` as an async-safe context manager that pushes
values onto a contextvar stack on entry and restores the previous values
on exit. The :class:`RunContextLogFilter` reads the current values and
attaches them to every :class:`logging.LogRecord`.
"""

from __future__ import annotations

import contextlib
from contextvars import ContextVar
from typing import Iterator, Optional, Union

# ContextVars carry per-task state across ``await`` boundaries, which is
# exactly what we need for an asyncio scraper. ``None`` means "no active
# run" — the log filter tolerates that and simply omits the field.
current_run_id: ContextVar[Optional[Union[int, str]]] = ContextVar(
    "current_run_id", default=None
)
current_worker_id: ContextVar[Optional[str]] = ContextVar(
    "current_worker_id", default=None
)


def get_run_id() -> Optional[Union[int, str]]:
    """Return the active run id, or ``None`` if no run is active."""
    return current_run_id.get()


def get_worker_id() -> Optional[str]:
    """Return the active worker id, or ``None`` if unset."""
    return current_worker_id.get()


@contextlib.contextmanager
def set_run_context(
    run_id: Optional[Union[int, str]],
    worker_id: Optional[str] = None,
) -> Iterator[None]:
    """Push run/worker identifiers onto the contextvar stack.

    Restores the previous values on exit, so nested runs (or runs
    triggered from within a worker that already has a worker_id set)
    behave correctly.
    """
    run_token = current_run_id.set(run_id)
    worker_token = current_worker_id.set(worker_id) if worker_id is not None else None
    try:
        yield
    finally:
        current_run_id.reset(run_token)
        if worker_token is not None:
            current_worker_id.reset(worker_token)


def clear_run_context() -> None:
    """Forcibly clear the current run context.

    Prefer :func:`set_run_context` as a context manager. This helper
    exists for code paths that cannot use ``with`` (e.g. error handlers
    that need to clear correlation before re-raising).
    """
    current_run_id.set(None)
    current_worker_id.set(None)
