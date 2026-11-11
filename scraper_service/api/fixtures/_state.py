"""Module-level mutable state shared across the fixture-pipeline split.

Owning these globals in one place lets every helper / route / background-task
module mutate the same single instance, preserving the original behavior of
the monolithic ``fixture_pipeline_api.py``.
"""

import asyncio
from typing import Any, Dict, Optional

# Background-task handle. Mutated by :func:`_start_background_task`,
# :func:`cancel_auto_pipeline`, the cancel route, and ``_cancel_and_reset_if_running``.
_active_task: Optional[asyncio.Task] = None


# Service-availability cache (Addendum 8 L2).
#
# The /status endpoint previously called ``_check_service_available`` twice
# synchronously (flaresolverr + LLM) on every request. Each call has a 5s
# HTTP timeout, so /status could block up to 10s. The admin dashboard polls
# /status every ~3s, which caused every poll to time out with
# "Request to Python service timed out" banners. Fix: a single background
# poller updates this cache every 10s; the hot /status path reads cache.
#
# The cache is module-level (fine for a single-process uvicorn worker; if
# we ever go multi-worker we switch to Redis).
_service_cache: Dict[str, Any] = {
    "flaresolverr_available": False,
    "llm_available": False,
    "last_update": 0.0,
    "last_flaresolverr_url": None,
    "last_llm_url": None,
}
_service_cache_poller_task: Optional["asyncio.Task[Any]"] = None
