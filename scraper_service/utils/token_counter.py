"""
Token counting and smart content truncation using tiktoken.

Provides utilities for:
- Counting tokens in text content
- Smart truncation that preserves both beginning and ending context
- Token limit enforcement for LLM prompts

This prevents LLM context overflow by truncating content intelligently
before sending to the model, preserving the most important parts of the text.
"""
import logging
from typing import Any, Dict, Tuple, Optional

try:
    import tiktoken
    TIKTOKEN_AVAILABLE = True
except ImportError:
    TIKTOKEN_AVAILABLE = False

logger = logging.getLogger(__name__)

# Cache for encodings to avoid repeated initialization
_encoding_cache: Dict[str, Any] = {}

# Default encoding compatible with GPT-4, Claude, and most modern LLMs.
DEFAULT_ENCODING_MODEL = "cl100k_base"

# Conservative chars-per-token estimate when tiktoken is unavailable.
CHARS_PER_TOKEN_FALLBACK = 4

# Smart-truncation split: keep 80% from the start, 20% from the end.
TRUNCATION_BEGIN_FRACTION = 0.8

# Default fixed token overhead for prompt assembly (formatting + response buffer).
DEFAULT_PROMPT_OVERHEAD_TOKENS = 500

# Default truncation marker inserted between preserved beginning and ending sections.
DEFAULT_TRUNCATION_MARKER = "\n\n[Content truncated due to length...]\n\n"


def get_encoding(model: str = DEFAULT_ENCODING_MODEL) -> Optional[Any]:
    """
    Get a tiktoken encoding for token counting.

    Args:
    model: The encoding model to use. Defaults to "cl100k_base" which is
    compatible with GPT-4, Claude, and most modern LLMs.

    Returns:
    A tiktoken Encoding object, or None if tiktoken is not available.
    """
    if not TIKTOKEN_AVAILABLE:
        return None

    if model in _encoding_cache:
        return _encoding_cache[model]

    try:
        encoding = tiktoken.get_encoding(model)
        _encoding_cache[model] = encoding
        return encoding
    except Exception as e:
        logger.warning(f"Failed to get encoding '{model}', falling back to {DEFAULT_ENCODING_MODEL}: {e}")
        try:
            encoding = tiktoken.get_encoding(DEFAULT_ENCODING_MODEL)
            _encoding_cache[model] = encoding
            return encoding
        except Exception as e2:
            logger.error(f"Failed to get any tiktoken encoding: {e2}")
            return None


def count_tokens(text: str, model: str = DEFAULT_ENCODING_MODEL) -> int:
    """
    Count the number of tokens in a text string.

    Args:
    text: The text to count tokens in.
    model: The encoding model to use for counting.

    Returns:
    The number of tokens, or an estimate based on character count if tiktoken unavailable.
    """
    if not text:
        return 0

    encoding = get_encoding(model)
    if encoding is None:
        # Fallback: estimate ~CHARS_PER_TOKEN_FALLBACK characters per token (conservative)
        return len(text) // CHARS_PER_TOKEN_FALLBACK

    try:
        return len(encoding.encode(text))
    except Exception as e:
        logger.warning(f"Token counting failed, using character estimate: {e}")
        return len(text) // CHARS_PER_TOKEN_FALLBACK


def truncate_to_token_limit(
    text: str,
    max_tokens: int,
    preserve_ending: bool = True,
    truncation_marker: str = DEFAULT_TRUNCATION_MARKER,
    model: str = DEFAULT_ENCODING_MODEL,
) -> Tuple[str, bool]:
    """
    Truncate text to fit within a token limit, optionally preserving both beginning and ending.

    This implements "smart truncation" that keeps:
    - The beginning of the content (usually contains important headers, titles, navigation)
    - The ending of the content (often contains pricing, specifications, contact info)

    Args:
    text: The text to potentially truncate.
    max_tokens: Maximum number of tokens allowed.
    preserve_ending: If True, preserves ~20% of tokens from the end. If False, only keeps beginning.
    truncation_marker: Text inserted between beginning and ending sections when truncated.
    model: The encoding model to use.

    Returns:
    A tuple of (truncated_text, was_truncated).
    was_truncated is True if the text was modified.
    """
    if not text:
        return text, False

    if max_tokens <= 0:
        return text, False

    encoding = get_encoding(model)

    # If tiktoken not available, use character-based estimation
    if encoding is None:
        estimated_tokens = len(text) // CHARS_PER_TOKEN_FALLBACK
        if estimated_tokens <= max_tokens:
            return text, False

        # Estimate character limit based on token limit
        char_limit = max_tokens * CHARS_PER_TOKEN_FALLBACK
        marker_chars = len(truncation_marker)

        if preserve_ending:
            available = char_limit - marker_chars
            begin_chars = int(available * TRUNCATION_BEGIN_FRACTION)
            end_chars = available - begin_chars
            truncated = text[:begin_chars] + truncation_marker + text[-end_chars:]
        else:
            truncated = text[:char_limit]

        return truncated, True

    try:
        tokens = encoding.encode(text)

        if len(tokens) <= max_tokens:
            return text, False

        marker_tokens = len(encoding.encode(truncation_marker))

        if preserve_ending:
            # Reserve space for the truncation marker
            available = max_tokens - marker_tokens

            if available <= 0:
                # Not enough space even for marker, just truncate hard
                return encoding.decode(tokens[:max_tokens]), True

            # Split TRUNCATION_BEGIN_FRACTION beginning, remainder ending
            begin_tokens = int(available * TRUNCATION_BEGIN_FRACTION)
            end_tokens = available - begin_tokens

            if end_tokens <= 0:
                # Not enough for ending, just keep beginning
                truncated = encoding.decode(tokens[:available]) + truncation_marker
            else:
                truncated = (
                    encoding.decode(tokens[:begin_tokens]) +
                    truncation_marker +
                    encoding.decode(tokens[-end_tokens:])
                )
        else:
            truncated = encoding.decode(tokens[:max_tokens])

        return truncated, True

    except Exception as e:
        logger.warning(f"Token truncation failed, using character fallback: {e}")
        # Fallback to character-based truncation
        char_limit = max_tokens * CHARS_PER_TOKEN_FALLBACK
        if len(text) <= char_limit:
            return text, False

        if preserve_ending:
            marker_chars = len(truncation_marker)
            available = char_limit - marker_chars
            begin_chars = int(available * TRUNCATION_BEGIN_FRACTION)
            end_chars = available - begin_chars
            truncated = text[:begin_chars] + truncation_marker + text[-end_chars:]
        else:
            truncated = text[:char_limit]

        return truncated, True


def estimate_prompt_tokens(
    content: str,
    instruction: str = "",
    schema: str = "",
    overhead: int = DEFAULT_PROMPT_OVERHEAD_TOKENS,
    model: str = DEFAULT_ENCODING_MODEL,
) -> int:
    """
    Estimate total tokens for a complete LLM prompt.

    Args:
    content: The main content/context being sent to the LLM.
    instruction: The instruction/system prompt.
    schema: Any schema or format specification.
    overhead: Additional tokens for formatting, response buffer, etc.
    model: The encoding model to use.

    Returns:
    Estimated total token count for the complete prompt.
    """
    total = 0
    total += count_tokens(content, model)
    total += count_tokens(instruction, model)
    total += count_tokens(schema, model)
    total += overhead
    return total


