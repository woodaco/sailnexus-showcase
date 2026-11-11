"""
Advanced logging configuration for the Python scraper service
"""
import logging
import logging.handlers
import os
import sys
from datetime import datetime, timezone
from pathlib import Path
from typing import Optional
import json

class StructuredFormatter(logging.Formatter):
    """JSON structured logging formatter"""

    def format(self, record: logging.LogRecord) -> str:
        log_entry = {
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "level": record.levelname,
            "logger": record.name,
            "message": record.getMessage(),
            "module": record.module,
            "function": record.funcName,
            "line": record.lineno,
            "process": os.getpid(),
            "thread": record.thread,
        }
        
        # Add exception info if present
        if record.exc_info:
            log_entry["exception"] = self.formatException(record.exc_info)
        
        # Add any extra fields
        for key, value in record.__dict__.items():
            if key not in ['name', 'msg', 'args', 'levelname', 'levelno', 'pathname',
                          'filename', 'module', 'lineno', 'funcName', 'created', 'msecs',
                          'relativeCreated', 'thread', 'threadName', 'processName', 'process',
                          'getMessage', 'exc_info', 'exc_text', 'stack_info']:
                log_entry[key] = value
        
        return json.dumps(log_entry)

class ColoredFormatter(logging.Formatter):
    """Colored console formatter for development"""
    
    COLORS = {
        'DEBUG': '\033[36m',     # Cyan
        'INFO': '\033[32m',      # Green
        'WARNING': '\033[33m',   # Yellow
        'ERROR': '\033[31m',     # Red
        'CRITICAL': '\033[35m',  # Magenta
        'RESET': '\033[0m'       # Reset
    }
    
    def format(self, record: logging.LogRecord) -> str:
        log_color = self.COLORS.get(record.levelname, self.COLORS['RESET'])
        reset_color = self.COLORS['RESET']
        
        # Format timestamp
        timestamp = datetime.now(timezone.utc).strftime("%Y-%m-%d %H:%M:%S")
        
        # Format the message
        message = super().format(record)

        return f"{log_color}[{timestamp}] {record.levelname:8} {record.name:20} | {message}{reset_color}"

def setup_logging(
    log_level: str = "INFO",
    log_dir: Optional[str] = None,
    enable_structured_logging: bool = True,
    enable_file_logging: bool = True,
    max_file_size: int = 10 * 1024 * 1024,  # 10MB
    backup_count: int = 5
) -> logging.Logger:
    """Set up logging for the scraper service.

    Args:
        log_level: Logging level (DEBUG, INFO, WARNING, ERROR, CRITICAL).
        log_dir: Directory for log files (defaults to logs/).
        enable_structured_logging: Enable JSON structured logging.
        enable_file_logging: Enable file logging.
        max_file_size: Maximum size of log files before rotation.
        backup_count: Number of backup log files to keep.

    Returns:
        Configured logger instance.
    """
    
    # Create log directory if it doesn't exist
    if log_dir is None:
        log_dir = Path(__file__).parent.parent / "logs"
    
    log_dir = Path(log_dir)
    try:
        log_dir.mkdir(exist_ok=True)
    except (PermissionError, OSError) as e:
        # If we can't create the log directory, disable file logging
        print(f"WARNING: Cannot create log directory {log_dir}: {e}")
        print("Disabling file logging, using console only")
        enable_file_logging = False
    
    # Convert log level string to logging constant
    numeric_level = getattr(logging, log_level.upper(), logging.INFO)
    
    # Create root logger
    root_logger = logging.getLogger()
    root_logger.setLevel(numeric_level)

    # Clear existing handlers
    for handler in root_logger.handlers[:]:
        root_logger.removeHandler(handler)
    
    # Console handler with colored output and proper encoding for Windows
    if sys.platform.startswith('win'):
        # Force UTF-8 encoding for Windows console
        import io
        sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8', errors='replace')
        sys.stderr = io.TextIOWrapper(sys.stderr.buffer, encoding='utf-8', errors='replace')
    
    console_handler = logging.StreamHandler(sys.stdout)
    console_handler.setLevel(numeric_level)
    
    if enable_structured_logging:
        console_formatter = StructuredFormatter()
    else:
        console_formatter = ColoredFormatter()
    
    console_handler.setFormatter(console_formatter)
    root_logger.addHandler(console_handler)
    
    if enable_file_logging:
        try:
            # Main log file with rotation
            main_log_file = log_dir / "scraper_service.log"
            main_handler = logging.handlers.RotatingFileHandler(
                main_log_file,
                maxBytes=max_file_size,
                backupCount=backup_count
            )
            main_handler.setLevel(numeric_level)
            main_handler.setFormatter(StructuredFormatter())
            root_logger.addHandler(main_handler)
            
            # Error log file (ERROR and above only)
            error_log_file = log_dir / "scraper_errors.log"
            error_handler = logging.handlers.RotatingFileHandler(
                error_log_file,
                maxBytes=max_file_size,
                backupCount=backup_count
            )
            error_handler.setLevel(logging.ERROR)
            error_handler.setFormatter(StructuredFormatter())
            root_logger.addHandler(error_handler)
            
            # Performance log file (for performance metrics)
            perf_log_file = log_dir / "scraper_performance.log"
            perf_handler = logging.handlers.RotatingFileHandler(
                perf_log_file,
                maxBytes=max_file_size,
                backupCount=backup_count
            )
            perf_handler.setLevel(logging.INFO)
            perf_handler.setFormatter(StructuredFormatter())
            
            # Create performance logger
            perf_logger = logging.getLogger("performance")
            perf_logger.addHandler(perf_handler)
            perf_logger.setLevel(logging.INFO)
            
        except (PermissionError, OSError) as e:
            print(f"WARNING: Cannot create log files in {log_dir}: {e}")
            print("File logging disabled, using console only")
    # Continue with console logging only
    
    # Silence noisy third-party loggers that flood DEBUG/INFO with no value.
    noisy_loggers = [
        # HTTP client libraries - extremely verbose with connection details
        "httpcore",
        "httpcore.connection",
        "httpcore.http11",
        "httpcore.http2",
        "httpx",
        "urllib3",
        "urllib3.connectionpool",
        "urllib3.util.retry",
        "requests",

        # Async libraries
        "asyncio",
        "concurrent.futures",

        # Web frameworks
        "uvicorn",
        "uvicorn.access",
        "uvicorn.error",
        "fastapi",
        "starlette",

        # Database/ORM
        "sqlalchemy",
        "sqlalchemy.engine",
        "sqlalchemy.pool",

        # Other noisy libraries
        "charset_normalizer",
        "PIL",
        "matplotlib",
        "brotli",
        "websockets",
        "aiohttp",
        "httptools",
        "watchfiles",
        "hpack",
        "h2",
        "parso",
    ]

    for logger_name in noisy_loggers:
        noisy_logger = logging.getLogger(logger_name)
        noisy_logger.setLevel(logging.WARNING)
        # Prevent propagation to root logger to avoid duplicate messages
        noisy_logger.propagate = True

    # Create service-specific logger
    service_logger = logging.getLogger("scraper_service")
    service_logger.info("Logging system initialized", extra={
        "log_level": log_level,
        "log_dir": str(log_dir),
        "structured_logging": enable_structured_logging,
        "file_logging": enable_file_logging
    })

    return service_logger

def get_logger(name: str) -> logging.Logger:
    """Get a logger with the specified name"""
    return logging.getLogger(name)

def log_performance(operation: str, duration: float, **kwargs):
    """Log performance metrics"""
    try:
        perf_logger = logging.getLogger("performance")
        perf_logger.info(f"Performance: {operation}", extra={
            "operation": operation,
            "duration_seconds": duration,
            "performance_metric": True,
            **kwargs
        })
    except Exception as e:
        # Fallback to root logger if performance logging fails
        root_logger = logging.getLogger()
        root_logger.info(f"Performance: {operation} (duration: {duration}s) - perf logging failed: {e}")

def log_scraper_event(event_type: str, scraper_id: int, **kwargs):
    """Log scraper-specific events"""
    try:
        scraper_logger = logging.getLogger("scraper_events")
        scraper_logger.info(f"Scraper event: {event_type}", extra={
            "event_type": event_type,
            "scraper_id": scraper_id,
            "scraper_event": True,
            **kwargs
        })
    except Exception as e:
        # Fallback to root logger if scraper event logging fails
        root_logger = logging.getLogger()
        root_logger.info(f"Scraper event: {event_type} (scraper: {scraper_id}) - event logging failed: {e}")

def log_error_with_context(logger: logging.Logger, error: Exception, context: dict = None):
    """Log errors with additional context"""
    error_context = {
        "error_type": type(error).__name__,
        "error_message": str(error),
        "error_details": True
    }
    
    if context:
        error_context.update(context)
    
    logger.error(f"Error occurred: {error}", extra=error_context, exc_info=True)