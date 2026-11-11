"""
Tool Executor for LLM Tool Calling

Executes tools requested by LLM models and manages the agentic loop
for multi-turn tool calling workflows.
"""

import asyncio
import json
import logging
from dataclasses import dataclass, field
from typing import Dict, List, Any, Optional, Callable, Awaitable
from datetime import datetime
from enum import Enum

from .definitions import get_tool_by_name, get_tool_definitions
from .web_search import get_web_search_tool
from .boat_knowledge import (
    get_forums_tool,
    get_reviews_tool,
    get_manufacturer_tool,
    get_history_tool,
    get_market_tool
)

logger = logging.getLogger(__name__)


class ToolCallStatus(Enum):
    """Status of a tool call"""
    SUCCESS = "success"
    ERROR = "error"
    TIMEOUT = "timeout"
    INVALID_TOOL = "invalid_tool"
    INVALID_PARAMS = "invalid_params"


@dataclass
class ToolCallResult:
    """Result of a single tool call"""
    tool_name: str
    status: ToolCallStatus
    result: Any
    error_message: Optional[str] = None
    execution_time_ms: float = 0.0
    call_id: Optional[str] = None


@dataclass
class AgenticLoopState:
    """State tracking for an agentic tool calling loop"""
    loop_id: str
    started_at: datetime
    max_iterations: int = 5
    current_iteration: int = 0
    tool_calls: List[ToolCallResult] = field(default_factory=list)
    accumulated_context: str = ""
    is_complete: bool = False
    final_response: Optional[str] = None


class ToolExecutor:
    """
    Executes tools requested by LLM models.

    Supports:
    - Single tool execution
    - Parallel tool execution
    - Agentic loop with multiple rounds
    - Result formatting for LLM consumption
    """

    def __init__(self):
        self.web_search = get_web_search_tool()
        self.forums_tool = get_forums_tool()
        self.reviews_tool = get_reviews_tool()
        self.manufacturer_tool = get_manufacturer_tool()
        self.history_tool = get_history_tool()
        self.market_tool = get_market_tool()

        # Map tool names to execution handlers
        self._tool_handlers: Dict[str, Callable[[Dict[str, Any]], Awaitable[Any]]] = {
            "web_search": self._execute_web_search,
            "search_sailing_forums": self._execute_forums_search,
            "search_boat_reviews": self._execute_reviews_search,
            "search_manufacturer_info": self._execute_manufacturer_search,
            "search_boat_history": self._execute_history_search,
            "search_market_data": self._execute_market_search,
        }

        # Active agentic loops
        self._active_loops: Dict[str, AgenticLoopState] = {}

    def get_available_tools(self) -> List[Dict[str, Any]]:
        """Get tool definitions in LLM format"""
        return get_tool_definitions(enabled_only=True)

    async def execute_tool(
        self,
        tool_name: str,
        parameters: Dict[str, Any],
        call_id: Optional[str] = None
    ) -> ToolCallResult:
        """
        Execute a single tool call.

        Args:
        tool_name: Name of the tool to execute
        parameters: Tool parameters
        call_id: Optional ID for tracking the call

        Returns:
        ToolCallResult with execution result
        """
        start_time = datetime.now()

        # Validate tool exists
        tool_def = get_tool_by_name(tool_name)
        if not tool_def:
            return ToolCallResult(
                tool_name=tool_name,
                status=ToolCallStatus.INVALID_TOOL,
                result=None,
                error_message=f"Unknown tool: {tool_name}",
                call_id=call_id
            )

        if not tool_def.enabled:
            return ToolCallResult(
                tool_name=tool_name,
                status=ToolCallStatus.INVALID_TOOL,
                result=None,
                error_message=f"Tool is disabled: {tool_name}",
                call_id=call_id
            )

        # Get handler
        handler = self._tool_handlers.get(tool_name)
        if not handler:
            return ToolCallResult(
                tool_name=tool_name,
                status=ToolCallStatus.INVALID_TOOL,
                result=None,
                error_message=f"No handler for tool: {tool_name}",
                call_id=call_id
            )

        # Execute with timeout
        try:
            result = await asyncio.wait_for(
                handler(parameters),
                timeout=tool_def.timeout_seconds
            )

            execution_time = (datetime.now() - start_time).total_seconds() * 1000

            logger.info(f"Tool '{tool_name}' executed successfully in {execution_time:.0f}ms")

            return ToolCallResult(
                tool_name=tool_name,
                status=ToolCallStatus.SUCCESS,
                result=result,
                execution_time_ms=execution_time,
                call_id=call_id
            )

        except asyncio.TimeoutError:
            execution_time = (datetime.now() - start_time).total_seconds() * 1000
            logger.warning(f"Tool '{tool_name}' timed out after {tool_def.timeout_seconds}s")
            return ToolCallResult(
                tool_name=tool_name,
                status=ToolCallStatus.TIMEOUT,
                result=None,
                error_message=f"Tool execution timed out after {tool_def.timeout_seconds}s",
                execution_time_ms=execution_time,
                call_id=call_id
            )

        except Exception as e:
            execution_time = (datetime.now() - start_time).total_seconds() * 1000
            logger.error(f"Tool '{tool_name}' failed: {e}")
            return ToolCallResult(
                tool_name=tool_name,
                status=ToolCallStatus.ERROR,
                result=None,
                error_message=str(e),
                execution_time_ms=execution_time,
                call_id=call_id
            )

    async def execute_tools_parallel(
        self,
        tool_calls: List[Dict[str, Any]]
    ) -> List[ToolCallResult]:
        """
        Execute multiple tool calls in parallel.

        Args:
        tool_calls: List of tool calls, each with 'name', 'parameters', and optional 'id'

        Returns:
        List of ToolCallResults
        """
        tasks = []
        for call in tool_calls:
            tasks.append(
                self.execute_tool(
                    tool_name=call.get("name", call.get("function", {}).get("name", "")),
                    parameters=call.get("parameters", call.get("function", {}).get("arguments", {})),
                    call_id=call.get("id")
                )
            )

        results = await asyncio.gather(*tasks, return_exceptions=True)

        # Convert any exceptions to error results
        processed_results = []
        for i, result in enumerate(results):
            if isinstance(result, Exception):
                processed_results.append(ToolCallResult(
                    tool_name=tool_calls[i].get("name", "unknown"),
                    status=ToolCallStatus.ERROR,
                    result=None,
                    error_message=str(result),
                    call_id=tool_calls[i].get("id")
                ))
            else:
                processed_results.append(result)

        return processed_results

    def format_tool_results_for_llm(
        self,
        results: List[ToolCallResult]
    ) -> List[Dict[str, Any]]:
        """
        Format tool results for feeding back to the LLM.

        Returns tool results in the format the LLM expects for the messages array.
        """
        formatted = []
        for result in results:
            content = ""
            if result.status == ToolCallStatus.SUCCESS:
                # Serialize result to JSON string
                if isinstance(result.result, dict):
                    content = json.dumps(result.result, indent=2, default=str)
                else:
                    content = str(result.result)
            else:
                content = f"Error: {result.error_message}"

            formatted.append({
                "role": "tool",
                "content": content,
                "tool_name": result.tool_name
            })

        return formatted

    def format_results_as_context(self, results: List[ToolCallResult]) -> str:
        """
        Format tool results as context text for models without native tool support.

        Returns a human-readable summary of tool results.
        """
        lines = ["=== Research Results ===\n"]

        for result in results:
            lines.append(f"## Tool: {result.tool_name}")
            lines.append(f"Status: {result.status.value}")

            if result.status == ToolCallStatus.SUCCESS and result.result:
                if isinstance(result.result, dict):
                    # Extract key information from the result
                    if "results" in result.result:
                        lines.append(f"Found {result.result.get('total_results', 0)} results:")
                        for i, r in enumerate(result.result.get("results", [])[:5], 1):
                            title = r.get("title", "Unknown")
                            snippet = r.get("snippet", "")[:200]
                            url = r.get("url", "")
                            lines.append(f"  {i}. {title}")
                            if snippet:
                                lines.append(f"     {snippet}")
                            if url:
                                lines.append(f"     Source: {url}")
                    else:
                        lines.append(json.dumps(result.result, indent=2, default=str)[:1000])
                else:
                    lines.append(str(result.result)[:1000])
            elif result.error_message:
                lines.append(f"Error: {result.error_message}")

            lines.append("")

        return "\n".join(lines)

    # Tool execution handlers

    async def _execute_web_search(self, params: Dict[str, Any]) -> Dict[str, Any]:
        """Execute web search tool"""
        query = params.get("query", "")
        num_results = params.get("num_results", 5)

        if not query:
            raise ValueError("Query parameter is required")

        response = await self.web_search.search(query, num_results)

        return {
            "success": response.success,
            "query": response.query,
            "results": [
                {
                    "title": r.title,
                    "url": r.url,
                    "snippet": r.snippet
                }
                for r in response.results
            ],
            "total_results": response.total_results,
            "search_time_ms": response.search_time_ms
        }

    async def _execute_forums_search(self, params: Dict[str, Any]) -> Dict[str, Any]:
        """Execute sailing forums search tool"""
        boat_make = params.get("boat_make", "")
        boat_model = params.get("boat_model", "")
        topic = params.get("topic")

        if not boat_make or not boat_model:
            raise ValueError("boat_make and boat_model parameters are required")

        return await self.forums_tool.search(
            boat_make=boat_make,
            boat_model=boat_model,
            topic=topic
        )

    async def _execute_reviews_search(self, params: Dict[str, Any]) -> Dict[str, Any]:
        """Execute boat reviews search tool"""
        boat_make = params.get("boat_make", "")
        boat_model = params.get("boat_model", "")
        review_type = params.get("review_type")

        if not boat_make or not boat_model:
            raise ValueError("boat_make and boat_model parameters are required")

        return await self.reviews_tool.search(
            boat_make=boat_make,
            boat_model=boat_model,
            review_type=review_type
        )

    async def _execute_manufacturer_search(self, params: Dict[str, Any]) -> Dict[str, Any]:
        """Execute manufacturer info search tool"""
        boat_make = params.get("boat_make", "")
        boat_model = params.get("boat_model", "")
        info_type = params.get("info_type")

        if not boat_make or not boat_model:
            raise ValueError("boat_make and boat_model parameters are required")

        return await self.manufacturer_tool.search(
            boat_make=boat_make,
            boat_model=boat_model,
            info_type=info_type
        )

    async def _execute_history_search(self, params: Dict[str, Any]) -> Dict[str, Any]:
        """Execute boat history search tool"""
        boat_make = params.get("boat_make", "")
        boat_model = params.get("boat_model", "")
        year = params.get("year")

        if not boat_make or not boat_model:
            raise ValueError("boat_make and boat_model parameters are required")

        return await self.history_tool.search(
            boat_make=boat_make,
            boat_model=boat_model,
            year=year
        )

    async def _execute_market_search(self, params: Dict[str, Any]) -> Dict[str, Any]:
        """Execute market data search tool"""
        boat_make = params.get("boat_make", "")
        boat_model = params.get("boat_model", "")
        year_range = params.get("year_range")

        if not boat_make or not boat_model:
            raise ValueError("boat_make and boat_model parameters are required")

        return await self.market_tool.search(
            boat_make=boat_make,
            boat_model=boat_model,
            year_range=year_range
        )


# Global tool executor instance
_tool_executor: Optional[ToolExecutor] = None


def get_tool_executor() -> ToolExecutor:
    """Get the global tool executor instance"""
    global _tool_executor
    if _tool_executor is None:
        _tool_executor = ToolExecutor()
    return _tool_executor


async def execute_tool_call(
    tool_name: str,
    parameters: Dict[str, Any],
    call_id: Optional[str] = None
) -> ToolCallResult:
    """Convenience function to execute a single tool call"""
    executor = get_tool_executor()
    return await executor.execute_tool(tool_name, parameters, call_id)


async def execute_tool_calls(
    tool_calls: List[Dict[str, Any]]
) -> List[ToolCallResult]:
    """Convenience function to execute multiple tool calls in parallel"""
    executor = get_tool_executor()
    return await executor.execute_tools_parallel(tool_calls)
