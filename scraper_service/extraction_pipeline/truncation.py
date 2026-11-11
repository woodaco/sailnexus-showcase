"""Content truncation — applies a DB ``TruncationPolicy`` against a
``TokenBudget``.

Replaces:

- ``LLMProcessor._truncate_content_for_extraction`` /
 ``_max_content_tokens`` properties in
 ``scraper_service/extraction/llm_processor.py:265`` and the ``* 0.7``
 clamp at lines 258-269 (the magic multiplier the Phase 0 ``TokenBudget``
 refactor already eliminated for the budget side, but the actual
 truncation logic still lived inline in ``LLMProcessor``).
- The hardcoded ``preserve_ending=True`` calls into
 ``utils.token_counter.truncate_to_token_limit`` from
 ``services/sailboatdata_llm_extractor.py``.

Truncation behavior is now driven entirely by the ``TruncationPolicy``
row attached to each ``ExtractionTemplate``.

Note: ``ExtractionPipelineConfiguration``
(ContextTokenBudget/OutputTokenBudget/PromptReservationTokens/
MaxListingsPerExtraction/QualityScoreAutoApprove/ConfidenceScoreAutoApprove)
is not surfaced through ``/api/config/bootstrap/python`` (see
``PythonBootstrapController.cs``) and is therefore not present on
``config.schema.BootstrapPayload``. Callers that construct
``TokenBudget`` and auto-approval gates currently read budgets from
template-local values. Truncation (this file) is config-source
agnostic — it consumes whichever ``TokenBudget`` is passed in.
"""

from __future__ import annotations

import structlog

logger = structlog.get_logger(__name__)
from config.schema import TruncationPolicySchema
from transport import TokenBudget
from utils.token_counter import (
    count_tokens,
    get_encoding,
    truncate_to_token_limit,
)


class Truncation:
    """Apply a DB-driven truncation policy to fit a content body into a budget.

    The class has no per-instance state; instantiate once at startup and
    call :meth:`apply` per extraction.
    """

    def apply(
        self,
        content: str,
        policy: TruncationPolicySchema,
        budget: TokenBudget,
    ) -> tuple[str, bool]:
        """Truncate ``content`` to fit ``budget.max_content_tokens``.

        The available token budget is reduced by ``policy.safety_margin_tokens``
        before splitting — the policy gets to reserve extra headroom on top
        of the budget's own ``safety_margin``.

        Three modes:

        - ``preserve_beginning=True`` and ``preserve_ending=True``: split the
        available tokens between begin and end using
        ``policy.beginning_ratio`` and ``policy.ending_ratio``. The marker
        (``policy.truncation_marker``) is inserted between the two halves.
        - Beginning only: keep the head of the content up to the available
        budget; no marker.
        - Ending only: keep the tail of the content; no marker.

        Returns:
        ``(truncated_content, was_truncated)``. ``was_truncated`` is True
        iff the original content actually exceeded the budget.
        """
        if not content:
            return content, False

        # Compute the working budget for content body. The TokenBudget is the
        # cap; the policy's safety margin is an additional reservation on top.
        usable_tokens = budget.max_content_tokens - policy.safety_margin_tokens
        if usable_tokens <= 0:
            logger.warning(
                "Truncation: usable token count is non-positive after subtracting "
                "policy safety margin; returning empty content",
                budget_max_content_tokens=budget.max_content_tokens,
                policy_safety_margin=policy.safety_margin_tokens,
                policy_name=policy.name,
            )
            return "", True

        current_tokens = count_tokens(content)
        if current_tokens <= usable_tokens:
            return content, False

        encoding = get_encoding()
        marker = policy.truncation_marker or ""

        # Both halves preserved — split per the policy ratios.
        if policy.preserve_beginning and policy.preserve_ending:
            return self._truncate_both(
                content=content,
                policy=policy,
                usable_tokens=usable_tokens,
                marker=marker,
                encoding=encoding,
            )

        # Only the beginning is preserved — delegate to the shared helper
        # which handles tiktoken vs character fallback uniformly.
        if policy.preserve_beginning and not policy.preserve_ending:
            return truncate_to_token_limit(
                content,
                max_tokens=usable_tokens,
                preserve_ending=False,
                truncation_marker=marker,
            )

        # Only the ending is preserved — keep the last N tokens.
        if policy.preserve_ending and not policy.preserve_beginning:
            return self._truncate_tail(
                content=content,
                usable_tokens=usable_tokens,
                marker=marker,
                encoding=encoding,
            )

        # Pathological case: policy preserves nothing. Fall back to a head
        # truncate so we still emit something usable for the LLM.
        logger.warning(
            "Truncation: policy preserves neither beginning nor ending; "
            "falling back to head truncation",
            policy_name=policy.name,
        )
        return truncate_to_token_limit(
            content,
            max_tokens=usable_tokens,
            preserve_ending=False,
            truncation_marker=marker,
        )

    # ── helpers ─────────────────────────────────────────────────────

    def _truncate_both(
        self,
        *,
        content: str,
        policy: TruncationPolicySchema,
        usable_tokens: int,
        marker: str,
        encoding,
    ) -> tuple[str, bool]:
        """Preserve both ends, splitting available tokens by policy ratios."""
        if encoding is None:
            return self._truncate_both_chars(content, policy, usable_tokens, marker)

        try:
            tokens = encoding.encode(content)
            marker_tokens = len(encoding.encode(marker)) if marker else 0
            available = usable_tokens - marker_tokens
            if available <= 0:
                return encoding.decode(tokens[:usable_tokens]), True

            beginning_ratio = max(0.0, min(1.0, policy.beginning_ratio))
            ending_ratio = max(0.0, min(1.0, policy.ending_ratio))
            total_ratio = beginning_ratio + ending_ratio
            if total_ratio <= 0:
                # Both ratios zero — fall back to a 80/20 head/tail split so we
                # still produce a useful result instead of dropping content.
                beginning_ratio, ending_ratio, total_ratio = 0.8, 0.2, 1.0

            begin_tokens = int(available * (beginning_ratio / total_ratio))
            end_tokens = available - begin_tokens

            if end_tokens <= 0:
                truncated = encoding.decode(tokens[:available]) + marker
            elif begin_tokens <= 0:
                truncated = marker + encoding.decode(tokens[-end_tokens:])
            else:
                truncated = (
                    encoding.decode(tokens[:begin_tokens])
                    + marker
                    + encoding.decode(tokens[-end_tokens:])
                )
            return truncated, True
        except Exception as exc:  # pragma: no cover - defensive
            logger.warning(
                "Truncation: tiktoken encode/decode failed, using char fallback",
                error=str(exc),
            )
            return self._truncate_both_chars(content, policy, usable_tokens, marker)

    @staticmethod
    def _truncate_both_chars(
        content: str,
        policy: TruncationPolicySchema,
        usable_tokens: int,
        marker: str,
    ) -> tuple[str, bool]:
        """Character-based fallback when tiktoken is unavailable."""
        char_limit = usable_tokens * 4  # ~4 chars/token
        marker_chars = len(marker)
        available = char_limit - marker_chars
        if available <= 0:
            return content[:char_limit], True

        beginning_ratio = max(0.0, min(1.0, policy.beginning_ratio))
        ending_ratio = max(0.0, min(1.0, policy.ending_ratio))
        total_ratio = beginning_ratio + ending_ratio
        if total_ratio <= 0:
            beginning_ratio, ending_ratio, total_ratio = 0.8, 0.2, 1.0

        begin_chars = int(available * (beginning_ratio / total_ratio))
        end_chars = available - begin_chars
        truncated = content[:begin_chars] + marker + content[-end_chars:]
        return truncated, True

    @staticmethod
    def _truncate_tail(
        *,
        content: str,
        usable_tokens: int,
        marker: str,
        encoding,
    ) -> tuple[str, bool]:
        """Preserve only the tail of the content."""
        if encoding is None:
            char_limit = usable_tokens * 4
            return marker + content[-char_limit:], True

        try:
            tokens = encoding.encode(content)
            marker_tokens = len(encoding.encode(marker)) if marker else 0
            available = max(usable_tokens - marker_tokens, 1)
            tail = encoding.decode(tokens[-available:])
            return marker + tail if marker else tail, True
        except Exception as exc:  # pragma: no cover - defensive
            logger.warning(
                "Truncation: tail encode/decode failed, using char fallback",
                error=str(exc),
            )
            char_limit = usable_tokens * 4
            return marker + content[-char_limit:], True
