"""Cancellation polling helpers for long-running scrape operations.

The Redis cancellation key (``scraper:run:{run_id}:cancel_requested``) is
set by .NET when an operator requests cancellation. The orchestrator's
``SessionManager`` polls it per URL, but individual page renders inside
Crawl4AI / Playwright / FlareSolverr can take 60-120s and previously
ran to completion regardless of the signal. This module provides:

- ``raise_if_cancelled(run_id)`` — single point check that raises
  ``RunCancelledError`` when the signal is set.
- ``watchdog(run_id, coro)`` — async context that races a long task
  against a periodic cancellation poll, cancelling the task and
  raising ``RunCancelledError`` if the signal flips mid-flight.

``RunCancelledError`` is an alias of the canonical
``ScrapingCancelledException`` so existing handlers (orchestrator,
session manager) continue to catch it.
"""

from cancellation.poller import (
    RunCancelledError,
    raise_if_cancelled,
    watchdog,
)

__all__ = ["RunCancelledError", "raise_if_cancelled", "watchdog"]
