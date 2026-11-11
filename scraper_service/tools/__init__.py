"""
Tools Module for LLM Tool Calling

Provides external knowledge search tools that LLM models can call during generation
to gather information from sources beyond sailboatdata.com.

Supported tools:
- web_search: Search the web for boat information, reviews, historical context
- search_sailing_forums: Search sailing community discussions
- search_manufacturer_info: Find manufacturer specifications and documentation
- search_boat_reviews: Find professional boat reviews and test reports
- search_boat_history: Find historical information about boat models
- search_market_data: Find market pricing and trends

Configuration:
- TOOL_CALLING_ENABLED: Enable/disable tool calling (default: true)
- TOOL_CALLING_MAX_ITERATIONS: Max tool calling iterations (default: 5)
- TOOL_CALLING_TIMEOUT: Per-tool timeout in seconds (default: 30)
- Individual tools can be enabled/disabled via TOOL_CALLING_*_ENABLED

Usage:
 from tools import get_tool_executor, get_enabled_tool_definitions

 # Get enabled tools for LLM
 tools = get_enabled_tool_definitions()

 # Execute a tool directly
 executor = get_tool_executor()
 result = await executor.execute_tool("web_search", {"query": "Catalina 27 review"})
"""

from .definitions import (
    BOAT_RESEARCH_TOOLS,
    get_tool_definitions,
    get_tool_by_name,
    get_enabled_tool_definitions,
    get_tool_config,
    ToolDefinition,
    ToolCallingConfig
)
from .tool_executor import (
    ToolExecutor,
    get_tool_executor,
    ToolCallResult,
    ToolCallStatus,
    execute_tool_call,
    execute_tool_calls
)
from .web_search import WebSearchTool, get_web_search_tool
from .boat_knowledge import (
    SailingForumsSearchTool,
    BoatReviewsSearchTool,
    ManufacturerInfoTool,
    BoatHistoryTool,
    MarketDataTool,
    get_forums_tool,
    get_reviews_tool,
    get_manufacturer_tool,
    get_history_tool,
    get_market_tool
)

__all__ = [
    # Tool definitions
    'BOAT_RESEARCH_TOOLS',
    'get_tool_definitions',
    'get_tool_by_name',
    'get_enabled_tool_definitions',
    'ToolDefinition',
    # Configuration
    'get_tool_config',
    'ToolCallingConfig',
    # Executor
    'ToolExecutor',
    'get_tool_executor',
    'ToolCallResult',
    'ToolCallStatus',
    'execute_tool_call',
    'execute_tool_calls',
    # Individual tools
    'WebSearchTool',
    'get_web_search_tool',
    'SailingForumsSearchTool',
    'BoatReviewsSearchTool',
    'ManufacturerInfoTool',
    'BoatHistoryTool',
    'MarketDataTool',
    'get_forums_tool',
    'get_reviews_tool',
    'get_manufacturer_tool',
    'get_history_tool',
    'get_market_tool',
]
