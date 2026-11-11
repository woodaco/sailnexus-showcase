"""
Tool Definitions for LLM Tool Calling

Defines the tools available for LLM models to call during generation.
Uses OpenAI-compatible tool calling format, compatible with llama3.1+, mistral, etc.
"""

from dataclasses import dataclass
from enum import Enum
from typing import Any, Dict, List, Optional


class ToolCategory(Enum):
    """Categories of available tools"""
    WEB_SEARCH = "web_search"
    SAILING_COMMUNITY = "sailing_community"
    REVIEWS = "reviews"
    MANUFACTURER = "manufacturer"
    KNOWLEDGE_BASE = "knowledge_base"


@dataclass
class ToolParameter:
    """Definition of a tool parameter"""
    name: str
    type: str  # string, number, boolean, array, object
    description: str
    required: bool = True
    enum: Optional[List[str]] = None
    default: Optional[Any] = None


@dataclass
class ToolDefinition:
    """Definition of a tool for LLM tool calling"""
    name: str
    description: str
    parameters: List[ToolParameter]
    category: ToolCategory
    enabled: bool = True
    timeout_seconds: int = 30
    max_results: int = 5

    def to_llm_format(self) -> Dict[str, Any]:
        """Convert to LLM tool calling format (OpenAI-compatible)"""
        properties = {}
        required = []

        for param in self.parameters:
            prop = {
                "type": param.type,
                "description": param.description
            }
            if param.enum:
                prop["enum"] = param.enum
            if param.default is not None:
                prop["default"] = param.default

            properties[param.name] = prop

            if param.required:
                required.append(param.name)

        return {
            "type": "function",
            "function": {
                "name": self.name,
                "description": self.description,
                "parameters": {
                    "type": "object",
                    "properties": properties,
                    "required": required
                }
            }
        }


# Define available tools for boat research
BOAT_RESEARCH_TOOLS: List[ToolDefinition] = [
    ToolDefinition(
        name="web_search",
        description="Search the web for general information about a sailboat, including historical context, design philosophy, owner experiences, and market trends. Use this for broad research questions.",
        parameters=[
            ToolParameter(
                name="query",
                type="string",
                description="The search query. Be specific and include boat make/model if relevant. Example: 'Beneteau Oceanis 45 owner reviews blue water sailing'"
            ),
            ToolParameter(
                name="num_results",
                type="number",
                description="Number of search results to return (1-10)",
                required=False,
                default=5
            )
        ],
        category=ToolCategory.WEB_SEARCH,
        timeout_seconds=30,
        max_results=10
    ),

    ToolDefinition(
        name="search_sailing_forums",
        description="Search sailing community forums (CruisersForum, SailNet, Sailing Anarchy) for owner discussions, real-world experiences, known issues, and community opinions about a specific boat model.",
        parameters=[
            ToolParameter(
                name="boat_make",
                type="string",
                description="The boat manufacturer (e.g., 'Catalina', 'Beneteau', 'Hunter')"
            ),
            ToolParameter(
                name="boat_model",
                type="string",
                description="The boat model (e.g., '27', 'Oceanis 45', '340')"
            ),
            ToolParameter(
                name="topic",
                type="string",
                description="Optional topic focus (e.g., 'problems', 'upgrades', 'blue water', 'liveaboard')",
                required=False
            )
        ],
        category=ToolCategory.SAILING_COMMUNITY,
        timeout_seconds=45,
        max_results=8
    ),

    ToolDefinition(
        name="search_boat_reviews",
        description="Search for professional boat reviews, test reports, and expert opinions from sailing publications like Practical Sailor, Sail Magazine, Cruising World, and boat test databases.",
        parameters=[
            ToolParameter(
                name="boat_make",
                type="string",
                description="The boat manufacturer"
            ),
            ToolParameter(
                name="boat_model",
                type="string",
                description="The boat model"
            ),
            ToolParameter(
                name="review_type",
                type="string",
                description="Type of review to search for",
                required=False,
                enum=["full_review", "comparison", "used_boat", "sea_trial", "owner_survey"]
            )
        ],
        category=ToolCategory.REVIEWS,
        timeout_seconds=30,
        max_results=5
    ),

    ToolDefinition(
        name="search_manufacturer_info",
        description="Search for official manufacturer information, brochures, specifications, and documentation for a boat model. Useful for finding original design specs and factory options.",
        parameters=[
            ToolParameter(
                name="boat_make",
                type="string",
                description="The boat manufacturer"
            ),
            ToolParameter(
                name="boat_model",
                type="string",
                description="The boat model"
            ),
            ToolParameter(
                name="info_type",
                type="string",
                description="Type of information to find",
                required=False,
                enum=["specifications", "brochure", "options", "history", "dealer"]
            )
        ],
        category=ToolCategory.MANUFACTURER,
        timeout_seconds=30,
        max_results=5
    ),

    ToolDefinition(
        name="search_boat_history",
        description="Search for historical information about a boat model including production history, design evolution, notable achievements, and racing/cruising records.",
        parameters=[
            ToolParameter(
                name="boat_make",
                type="string",
                description="The boat manufacturer"
            ),
            ToolParameter(
                name="boat_model",
                type="string",
                description="The boat model"
            ),
            ToolParameter(
                name="year",
                type="number",
                description="Optional specific year to focus on",
                required=False
            )
        ],
        category=ToolCategory.KNOWLEDGE_BASE,
        timeout_seconds=30,
        max_results=5
    ),

    ToolDefinition(
        name="search_market_data",
        description="Search for current market data, pricing trends, and sales information for a boat model. Useful for valuation and market analysis.",
        parameters=[
            ToolParameter(
                name="boat_make",
                type="string",
                description="The boat manufacturer"
            ),
            ToolParameter(
                name="boat_model",
                type="string",
                description="The boat model"
            ),
            ToolParameter(
                name="year_range",
                type="string",
                description="Optional year range (e.g., '2010-2020')",
                required=False
            )
        ],
        category=ToolCategory.KNOWLEDGE_BASE,
        timeout_seconds=30,
        max_results=5
    )
]


def get_tool_definitions(enabled_only: bool = True, categories: Optional[List[ToolCategory]] = None) -> List[Dict[str, Any]]:
    """
    Get tool definitions in LLM format (OpenAI-compatible).

    Args:
    enabled_only: Only return enabled tools
    categories: Filter by specific categories

    Returns:
    List of tool definitions in LLM format
    """
    tools = []
    for tool in BOAT_RESEARCH_TOOLS:
        if enabled_only and not tool.enabled:
            continue
        if categories and tool.category not in categories:
            continue
        tools.append(tool.to_llm_format())
    return tools


def get_tool_by_name(name: str) -> Optional[ToolDefinition]:
    """Get a tool definition by name"""
    for tool in BOAT_RESEARCH_TOOLS:
        if tool.name == name:
            return tool
    return None


def get_tools_for_prompt() -> str:
    """
    Generate a human-readable description of available tools for prompts.
    Useful for models that don't support native tool calling.
    """
    lines = ["Available research tools:"]
    for tool in BOAT_RESEARCH_TOOLS:
        if not tool.enabled:
            continue
        lines.append(f"\n- {tool.name}: {tool.description}")
        lines.append("  Parameters:")
        for param in tool.parameters:
            req = "(required)" if param.required else "(optional)"
            lines.append(f"    - {param.name} {req}: {param.description}")
    return "\n".join(lines)
