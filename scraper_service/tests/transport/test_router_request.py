"""Router dispatch envelope types: RequestPriority ordering, RouterRequest
deadline + is_expired, deadline_from_timeout_seconds helper,
RouterResult.success, RouterError dict serialization.
"""
from __future__ import annotations

import os
import sys
import time

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from transport.capability import LlmCapability
from transport.router_request import (
    RequestPriority,
    RouterError,
    RouterErrorKind,
    RouterRequest,
    RouterResult,
    deadline_from_timeout_seconds,
)


def test_priority_ordering_interactive_lower_than_batch():
    assert int(RequestPriority.INTERACTIVE) < int(RequestPriority.BATCH)


def test_priority_from_string_defaults_to_batch():
    assert RequestPriority.from_string(None) == RequestPriority.BATCH
    assert RequestPriority.from_string("") == RequestPriority.BATCH
    assert RequestPriority.from_string("unknown") == RequestPriority.BATCH


def test_priority_from_string_accepts_common_aliases():
    for alias in ("INTERACTIVE", "inter", "HIGH", "fg", "Foreground"):
        assert RequestPriority.from_string(alias) == RequestPriority.INTERACTIVE


def test_priority_from_string_case_insensitive():
    assert RequestPriority.from_string("interactive") == RequestPriority.INTERACTIVE
    assert RequestPriority.from_string("BATCH") == RequestPriority.BATCH


def test_priority_queue_tuple_ordering_puts_interactive_first():
    a = (int(RequestPriority.BATCH), 1, "b")
    b = (int(RequestPriority.INTERACTIVE), 2, "i")
    assert b < a


def test_deadline_zero_or_negative_returns_zero():
    assert deadline_from_timeout_seconds(0) == 0
    assert deadline_from_timeout_seconds(-1) == 0
    assert deadline_from_timeout_seconds(None) == 0  # type: ignore[arg-type]


def test_deadline_positive_returns_future_ns():
    before = time.monotonic_ns()
    d = deadline_from_timeout_seconds(10)
    assert d > before
    delta = d - before
    assert 9_000_000_000 < delta < 11_000_000_000


def _mk_request(deadline_ns: int = 0) -> RouterRequest:
    return RouterRequest(
        op_name="extract",
        capability=LlmCapability.TEXT_GENERATION,
        priority=RequestPriority.BATCH,
        deadline_monotonic_ns=deadline_ns,
        payload={"stub": True},
    )


def test_router_request_no_deadline_never_expires():
    req = _mk_request(deadline_ns=0)
    assert req.is_expired() is False
    assert req.remaining_seconds() == float("inf")


def test_router_request_past_deadline_is_expired():
    past_ns = time.monotonic_ns() - 100_000_000
    req = _mk_request(deadline_ns=past_ns)
    assert req.is_expired() is True


def test_router_request_remaining_returns_positive_floor_on_past_deadline():
    past_ns = time.monotonic_ns() - 100_000_000
    req = _mk_request(deadline_ns=past_ns)
    remaining = req.remaining_seconds()
    assert remaining > 0
    assert remaining <= 0.01


def test_router_request_with_payload_returns_new_instance():
    req = _mk_request()
    new_payload = {"replaced": True}
    copy = req.with_payload(new_payload)
    assert copy is not req
    assert copy.payload == new_payload
    assert req.payload != new_payload


def test_router_request_is_frozen():
    req = _mk_request()
    with pytest.raises(Exception):
        req.op_name = "cannot mutate"  # type: ignore[misc]


def test_router_result_success_when_response_set_and_no_error():
    from transport.protocol import TransportResponse
    r = RouterResult(
        response=TransportResponse(content="ok", model="m", server_url="u"),
        error=None,
    )
    assert r.success is True


def test_router_result_not_success_when_error_set():
    r = RouterResult(
        response=None,
        error=RouterError(kind=RouterErrorKind.ALL_WORKERS_FAILED, message="x"),
    )
    assert r.success is False


def test_router_result_not_success_when_neither_set():
    r = RouterResult()
    assert r.success is False


def test_router_error_to_dict_round_trip():
    err = RouterError(
        kind=RouterErrorKind.BUDGET_EXHAUSTED,
        message="content too large",
        capability=LlmCapability.TEXT_GENERATION,
        tried_workers=[1, 2, 3],
        last_status_code=503,
        detail={"tokens": 50000},
    )
    d = err.to_dict()
    assert d["kind"] == "BUDGET_EXHAUSTED"
    assert d["message"] == "content too large"
    assert d["capability"] == "TEXT_GENERATION"
    assert d["tried_workers"] == [1, 2, 3]
    assert d["last_status_code"] == 503
    assert d["detail"] == {"tokens": 50000}


def test_router_error_to_dict_handles_no_capability():
    err = RouterError(kind=RouterErrorKind.NO_ELIGIBLE_SERVERS, message="none")
    d = err.to_dict()
    assert d["capability"] is None
    assert d["tried_workers"] == []
