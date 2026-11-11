"""Tests for scraper_service/transport/token_budget.py — the single authority for
LLM token budget math.

Replaces the test coverage of the deleted calculate_max_content_tokens helper
in tests/test_token_counter.py. The TokenBudget module is the only place content
budget math lives after Phase 0 lands, so these tests are the guardrail that
prevents silent regressions like the * 0.7 clamp from creeping back in.
"""
from __future__ import annotations

import sys
import os
from dataclasses import FrozenInstanceError

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from transport import (
    TokenBudget,
    TokenBudgetError,
    TokenBudgetExceededError,
)
from transport.token_budget import (
    DEFAULT_SAFETY_MARGIN,
    MIN_USEFUL_CONTENT_TOKENS,
)


class TestDeriveHappyPath:
    """Derive with valid inputs returns the expected math."""

    def test_derives_content_budget(self):
        budget = TokenBudget.derive(
            context_window=65536,
            response_tokens=8192,
            prompt_overhead=2000,
        )
        expected_content = 65536 - 8192 - 2000 - DEFAULT_SAFETY_MARGIN
        assert budget.content_tokens == expected_content
        assert budget.max_content_tokens == expected_content
        assert budget.context_window == 65536
        assert budget.response_tokens == 8192
        assert budget.prompt_overhead == 2000
        assert budget.safety_margin == DEFAULT_SAFETY_MARGIN

    def test_usable_window_excludes_response_only(self):
        budget = TokenBudget.derive(
            context_window=65536,
            response_tokens=8192,
            prompt_overhead=2000,
        )
        assert budget.usable_window == 65536 - 8192

    def test_custom_safety_margin(self):
        budget = TokenBudget.derive(
            context_window=16384,
            response_tokens=4096,
            prompt_overhead=1000,
            safety_margin=512,
        )
        assert budget.content_tokens == 16384 - 4096 - 1000 - 512
        assert budget.safety_margin == 512

    def test_describe_contains_all_fields(self):
        budget = TokenBudget.derive(
            context_window=65536,
            response_tokens=8192,
            prompt_overhead=2000,
        )
        text = budget.describe()
        assert "context_window=65536" in text
        assert "response_tokens=8192" in text
        assert "prompt_overhead=2000" in text
        assert "content_tokens=" in text


class TestDerivePostFixDefaults:
    """The new defaults from Phase 0 (NumPredict=8192, MaxContentTokens=null)
    must derive successfully and produce a content budget large enough to be useful."""

    def test_post_fix_defaults_succeed(self):
        # Mirrors Constants/LlmDefaults.cs after the Phase 0 fix.
        budget = TokenBudget.derive(
            context_window=65536,
            response_tokens=8192,
            prompt_overhead=2000,
        )
        assert budget.content_tokens >= MIN_USEFUL_CONTENT_TOKENS
        # Sanity: at least 50,000 tokens of content.
        assert budget.content_tokens > 50_000


class TestDeriveBrokenDefaults:
    """The old broken defaults (NumPredict=32768, override=32768) must raise loudly."""

    def test_old_broken_defaults_raise(self):
        # The exact combination that was masked by the * 0.7 clamp.
        with pytest.raises(TokenBudgetError) as excinfo:
            TokenBudget.derive(
                context_window=65536,
                response_tokens=32768,
                prompt_overhead=2000,
                override_content_tokens=32768,
            )
        msg = str(excinfo.value)
        assert "65536" in msg
        assert "32768" in msg
        assert "2000" in msg

    def test_num_predict_alone_too_big_raises(self):
        # Even without an override, NumPredict=32768 on a 65536 window
        # leaves only 32768 - 2000 - 256 = 30512 for content — still valid,
        # but on a smaller window it should fail.
        with pytest.raises(TokenBudgetError):
            TokenBudget.derive(
                context_window=8192,
                response_tokens=4096,
                prompt_overhead=2000,
            )  # 8192 - 4096 - 2000 - 256 = 1840 < MIN_USEFUL_CONTENT_TOKENS


class TestDeriveOverride:
    """override_content_tokens is allowed but validated — never clamped."""

    def test_valid_override_passes(self):
        budget = TokenBudget.derive(
            context_window=65536,
            response_tokens=8192,
            prompt_overhead=2000,
            override_content_tokens=30000,
        )
        assert budget.content_tokens == 30000

    def test_override_at_exact_boundary_passes(self):
        # context - response - overhead - margin = 55088, override exactly that should pass.
        max_valid = 65536 - 8192 - 2000 - DEFAULT_SAFETY_MARGIN
        budget = TokenBudget.derive(
            context_window=65536,
            response_tokens=8192,
            prompt_overhead=2000,
            override_content_tokens=max_valid,
        )
        assert budget.content_tokens == max_valid

    def test_override_exceeding_window_raises(self):
        with pytest.raises(TokenBudgetError) as excinfo:
            TokenBudget.derive(
                context_window=65536,
                response_tokens=8192,
                prompt_overhead=2000,
                override_content_tokens=60000,  # 60000 + 8192 + 2000 + 256 = 70448 > 65536
            )
        msg = str(excinfo.value)
        assert "override" in msg.lower() or "60000" in msg
        assert "65536" in msg

    def test_override_zero_raises(self):
        with pytest.raises(TokenBudgetError):
            TokenBudget.derive(
                context_window=65536,
                response_tokens=8192,
                prompt_overhead=2000,
                override_content_tokens=0,
            )

    def test_override_negative_raises(self):
        with pytest.raises(TokenBudgetError):
            TokenBudget.derive(
                context_window=65536,
                response_tokens=8192,
                prompt_overhead=2000,
                override_content_tokens=-1,
            )


class TestDeriveInvalidInputs:
    """Invariant violations in the inputs themselves."""

    def test_zero_context_window_raises(self):
        with pytest.raises(TokenBudgetError):
            TokenBudget.derive(context_window=0, response_tokens=8192, prompt_overhead=2000)

    def test_negative_context_window_raises(self):
        with pytest.raises(TokenBudgetError):
            TokenBudget.derive(context_window=-1, response_tokens=8192, prompt_overhead=2000)

    def test_zero_response_tokens_raises(self):
        with pytest.raises(TokenBudgetError):
            TokenBudget.derive(context_window=65536, response_tokens=0, prompt_overhead=2000)

    def test_negative_prompt_overhead_raises(self):
        with pytest.raises(TokenBudgetError):
            TokenBudget.derive(
                context_window=65536, response_tokens=8192, prompt_overhead=-1
            )

    def test_negative_safety_margin_raises(self):
        with pytest.raises(TokenBudgetError):
            TokenBudget.derive(
                context_window=65536,
                response_tokens=8192,
                prompt_overhead=2000,
                safety_margin=-1,
            )


class TestDeriveMinUsefulFloor:
    """A derived content budget below MIN_USEFUL_CONTENT_TOKENS must fail loudly."""

    def test_below_minimum_raises_with_equation(self):
        with pytest.raises(TokenBudgetError) as excinfo:
            TokenBudget.derive(
                context_window=8192,
                response_tokens=6000,
                prompt_overhead=2000,
            )
        msg = str(excinfo.value)
        # The error message must contain the full equation so operators
        # can see exactly which knob is wrong.
        assert "8192" in msg
        assert "6000" in msg
        assert "2000" in msg
        assert str(MIN_USEFUL_CONTENT_TOKENS) in msg


class TestFrozenDataclass:
    """TokenBudget is immutable post-construction."""

    def test_cannot_mutate_content_tokens(self):
        budget = TokenBudget.derive(
            context_window=65536, response_tokens=8192, prompt_overhead=2000
        )
        with pytest.raises(FrozenInstanceError):
            budget.content_tokens = 12345  # type: ignore[misc]

    def test_cannot_mutate_context_window(self):
        budget = TokenBudget.derive(
            context_window=65536, response_tokens=8192, prompt_overhead=2000
        )
        with pytest.raises(FrozenInstanceError):
            budget.context_window = 12345  # type: ignore[misc]


class TestValidateBeforeCall:
    """validate_before_call catches oversized prompts right before the HTTP request."""

    def test_small_prompt_passes(self):
        budget = TokenBudget.derive(
            context_window=65536, response_tokens=8192, prompt_overhead=2000
        )
        messages = [
            {"role": "system", "content": "short system"},
            {"role": "user", "content": "short user"},
        ]
        budget.validate_before_call(messages)  # no exception

    def test_empty_messages_passes(self):
        budget = TokenBudget.derive(
            context_window=65536, response_tokens=8192, prompt_overhead=2000
        )
        budget.validate_before_call([])

    def test_oversized_prompt_raises(self):
        budget = TokenBudget.derive(
            context_window=8192, response_tokens=2048, prompt_overhead=500
        )
        # Build a prompt that exceeds the usable_window of 6144.
        giant_content = "token " * 10_000  # ~10,000 tokens of filler
        messages = [
            {"role": "user", "content": giant_content},
        ]
        with pytest.raises(TokenBudgetExceededError) as excinfo:
            budget.validate_before_call(messages)
        msg = str(excinfo.value)
        assert "usable_window" in msg or "6144" in msg

    def test_missing_content_key_defaults_to_empty(self):
        budget = TokenBudget.derive(
            context_window=65536, response_tokens=8192, prompt_overhead=2000
        )
        # Message without 'content' key — validate_before_call should not crash.
        budget.validate_before_call([{"role": "user"}])
