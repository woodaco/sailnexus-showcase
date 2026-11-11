"""Per-worker budget + message assembler for extraction requests.

Split out of :mod:`extraction_pipeline.pipeline` so the orchestrator
module can focus on the high-level extract flow. Implements the
``transport.router_request.BudgetBuilder`` protocol.
"""

from __future__ import annotations

from typing import Any, Optional

from config import get_config
from config.schema import ExtractionTemplateSchema
from transport import TokenBudget

from extraction_pipeline.prompt_assembler import PromptAssembler
from extraction_pipeline.truncation import Truncation


# Hard ceiling on response tokens for extraction calls. Extraction outputs are
# structured JSON in the 1-4k range; reserving more is wasted context budget.
# This is a pipeline-invariant, not an ops knob — it protects the token budget
# from admin-UI drift (e.g. LlmConfiguration.NumPredict being set to 32768 to
# match a generic MaxTokens value would otherwise crowd out content).
#
# Generic.chat() callers outside the pipeline continue to use raw
# cfg.llm.num_predict; this cap only applies to extraction.
MAX_EXTRACTION_RESPONSE_TOKENS = 8192


class ExtractionBudgetBuilder:
    """Per-worker budget + message assembler for extraction requests.

    Implements the ``transport.router_request.BudgetBuilder`` protocol.
    The router calls ``build(worker, raw_content_tokens)`` once per
    worker-acquisition attempt — on failover, the next worker invokes
    ``build`` again against its own context window, so each attempt
    gets the correct budget for the specific server running it.

    The builder owns:
    * raw cleaned content (not pre-truncated)
    * the extraction template + prompt assembler
    * the learned rules for this URL (if any)
    * the truncation policy

    Each ``build`` call walks:
    1. resolve_context_window(worker.server_config, cfg.llm)
    2. TokenBudget.derive(ctx, response_tokens, overhead,...)
    3. truncation.apply(raw_content, policy, budget)
    4. prompt_assembler.build_messages(template, truncated, url, rules)

    and returns ``(budget, messages)`` ready to drop into the
    ``ChatRequest`` the router is about to dispatch.

    Raises ``TokenBudgetError`` when the content doesn't fit even after
    maximum truncation on the target worker; the router catches this
    and retries only on workers with strictly larger context windows.
    """

    def __init__(
        self,
        *,
        raw_content: str,
        template: "ExtractionTemplateSchema",
        prompt_overhead: int,
        truncation_policy: Any,
        truncation_engine: Truncation,
        prompt_assembler: PromptAssembler,
        url: str,
        learned_rules: Optional[list[dict[str, Any]]],
        override_content_tokens: Optional[int],
    ) -> None:
        self._raw_content = raw_content
        self._template = template
        self._overhead = max(1, int(prompt_overhead))
        self._policy = truncation_policy
        self._truncation = truncation_engine
        self._assembler = prompt_assembler
        self._url = url
        self._learned_rules = learned_rules
        self._override_content_tokens = override_content_tokens

    def build(
        self,
        worker: Any,
        raw_content_tokens: int,
    ) -> "tuple[TokenBudget, list[dict[str, Any]]]":
        from transport.server_config_resolver import (
            find_model_config,
            resolve_context_window,
        )

        cfg = get_config()
        model_cfg = find_model_config(worker.server_config, None)
        ctx = resolve_context_window(model_cfg, worker.server_config, cfg.llm) or (
            cfg.llm.context_window_size or 65536
        )
        response_tokens = min(cfg.llm.num_predict, MAX_EXTRACTION_RESPONSE_TOKENS)

        budget = TokenBudget.derive(
            context_window=ctx,
            response_tokens=response_tokens,
            prompt_overhead=self._overhead,
            override_content_tokens=self._override_content_tokens,
        )

        truncated, _was_truncated = self._truncation.apply(
            self._raw_content, self._policy, budget,
        )
        messages, _overhead = self._assembler.build_messages(
            template=self._template,
            content=truncated,
            url=self._url,
            learned_rules=self._learned_rules,
        )
        return budget, messages
