"""Per-field adaptive-learning integration for the extraction pipeline.

This class is the single seam where the extractor consults the
hydrated rule cache (the dedicated
:class:`extraction.adaptive_rules_cache.AdaptiveRulesCache`) and
publishes ``rule_applied`` / ``rule_proposed`` envelopes back to .NET
over the ``scraper:learning_rules`` Redis stream.

The four rule families consumed here mirror the ``rule_type`` values
written by ``RejectionFeedbackStore._publish_proposed_rule_from_event``
and by the .NET-side rule editor:

- ``AVOID_SELECTOR``: drop candidates whose source selector matches.
- ``PREFER_SELECTOR``: re-rank matching candidates to the front.
- ``VALIDATION``: drop candidates whose value fails a regex/range check.
- ``TRANSFORMATION``: rewrite candidate values in-place.

All other rule_types are ignored (skipped, with an envelope so .NET
sees the no-op decision).
"""

from __future__ import annotations

import re
import time
from decimal import Decimal
from typing import Any, Dict, List, Optional

import structlog

from extraction.adaptive_rules_cache import get_adaptive_rules_cache
from streams.schemas import (
    LearningRuleAppliedPayload,
    LearningRuleProposedPayload,
)

logger = structlog.get_logger(__name__)


# Recognised rule_type families. Anything outside this set is treated as
# "skipped" so the .NET side gets a complete audit trail of what we saw
# and what we did not understand.
_KNOWN_RULE_TYPES = {
    "AVOID_SELECTOR",
    "PREFER_SELECTOR",
    "VALIDATION",
    "TRANSFORMATION",
}


def _get_stream_publisher():
    """Resolve the FastAPI-app-scoped stream publisher.

    See ``api.adaptive_learning.store._get_stream_publisher`` for the
    contract — kept duplicated (rather than imported) so this module
    doesn't pull the store into modules that already have it.
    """
    try:
        from main import app  # type: ignore
        return getattr(app.state, "stream_publisher", None)
    except Exception:
        return None


class ExtractionAdaptiveLearner:
    """Apply hydrated adaptive-learning rules to a list of candidate
    extractions, and publish back-pressure to .NET."""

    def __init__(self, run_id: int = 0) -> None:
        self._run_id = run_id

    async def apply_rules_for_field(
        self,
        *,
        domain: str,
        scraper_id: int,
        field_name: str,
        candidates: List[Dict[str, Any]],
        context: Optional[Dict[str, Any]] = None,
    ) -> List[Dict[str, Any]]:
        """Apply every matching active rule to ``candidates``.

        Each candidate is expected to be a dict with at least
        ``value`` and (optionally) ``selector``. Rules are applied in
        priority order; ``rule_applied`` envelopes are published for
        every rule we consulted (succeeded / failed / skipped) so the
        .NET side has a per-application audit trail.

        Returns the filtered/transformed candidate list.
        """
        if not candidates:
            return candidates

        ctx = context or {}

        # Single rule cache. Lazily fetched per (domain, scraper_id) shard
        # with TTL from AdaptiveLearningConfiguration; invalidated by the
        # learning_rules stream consumer the moment .NET deactivates a
        # rule. No polling cycle, no duplicate caches.
        cache = get_adaptive_rules_cache()
        rules = await cache.get_rules_for_field(
            domain=domain,
            scraper_id=scraper_id,
            field_name=field_name,
            active_only=True,
        )
        if not rules:
            return candidates

        publisher = _get_stream_publisher()
        working: List[Dict[str, Any]] = list(candidates)

        for rule in rules:
            rule_id = rule.get("rule_id")
            rule_type = (rule.get("rule_type") or "").upper()
            if not rule_id:
                continue

            start = time.monotonic()
            outcome = "skipped"
            failure_reason: Optional[str] = None
            before_value: Optional[str] = None
            after_value: Optional[str] = None

            try:
                if rule_type not in _KNOWN_RULE_TYPES:
                    failure_reason = f"unknown_rule_type:{rule_type}"
                else:
                    before_value = _summarise_candidates(working)
                    working, applied = self._apply_one_rule(rule, working)
                    after_value = _summarise_candidates(working)
                    outcome = "succeeded" if applied else "skipped"
                    if not applied:
                        failure_reason = "no_match"
            except Exception as exc:
                outcome = "failed"
                failure_reason = f"exception:{exc.__class__.__name__}:{exc}"
                logger.warning(
                    "adaptive rule application failed",
                    rule_id=rule_id,
                    rule_type=rule_type,
                    field=field_name,
                    domain=domain,
                    error=str(exc),
                )

            duration_ms = int((time.monotonic() - start) * 1000)

            if publisher is None:
                continue

            try:
                await publisher.publish_rule_applied(
                    run_id=self._run_id,
                    payload=LearningRuleAppliedPayload(
                        source_rule_id=str(rule_id),
                        scraper_run_id=ctx.get("scraper_run_id") or self._run_id or None,
                        boat_listing_id=ctx.get("boat_listing_id"),
                        domain=domain,
                        field_name=field_name,
                        outcome=outcome,
                        before_value=before_value,
                        after_value=after_value,
                        failure_reason=failure_reason,
                        duration_ms=duration_ms,
                        context={
                            "rule_type": rule_type,
                            "candidate_count_before": len(candidates),
                            "candidate_count_after": len(working),
                            **{k: v for k, v in ctx.items() if k not in {"scraper_run_id", "boat_listing_id"}},
                        },
                    ),
                )
            except Exception as publish_exc:
                logger.debug(
                    "publish_rule_applied failed (non-fatal)",
                    rule_id=rule_id,
                    error=str(publish_exc),
                )

        return working

    async def propose_rule_from_failure(
        self,
        *,
        scraper_id: int,
        domain: str,
        field_name: str,
        signature: str,
        evidence: Dict[str, Any],
    ) -> None:
        """Publish a ``rule_proposed`` envelope when extraction failed in
        a recognizable pattern.

        ``signature`` is the deterministic key that identifies the
        failure class (e.g. "empty:price", "regex_failed:length_ft").
        .NET will upsert on ``source_rule_id``, so the same signature
        repeatedly published will be deduplicated and have its
        RuleVersion bumped only when conditions/actions change.
        """
        publisher = _get_stream_publisher()
        if publisher is None:
            return

        source_rule_id = f"py:failure:{scraper_id}:{domain}:{field_name}:{signature}"

        # Heuristic: more evidence points → higher confidence + impact.
        evidence_count = int(evidence.get("count") or 1)
        confidence = min(1.0, evidence_count / 10.0)
        impact = float(evidence.get("impact") or 0.5)

        payload = LearningRuleProposedPayload(
            scraper_id=scraper_id,
            domain=domain or None,
            field_name=field_name or None,
            rule_name=f"Auto-proposed VALIDATION for {domain}/{field_name} ({signature})",
            rule_description=(
                f"Extraction repeatedly failed with signature '{signature}'. "
                f"Add an explicit validation/fallback for this field on this domain."
            ),
            rule_type="VALIDATION",
            rule_category="extraction_failure",
            source_rule_id=source_rule_id,
            conditions={
                "signature": signature,
                "domain": domain,
                "field_name": field_name,
                "evidence_sample": {k: v for k, v in evidence.items() if k != "raw"},
            },
            actions={
                "kind": "VALIDATION",
                "require_non_empty": True,
                "field_name": field_name,
            },
            priority=min(100, evidence_count * 5),
            confidence_score=Decimal(str(round(confidence, 4))),
            impact_score=Decimal(str(round(impact, 4))),
            metadata={
                "source": "extraction_failure",
                "evidence_count": evidence_count,
            },
        )

        try:
            await publisher.publish_rule_proposed(run_id=self._run_id, payload=payload)
        except Exception as exc:
            logger.debug(
                "publish_rule_proposed failed (non-fatal)",
                source_rule_id=source_rule_id,
                error=str(exc),
            )

    # ------------------------------------------------------------------
    # Rule-family implementations
    # ------------------------------------------------------------------

    def _apply_one_rule(
        self,
        rule: Dict[str, Any],
        candidates: List[Dict[str, Any]],
    ) -> tuple[List[Dict[str, Any]], bool]:
        """Dispatch one rule. Returns (new_candidates, applied?)."""
        rule_type = (rule.get("rule_type") or "").upper()
        actions = rule.get("actions") or {}

        if rule_type == "AVOID_SELECTOR":
            target = actions.get("selector") or actions.get("avoid_selector")
            if not target:
                return candidates, False
            filtered = [c for c in candidates if (c.get("selector") or "") != target]
            return filtered, len(filtered) != len(candidates)

        if rule_type == "PREFER_SELECTOR":
            target = actions.get("selector") or actions.get("prefer_selector")
            if not target:
                return candidates, False
            preferred = [c for c in candidates if (c.get("selector") or "") == target]
            others = [c for c in candidates if (c.get("selector") or "") != target]
            if not preferred:
                return candidates, False
            return preferred + others, True

        if rule_type == "VALIDATION":
            pattern = actions.get("regex")
            require_non_empty = bool(actions.get("require_non_empty"))
            if not pattern and not require_non_empty:
                return candidates, False
            compiled = re.compile(pattern) if pattern else None
            survivors: List[Dict[str, Any]] = []
            for c in candidates:
                v = c.get("value")
                if require_non_empty and (v is None or v == ""):
                    continue
                if compiled is not None and not compiled.search(str(v or "")):
                    continue
                survivors.append(c)
            return survivors, len(survivors) != len(candidates)

        if rule_type == "TRANSFORMATION":
            replace = actions.get("replace")
            if not isinstance(replace, dict):
                return candidates, False
            search = replace.get("search")
            replacement = replace.get("with", "")
            if search is None:
                return candidates, False
            applied = False
            new_candidates: List[Dict[str, Any]] = []
            for c in candidates:
                v = c.get("value")
                if v is None:
                    new_candidates.append(c)
                    continue
                rewritten = str(v).replace(str(search), str(replacement))
                if rewritten != str(v):
                    applied = True
                new_candidates.append({**c, "value": rewritten})
            return new_candidates, applied

        return candidates, False


def _summarise_candidates(candidates: List[Dict[str, Any]]) -> Optional[str]:
    """Compact preview for the rule_applied audit trail.

    Keeps the envelope payload small (.NET truncates ``before_value`` /
    ``after_value`` at the column width anyway). Returns up to 200 chars.
    """
    if not candidates:
        return ""
    preview = ",".join(str(c.get("value", ""))[:40] for c in candidates[:5])
    return preview[:200]
