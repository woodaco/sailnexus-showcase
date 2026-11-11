"""Internal package for the :class:`Config` class split.

Re-exports :class:`Config` so the legacy ``config.core`` module remains a
flat public path.
"""

from .config_class import Config

__all__ = ["Config"]
