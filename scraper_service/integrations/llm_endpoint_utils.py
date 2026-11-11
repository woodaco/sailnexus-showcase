"""
Centralized LLM endpoint routing utilities.

Different LLM server types expose chat completions at different paths:
- Ollama: POST /api/chat (native format) or /v1/chat/completions (OpenAI compat)
- OpenAI-compatible (LM Studio, vLLM, etc.): POST /v1/chat/completions

Ollama's endpoint availability can vary between versions and restarts, so we
provide both a primary URL and a fallback for automatic retry on 404.

Note: Response parsing is NOT centralized here because existing call sites
already handle both OpenAI and Ollama response formats via fallback logic
(checking choices[0].message.content then falling back to message.content).
"""
import logging
from typing import Optional, List

logger = logging.getLogger(__name__)


def get_chat_url(base_url: str, server_type: Optional[str]) -> str:
    """Return the preferred chat completion URL for the given server type.

    Args:
    base_url: Server base URL (e.g. "http://localhost:11434")
    server_type: Server type string from config ("Ollama", "OpenAICompatible", "LMStudio", etc.)
    None or empty defaults to OpenAI-compatible.

    Returns:
    Full URL to POST chat completion requests to.
    """
    return get_chat_urls(base_url, server_type)[0]


def get_chat_urls(base_url: str, server_type: Optional[str]) -> List[str]:
    """Return chat completion URLs in priority order, with fallback.

    Ollama servers try /api/chat first, then /v1/chat/completions.
    OpenAI-compatible servers try /v1/chat/completions first, then /api/chat.

    This handles Ollama versions that only support one or the other.

    Args:
    base_url: Server base URL
    server_type: Server type string from config

    Returns:
    List of URLs to try in order.
    """
    from transport import is_ollama_server

    base = base_url.rstrip("/")
    ollama_url = f"{base}/api/chat"
    openai_url = f"{base}/v1/chat/completions"

    if is_ollama_server(server_type):
        return [ollama_url, openai_url]
    return [openai_url, ollama_url]


