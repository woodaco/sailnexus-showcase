"""Compatibility shim — :mod:`adaptive.dynamic_content_handler` was split into
the :mod:`adaptive.dynamic_content` sub-package. Re-exports the public
``DynamicContentHandler`` symbol so existing imports keep working.
"""

from .dynamic_content import DynamicContentHandler

__all__ = ["DynamicContentHandler"]
