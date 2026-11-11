"""Single canonical tool-calling loop.

Before Phase 3d, the agentic tool loop lived inside
``llm_client.generate_with_tools`` where it:

- bypassed the balancer slot accounting on every iteration,
- read ``MAX_TOOL_CALLS_PER_ITERATION`` and ``MAX_TOOL_RESULT_LENGTH`` from
 hardcoded Python constants,
- built its own per-iteration HTTP payload that couldn't share the
 ``CachingMiddleware`` / ``LoggingMiddleware`` / ``TokenBudgetMiddleware``
 stack the rest of the scraper uses.

``ToolCallingLoop`` is the one place the loop exists. It takes an
``LlmTransport`` (any implementation — real, mocked, or stacked with
middleware) and runs the iteration loop against it. The slot ownership
policy is explicit: whoever owns the transport owns the slot. In Phase 3e
``CompositeTransport.generate_with_tools`` will call this class and hold
the balancer slot across the whole loop lifetime.

Limits come from ``ToolRequest`` fields, which callers read from
``get_config().tool_calling``. The loop does not read config directly —
that would hide the dependency from call sites.
"""

from __future__ import annotations

import asyncio
import json
import logging
from dataclasses import dataclass
from typing import Any, Callable, Optional, Protocol

from transport.protocol import (
    ChatRequest,
    LlmTransport,
    ToolRequest,
    TransportResponse,
)

logger = logging.getLogger(__name__)


@dataclass
class ToolInvocation:
    """A single tool call extracted from a model response."""

    name: str
    parameters: dict[str, Any]
    tool_call_id: Optional[str] = None


@dataclass
class ToolResult:
    """The outcome of a single tool invocation."""

    invocation: ToolInvocation
    success: bool
    content: str
    error: Optional[str] = None


class ToolExecutor(Protocol):
    """Minimal interface the loop expects from a tool executor.

    The existing ``tools.tool_executor.ToolExecutor`` already matches this
    shape; the Protocol just makes the dependency explicit at the type
    level so tests can mock it.
    """

    async def execute_tools_parallel(
        self, calls: list[dict[str, Any]]
    ) -> list[Any]: ...


@dataclass
class ToolLoopOutcome:
    """Result returned by :meth:`ToolCallingLoop.run`."""

    success: bool
    response_text: str
    iterations: int
    tool_calls_made: list[dict[str, Any]]
    tool_results: list[dict[str, Any]]
    total_prompt_tokens: int
    total_completion_tokens: int
    error: Optional[str] = None


class ToolCallingLoop:
    """The single agentic tool-calling loop.

    Parameters
    ----------
    transport:
    Any ``LlmTransport`` implementation. The loop calls ``transport.chat``
    once per iteration with the accumulating conversation history and
    the tool list threaded into the ``ChatRequest`` via a private helper.
    Note: the ``LlmTransport.chat`` signature takes a ``ChatRequest``
    which does not have a tools field, so the loop calls a special
    transport-aware private entry point. Concrete transports that
    support tools implement ``_chat_with_tools`` in addition to
    ``chat``. The default middleware wrappers forward it unchanged.

    tool_executor:
    The object that executes tool calls. In production this is the
    module-level executor from ``tools.tool_executor``; tests pass a
    mock.

    build_tool_message:
    Optional hook for building the final ``role=tool`` message shape.
    The default produces the format both Ollama and OpenAI-compatible
    servers accept: ``{"role": "tool", "content", "name", "tool_call_id"?}``.
    """

    def __init__(
        self,
        transport: LlmTransport,
        tool_executor: ToolExecutor,
        build_tool_message: Optional[Callable[[ToolInvocation, str], dict[str, Any]]] = None,
    ) -> None:
        self._transport = transport
        self._tool_executor = tool_executor
        self._build_tool_message = build_tool_message or _default_tool_message

    async def run(self, req: ToolRequest) -> ToolLoopOutcome:
        """Execute the tool-calling loop against ``req.messages``.

        Returns when one of:
        - The model responds with no tool_calls (normal termination).
        - ``req.max_iterations`` is reached.
        - A transport error propagates up.
        """
        messages = list(req.messages)  # mutate a copy
        tool_calls_made: list[dict[str, Any]] = []
        tool_results: list[dict[str, Any]] = []
        total_prompt = 0
        total_completion = 0

        for iteration in range(1, req.max_iterations + 1):
            logger.debug(
                "tool_loop: iteration %d/%d with %d messages",
                iteration, req.max_iterations, len(messages),
            )

            chat_req = _build_chat_from_tool_request(req, messages)
            # On the final allotted iteration, force a terminal response
            # by dropping tools from the request. Without this the model
            # can return ``tool_calls`` on every turn (especially the
            # 9B Qwen variant tends to do this for our analysis prompts)
            # and the loop exits with ``Max tool iterations reached``,
            # never producing the JSON the caller asked for.
            # Appending an explicit "no more tools, return JSON now"
            # nudge in addition to dropping tools makes the model
            # commit to the terminal turn reliably.
            is_final_iter = iteration == req.max_iterations
            iter_tools = [] if is_final_iter else req.tools
            if is_final_iter:
                messages_for_call = list(messages) + [{
                    "role": "user",
                    "content": (
                        "No more tools available. Using only the evidence "
                        "you've gathered so far, return the final JSON "
                        "object as specified in your instructions. Do not "
                        "request additional tool calls."
                    ),
                }]
                chat_req = _build_chat_from_tool_request(req, messages_for_call)
            try:
                response = await _call_transport_with_tools(
                    self._transport, chat_req, iter_tools
                )
            except Exception as exc:
                logger.error("tool_loop: transport.chat failed on iteration %d: %s", iteration, exc)
                return ToolLoopOutcome(
                    success=False,
                    response_text="",
                    iterations=iteration,
                    tool_calls_made=tool_calls_made,
                    tool_results=tool_results,
                    total_prompt_tokens=total_prompt,
                    total_completion_tokens=total_completion,
                    error=str(exc),
                )

            total_prompt += response.prompt_tokens
            total_completion += response.completion_tokens

            # Append assistant message (with any tool_calls) to the transcript.
            assistant_message: dict[str, Any] = {"role": "assistant", "content": response.content}
            if response.tool_calls:
                assistant_message["tool_calls"] = response.tool_calls
            messages.append(assistant_message)

            if not response.tool_calls:
                # Normal termination: the model produced a terminal response.
                logger.info(
                    "tool_loop: complete after %d iterations, %d tool calls",
                    iteration, len(tool_calls_made),
                )
                return ToolLoopOutcome(
                    success=True,
                    response_text=response.content,
                    iterations=iteration,
                    tool_calls_made=tool_calls_made,
                    tool_results=tool_results,
                    total_prompt_tokens=total_prompt,
                    total_completion_tokens=total_completion,
                )

            # Cap tool calls per iteration (limit from req, sourced from DB).
            raw_calls = response.tool_calls
            if len(raw_calls) > req.max_tool_calls_per_iteration:
                logger.warning(
                    "tool_loop: capping tool calls from %d to %d",
                    len(raw_calls), req.max_tool_calls_per_iteration,
                )
                raw_calls = raw_calls[: req.max_tool_calls_per_iteration]

            invocations = _parse_tool_calls(raw_calls)
            for inv in invocations:
                tool_calls_made.append({
                    "iteration": iteration,
                    "tool_name": inv.name,
                    "arguments": inv.parameters,
                    "tool_call_id": inv.tool_call_id,
                })

            if not invocations:
                # Model emitted tool_calls but all were malformed — treat as
                # a terminal response to avoid spinning.
                logger.warning("tool_loop: all tool_calls malformed on iteration %d", iteration)
                return ToolLoopOutcome(
                    success=True,
                    response_text=response.content,
                    iterations=iteration,
                    tool_calls_made=tool_calls_made,
                    tool_results=tool_results,
                    total_prompt_tokens=total_prompt,
                    total_completion_tokens=total_completion,
                )

            # Execute tools in parallel, honoring the req.tool_timeout_seconds
            # with a small buffer for concurrent scheduling overhead.
            executor_calls = [
                {"name": inv.name, "parameters": inv.parameters, "tool_call_id": inv.tool_call_id}
                for inv in invocations
            ]

            # Activity stream — announce each tool call before execution.
            # The request_id is threaded via ``req.metadata['correlation_id']``
            # (router writes it before dispatch). Best-effort observer
            # emission — never block the tool path on telemetry.
            from transport.observability import get_observer as _get_obs
            _obs = _get_obs()
            _md = req.metadata or {}
            _req_id = str(_md.get("correlation_id") or "")
            _server_id = int(_md.get("_active_server_id") or 0)
            _tool_start_ns: dict[str, int] = {}
            import json as _json
            import time as _time
            for inv in invocations:
                try:
                    args_preview = _json.dumps(inv.parameters)[:200] if inv.parameters else ""
                except Exception:
                    args_preview = ""
                try:
                    await _obs.on_tool_call_started(
                        req_id=_req_id,
                        server_id=_server_id or 0,
                        tool_name=inv.name,
                        args_preview=args_preview,
                    )
                except Exception:
                    pass
                _tool_start_ns[inv.tool_call_id or inv.name] = _time.monotonic_ns()

            try:
                parallel_results = await asyncio.wait_for(
                    self._tool_executor.execute_tools_parallel(executor_calls),
                    timeout=req.tool_timeout_seconds + 5,
                )
            except asyncio.TimeoutError:
                logger.warning(
                    "tool_loop: parallel tool execution timed out after %ds",
                    req.tool_timeout_seconds + 5,
                )
                parallel_results = []
                for inv in invocations:
                    tool_results.append({
                        "iteration": iteration,
                        "tool_name": inv.name,
                        "success": False,
                        "error": "timeout",
                    })
                    messages.append(self._build_tool_message(
                        inv, f"Error: Tool execution timed out after {req.tool_timeout_seconds}s"
                    ))
                continue
            except Exception as exc:
                logger.error("tool_loop: parallel tool execution failed: %s", exc)
                for inv in invocations:
                    tool_results.append({
                        "iteration": iteration,
                        "tool_name": inv.name,
                        "success": False,
                        "error": str(exc),
                    })
                    messages.append(self._build_tool_message(inv, f"Error: {exc}"))
                continue

            # Append each tool result to the conversation, truncating at
            # req.max_tool_result_length to prevent context overflow.
            for inv, raw_result in zip(invocations, parallel_results):
                success, content, error_msg = _extract_tool_result(raw_result)
                if len(content) > req.max_tool_result_length:
                    content = content[: req.max_tool_result_length] + "\n... (truncated)"

                tool_results.append({
                    "iteration": iteration,
                    "tool_name": inv.name,
                    "success": success,
                    "result": content if success else None,
                    "error": error_msg,
                })
                messages.append(self._build_tool_message(inv, content))

                # Activity stream — tool call completed.
                try:
                    key = inv.tool_call_id or inv.name
                    started = _tool_start_ns.get(key, _time.monotonic_ns())
                    duration_ms = max(0, int((_time.monotonic_ns() - started) / 1_000_000))
                    await _obs.on_tool_call_completed(
                        req_id=_req_id,
                        server_id=_server_id or 0,
                        tool_name=inv.name,
                        duration_ms=duration_ms,
                        bytes_returned=len(content.encode("utf-8")) if isinstance(content, str) else 0,
                    )
                except Exception:
                    pass

        # Max iterations exhausted without a terminal response.
        logger.warning("tool_loop: max iterations (%d) reached", req.max_iterations)
        last_content = messages[-1].get("content", "") if messages else ""
        return ToolLoopOutcome(
            success=False,
            response_text=last_content if isinstance(last_content, str) else "",
            iterations=req.max_iterations,
            tool_calls_made=tool_calls_made,
            tool_results=tool_results,
            total_prompt_tokens=total_prompt,
            total_completion_tokens=total_completion,
            error=f"Max tool iterations ({req.max_iterations}) reached",
        )


# Helpers


def _default_tool_message(inv: ToolInvocation, content: str) -> dict[str, Any]:
    """Build a ``role=tool`` message in the union format accepted by both
    Ollama and OpenAI-compatible servers."""
    msg: dict[str, Any] = {"role": "tool", "content": content, "name": inv.name}
    if inv.tool_call_id:
        msg["tool_call_id"] = inv.tool_call_id
    return msg


def _parse_tool_calls(raw_calls: list[dict[str, Any]]) -> list[ToolInvocation]:
    """Extract ToolInvocation objects from the model's ``tool_calls`` array.

    Handles both shapes:
    - OpenAI: ``{"id": "...", "function": {"name": "...", "arguments": "..."}}``
    - Ollama: ``{"function": {"name": "...", "arguments": {...}}}``
    """
    result: list[ToolInvocation] = []
    for tool_call in raw_calls:
        function_info = tool_call.get("function", {}) if isinstance(tool_call, dict) else {}
        name = function_info.get("name", "") or tool_call.get("name", "")
        args = function_info.get("arguments", {}) or tool_call.get("arguments", {})
        tool_call_id = tool_call.get("id") if isinstance(tool_call, dict) else None

        if not name:
            logger.warning("tool_loop: skipping tool call with empty name: %s", tool_call)
            continue

        if isinstance(args, str):
            try:
                args = json.loads(args)
            except (json.JSONDecodeError, TypeError):
                args = {}

        if not isinstance(args, dict):
            args = {}

        result.append(ToolInvocation(
            name=name,
            parameters=args,
            tool_call_id=tool_call_id,
        ))

    return result


def _extract_tool_result(raw_result: Any) -> tuple[bool, str, Optional[str]]:
    """Normalize a tool executor result into ``(success, content, error)``.

    The existing tool executor returns objects with a ``status`` enum and
    optional ``result`` / ``error_message``. This helper is duck-typed so
    it also works with plain dict results (used by tests).
    """
    if raw_result is None:
        return False, "Error: no result", "no result"

    status = getattr(raw_result, "status", None)
    if status is not None:
        # Real ToolCallResult object
        status_name = getattr(status, "name", str(status))
        if status_name == "SUCCESS":
            result_obj = getattr(raw_result, "result", None)
            try:
                content = json.dumps(result_obj, default=str)
            except (TypeError, ValueError):
                content = str(result_obj)
            return True, content, None
        error_msg = getattr(raw_result, "error_message", "") or "unknown error"
        return False, f"Error: {error_msg}", error_msg

    if isinstance(raw_result, dict):
        if raw_result.get("success", True):
            return True, json.dumps(raw_result.get("result", raw_result), default=str), None
        err = raw_result.get("error", "unknown error")
        return False, f"Error: {err}", err

    # Plain value — assume success
    try:
        return True, json.dumps(raw_result, default=str), None
    except (TypeError, ValueError):
        return True, str(raw_result), None


def _build_chat_from_tool_request(req: ToolRequest, messages: list[dict[str, Any]]) -> ChatRequest:
    """Convert a ToolRequest plus accumulating messages into a ChatRequest.

    Preserves the budget, model, and ``metadata`` (including any
    ``pinned_route`` the chain walker installed) from the parent
    ToolRequest. Each iteration builds a fresh ChatRequest; ChatRequest
    is frozen so we can't mutate.
    """
    parent_metadata = getattr(req, "metadata", None)
    metadata = dict(parent_metadata) if isinstance(parent_metadata, dict) else None
    return ChatRequest(
        messages=messages,
        model=req.model,
        budget=req.budget,
        temperature=req.temperature,
        operation_type=req.operation_type,
        stream=False,
        metadata=metadata,
    )


async def _call_transport_with_tools(
    transport: LlmTransport,
    chat_req: ChatRequest,
    tools: list[dict[str, Any]],
) -> TransportResponse:
    """Invoke the transport with tools attached.

    The current ``LlmTransport.chat`` signature doesn't expose a tools
    parameter. For now, we attach tools via a private protocol extension:
    if the transport has ``_chat_with_tools``, use it; otherwise fall back
    to ``chat`` and hope the transport can see tools via an attribute on
    the ChatRequest. Phase 3e's concrete transports implement
    ``_chat_with_tools`` directly.
    """
    chat_with_tools = getattr(transport, "_chat_with_tools", None)
    if chat_with_tools is not None:
        return await chat_with_tools(chat_req, tools)
    # Fallback for middleware wrappers and mock transports: they should
    # forward tools via their own mechanism.
    return await transport.chat(chat_req)


__all__ = [
    "ToolCallingLoop",
    "ToolInvocation",
    "ToolResult",
    "ToolLoopOutcome",
    "ToolExecutor",
]
