"""Sub-package for the split ``api.monitoring_routes`` module.

All sub-modules register their endpoints on the same shared ``router``
defined in ``_shared``, preserving every original URL path.
"""

from . import _shared  # noqa: F401
from . import errors_performance  # noqa: F401
from . import health_basic  # noqa: F401
from . import hardening_tracing  # noqa: F401
from . import health_extras  # noqa: F401

from ._shared import router, logger

__all__ = ["router", "logger"]
