"""Sub-package for the split ``api.admin_api`` module.

Importing the leaf modules registers their endpoints on the shared
``router`` defined in ``_shared``.
"""

from . import _shared  # noqa: F401
from . import reset_routes  # noqa: F401
from . import sessions_routes  # noqa: F401
from . import config_routes  # noqa: F401
from . import transport_capture_routes  # noqa: F401

from ._shared import router, logger, verify_admin_api_key

__all__ = ["router", "logger", "verify_admin_api_key"]
