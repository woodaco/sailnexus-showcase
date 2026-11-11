"""Utilities for converting LLM model names between server formats.

LM Studio expects org/model format (e.g., "qwen/qwen3.5-9b")
Ollama expects name:tag format (e.g., "qwen3.5:9b")

The ModelTypeRoutes in the database store the correct model_id per server,
but when routes are missing or don't match, these utilities convert the
default model name to the correct format based on server type.

Model name normalization:
 Config names often differ from Ollama-reported names. For example:
 - Config: "Qwen3.5-9B-Q4_K_M" -> Ollama: "qwen3.5:9b"
 - Config: "nomic-embed-text" -> Ollama: "nomic-embed-text:latest"
 The normalize_model_name() and models_match() functions handle these
 differences for reliable comparison across the codebase.
"""

import logging
import re
import time
from typing import Optional, List

from transport.http_pool import HttpClientKind, get_client

logger = logging.getLogger(__name__)

# Regex for GGUF quantization suffixes (case-insensitive)
# Matches patterns like -Q4_K_M, -Q5_K_S, -Q8_0, -IQ4_XS, -Q4_0_4_4, etc.
_QUANT_SUFFIX_RE = re.compile(
    r'[-_.](?:I?Q\d+(?:_[A-Z0-9]+)*(?:_[A-Z0-9]+)*)$',
    re.IGNORECASE
)

# Version tag like "-v1.5" or ".v1.5" some HF repos embed in filenames
# (e.g. "nomic-embed-text-v1.5.Q8_0.gguf" → after quant strip becomes
# "nomic-embed-text-v1.5" which should normalize to "nomic-embed-text").
_VERSION_SUFFIX_RE = re.compile(r'[-.]v\d+(?:\.\d+)*$', re.IGNORECASE)

# Regex for size suffixes like -9B, -7b, -3b, -70b (used as Ollama tags)
_SIZE_SUFFIX_RE = re.compile(r'[-_](\d+[bB])$')


def normalize_model_name(name: str) -> str:
    """Normalize a model name for comparison purposes.

    Handles differences between config names and server-reported names:
    - Case insensitive: "Qwen3.5" -> "qwen3.5"
    - Strip ":latest" tag: "nomic-embed-text:latest" -> "nomic-embed-text"
    - Strip org prefix: "qwen/qwen3.5-9b" -> "qwen3.5-9b"
    - Strip quantization suffixes: "Qwen3.5-9B-Q4_K_M" -> "qwen3.5-9b"
    - Normalize tag separator: "qwen3.5:9b" -> "qwen3.5-9b"

    The result is a canonical form suitable for equality comparison.

    Examples:
    >>> normalize_model_name("Qwen3.5-9B-Q4_K_M")
    'qwen3.5-9b'
    >>> normalize_model_name("qwen3.5:9b")
    'qwen3.5-9b'
    >>> normalize_model_name("nomic-embed-text:latest")
    'nomic-embed-text'
    >>> normalize_model_name("nomic-embed-text")
    'nomic-embed-text'
    >>> normalize_model_name("ministral-3:8b")
    'ministral-3-8b'
    """
    if not name:
        return ""

    # Lowercase
    name = name.lower().strip()

    # Strip ".gguf" filename suffix (llama-server reports the on-disk
    # filename, e.g. "Qwen3.5-9B-Q4_K_M.gguf", while config stores the
    # logical model name without it).
    if name.endswith(".gguf"):
        name = name[:-len(".gguf")]

    # Strip ":latest" suffix (Ollama adds this implicitly)
    if name.endswith(":latest"):
        name = name[:-len(":latest")]

    # Strip org prefix (e.g. "qwen/qwen3.5-9b" -> "qwen3.5-9b")
    if '/' in name:
        name = name.rsplit('/', 1)[-1]

    # Normalize Ollama tag separator: "qwen3.5:9b" -> "qwen3.5-9b"
    name = name.replace(':', '-')

    # Strip GGUF quantization suffixes (e.g. "-q4_k_m", "-q5_k_s", "-iq4_xs")
    name = _QUANT_SUFFIX_RE.sub('', name)

    # Strip embedded version tag left behind after quant strip
    # (e.g. "nomic-embed-text-v1.5" → "nomic-embed-text")
    name = _VERSION_SUFFIX_RE.sub('', name)

    return name


def models_match(configured_name: str, server_name: str) -> bool:
    """Check if a configured model name matches a server-reported model name.

    Uses normalized comparison to handle naming differences between what's
    stored in the database config and what the LLM server (Ollama, LM Studio,
    etc.) reports.

    Args:
    configured_name: The model name from config/database (e.g. "Qwen3.5-9B-Q4_K_M")
    server_name: The model name reported by the server (e.g. "qwen3.5:9b")

    Returns:
    True if the names refer to the same model.

    Examples:
    >>> models_match("Qwen3.5-9B-Q4_K_M", "qwen3.5:9b")
    True
    >>> models_match("nomic-embed-text", "nomic-embed-text:latest")
    True
    >>> models_match("ministral-3:8b", "ministral-3:8b")
    True
    >>> models_match("qwen3.5:9b", "llama3:8b")
    False
    """
    if not configured_name or not server_name:
        return False

    norm_config = normalize_model_name(configured_name)
    norm_server = normalize_model_name(server_name)

    # Exact normalized match
    if norm_config == norm_server:
        return True

    # One name may include a size tag and the other may not.
    # E.g. config="qwen3.5" should match server="qwen3.5-9b" (base name match)
    # But "qwen3.5-9b" should NOT match "qwen3.5-70b" (different size)
    config_base = _SIZE_SUFFIX_RE.sub('', norm_config)
    server_base = _SIZE_SUFFIX_RE.sub('', norm_server)

    if config_base and server_base and config_base == server_base:
        # Base names match. Accept only if the one WITH a size tag doesn't
        # conflict with the other's size tag.
        config_size = _SIZE_SUFFIX_RE.search(norm_config)
        server_size = _SIZE_SUFFIX_RE.search(norm_server)
        if config_size and server_size:
            # Both have sizes - they must match
            return config_size.group(1).lower() == server_size.group(1).lower()
        # Only one has a size tag, or neither - base match is sufficient
        return True

    return False


def find_matching_server_model(
    configured_name: str,
    server_models: List[str]
) -> Optional[str]:
    """Find the server-reported model name that matches a configured name.

    This is useful when you need the exact server name (e.g. for API requests)
    rather than just knowing whether a match exists.

    Args:
    configured_name: The model name from config/database
    server_models: List of model names/IDs reported by the server

    Returns:
    The matching server model name, or None if no match found.
    """
    if not configured_name or not server_models:
        return None

    for server_model in server_models:
        if models_match(configured_name, server_model):
            return server_model

    return None

_lmstudio_cache: dict = {}
_ollama_cache: dict = {}
_CACHE_TTL = 300  # 5 minutes


async def find_ollama_model_name(server_url: str, config_model: str) -> Optional[str]:
    """Query Ollama /v1/models to find the server-side model name matching a config name.

    Config names like "Qwen3.5-9B-Q4_K_M" don't match what Ollama reports ("qwen3.5:9b").
    This function queries the server and uses models_match() normalization to find the
    correct server-side name.

    Args:
    server_url: The Ollama server URL
    config_model: The model name from config/database

    Returns:
    The matching Ollama model name (e.g. "qwen3.5:9b"), or None if not found.
    """
    cache_key = f"{server_url}:{config_model}"
    cached = _ollama_cache.get(cache_key)
    if cached and (time.time() - cached[1]) < _CACHE_TTL:
        return cached[0]

    try:
        from config.service_timeouts import get_service_timeouts

        client = get_client(HttpClientKind.Llm)
        response = await client.get(
            f"{server_url.rstrip('/')}/v1/models",
            timeout=get_service_timeouts().short_probe_seconds,
        )
        if response.status_code == 200:
            models_data = response.json().get("data", [])
            server_models = [m.get("id", "") for m in models_data if m.get("id")]
            match = find_matching_server_model(config_model, server_models)
            if match:
                _ollama_cache[cache_key] = (match, time.time())
                return match
    except Exception as e:
        logger.debug(f"Ollama model query failed for {config_model}: {e}")

    _ollama_cache[cache_key] = (None, time.time())
    return None


async def format_model_for_server(model_name: str, server_url: str, server_type: str) -> str:
    """Convert a model name to the correct format for the given server type.

    Args:
    model_name: The model name to convert (could be Ollama or LM Studio format)
    server_url: The server URL (used for querying /v1/models on LM Studio)
    server_type: The server type string (e.g., "Ollama", "LMStudio", "OpenAICompatible")

    Returns:
    The model name in the correct format for the server type.
    """
    if not model_name:
        logger.warning("format_model_for_server called with empty model_name")
        return model_name or ""

    from transport import is_ollama_server
    is_ollama = is_ollama_server(server_type)
    is_lmstudio = (server_type or "").strip().lower() == "lmstudio"

    if is_ollama:
        # Already in Ollama name:tag format — use as-is
        if ':' in model_name:
            return model_name

        # LM Studio org/model format — convert to Ollama
        if '/' in model_name:
            after_slash = model_name.split('/')[-1]
            last_hyphen = after_slash.rfind('-')
            if last_hyphen > 0:
                converted = after_slash[:last_hyphen] + ':' + after_slash[last_hyphen + 1:]
            else:
                converted = after_slash
            logger.info(f"Converted model for Ollama: {model_name} -> {converted}")
            return converted

        # Config name (e.g. "Qwen3.5-9B-Q4_K_M") — look up the actual Ollama model name
        found = await find_ollama_model_name(server_url, model_name)
        if found:
            logger.info(f"Resolved model for Ollama: {model_name} -> {found}")
            return found

        # Couldn't resolve — return as-is
        return model_name

    if is_lmstudio:
        # Model should be org/model format - if it has a colon, convert
        if ':' in model_name and '/' not in model_name:
            # Try to find the actual model ID from LM Studio's /v1/models
            found = await find_lmstudio_model_id(server_url, model_name)
            if found:
                logger.info(f"Converted model for LM Studio (from /v1/models): {model_name} -> {found}")
                return found
            # Heuristic: "qwen3.5:9b" -> "qwen/qwen3.5-9b"
            name, tag = model_name.split(':', 1)
            org_match = re.match(r'^([a-zA-Z]+)', name)
            org = org_match.group(1) if org_match else name
            converted = f"{org}/{name}-{tag}"
            logger.info(f"Heuristic model conversion for LM Studio: {model_name} -> {converted}")
            return converted
        return model_name

    # Unknown server type - return as-is
    return model_name


async def find_lmstudio_model_id(server_url: str, ollama_model: str) -> Optional[str]:
    """Query LM Studio /v1/models to find the model ID matching an Ollama-format name.

    E.g., given "qwen3.5:9b", find "qwen/qwen3.5-9b" from the models list.
    """
    cache_key = f"{server_url}:{ollama_model}"
    cached = _lmstudio_cache.get(cache_key)
    if cached and (time.time() - cached[1]) < _CACHE_TTL:
        return cached[0]
    try:
        from config.service_timeouts import get_service_timeouts

        client = get_client(HttpClientKind.Llm)
        response = await client.get(
            f"{server_url.rstrip('/')}/v1/models",
            timeout=get_service_timeouts().short_probe_seconds,
        )
        if response.status_code == 200:
            models = response.json().get("data", [])
            name, tag = ollama_model.split(':', 1)
            for m in models:
                mid = m.get("id", "")
                if name in mid and tag in mid:
                    _lmstudio_cache[cache_key] = (mid, time.time())
                    return mid
    except Exception as e:
        logger.debug(f"LM Studio model query failed for {ollama_model}: {e}")
    _lmstudio_cache[cache_key] = (None, time.time())
    return None


async def get_model_for_route_chain(
    routes: list,
    server_url: str,
    default_model: str,
    server_type: str,
    model_type: str = "TextGeneration"
) -> str:
    """Look up the per-server model_id from route chain, with format conversion fallback.

    Args:
    routes: List of route dicts with 'server_url' and 'model_id' keys
    server_url: The server URL to match against
    default_model: The default model name to convert if no route matches
    server_type: The server type for format conversion
    model_type: The model type for logging

    Returns:
    The correct model name for this server.
    """
    normalized = server_url.rstrip('/')

    if routes:
        for route in routes:
            route_url = (route.get('server_url') or '').rstrip('/')
            if route_url == normalized:
                model_id = route.get('model_id')
                if model_id:
                    return model_id
        logger.warning(
            f"No route match for {normalized} in {len(routes)} {model_type} routes "
            f"(urls: {[r.get('server_url', '?') for r in routes]}). "
            f"Will convert default model based on server type."
        )

    # Fallback: convert default model name to the right format for this server type
    return await format_model_for_server(default_model, normalized, server_type)
