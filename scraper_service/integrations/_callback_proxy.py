"""Lazy proxy to the process-global CallbackPublisher.

Modules that built their ``aspnet_client = get_aspnet_client()`` reference
at import time (before the publisher is wired up in lifespan startup)
now do ``aspnet_client = LazyCallbackProxy()`` instead. Every
``await aspnet_client.report_X(...)`` resolves the current
``CallbackPublisher`` on the fly and degrades to ``None`` when Redis is
unavailable.
"""
from __future__ import annotations

from typing import Any

from integrations.callback_publisher import get_callback_publisher


class LazyCallbackProxy:
    """Forward every attribute access to the live CallbackPublisher."""

    def __bool__(self) -> bool:  # remain truthy for legacy ``if client:`` checks
        return True

    def __getattr__(self, name: str) -> Any:
        async def _call(*args: Any, **kwargs: Any) -> Any:
            cp = get_callback_publisher()
            if cp is None:
                return None
            fn = getattr(cp, name, None)
            if fn is None:
                return None
            return await fn(*args, **kwargs)
        return _call


__all__ = ["LazyCallbackProxy"]
