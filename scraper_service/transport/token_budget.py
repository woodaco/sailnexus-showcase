"""Single authority for LLM token budget math.

The invariant this module enforces is:

 context_window >= prompt_overhead + content_tokens + response_tokens + safety_margin

`TokenBudget.derive()` constructs an immutable budget from DB config and raises
`TokenBudgetError` if the invariant is violated. It never clamps, never falls
back to a magic multiplier, and never logs a warning per request.

`TokenBudget.validate_before_call()` is called by the transport layer right
before an LLM request goes out. If the assembled prompt exceeds the window,
it raises `TokenBudgetExceededError` — a hard failure the caller must handle.

Replaces:
- The `* 0.7` clamp in `extraction/llm_processor.py:258-269`
- The `* 0.8` fallbacks in `utils/standalone_config.py:321` and `tools/extract_fixtures.py:445,448`
- The `PROMPT_TEMPLATE_OVERHEAD = 2000` magic constant in `extraction/prompt_builder.py:28`
- The dead `calculate_max_content_tokens` function in `utils/token_counter.py:219`
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Sequence

from utils.token_counter import count_tokens


# Any derived content budget below this is considered unusable — the budget
# can't hold enough of a page to make an extraction attempt worthwhile.
MIN_USEFUL_CONTENT_TOKENS = 4096

# The default safety margin reserved on top of prompt_overhead + response_tokens.
# Covers tokenizer-count drift (tiktoken vs. llama/ollama native tokenizers)
# and leaves a small buffer for unexpected growth in assembled prompts.
DEFAULT_SAFETY_MARGIN = 256


class TokenBudgetError(ValueError):
    """Raised at construction time when a budget's invariants cannot be satisfied.

    This is a hard configuration failure — the DB config is internally
    inconsistent (e.g., num_predict + overhead exceeds context_window).
    The service must not start with a budget that raised this exception.
    """


class TokenBudgetExceededError(RuntimeError):
    """Raised at request time when an assembled prompt exceeds the usable window.

    This is a hard runtime failure — the caller built a prompt too large for
    the configured budget. The transport layer does NOT truncate silently;
    callers must catch this and reduce content before retrying.
    """


@dataclass(frozen=True)
class TokenBudget:
    """Immutable token budget for a single LLM operation.

    All fields are required. The `content_tokens` field is derived from the
    others via `TokenBudget.derive()`; it should never be passed directly by
    callers that aren't testing this module.
    """

    context_window: int
    """Total context window of the model, in tokens. From LlmConfiguration."""

    response_tokens: int
    """Tokens reserved for the model's response. Equals NumPredict in LlmConfiguration."""

    prompt_overhead: int
    """Tokens reserved for the prompt template + schema. Measured per PromptTemplate.

    After Phase 2, this comes from `PromptTemplate.MeasuredOverheadTokens` which is
    populated by rendering the template with empty content at load time. In Phase 0,
    callers pass the old `PROMPT_TEMPLATE_OVERHEAD = 2000` value to preserve behavior.
    """

    content_tokens: int
    """Derived: how many tokens are available for the content body of the prompt."""

    safety_margin: int = DEFAULT_SAFETY_MARGIN
    """Extra headroom for tokenizer drift and unexpected prompt growth."""

    @classmethod
    def derive(
        cls,
        *,
        context_window: int,
        response_tokens: int,
        prompt_overhead: int,
        override_content_tokens: int | None = None,
        safety_margin: int = DEFAULT_SAFETY_MARGIN,
    ) -> "TokenBudget":
        """Compute a budget from DB config, raising on any invariant violation.

        Rules:
        - If `override_content_tokens` is None, content_tokens is derived as
        `context_window - response_tokens - prompt_overhead - safety_margin`.
        If the result is below MIN_USEFUL_CONTENT_TOKENS, raise.
        - If `override_content_tokens` is set, validate that
        `override + response + overhead + margin <= context_window`.
        On violation, raise — never clamp.

        The equation on any error includes every field so the operator can see
        exactly which knob is wrong.
        """
        if context_window <= 0:
            raise TokenBudgetError(
                f"context_window must be positive, got {context_window}"
            )
        if response_tokens <= 0:
            raise TokenBudgetError(
                f"response_tokens must be positive, got {response_tokens}"
            )
        if prompt_overhead < 0:
            raise TokenBudgetError(
                f"prompt_overhead cannot be negative, got {prompt_overhead}"
            )
        if safety_margin < 0:
            raise TokenBudgetError(
                f"safety_margin cannot be negative, got {safety_margin}"
            )

        if override_content_tokens is not None:
            if override_content_tokens <= 0:
                raise TokenBudgetError(
                    f"override_content_tokens must be positive, got {override_content_tokens}"
                )
            total = (
                override_content_tokens
                + response_tokens
                + prompt_overhead
                + safety_margin
            )
            if total > context_window:
                raise TokenBudgetError(
                    "Token budget override exceeds context window: "
                    f"override_content({override_content_tokens}) + "
                    f"response({response_tokens}) + "
                    f"overhead({prompt_overhead}) + "
                    f"margin({safety_margin}) = {total} > "
                    f"context_window({context_window}). "
                    "Reduce override to at most "
                    f"{context_window - response_tokens - prompt_overhead - safety_margin}."
                )
            content_tokens = override_content_tokens
        else:
            content_tokens = (
                context_window - response_tokens - prompt_overhead - safety_margin
            )
            if content_tokens < MIN_USEFUL_CONTENT_TOKENS:
                raise TokenBudgetError(
                    "Derived content budget is too small to be useful: "
                    f"context_window({context_window}) - "
                    f"response({response_tokens}) - "
                    f"overhead({prompt_overhead}) - "
                    f"margin({safety_margin}) = {content_tokens} "
                    f"< min({MIN_USEFUL_CONTENT_TOKENS}). "
                    "Reduce response_tokens or increase context_window."
                )

        return cls(
            context_window=context_window,
            response_tokens=response_tokens,
            prompt_overhead=prompt_overhead,
            content_tokens=content_tokens,
            safety_margin=safety_margin,
        )

    @property
    def max_content_tokens(self) -> int:
        """Alias for `content_tokens` — kept for readability at call sites.

        Replaces the `_max_content_tokens` property on `LLMProcessor` that
        previously silently clamped to 70% of the context window.
        """
        return self.content_tokens

    @property
    def usable_window(self) -> int:
        """How many tokens the prompt (system + user + content) may consume total.

        Equals `context_window - response_tokens`. The response has to fit in
        what's left over.
        """
        return self.context_window - self.response_tokens

    def validate_before_call(self, messages: Sequence[dict]) -> None:
        """Hard-fail if an assembled prompt already exceeds the usable window.

        Called by `TokenBudgetMiddleware` right before the HTTP call goes out.
        Raises `TokenBudgetExceededError` — no clamping, no warning.

        Args:
        messages: The list of chat messages about to be sent, each with a
        `content` key.
        """
        total = sum(count_tokens(m.get("content", "")) for m in messages)
        if total > self.usable_window:
            raise TokenBudgetExceededError(
                "Assembled prompt exceeds usable window: "
                f"{total} tokens > "
                f"usable_window({self.usable_window}) "
                f"(context_window={self.context_window} - "
                f"response_tokens={self.response_tokens}). "
                f"Measured prompt_overhead was {self.prompt_overhead}; "
                "reduce content or increase the budget."
            )

    def describe(self) -> str:
        """Human-readable one-line summary for startup logs."""
        return (
            f"context_window={self.context_window} "
            f"response_tokens={self.response_tokens} "
            f"prompt_overhead={self.prompt_overhead} "
            f"safety_margin={self.safety_margin} "
            f"content_tokens={self.content_tokens}"
        )
