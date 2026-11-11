"""Main extraction pipeline orchestrator.

Replaces the deleted hardcoded pipeline modules:

- ``scraper_service/extraction/llm_processor.py`` (1558 lines) — the
 ``LLMProcessor`` class with its inline prompt-builder, schema text,
 truncation policy, response parser, validator, and quality scorer.
- ``scraper_service/services/sailboatdata_llm_extractor.py`` (789 lines) —
 the ``SailboatDataLLMExtractor`` class which forked the same pipeline
 for sailboatdata.com via a pinned Python template module.

Both old paths are now collapsed into one DB-driven flow:

1. Resolve the right ``ExtractionTemplate`` and (optional) ``SiteProfile``
 for the URL via :class:`TemplateLoader`.
2. Run the optional ``pre_extraction_hook`` (e.g.
 ``services.site_hooks.sailboatdata.extract_spec_table``) — its return
 dict gets merged into the LLM result so the LLM doesn't have to repeat
 work the structured page already gave us.
3. Run the active ``CleaningRule`` rows in priority order via
 :class:`ContentCleaner`.
4. Apply the ``TruncationPolicy`` against the configured ``TokenBudget``
 via :class:`Truncation`.
5. Render the ``PromptTemplate`` placeholders via :class:`PromptAssembler`.
6. Call the existing ``integrations.llm_client.LlmClient`` (will be
 replaced in Phase 3 by the new transport layer).
7. Repair + coerce + enum-normalize the response via
 :class:`JsonValidator`.
8. Merge the pre-hook dict (LLM values win on conflicts).
9. Score the result via :class:`QualityScorer`.
10. Return an :class:`ExtractionResult` with the merged data, score,
 template key, truncation flag, validation errors, and token counts.

The pipeline holds an ``LlmClient`` instance — for Phase 2 it's the
existing client. Phase 3 swaps it for the new transport protocol.
"""

from __future__ import annotations

import importlib
from typing import Any, Optional

import structlog

logger = structlog.get_logger(__name__)
from config import get_config
from config.schema import ExtractionTemplateSchema
from transport import TokenBudget, TokenBudgetError

from extraction_pipeline.budget_builder import (
    MAX_EXTRACTION_RESPONSE_TOKENS,
    ExtractionBudgetBuilder,
)
from extraction_pipeline.content_cleaner import ContentCleaner
from extraction_pipeline.json_validator import JsonValidator
from extraction_pipeline.prompt_assembler import PromptAssembler
from extraction_pipeline.quality_scorer import QualityScorer
from extraction_pipeline.result import ExtractionPipelineError, ExtractionResult
from extraction_pipeline.template_loader import TemplateLoader
from extraction_pipeline.truncation import Truncation


class ExtractionPipeline:
    """The single DB-driven extraction pipeline.

    Construct one instance at startup and call :meth:`extract` per page.
    The class is safe to share across asyncio tasks: every collaborator
    is stateless aside from the ``LlmClient`` (which manages its own
    connection pool internally).
    """

    def __init__(
        self,
        transport: Any,
        learned_rules_service: Optional[Any] = None,
    ) -> None:
        """Wire the pipeline up.

        Args:
        transport: An ``LlmTransport`` instance (from
        ``transport.get_transport()``). The pipeline calls
        ``transport.chat(ChatRequest(...))`` for every
        extraction request.
        learned_rules_service: Optional service that supplies
        per-domain learned rules to be injected into the prompt
        via the ``{{learned_rules}}`` placeholder. Pass None
        to disable.
        """
        if transport is None:
            raise ValueError("ExtractionPipeline requires a transport")
        self._transport = transport
        self._learned_rules_service = learned_rules_service

        self._template_loader = TemplateLoader()
        self._content_cleaner = ContentCleaner()
        self._truncation = Truncation()
        self._prompt_assembler = PromptAssembler()
        self._json_validator = JsonValidator()
        self._quality_scorer = QualityScorer()

    async def extract(
        self,
        content: str,
        url: str,
        template_key: str = "boat_listing",
        *,
        model_override: Optional[str] = None,
        pinned_route: Optional[dict[str, Any]] = None,
        budget_override: Optional["TokenBudget"] = None,
        operation_type_override: Optional[str] = None,
        scraper_id: int = 0,
        run_id: int = 0,
    ) -> ExtractionResult:
        """Run the full DB-driven extraction pipeline against ``content``.

        Args:
        content: The raw page text/markdown/HTML to extract from.
        url: The source URL — used for site-profile lookup, prompt
        rendering, and logging.
        template_key: The default ``ExtractionTemplate.key`` to use
        when no ``SiteProfile`` matches the URL's domain.

        Returns:
        An :class:`ExtractionResult`. ``success=False`` results carry
        an ``error`` string and (when applicable) any partial data the
        pipeline was able to gather (e.g. pre-hook output).
        """
        try:
            template, site_profile = self._template_loader.get_for_url(
                url, default_key=template_key
            )
        except Exception as exc:
            return ExtractionResult(
                success=False,
                extracted_data=None,
                quality_score=0.0,
                template_key=template_key,
                content_was_truncated=False,
                validation_errors=[],
                error=f"template_resolution_failed: {exc}",
            )

        # 1. Pre-extraction hook (raw HTML, before cleaning).
        pre_hook_data: Optional[dict[str, Any]] = None
        if site_profile is not None and site_profile.pre_extraction_hook:
            pre_hook_data = self._run_pre_hook(
                hook_path=site_profile.pre_extraction_hook,
                html=content,
                url=url,
            )

        # 2. Cleaning.
        cleaned = self._content_cleaner.clean(
            content=content,
            template=template,
            site_profile=site_profile,
        )

        # 3. Truncation against the configured token budget.
        # If the caller pinned a specific server via routing metadata, use
        # that server's actual context window (deterministic routing — we
        # know exactly which server will handle the request). Otherwise use
        # the min across the healthy chain so the budget is safe for any
        # server the balancer might pick.
        pinned_server_id: Optional[int] = None
        if pinned_route and isinstance(pinned_route, dict):
            target_type = (pinned_route.get("target_type") or "").lower()
            if target_type == "localserver":
                sid = pinned_route.get("server_id")
                if isinstance(sid, int):
                    pinned_server_id = sid
        try:
            budget = self._build_budget(template, pinned_server_id=pinned_server_id)
        except TokenBudgetError as exc:
            return ExtractionResult(
                success=False,
                extracted_data=None,
                quality_score=0.0,
                template_key=template.key,
                content_was_truncated=False,
                validation_errors=[],
                pre_hook_data=pre_hook_data,
                error=f"token_budget_invalid: {exc}",
            )

        policy = get_config().extraction.get_truncation_policy(template.truncation_policy_id)
        if policy is None:
            return ExtractionResult(
                success=False,
                extracted_data=None,
                quality_score=0.0,
                template_key=template.key,
                content_was_truncated=False,
                validation_errors=[],
                pre_hook_data=pre_hook_data,
                error=(
                    "truncation_policy_missing: ExtractionTemplate "
                    f"{template.key!r} references truncation_policy_id="
                    f"{template.truncation_policy_id} which has no row."
                ),
            )

        truncated, was_truncated = self._truncation.apply(cleaned, policy, budget)

        # 4. Prompt assembly. Learned rules are looked up per-domain if a
        # service was injected.
        learned_rules = await self._maybe_get_learned_rules(url)
        try:
            messages, _overhead = self._prompt_assembler.build_messages(
                template=template,
                content=truncated,
                url=url,
                learned_rules=learned_rules,
            )
        except Exception as exc:
            return ExtractionResult(
                success=False,
                extracted_data=None,
                quality_score=0.0,
                template_key=template.key,
                content_was_truncated=was_truncated,
                validation_errors=[],
                pre_hook_data=pre_hook_data,
                error=f"prompt_assembly_failed: {exc}",
            )

        # 5. LLM call via the transport protocol.
        import time as _time
        from transport import ChatRequest

        effective_model = model_override or get_config().llm.model_name or ""
        effective_budget = budget_override or budget
        effective_op = operation_type_override or self._operation_type_for(template.key)

        # Build the per-worker BudgetBuilder. The router invokes it once
        # per worker-acquisition attempt so each server gets a budget
        # sized for its actual context window. The upfront ``messages``
        # + ``budget`` above are the max-case placeholders; they satisfy
        # TokenBudgetMiddleware's upfront validation and are replaced by
        # the worker's per-attempt assembly inside
        # QueuedServerWorker._prepare_request.
        from utils.token_counter import count_tokens as _count_tokens
        raw_content_tokens = _count_tokens(cleaned)
        overhead_tokens = budget.prompt_overhead
        builder = ExtractionBudgetBuilder(
            raw_content=cleaned,
            template=template,
            prompt_overhead=overhead_tokens,
            truncation_policy=policy,
            truncation_engine=self._truncation,
            prompt_assembler=self._prompt_assembler,
            url=url,
            learned_rules=learned_rules,
            override_content_tokens=get_config().llm.max_content_tokens,
        )
        request_metadata: dict[str, Any] = {
            "budget_builder": builder,
            "raw_content_tokens": raw_content_tokens,
        }
        if pinned_route:
            request_metadata["pinned_route"] = pinned_route

        chat_req = ChatRequest(
            messages=messages,
            model=effective_model,
            budget=effective_budget,
            operation_type=effective_op,
            response_format={"type": "json_object"},
            metadata=request_metadata,
        )

        budget_snapshot = {
            "context_window": effective_budget.context_window,
            "content_tokens": effective_budget.content_tokens,
            "response_tokens": effective_budget.response_tokens,
            "prompt_overhead": effective_budget.prompt_overhead,
            "safety_margin": effective_budget.safety_margin,
        }

        llm_start = _time.monotonic()
        try:
            transport_response = await self._transport.chat(chat_req)
        except Exception as exc:
            # Classify common budget failures for Model Lab UI
            err_kind = "budget_exceeded" if "budget" in str(exc).lower() else "llm_call_raised"
            return ExtractionResult(
                success=False,
                extracted_data=None,
                quality_score=0.0,
                template_key=template.key,
                content_was_truncated=was_truncated,
                validation_errors=[],
                pre_hook_data=pre_hook_data,
                error=f"llm_call_raised: {exc}",
                error_kind=err_kind,
                model_used=effective_model,
                budget_snapshot=budget_snapshot,
                llm_latency_ms=int((_time.monotonic() - llm_start) * 1000),
            )
        llm_latency_ms = int((_time.monotonic() - llm_start) * 1000)

        # Telemetry common to success and structured-failure paths
        tele_kwargs: dict[str, Any] = {
            "model_used": transport_response.model or effective_model,
            "server_url": transport_response.server_url or None,
            "provider_id": (transport_response.metadata or {}).get("provider_id"),
            "prompt_tokens": transport_response.prompt_tokens or None,
            "completion_tokens": transport_response.completion_tokens or None,
            "llm_latency_ms": llm_latency_ms,
            "queue_wait_ms": (transport_response.metadata or {}).get("queue_wait_ms"),
            "estimated_cost_usd": (transport_response.metadata or {}).get("cost_usd"),
            "raw_llm_response": transport_response.raw,
            "budget_snapshot": budget_snapshot,
        }

        if transport_response.error:
            return ExtractionResult(
                success=False,
                extracted_data=None,
                quality_score=0.0,
                template_key=template.key,
                content_was_truncated=was_truncated,
                validation_errors=[],
                pre_hook_data=pre_hook_data,
                error=f"llm_call_failed: {transport_response.error}",
                error_kind="llm_call_failed",
                **tele_kwargs,
            )

        raw_text = transport_response.content or ""
        if not raw_text.strip():
            return ExtractionResult(
                success=False,
                extracted_data=None,
                quality_score=0.0,
                template_key=template.key,
                content_was_truncated=was_truncated,
                validation_errors=[],
                pre_hook_data=pre_hook_data,
                error="llm_call_failed: empty response",
                error_kind="empty_response",
                **tele_kwargs,
            )

        tokens_used = (
            (transport_response.prompt_tokens or 0)
            + (transport_response.completion_tokens or 0)
        ) or None

        # 6. Parse + coerce + enum-normalize.
        extracted, validation_errors = self._json_validator.parse_and_coerce(
            raw_response=raw_text,
            template=template,
        )

        # 7. Merge pre-hook data. LLM values win on conflicts so a wrong
        # hook value never silently overrides the LLM. Pre-hook fills
        # the gaps the LLM left null/empty.
        merged = self._merge_with_pre_hook(extracted, pre_hook_data)

        # 7b. If parsing yielded nothing AND the pre-hook didn't fill any
        # fields either, surface this as a first-class failure. Returning
        # ``success=True, extracted_data={}`` (the old behavior) misled
        # every caller: ``tools/extract_fixtures.py`` saw ``data={}`` and
        # reported the useless ``"No data extracted"`` error, hiding the
        # real root cause (unparseable LLM response — malformed JSON,
        # HTML error page, truncated output, etc.). Fail-fast with a
        # preview of the raw text so operators can see why the parse
        # failed without opening the extraction capture modal.
        if not merged:
            preview = raw_text.strip()[:200]
            return ExtractionResult(
                success=False,
                extracted_data=None,
                quality_score=0.0,
                template_key=template.key,
                content_was_truncated=was_truncated,
                validation_errors=validation_errors,
                pre_hook_data=pre_hook_data,
                error=(
                    "llm_returned_unparseable_content: JSON parse yielded no "
                    f"fields. Preview: {preview}"
                ),
                error_kind="unparseable_response",
                tokens_used=tokens_used,
                **tele_kwargs,
            )

        # 7c. Adaptive-learning per-field hook. The learner consults
        # hydrated rules (rule_proposed envelopes materialized into
        # AdaptiveLearningRule rows on the .NET side) and publishes one
        # rule_applied envelope per rule consulted, with the outcome.
        # Failures here MUST NOT block extraction — the result has
        # already been parsed and quality-scored downstream.
        try:
            merged = await self._run_adaptive_learner(
                merged=merged,
                url=url,
                template_key=template.key,
                scraper_id=scraper_id,
                run_id=run_id,
            )
        except Exception as exc:
            logger.debug(
                "adaptive learner application failed (non-fatal)",
                error=str(exc),
            )

        # 8. Quality score.
        quality_score = self._quality_scorer.score(merged, template)

        return ExtractionResult(
            success=True,
            extracted_data=merged,
            quality_score=quality_score,
            template_key=template.key,
            content_was_truncated=was_truncated,
            validation_errors=validation_errors,
            pre_hook_data=pre_hook_data,
            tokens_used=tokens_used,
            **tele_kwargs,
        )

    async def _run_adaptive_learner(
        self,
        *,
        merged: dict[str, Any],
        url: str,
        template_key: str,
        scraper_id: int = 0,
        run_id: int = 0,
    ) -> dict[str, Any]:
        """Apply per-field adaptive-learning rules to the merged result.

        We invoke the learner once per field with a single-element
        candidate list (the LLM-produced value). This keeps the per-rule
        audit envelope shape consistent with future paths that have
        multiple selector candidates per field.
        """
        if not merged:
            return merged

        # Lazy import — keeps the pipeline importable in test contexts
        # that don't bring up the streams package.
        from extraction.adaptive_learner import ExtractionAdaptiveLearner
        from urllib.parse import urlparse

        domain = (urlparse(url).hostname or "").lower()
        if domain.startswith("www."):
            domain = domain[4:]
        if not domain:
            return merged

        learner = ExtractionAdaptiveLearner(run_id=run_id)
        new_merged: dict[str, Any] = dict(merged)

        for field_name, value in list(merged.items()):
            candidates = [{"value": value, "selector": None}]
            try:
                filtered = await learner.apply_rules_for_field(
                    domain=domain,
                    scraper_id=scraper_id,
                    field_name=field_name,
                    candidates=candidates,
                    context={"template_key": template_key},
                )
            except Exception as exc:
                logger.debug(
                    "adaptive learner field-apply failed",
                    field=field_name,
                    error=str(exc),
                )
                continue

            if filtered:
                # First survivor wins — VALIDATION/AVOID_SELECTOR may
                # have dropped the original; TRANSFORMATION may have
                # rewritten its value.
                new_merged[field_name] = filtered[0].get("value", value)
            else:
                # All candidates dropped → propose a rule explaining the
                # failure and leave the field unset for downstream
                # validators to surface.
                try:
                    await learner.propose_rule_from_failure(
                        scraper_id=scraper_id,
                        domain=domain,
                        field_name=field_name,
                        signature="all_candidates_dropped",
                        evidence={"count": 1, "impact": 0.6, "raw": str(value)[:200]},
                    )
                except Exception as exc:
                    logger.debug(
                        "propose_rule_from_failure failed",
                        field=field_name,
                        error=str(exc),
                    )
                new_merged.pop(field_name, None)

        return new_merged

    # ── helpers ─────────────────────────────────────────────────────

    def _build_budget(
        self,
        template: ExtractionTemplateSchema,
        *,
        pinned_server_id: Optional[int] = None,
    ) -> TokenBudget:
        """Build a placeholder ``TokenBudget`` for TokenBudgetMiddleware.

        The router's per-worker ``BudgetBuilder`` hook
        (``ExtractionBudgetBuilder``) re-derives the real budget at
        dispatch time against each candidate worker's configured
        context window via ``server_config_resolver.resolve_context_window``.
        This upfront budget exists only to satisfy the frozen
        ``ChatRequest.budget`` invariant and the middleware's validation
        — it uses the global config's context window as an optimistic
        ceiling, which the worker-side builder will narrow to the actual
        value when the request lands.

        ``pinned_server_id`` is retained for legacy callers (Model Lab
        sends pinned routes); when provided, we query the router for
        that specific worker's config and use its context_window_override
        / detected_context_window. Falls back to the global config when
        the worker isn't registered yet.
        """
        cfg = get_config()
        prompt_template = cfg.extraction.get_prompt_template(template.prompt_template_id)
        if prompt_template is None:
            raise ExtractionPipelineError(
                f"ExtractionTemplate {template.key!r} references "
                f"prompt_template_id={template.prompt_template_id} which has "
                "no PromptTemplate row."
            )
        overhead = prompt_template.measured_overhead_tokens
        if overhead <= 0:
            overhead = self._prompt_assembler.measure_overhead(template) or 2000

        effective_ctx = cfg.llm.context_window_size or 65536
        if pinned_server_id is not None:
            # Pinned routes honor the worker's own window if we can read it.
            try:
                from transport.transport_lifecycle import get_active_router
                from transport.server_config_resolver import (
                    find_model_config,
                    resolve_context_window,
                )
                router = get_active_router()
                worker = router.worker_for(pinned_server_id) if router else None
                if worker is not None:
                    model_cfg = find_model_config(worker.server_config, None)
                    effective_ctx = resolve_context_window(
                        model_cfg, worker.server_config, cfg.llm,
                    ) or effective_ctx
            except Exception:
                # Best-effort — fall back to global config.
                pass

        # Cap response tokens at the extraction ceiling. See
        # MAX_EXTRACTION_RESPONSE_TOKENS above for the rationale.
        response_tokens = min(
            cfg.llm.num_predict,
            MAX_EXTRACTION_RESPONSE_TOKENS,
        )

        return TokenBudget.derive(
            context_window=effective_ctx,
            response_tokens=response_tokens,
            prompt_overhead=overhead,
            override_content_tokens=cfg.llm.max_content_tokens,
        )

    async def _maybe_get_learned_rules(
        self, url: str
    ) -> Optional[list[dict[str, Any]]]:
        """Pull learned rules from the optional service, if one was injected.

        The pipeline doesn't care about the rule schema — it just hands
        the raw list to the prompt assembler. Returns None on any error
        so a learned-rules outage never blocks a regular extraction.
        """
        if self._learned_rules_service is None:
            return None
        try:
            from urllib.parse import urlparse

            domain = (urlparse(url).hostname or "").lower()
            if not domain:
                return None
            rules = await self._learned_rules_service.get_rules_for_domain(domain)
            if rules is None:
                return None
            # Best-effort serialization — different services return
            # different shapes. We accept anything dict-like and any list.
            if hasattr(rules, "to_dict"):
                value = rules.to_dict()
                return value if isinstance(value, list) else [value]
            if isinstance(rules, list):
                return rules
            if isinstance(rules, dict):
                return [rules]
            return None
        except Exception as exc:
            logger.warning(
                "ExtractionPipeline: learned rules lookup failed, continuing "
                "without them",
                url=url,
                error=str(exc),
            )
            return None

    @staticmethod
    def _split_messages(messages: list[dict[str, str]]) -> tuple[str, str]:
        """Pull system + user prompts out of the rendered chat messages.

        The existing ``LlmClient.generate`` API takes ``prompt`` and
        ``system_prompt`` as separate string args, not an OpenAI message
        list. The Phase 3 transport refactor will switch to native
        message passing; until then we unpack here so the rest of the
        pipeline can stay in chat-message shape.
        """
        system_prompt = ""
        user_prompt = ""
        for message in messages:
            role = message.get("role")
            content = message.get("content", "")
            if role == "system":
                system_prompt = content
            elif role == "user":
                user_prompt = content
        return system_prompt, user_prompt

    @staticmethod
    def _operation_type_for(template_key: str) -> str:
        """Map a template key onto the LlmClient ``operation_type`` string.

        The ``operation_type`` is used by the existing client for
        per-operation timeouts and cache key separation. Phase 3 drops
        this in favor of the transport's per-call config; until then we
        keep the legacy strings the existing client recognizes.
        """
        if template_key == "sailboat_specs":
            return "sailboat_data_extraction"
        if template_key == "url_ranking":
            return "url_ranking"
        return "data_extraction"

    @staticmethod
    def _run_pre_hook(
        *,
        hook_path: str,
        html: str,
        url: str,
    ) -> Optional[dict[str, Any]]:
        """Resolve a ``module.function`` dotted path and call it.

        Hook errors are logged and swallowed — the LLM is always the
        fallback, and a broken hook should never block extraction.
        """
        try:
            module_path, _, attr = hook_path.rpartition(".")
            if not module_path or not attr:
                logger.warning(
                    "ExtractionPipeline: pre_extraction_hook is not a "
                    "fully-qualified dotted path",
                    hook_path=hook_path,
                )
                return None
            module = importlib.import_module(module_path)
            func = getattr(module, attr, None)
            if func is None or not callable(func):
                logger.warning(
                    "ExtractionPipeline: pre_extraction_hook attribute is not callable",
                    hook_path=hook_path,
                )
                return None
            result = func(html, url)
            if not isinstance(result, dict):
                logger.warning(
                    "ExtractionPipeline: pre_extraction_hook did not return a dict",
                    hook_path=hook_path,
                    actual_type=type(result).__name__,
                )
                return None
            return result
        except Exception as exc:
            logger.warning(
                "ExtractionPipeline: pre_extraction_hook raised, skipping",
                hook_path=hook_path,
                error=str(exc),
            )
            return None

    @staticmethod
    def _merge_with_pre_hook(
        extracted: dict[str, Any],
        pre_hook_data: Optional[dict[str, Any]],
    ) -> dict[str, Any]:
        """Merge LLM output with pre-hook output. LLM wins on conflicts.

        The pre-hook fills gaps where the LLM produced None or empty
        values. This is the safe direction — a confident LLM result
        always overrides a heuristic table parser, but missing fields
        get backfilled from the structured source.
        """
        if not pre_hook_data:
            return dict(extracted)
        merged = dict(extracted)
        for key, value in pre_hook_data.items():
            existing = merged.get(key)
            if existing is None or existing == "" or existing == [] or existing == {}:
                merged[key] = value
        return merged
