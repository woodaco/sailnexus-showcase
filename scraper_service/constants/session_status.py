"""
Single source of truth for all session/process status strings.
"""


class SessionStatus:
    INITIALIZING = "initializing"
    DISCOVERING = "discovering"
    SCRAPING = "scraping"
    PROCESSING = "processing"
    ACCEPTED = "accepted"
    COMPLETED = "completed"
    FAILED = "failed"
    CANCELLED = "cancelled"
    UNKNOWN = "unknown"
    READY = "ready"
    COMPLETED_NO_RESULTS = "completed_no_results"
    OK = "ok"
    ERROR = "error"
    RUNNING = "running"
    HEALTH_OK = "C4AI_HEALTH_OK"
