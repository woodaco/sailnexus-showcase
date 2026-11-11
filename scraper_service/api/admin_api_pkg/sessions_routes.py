"""Session cleanup admin endpoints."""

from datetime import datetime, timezone

from ._shared import router, logger


@router.post("/cleanup-sessions")
async def cleanup_sessions(
    max_age_hours: float = 2.0,
    include_terminal: bool = True
):
    """
    Clean up stale scraper sessions.

    This removes:
    - Sessions older than max_age_hours
    - Completed/failed/cancelled sessions (if include_terminal=True)

    Used to clean up zombie sessions after crashes or long interruptions.
    """
    from api.crawl4ai_api import active_sessions, scraping_tasks

    now = datetime.now(timezone.utc)
    stale_threshold_seconds = max_age_hours * 3600
    terminal_statuses = {"completed", "failed", "cancelled", "error"}

    sessions_to_remove = []
    for session_id, session in active_sessions.items():
        started_at = session.get("started_at")
        if started_at:
            if isinstance(started_at, datetime):
                started_at_dt = started_at if started_at.tzinfo else started_at.replace(tzinfo=timezone.utc)
            else:
                try:
                    started_at_dt = datetime.fromisoformat(str(started_at).replace('Z', '+00:00'))
                except (ValueError, TypeError):
                    started_at_dt = now
        else:
            started_at_dt = now

        status = session.get("status", "unknown").lower()
        age_seconds = (now - started_at_dt).total_seconds()

        # Mark for removal if stale or terminal
        if age_seconds > stale_threshold_seconds:
            sessions_to_remove.append(session_id)
        elif status in terminal_statuses and include_terminal:
            sessions_to_remove.append(session_id)

    # Remove marked sessions
    removed_count = 0
    for session_id in sessions_to_remove:
        if session_id in active_sessions:
            del active_sessions[session_id]
            removed_count += 1
        if session_id in scraping_tasks:
            del scraping_tasks[session_id]

    logger.info(f"Admin: Cleaned up {removed_count} stale/completed sessions")

    return {
        "success": True,
        "removed_count": removed_count,
        "remaining_sessions": len(active_sessions),
        "removed_session_ids": sessions_to_remove,
        "timestamp": datetime.now(timezone.utc).isoformat()
    }


@router.delete("/clear-sessions")
async def clear_all_sessions():
    """
    Clear ALL scraper sessions (use with caution).

    This is a destructive admin action that removes all tracked sessions
    regardless of their state. Use only when necessary.
    """
    from api.crawl4ai_api import active_sessions, scraping_tasks

    count = len(active_sessions)
    active_sessions.clear()
    scraping_tasks.clear()

    logger.warning(f"Admin: Cleared all {count} sessions (admin action)")

    return {
        "success": True,
        "cleared_count": count,
        "message": "All sessions cleared",
        "timestamp": datetime.now(timezone.utc).isoformat()
    }
