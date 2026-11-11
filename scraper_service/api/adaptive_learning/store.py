"""RejectionFeedbackStore + module-level locks/store singleton.

Stream-write-through cache around the canonical .NET adaptive-learning
tables. The local in-memory state (``feedbacks``, ``domain_stats``,
``patterns``, ``learning_events``) is maintained for cheap recent-activity
reads, but the authoritative record lives in .NET. Rule storage lives
exclusively in :class:`extraction.adaptive_rules_cache.AdaptiveRulesCache`
— this module no longer caches rules.

Round 2 changes:
* ``known_rules`` + ``hydrate_rules`` + ``get_rules`` are gone — duplicate
  cache deleted in favor of :class:`AdaptiveRulesCache`.
* ``_ensure_loaded`` + ``_persist_feedback`` HTTP calls to
  ``/api/python-scraper/learning-feedback`` are gone — the .NET endpoint
  was never built; the calls were silently failing. Rejection data flows
  to .NET exclusively via the ``scraper:learning_rules`` Redis stream
  now (the ``rule_proposed`` envelope below).
"""

import asyncio
import hashlib
from collections import defaultdict
from datetime import datetime, timezone
from decimal import Decimal
from typing import Any, Dict, List, Optional

from .models import RejectionFeedbackRequest

import structlog

logger = structlog.get_logger(__name__)


class RejectionFeedbackStore:
    """Stores and analyzes rejection feedback. Stream-write-through to
    .NET via the ``scraper:learning_rules`` Redis stream."""

    def __init__(self, aspnet_client=None):
        # Retained for backward-compat with constructors that pass it,
        # but no longer used — there's no legacy HTTP path anymore.
        self._aspnet_client = aspnet_client
        self.feedbacks: Dict[str, RejectionFeedbackRequest] = {}
        self.domain_stats: Dict[str, Dict[str, Any]] = defaultdict(lambda: {
            'total_rejections': 0,
            'categories': defaultdict(int),
            'affected_fields': defaultdict(int),
            'quality_scores': [],
            'last_rejection': None
        })
        self.patterns: Dict[str, List[Dict]] = defaultdict(list)
        self.learning_events: List[Dict] = []

    # ------------------------------------------------------------------
    # Feedback intake (stream-only — no HTTP persist)
    # ------------------------------------------------------------------

    def add_feedback(self, feedback: RejectionFeedbackRequest) -> str:
        """Add feedback and update statistics. Persistence to .NET happens
        through the ``rule_proposed`` envelope emitted when accumulated
        patterns cross the learning threshold — no separate HTTP path."""
        feedback_id = hashlib.md5(
            f"{feedback.review_id}:{feedback.rejected_at.isoformat()}".encode()
        ).hexdigest()[:16]

        self.feedbacks[feedback_id] = feedback

        # Update domain stats
        domain_stat = self.domain_stats[feedback.domain]
        domain_stat['total_rejections'] += 1
        domain_stat['total_extractions'] = domain_stat.get('total_extractions', 0) + 1
        domain_stat['categories'][feedback.rejection_category] += 1
        for field in feedback.affected_fields:
            domain_stat['affected_fields'][field] += 1
        domain_stat['quality_scores'].append(feedback.quality_score)
        domain_stat['last_rejection'] = feedback.rejected_at

        # Identify patterns + (when threshold crossed) propose a rule to
        # .NET via the learning_rules stream.
        self._identify_patterns(feedback)

        return feedback_id

    def _identify_patterns(self, feedback: RejectionFeedbackRequest):
        """Identify recurring rejection patterns"""
        pattern_key = f"{feedback.domain}:{feedback.rejection_category}"

        pattern = {
            'review_id': feedback.review_id,
            'source_url': feedback.source_url,
            'affected_fields': feedback.affected_fields,
            'quality_score': feedback.quality_score,
            'timestamp': feedback.rejected_at.isoformat(),
            'notes': feedback.review_notes[:200] if feedback.review_notes else None
        }

        if feedback.extracted_elements:
            pattern['elements'] = [
                {
                    'field': e.field_name,
                    'xpath': e.xpath,
                    'css_selector': e.css_selector,
                    'confidence': e.confidence,
                    'was_affected': e.was_affected
                }
                for e in feedback.extracted_elements if e.was_affected
            ]

        self.patterns[pattern_key].append(pattern)

        if len(self.patterns[pattern_key]) >= 3:
            self._trigger_pattern_learning(feedback.domain, feedback.rejection_category)

    def _trigger_pattern_learning(self, domain: str, category: str):
        """Trigger learning from accumulated patterns. Publishes a
        ``rule_proposed`` envelope so .NET materializes the candidate
        rule synchronously."""
        pattern_key = f"{domain}:{category}"
        patterns = self.patterns.get(pattern_key, [])

        if len(patterns) < 3:
            return

        common_fields: Dict[str, int] = defaultdict(int)
        total_patterns = len(patterns)

        for pattern in patterns:
            for field in pattern.get('affected_fields', []):
                common_fields[field] += 1

        problematic_fields = [
            field for field, count in common_fields.items()
            if count / total_patterns >= 0.5
        ]

        learning_event = {
            'domain': domain,
            'category': category,
            'pattern_count': total_patterns,
            'problematic_fields': problematic_fields,
            'average_quality_score': sum(p['quality_score'] for p in patterns) / total_patterns,
            'timestamp': datetime.now(timezone.utc).isoformat(),
            'recommendation': self._generate_recommendation(domain, category, problematic_fields)
        }

        self.learning_events.append(learning_event)
        logger.info(
            f"Learning event triggered for {domain} - {category}",
            pattern_count=total_patterns,
            problematic_fields=problematic_fields
        )

        # Propose a rule to .NET. Best-effort; a failing publish must
        # never block feedback intake.
        try:
            loop = asyncio.get_running_loop()
            loop.create_task(self._publish_proposed_rule_from_event(learning_event))
        except RuntimeError:
            # No running loop — sync context (tests). Skip; the next
            # async caller will trigger this path.
            pass

    async def _publish_proposed_rule_from_event(self, event: Dict[str, Any]) -> None:
        """Translate an in-memory learning event into a
        ``rule_proposed`` stream envelope, then mirror the proposal into
        the shared :class:`AdaptiveRulesCache` so the next extraction
        sees it without waiting for the next cache-fetch cycle."""
        try:
            from streams.schemas import LearningRuleProposedPayload
            from extraction.adaptive_rules_cache import get_adaptive_rules_cache

            publisher = _get_stream_publisher()
            if publisher is None:
                logger.debug("Stream publisher unavailable — skipping rule proposal")
                return

            domain = event.get("domain") or ""
            category = event.get("category") or "unspecified"
            problematic_fields = event.get("problematic_fields") or []
            pattern_count = int(event.get("pattern_count") or 0)
            avg_quality = float(event.get("average_quality_score") or 0.0)

            # Deterministic source_rule_id so re-running the same pattern
            # set updates the same .NET row (RuleVersion bumps on conditions
            # change). We don't have a per-scraper feedback signal yet, so
            # the scraper_id is 0 (cross-scraper). The .NET-side anchor row
            # is keyed by scraper_id so any future per-scraper variant gets
            # its own anchor.
            primary_field = problematic_fields[0] if problematic_fields else ""
            source_rule_id = (
                f"py:feedback:0:{domain or '*'}:{primary_field or '*'}:"
                f"{category}"
            )

            # Map category to a coarse rule_type that the .NET side
            # understands. The values here mirror the four families the
            # extractor consumes (avoid_selector / validation / parsing /
            # fallback). Categories we don't recognise default to
            # VALIDATION which is the safest no-op family.
            rule_type = _CATEGORY_TO_RULE_TYPE.get(category, "VALIDATION")

            # Confidence is the fraction of patterns sharing the affected
            # field set; impact is the inverse of the avg_quality_score
            # (lower quality = higher impact).
            confidence = min(1.0, max(0.0, pattern_count / 10.0))
            impact = min(1.0, max(0.0, 1.0 - avg_quality))

            payload = LearningRuleProposedPayload(
                scraper_id=0,
                domain=domain or None,
                field_name=primary_field or None,
                rule_name=f"Feedback-derived {rule_type} for {domain or '*'}/{primary_field or '*'}",
                rule_description=event.get("recommendation"),
                rule_type=rule_type,
                rule_category=category,
                source_rule_id=source_rule_id,
                conditions={
                    "category": category,
                    "domain": domain,
                    "affected_fields": problematic_fields,
                },
                actions={
                    "kind": rule_type,
                    "fields": problematic_fields,
                    "recommendation": event.get("recommendation"),
                },
                priority=min(100, pattern_count * 10),
                confidence_score=Decimal(str(round(confidence, 4))),
                impact_score=Decimal(str(round(impact, 4))),
                metadata={
                    "pattern_count": pattern_count,
                    "avg_quality_score": avg_quality,
                    "source": "rejection_feedback",
                },
            )

            await publisher.publish_rule_proposed(run_id=0, payload=payload)

            # Mirror into the single rule cache so the next get_rules call
            # sees the proposal without waiting for the next fetch cycle.
            get_adaptive_rules_cache().insert_proposed_rule({
                "rule_id": source_rule_id,
                "rule_name": payload.rule_name,
                "rule_type": payload.rule_type,
                "rule_category": payload.rule_category,
                "domain": payload.domain,
                "field_name": payload.field_name,
                "scraper_id": payload.scraper_id,
                "is_active": True,
                "priority": payload.priority,
                "confidence_score": float(payload.confidence_score),
                "impact_score": float(payload.impact_score),
                "conditions": payload.conditions,
                "actions": payload.actions,
            })
        except Exception as e:
            logger.warning(f"Failed to publish rule_proposed envelope: {e}")

    def _generate_recommendation(
        self,
        domain: str,
        category: str,
        problematic_fields: List[str]
    ) -> str:
        """Generate recommendation based on rejection patterns"""
        recommendations = {
            'wrong_field_value': f"Review extraction selectors for fields: {', '.join(problematic_fields)}. Consider using more specific CSS selectors or XPath expressions.",
            'wrong_element': f"The extraction is targeting the wrong DOM elements for {domain}. Review the page structure and update selectors.",
            'missing_data': "Required fields are frequently missing. Check if the page structure varies or if content is loaded dynamically.",
            'duplicate_listing': f"Implement deduplication checks before extraction for {domain}.",
            'not_a_listing': f"Update page classification rules for {domain} to filter non-listing pages.",
            'parsing_error': f"Review parsing logic for fields: {', '.join(problematic_fields)}. Check for format variations.",
            'wrong_currency': f"Implement currency detection for {domain}. Consider using locale-aware parsing.",
            'low_quality_data': f"Increase quality thresholds for {domain} or improve extraction confidence requirements."
        }

        return recommendations.get(
            category,
            f"Review extraction rules for {domain}, focusing on: {', '.join(problematic_fields)}"
        )

    async def ensure_loaded(self):
        """Backward-compat no-op. Legacy callers used this to trigger
        cold-start hydration; nothing hydrates from HTTP anymore."""
        return

    def get_domain_stats(self, domain: str) -> Dict[str, Any]:
        """Get statistics for a specific domain"""
        stats = self.domain_stats.get(domain, {})
        if not stats:
            return {'domain': domain, 'total_rejections': 0}

        return {
            'domain': domain,
            'total_rejections': stats.get('total_rejections', 0),
            'categories': dict(stats.get('categories', {})),
            'affected_fields': dict(stats.get('affected_fields', {})),
            'average_quality_score': (
                sum(stats.get('quality_scores', [])) / len(stats.get('quality_scores', [1]))
            ),
            'last_rejection': stats.get('last_rejection')
        }

    def get_all_domain_stats(self) -> Dict[str, Dict[str, Any]]:
        """Get statistics for all domains"""
        return {
            domain: self.get_domain_stats(domain)
            for domain in self.domain_stats.keys()
        }

    def get_learning_events(self, limit: int = 50) -> List[Dict]:
        """Get recent learning events"""
        return self.learning_events[-limit:]


# Category → rule_type mapping. Values must match the family names the
# extractor's ``ExtractionAdaptiveLearner`` understands.
_CATEGORY_TO_RULE_TYPE: Dict[str, str] = {
    "wrong_field_value": "AVOID_SELECTOR",
    "wrong_element": "AVOID_SELECTOR",
    "missing_data": "FALLBACK",
    "parsing_error": "TRANSFORMATION",
    "wrong_currency": "TRANSFORMATION",
    "low_quality_data": "VALIDATION",
    "duplicate_listing": "VALIDATION",
    "not_a_listing": "VALIDATION",
}


def _get_stream_publisher():
    """Resolve the FastAPI-app-scoped stream publisher.

    The publisher lives on ``app.state.stream_publisher`` (set during
    ``main.py`` startup). Importing here keeps the module free of
    top-level dependencies on FastAPI so unit tests that construct the
    store directly don't pull in the whole web stack.
    """
    try:
        from main import app  # type: ignore
        return getattr(app.state, "stream_publisher", None)
    except Exception:
        return None


# Global store instance — aspnet_client=True kept for backward-compat with
# call sites that still pass it; the constructor ignores it.
feedback_store = RejectionFeedbackStore(aspnet_client=True)

# Locks for protecting global mutable state from concurrent access.
_feedback_lock = asyncio.Lock()
_queue_lock = asyncio.Lock()
