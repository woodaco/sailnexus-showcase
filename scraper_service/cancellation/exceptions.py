"""Cancellation exception type — leaf module, no imports of `engines`.

Lives here (not in `engines.session_manager`) to break the import cycle
between `cancellation.poller` and the `engines` package. Re-exported
from `engines.session_manager` for backward-compat with existing
`except ScrapingCancelledException` blocks.
"""

from __future__ import annotations


class ScrapingCancelledException(Exception):
    """Raised when a scraping run is cancelled by the user.

    Allows clean abort of scraping operations. Aliased as
    ``cancellation.RunCancelledError`` for callers that prefer the
    spec name.
    """

    def __init__(self, message: str, run_id: int = None, reason: str = None):
        super().__init__(message)
        self.run_id = run_id
        self.reason = reason
