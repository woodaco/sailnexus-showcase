"""
tests for log_endpoints API routes.
Tests log management, filtering, export, and the custom log handler.
"""

import pytest
import json
from datetime import datetime
from fastapi import FastAPI
from fastapi.testclient import TestClient

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.log_endpoints import (
    router,
    add_log_entry,
    filter_logs,
    _log_entries,
    LogLevel,
    APILogHandler,
)


@pytest.fixture(autouse=True)
def clear_log_entries():
    """Clear log entries before and after each test."""
    _log_entries.clear()
    yield
    _log_entries.clear()


@pytest.fixture
def app():
    """Create a FastAPI app with the log router."""
    app = FastAPI()
    app.include_router(router)
    return app


@pytest.fixture
def client(app):
    """Create a test client."""
    return TestClient(app)


@pytest.fixture
def sample_logs():
    """Populate log entries with sample data."""
    add_log_entry(level="INFO", message="Test info message", logger="test.module", module="test", run_id=1)
    add_log_entry(level="ERROR", message="Test error message", logger="test.errors", module="errors", run_id=2)
    add_log_entry(level="WARNING", message="Test warning about URL", logger="test.warnings", url="https://example.com/boat")
    add_log_entry(level="DEBUG", message="Debug details", logger="test.debug", worker_id="worker-1")
    add_log_entry(level="INFO", message="Another info message", logger="test.module", run_id=1, worker_id="worker-2")
    return _log_entries


# add_log_entry tests

class TestAddLogEntry:
    def test_basic_entry_added(self):
        """Verify a basic log entry is added with correct fields."""
        add_log_entry(level="INFO", message="Hello", logger="test")
        assert len(_log_entries) == 1
        assert _log_entries[0]["level"] == "INFO"
        assert _log_entries[0]["message"] == "Hello"
        assert _log_entries[0]["logger"] == "test"

    def test_entry_has_timestamp(self):
        """Verify log entries get a timestamp."""
        add_log_entry(level="INFO", message="ts test", logger="test")
        ts = _log_entries[0]["timestamp"]
        assert ts is not None
        # Should be parseable ISO format
        datetime.fromisoformat(ts.replace("Z", "+00:00"))

    def test_entry_has_unique_id(self):
        """Verify log entries get unique IDs."""
        add_log_entry(level="INFO", message="first", logger="test")
        add_log_entry(level="INFO", message="second", logger="test")
        assert _log_entries[0]["id"] != _log_entries[1]["id"]

    def test_optional_fields_default_to_none(self):
        """Verify optional fields default to None."""
        add_log_entry(level="INFO", message="minimal", logger="test")
        entry = _log_entries[0]
        assert entry["module"] is None
        assert entry["function"] is None
        assert entry["line"] is None
        assert entry["runId"] is None
        assert entry["workerId"] is None
        assert entry["url"] is None

    def test_optional_fields_set(self):
        """Verify optional fields are stored when provided."""
        add_log_entry(
            level="ERROR", message="full", logger="test.mod",
            module="mod", function="func", line=42,
            run_id=99, worker_id="w-1", url="https://example.com",
            extra={"key": "value"}
        )
        entry = _log_entries[0]
        assert entry["module"] == "mod"
        assert entry["function"] == "func"
        assert entry["line"] == 42
        assert entry["runId"] == 99
        assert entry["workerId"] == "w-1"
        assert entry["url"] == "https://example.com"
        assert entry["extra"] == {"key": "value"}

    def test_entries_added_at_front(self):
        """Verify new entries are at the front of the list (most recent first)."""
        add_log_entry(level="INFO", message="first", logger="test")
        add_log_entry(level="INFO", message="second", logger="test")
        assert _log_entries[0]["message"] == "second"
        assert _log_entries[1]["message"] == "first"

    def test_max_entries_enforced(self):
        """Verify old entries are trimmed when max is reached."""
        from api.log_endpoints import MAX_LOG_ENTRIES
        for i in range(MAX_LOG_ENTRIES + 5):
            add_log_entry(level="INFO", message=f"msg-{i}", logger="test")
        assert len(_log_entries) == MAX_LOG_ENTRIES

    def test_extra_defaults_to_empty_dict(self):
        """Verify extra defaults to empty dict when not provided."""
        add_log_entry(level="INFO", message="test", logger="test")
        assert _log_entries[0]["extra"] == {}


# filter_logs tests

class TestFilterLogs:
    def test_filter_by_level(self, sample_logs):
        """Verify filtering by log level works."""
        result = filter_logs(sample_logs, level="ERROR")
        assert len(result) == 1
        assert result[0]["level"] == "ERROR"

    def test_filter_by_logger(self, sample_logs):
        """Verify filtering by logger name works."""
        result = filter_logs(sample_logs, logger="test.module")
        assert len(result) == 2
        for entry in result:
            assert entry["logger"] == "test.module"

    def test_filter_by_run_id(self, sample_logs):
        """Verify filtering by run ID works."""
        result = filter_logs(sample_logs, run_id="1")
        assert len(result) == 2
        for entry in result:
            assert entry["runId"] == 1

    def test_filter_by_worker_id(self, sample_logs):
        """Verify filtering by worker ID works."""
        result = filter_logs(sample_logs, worker_id="worker-1")
        assert len(result) == 1
        assert result[0]["workerId"] == "worker-1"

    def test_filter_by_search(self, sample_logs):
        """Verify search filter matches message content."""
        result = filter_logs(sample_logs, search="URL")
        assert len(result) == 1
        assert "URL" in result[0]["message"]

    def test_filter_search_case_insensitive(self, sample_logs):
        """Verify search is case insensitive."""
        result = filter_logs(sample_logs, search="url")
        assert len(result) >= 1

    def test_filter_search_matches_url_field(self, sample_logs):
        """Verify search matches the url field."""
        result = filter_logs(sample_logs, search="example.com")
        assert len(result) >= 1

    def test_filter_all_level_returns_everything(self, sample_logs):
        """Verify level='all' returns all entries."""
        result = filter_logs(sample_logs, level="all")
        assert len(result) == len(sample_logs)

    def test_filter_invalid_run_id_ignored(self, sample_logs):
        """Verify non-integer run_id is gracefully ignored."""
        result = filter_logs(sample_logs, run_id="not-a-number")
        assert len(result) == len(sample_logs)

    def test_filter_no_criteria_returns_all(self, sample_logs):
        """Verify no filter returns all entries."""
        result = filter_logs(sample_logs)
        assert len(result) == len(sample_logs)

    def test_filter_combined_criteria(self, sample_logs):
        """Verify combining multiple filters narrows results."""
        result = filter_logs(sample_logs, level="INFO", run_id="1")
        assert len(result) == 2
        for entry in result:
            assert entry["level"] == "INFO"
            assert entry["runId"] == 1


# GET /logs endpoint tests

class TestGetLogsEndpoint:
    def test_get_logs_empty(self, client):
        """Verify empty response when no logs exist."""
        response = client.get("/logs")
        assert response.status_code == 200
        data = response.json()
        assert data["total"] == 0
        assert data["returned"] == 0
        assert data["logs"] == []

    def test_get_logs_returns_entries(self, client, sample_logs):
        """Verify logs endpoint returns entries."""
        response = client.get("/logs")
        assert response.status_code == 200
        data = response.json()
        assert data["total"] == 5
        assert data["returned"] == 5
        assert len(data["logs"]) == 5

    def test_get_logs_filter_by_level(self, client, sample_logs):
        """Verify level query parameter filters results."""
        response = client.get("/logs?level=ERROR")
        assert response.status_code == 200
        data = response.json()
        assert data["total"] == 1
        assert data["logs"][0]["level"] == "ERROR"

    def test_get_logs_filter_by_logger(self, client, sample_logs):
        """Verify logger query parameter filters results."""
        response = client.get("/logs?logger=test.debug")
        assert response.status_code == 200
        data = response.json()
        assert data["total"] == 1

    def test_get_logs_max_entries(self, client, sample_logs):
        """Verify maxEntries limits returned results."""
        response = client.get("/logs?maxEntries=2")
        assert response.status_code == 200
        data = response.json()
        assert data["returned"] == 2
        assert data["total"] == 5

    def test_get_logs_includes_filters_in_response(self, client, sample_logs):
        """Verify filter parameters are echoed in response."""
        response = client.get("/logs?level=INFO&search=test")
        assert response.status_code == 200
        data = response.json()
        assert data["filters"]["level"] == "INFO"
        assert data["filters"]["search"] == "test"


# GET /logs/export endpoint tests

class TestExportLogsEndpoint:
    def test_export_json(self, client, sample_logs):
        """Verify JSON export returns valid JSON with content disposition header."""
        response = client.get("/logs/export?format=json")
        assert response.status_code == 200
        assert "application/json" in response.headers.get("content-type", "")
        data = json.loads(response.content)
        assert "logs" in data
        assert "exported_at" in data
        assert data["total_entries"] == 5

    def test_export_txt(self, client, sample_logs):
        """Verify TXT export returns text content."""
        response = client.get("/logs/export?format=txt")
        assert response.status_code == 200
        assert "text/plain" in response.headers.get("content-type", "")
        content = response.content.decode()
        assert "Python Service Logs Export" in content
        assert "Total Entries: 5" in content

    def test_export_invalid_format(self, client, sample_logs):
        """Verify invalid format returns an error status code."""
        response = client.get("/logs/export?format=csv")
        assert response.status_code in (400, 500)

    def test_export_with_filters(self, client, sample_logs):
        """Verify export respects filter parameters."""
        response = client.get("/logs/export?format=json&level=ERROR")
        assert response.status_code == 200
        data = json.loads(response.content)
        assert data["total_entries"] == 1

    def test_export_json_has_content_disposition(self, client, sample_logs):
        """Verify JSON export has download filename header."""
        response = client.get("/logs/export?format=json")
        assert "content-disposition" in response.headers
        assert "python-service-logs" in response.headers["content-disposition"]


# POST /logs/clear endpoint tests

class TestClearLogsEndpoint:
    def test_clear_logs(self, client, sample_logs):
        """Verify clearing logs empties the store."""
        assert len(_log_entries) == 5
        response = client.post("/logs/clear")
        assert response.status_code == 200
        data = response.json()
        assert data["message"] == "Log entries cleared"
        assert len(_log_entries) == 0

    def test_clear_empty_logs(self, client):
        """Verify clearing empty log store succeeds."""
        response = client.post("/logs/clear")
        assert response.status_code == 200


# LogLevel enum tests

class TestLogLevel:
    def test_log_levels(self):
        """Verify all expected log levels exist."""
        assert LogLevel.DEBUG == "DEBUG"
        assert LogLevel.INFO == "INFO"
        assert LogLevel.WARNING == "WARNING"
        assert LogLevel.ERROR == "ERROR"
        assert LogLevel.CRITICAL == "CRITICAL"


# APILogHandler tests

class TestAPILogHandler:
    def test_handler_captures_record(self):
        """Verify handler adds entries from log records."""
        import logging
        handler = APILogHandler()
        handler.setFormatter(logging.Formatter('%(message)s'))
        record = logging.LogRecord(
            name="test.handler", level=logging.INFO, pathname="", lineno=0,
            msg="Handler test message", args=(), exc_info=None
        )
        handler.emit(record)
        assert any("Handler test message" in e["message"] for e in _log_entries)

    def test_handler_captures_level(self):
        """Verify handler preserves log level."""
        import logging
        handler = APILogHandler()
        handler.setFormatter(logging.Formatter('%(message)s'))
        record = logging.LogRecord(
            name="test", level=logging.ERROR, pathname="", lineno=10,
            msg="Error msg", args=(), exc_info=None
        )
        handler.emit(record)
        matching = [e for e in _log_entries if "Error msg" in e["message"]]
        assert len(matching) == 1
        assert matching[0]["level"] == "ERROR"

    def test_handler_error_does_not_crash(self):
        """Verify handler errors are handled gracefully."""
        import logging
        handler = APILogHandler()
        handler.setFormatter(logging.Formatter('%(message)s'))
        # Create a record that might cause issues with extra attributes
        record = logging.LogRecord(
            name="test", level=logging.INFO, pathname="", lineno=0,
            msg="safe msg", args=(), exc_info=None
        )
        # Should not raise
        handler.emit(record)
