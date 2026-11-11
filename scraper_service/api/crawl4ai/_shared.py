"""Shared state and helpers for crawl4ai API sub-routers.

Module-level globals (active_sessions, scraping_tasks, adaptive_orchestrator,
aspnet_client) live here so all sub-routers and external importers (e.g.
admin_api) see the same instances.
"""
import asyncio
from datetime import datetime
from typing import Dict, Any

from integrations._callback_proxy import LazyCallbackProxy
from utils.logging_setup import get_logger
from constants.session_status import SessionStatus
from config import config  # noqa: F401 — re-exported so sub-routers and tests reach a single config attribute via api.crawl4ai._shared.config

logger = get_logger(__name__)

active_sessions: Dict[str, Dict[str, Any]] = {}
scraping_tasks: Dict[str, asyncio.Task] = {}

MAX_ACTIVE_SESSIONS = 500


def _evict_old_sessions():
    """Evict oldest terminal sessions when active_sessions exceeds MAX_ACTIVE_SESSIONS."""
    if len(active_sessions) <= MAX_ACTIVE_SESSIONS:
        return

    terminal_statuses = {SessionStatus.COMPLETED, SessionStatus.FAILED, SessionStatus.CANCELLED, SessionStatus.ERROR}
    terminal = []
    for sid, info in active_sessions.items():
        status = info.get("status", "").lower()
        if status in terminal_statuses:
            started = info.get("started_at", datetime.min)
            if not isinstance(started, datetime):
                started = datetime.min
            terminal.append((started, sid))

    terminal.sort()
    to_remove = len(active_sessions) - MAX_ACTIVE_SESSIONS
    for _, sid in terminal[:max(to_remove, 0)]:
        active_sessions.pop(sid, None)
        scraping_tasks.pop(sid, None)


adaptive_orchestrator = None


def update_orchestrator_reference(orchestrator):
    """Update the global orchestrator reference for adaptive learning integration."""
    global adaptive_orchestrator
    adaptive_orchestrator = orchestrator


aspnet_client = LazyCallbackProxy()
