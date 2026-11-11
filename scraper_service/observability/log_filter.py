"""Logging filter that injects the active run context into every record.

Attach :class:`RunContextLogFilter` to the root logger (or to any
specific handler) so that every emitted :class:`logging.LogRecord`
carries the ``run_id`` and ``worker_id`` from the current contextvars.
The :class:`StructuredFormatter` already serializes any extra attribute
on the record, so this filter is sufficient to surface correlation IDs
in JSON output without touching every call site.
"""

from __future__ import annotations

import logging

from .run_context import get_run_id, get_worker_id


class RunContextLogFilter(logging.Filter):
    """Stamp every record with the active run/worker correlation IDs.

    The filter never drops records — it always returns ``True``. Fields
    are written only when a value is present so log lines emitted
    outside an active run remain unchanged.
    """

    def filter(self, record: logging.LogRecord) -> bool:
        run_id = get_run_id()
        if run_id is not None and not hasattr(record, "run_id"):
            record.run_id = run_id

        worker_id = get_worker_id()
        if worker_id is not None and not hasattr(record, "worker_id"):
            record.worker_id = worker_id

        return True
