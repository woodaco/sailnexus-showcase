"""
tests for utils/token_counter.py

Tests cover:
- get_encoding: caching, fallback to cl100k_base, missing tiktoken
- count_tokens: empty text, normal text, fallback without tiktoken
- truncate_to_token_limit: no truncation, truncation with/without ending preservation,
  marker insertion, edge cases (empty text, zero max_tokens)
- estimate_prompt_tokens: content + instruction + schema + overhead

Note: The old `calculate_max_content_tokens` helper was deleted along with its tests.
It was dead code — the real token budget math lives in `transport.TokenBudget.derive()`
and is exercised by `tests/test_token_budget.py`.
"""

from unittest.mock import patch, Mock

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from utils.token_counter import (
    get_encoding,
    count_tokens,
    truncate_to_token_limit,
    estimate_prompt_tokens,
)


# get_encoding Tests

class TestGetEncoding:
    """Tests for the get_encoding function."""

    def test_returns_encoding_object(self):
        """Should return a tiktoken encoding for a valid model."""
        mock_enc = Mock()
        # Isolate the network (proxy 403s on the battery host) and any stale
        # cache entry from earlier tests so this is deterministic everywhere.
        with patch("tiktoken.get_encoding", return_value=mock_enc), \
             patch("utils.token_counter._encoding_cache", {}):
            encoding = get_encoding("cl100k_base")
        assert encoding is mock_enc

    def test_caching(self):
        """Same model should return cached encoding."""
        enc1 = get_encoding("cl100k_base")
        enc2 = get_encoding("cl100k_base")
        assert enc1 is enc2

    def test_unavailable_tiktoken(self):
        """Should return None when tiktoken is not available."""
        with patch("utils.token_counter.TIKTOKEN_AVAILABLE", False):
            result = get_encoding("cl100k_base")
            assert result is None


# count_tokens Tests

class TestCountTokens:
    """Tests for the count_tokens function."""

    def test_empty_text(self):
        """Empty text should return 0 tokens."""
        assert count_tokens("") == 0
        assert count_tokens(None) == 0

    def test_normal_text(self):
        """Normal text should return a positive token count."""
        count = count_tokens("Hello, world! This is a test sentence.")
        assert count > 0

    def test_single_word(self):
        """Single word should return at least 1 token."""
        assert count_tokens("hello") >= 1

    def test_long_text(self):
        """Longer text should have more tokens than shorter text."""
        short = count_tokens("hi")
        long = count_tokens("This is a much longer sentence with many more words and tokens")
        assert long > short

    def test_fallback_without_tiktoken(self):
        """Without tiktoken, should use character-based estimation."""
        with patch("utils.token_counter.get_encoding", return_value=None):
            count = count_tokens("a" * 100)
            assert count == 25  # 100 // 4

    def test_encoding_error_fallback(self):
        """If encoding.encode() fails, should fall back to char estimate."""
        mock_encoding = Mock()
        mock_encoding.encode.side_effect = Exception("encode failed")
        with patch("utils.token_counter.get_encoding", return_value=mock_encoding):
            count = count_tokens("a" * 80)
            assert count == 20  # 80 // 4


# truncate_to_token_limit Tests

class TestTruncateToTokenLimit:
    """Tests for the truncate_to_token_limit function."""

    def test_no_truncation_needed(self):
        """Short text should not be truncated."""
        text = "Hello world"
        result, was_truncated = truncate_to_token_limit(text, max_tokens=1000)
        assert result == text
        assert was_truncated is False

    def test_empty_text(self):
        """Empty text should return empty."""
        result, was_truncated = truncate_to_token_limit("", max_tokens=100)
        assert result == ""
        assert was_truncated is False

    def test_zero_max_tokens(self):
        """Zero max_tokens should return text unmodified."""
        result, was_truncated = truncate_to_token_limit("hello", max_tokens=0)
        assert result == "hello"
        assert was_truncated is False

    def test_truncation_with_ending_preserved(self):
        """Long text with preserve_ending should keep beginning and end."""
        # Create text that exceeds a small token limit
        text = "START " + "word " * 500 + "END"
        result, was_truncated = truncate_to_token_limit(
            text, max_tokens=50, preserve_ending=True
        )
        assert was_truncated is True
        assert "START" in result
        assert "[Content truncated" in result
        assert len(result) < len(text)

    def test_truncation_without_ending_preserved(self):
        """Long text without preserve_ending should only keep beginning."""
        text = "START " + "word " * 500 + " END"
        result, was_truncated = truncate_to_token_limit(
            text, max_tokens=50, preserve_ending=False
        )
        assert was_truncated is True
        assert "START" in result
        assert len(result) < len(text)

    def test_custom_truncation_marker(self):
        """Custom truncation marker should appear in truncated text."""
        text = "word " * 500
        marker = "...SNIP..."
        result, was_truncated = truncate_to_token_limit(
            text, max_tokens=50, truncation_marker=marker, preserve_ending=True
        )
        assert was_truncated is True
        assert "...SNIP..." in result

    def test_truncation_preserves_beginning_content(self):
        """Truncated text should preserve the beginning."""
        text = "IMPORTANT_START " + "filler " * 1000
        result, was_truncated = truncate_to_token_limit(text, max_tokens=100)
        assert was_truncated is True
        assert result.startswith("IMPORTANT_START")

    def test_fallback_truncation_without_tiktoken(self):
        """Without tiktoken, should use character-based truncation."""
        with patch("utils.token_counter.get_encoding", return_value=None):
            text = "a" * 1000  # 1000 chars ~ 250 tokens
            result, was_truncated = truncate_to_token_limit(
                text, max_tokens=50, preserve_ending=True
            )
            assert was_truncated is True
            assert len(result) < len(text)

    def test_fallback_no_truncation_needed(self):
        """Without tiktoken, short text should not be truncated."""
        with patch("utils.token_counter.get_encoding", return_value=None):
            text = "short"
            result, was_truncated = truncate_to_token_limit(text, max_tokens=100)
            assert result == text
            assert was_truncated is False

    def test_fallback_without_ending(self):
        """Character fallback without ending preservation."""
        with patch("utils.token_counter.get_encoding", return_value=None):
            text = "x" * 1000
            result, was_truncated = truncate_to_token_limit(
                text, max_tokens=50, preserve_ending=False
            )
            assert was_truncated is True
            assert len(result) == 200  # 50 * 4

    def test_encoding_error_fallback(self):
        """If encoding.encode() fails, should fall back to char-based."""
        mock_encoding = Mock()
        mock_encoding.encode.side_effect = Exception("encode error")
        with patch("utils.token_counter.get_encoding", return_value=mock_encoding):
            text = "a" * 1000
            result, was_truncated = truncate_to_token_limit(text, max_tokens=50)
            # Should still produce a result via fallback
            assert isinstance(result, str)


# estimate_prompt_tokens Tests

class TestEstimatePromptTokens:
    """Tests for the estimate_prompt_tokens function."""

    def test_basic_estimation(self):
        """Should sum content, instruction, schema tokens plus overhead."""
        total = estimate_prompt_tokens(
            content="Hello world",
            instruction="Extract data",
            schema='{"type": "object"}',
            overhead=100
        )
        assert total > 100  # At least overhead

    def test_empty_content(self):
        """Empty content should still include overhead."""
        total = estimate_prompt_tokens(content="", instruction="", schema="", overhead=500)
        assert total == 500

    def test_overhead_added(self):
        """Default overhead of 500 should be added."""
        total = estimate_prompt_tokens(content="Hello")
        assert total >= 500  # Minimum overhead

    def test_longer_content_more_tokens(self):
        """Longer content should result in more tokens."""
        short = estimate_prompt_tokens(content="hi")
        long = estimate_prompt_tokens(content="This is a much longer piece of content with many words")
        assert long > short
