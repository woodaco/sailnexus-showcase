"""
Log management endpoints for the Python scraper service
"""
import json
import logging
import threading
from datetime import datetime, timedelta, timezone
from typing import Dict, Any, List, Optional
from fastapi import APIRouter, Query, HTTPException
from fastapi.responses import StreamingResponse
from enum import Enum
import io

logger = logging.getLogger(__name__)

router = APIRouter()

# Maximum number of in-memory log entries retained for the API; oldest entries
# are evicted once this cap is reached. Tuned for a few MB of memory at most.
MAX_LOG_ENTRIES: int = 10_000
# Default cap on entries returned by GET /logs when the caller does not
# specify ``maxEntries``. Keeps responses bounded for the admin UI.
DEFAULT_LOG_QUERY_LIMIT: int = 1_000
# Width of the divider line written into the txt-format export header.
_TXT_EXPORT_DIVIDER_WIDTH: int = 80
# Mapping of API-facing time-range tokens to their ``timedelta`` window.
# Keys mirror the values the admin UI sends; ``"all"`` is handled by the
# caller as a no-op and intentionally absent here.
_TIME_RANGE_DELTAS: Dict[str, timedelta] = {
    "5m": timedelta(minutes=5),
    "15m": timedelta(minutes=15),
    "1h": timedelta(hours=1),
    "6h": timedelta(hours=6),
    "24h": timedelta(hours=24),
}

# In-memory log storage (in production, use a proper logging system)
_log_entries: List[Dict[str, Any]] = []
_log_entries_lock = threading.Lock()
_log_id_counter = 0

class LogLevel(str, Enum):
    DEBUG = "DEBUG"
    INFO = "INFO"
    WARNING = "WARNING"
    ERROR = "ERROR"
    CRITICAL = "CRITICAL"

def add_log_entry(
    level: str,
    message: str,
    logger: str,
    module: Optional[str] = None,
    function: Optional[str] = None,
    line: Optional[int] = None,
    run_id: Optional[int] = None,
    worker_id: Optional[str] = None,
    url: Optional[str] = None,
    extra: Optional[Dict[str, Any]] = None
) -> None:
    """Add a log entry to the in-memory store (thread-safe)"""
    global _log_id_counter

    with _log_entries_lock:
        _log_id_counter += 1
        entry_id = _log_id_counter

        entry = {
            "id": f"{datetime.now(timezone.utc).timestamp()}_{entry_id}",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "level": level,
            "message": message,
            "logger": logger,
            "module": module,
            "function": function,
            "line": line,
            "runId": run_id,
            "workerId": worker_id,
            "url": url,
            "extra": extra or {}
        }

        _log_entries.insert(0, entry)  # Add to beginning for recent-first ordering

        # Trim to max entries
        if len(_log_entries) > MAX_LOG_ENTRIES:
            _log_entries.pop()

def filter_logs(
    logs: List[Dict[str, Any]],
    level: Optional[str] = None,
    logger: Optional[str] = None,
    run_id: Optional[str] = None,
    worker_id: Optional[str] = None,
    time_range: Optional[str] = None,
    search: Optional[str] = None
) -> List[Dict[str, Any]]:
    """Filter log entries based on criteria"""
    filtered = logs
    
    # Level filter
    if level and level != "all":
        filtered = [log for log in filtered if log["level"] == level]
    
    # Logger filter
    if logger and logger != "all":
        filtered = [log for log in filtered if log["logger"] == logger]
    
    # Run ID filter
    if run_id and run_id != "all":
        try:
            run_id_int = int(run_id)
            filtered = [log for log in filtered if log.get("runId") == run_id_int]
        except ValueError:
            pass
    
    # Worker ID filter
    if worker_id and worker_id != "all":
        filtered = [log for log in filtered if log.get("workerId") == worker_id]
    
    # Time range filter
    if time_range and time_range != "all":
        delta = _TIME_RANGE_DELTAS.get(time_range)
        if delta is not None:
            cutoff_time = datetime.now(timezone.utc) - delta
            filtered = [
                log for log in filtered
                if datetime.fromisoformat(log["timestamp"].replace("Z", "+00:00")) >= cutoff_time
            ]
    
    # Search filter
    if search:
        search_lower = search.lower()
        filtered = [
            log for log in filtered 
            if search_lower in log["message"].lower() or
               search_lower in log["logger"].lower() or
               (log.get("url") and search_lower in log["url"].lower())
        ]
    
    return filtered

@router.get("/logs")
async def get_logs(
    level: Optional[str] = Query(None, description="Filter by log level"),
    logger: Optional[str] = Query(None, description="Filter by logger name"),
    runId: Optional[str] = Query(None, description="Filter by run ID"),
    workerId: Optional[str] = Query(None, description="Filter by worker ID"),
    timeRange: Optional[str] = Query(None, description="Filter by time range"),
    search: Optional[str] = Query(None, description="Search in log messages"),
    maxEntries: int = Query(DEFAULT_LOG_QUERY_LIMIT, description="Maximum number of log entries to return")
):
    """Get filtered log entries"""
    try:
        filtered_logs = filter_logs(
            _log_entries,
            level=level,
            logger=logger,
            run_id=runId,
            worker_id=workerId,
            time_range=timeRange,
            search=search
        )
        
        # Limit results
        limited_logs = filtered_logs[:maxEntries]
        
        return {
            "logs": limited_logs,
            "total": len(filtered_logs),
            "returned": len(limited_logs),
            "filters": {
                "level": level,
                "logger": logger,
                "runId": runId,
                "workerId": workerId,
                "timeRange": timeRange,
                "search": search
            }
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail="Internal server error")

@router.get("/logs/export")
async def export_logs(
    level: Optional[str] = Query(None, description="Filter by log level"),
    logger: Optional[str] = Query(None, description="Filter by logger name"),
    runId: Optional[str] = Query(None, description="Filter by run ID"),
    workerId: Optional[str] = Query(None, description="Filter by worker ID"),
    timeRange: Optional[str] = Query(None, description="Filter by time range"),
    search: Optional[str] = Query(None, description="Search in log messages"),
    format: str = Query("json", description="Export format: json or txt")
):
    """Export filtered log entries"""
    try:
        filtered_logs = filter_logs(
            _log_entries,
            level=level,
            logger=logger,
            run_id=runId,
            worker_id=workerId,
            time_range=timeRange,
            search=search
        )
        
        if format == "json":
            export_data = {
                "exported_at": datetime.now(timezone.utc).isoformat(),
                "total_entries": len(filtered_logs),
                "filters": {
                    "level": level,
                    "logger": logger,
                    "runId": runId,
                    "workerId": workerId,
                    "timeRange": timeRange,
                    "search": search
                },
                "logs": filtered_logs
            }
            
            json_str = json.dumps(export_data, indent=2)

            return StreamingResponse(
                io.BytesIO(json_str.encode()),
                media_type="application/json",
                headers={"Content-Disposition": f"attachment; filename=python-service-logs-{datetime.now().strftime('%Y%m%d_%H%M%S')}.json"}
            )
        
        elif format == "txt":
            lines = []
            lines.append(f"Python Service Logs Export - {datetime.now(timezone.utc).isoformat()}")
            lines.append(f"Total Entries: {len(filtered_logs)}")
            lines.append("-" * _TXT_EXPORT_DIVIDER_WIDTH)
            
            for log in filtered_logs:
                lines.append(f"[{log['timestamp']}] {log['level']} - {log['logger']}")
                lines.append(f"  {log['message']}")
                if log.get('runId'):
                    lines.append(f"  Run ID: {log['runId']}")
                if log.get('workerId'):
                    lines.append(f"  Worker ID: {log['workerId']}")
                if log.get('url'):
                    lines.append(f"  URL: {log['url']}")
                if log.get('extra'):
                    lines.append(f"  Extra: {json.dumps(log['extra'])}")
                lines.append("")
            
            content = "\n".join(lines)
            
            return StreamingResponse(
                io.BytesIO(content.encode()),
                media_type="text/plain",
                headers={"Content-Disposition": f"attachment; filename=python-service-logs-{datetime.now().strftime('%Y%m%d_%H%M%S')}.txt"}
            )
        
        else:
            raise HTTPException(status_code=400, detail="Unsupported format. Use 'json' or 'txt'")
            
    except Exception as e:
        raise HTTPException(status_code=500, detail="Internal server error")

@router.post("/logs/clear")
async def clear_logs():
    """Clear all log entries"""
    try:
        _log_entries.clear()
        return {"message": "Log entries cleared", "timestamp": datetime.now(timezone.utc).isoformat()}
    except Exception as e:
        raise HTTPException(status_code=500, detail="Internal server error")

# Custom log handler to capture logs from the application
class APILogHandler(logging.Handler):
    """Custom log handler that captures logs for the API"""
    
    def emit(self, record):
        try:
            # Extract information from the log record
            level = record.levelname
            message = self.format(record)
            logger = record.name
            module = getattr(record, 'module', None)
            function = getattr(record, 'funcName', None)
            line = getattr(record, 'lineno', None)
            
            # Extract additional context if available
            run_id = getattr(record, 'run_id', None)
            worker_id = getattr(record, 'worker_id', None)
            url = getattr(record, 'url', None)
            extra = getattr(record, 'extra', None)
            
            # Add to log entries
            add_log_entry(
                level=level,
                message=message,
                logger=logger,
                module=module,
                function=function,
                line=line,
                run_id=run_id,
                worker_id=worker_id,
                url=url,
                extra=extra
            )
            
        except Exception:
            # Don't let logging errors break the application
            # Note: Cannot use logger here as it would cause infinite recursion in a log handler
            # handleError uses sys.exc_info() internally for proper error reporting
            self.handleError(record)

# Initialize the log handler
def setup_log_capture():
    """Setup log capture for the API"""
    root_logger = logging.getLogger()
    
    # Create and configure the API log handler
    api_handler = APILogHandler()
    api_handler.setLevel(logging.INFO)
    
    # Create a formatter
    formatter = logging.Formatter(
        '%(asctime)s - %(name)s - %(levelname)s - %(message)s'
    )
    api_handler.setFormatter(formatter)
    
    # Add the handler to the root logger
    root_logger.addHandler(api_handler)
    
    # Add some initial log entries for testing
    add_log_entry(
        level="INFO",
        message="Python scraper service log capture initialized",
        logger="scraper_service.api.log_endpoints",
        module="log_endpoints",
        function="setup_log_capture"
    )

# Call setup when module is imported
setup_log_capture()