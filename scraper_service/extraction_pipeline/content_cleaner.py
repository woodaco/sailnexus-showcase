"""Content cleaner — applies DB ``CleaningRule`` rows in priority order.

Replaces:

- The hardcoded ``_clean_content_for_extraction`` /
 ``_strip_boilerplate_from_content`` paths in
 ``scraper_service/extraction/llm_processor.py:397`` and the various
 per-site regex constants under ``boilerplate/``.
- The site-specific cleanup baked into
 ``scraper_service/services/sailboatdata_llm_extractor.py`` (the calls
 into ``preprocess_html_with_template`` from
 ``extraction/template_preprocessor.py``).

After Phase 2 every cleaning rule lives as a row in the ``CleaningRules``
table. Rules with ``ExtractionTemplateId IS NULL`` are global; rules with
a non-null FK are template-specific. ``SiteProfile.OverrideCleaningRuleIds``
lets a domain swap in a custom rule set instead of inheriting the
template-default rules.
"""

from __future__ import annotations

import json
import re
from typing import Optional

import structlog

logger = structlog.get_logger(__name__)
from config import get_config
from config.schema import (
    CleaningRuleSchema,
    ExtractionTemplateSchema,
    SiteProfileSchema,
)


class ContentCleaner:
    """Apply ``CleaningRule`` rows in (template, site-profile, global) order.

    The cleaner is intentionally stateless; the rule set is recomputed per
    call from the in-memory snapshot. Rule application is deterministic:
    rules are sorted by ``priority`` ascending so the seed data can express
    a strict order even when several rules touch overlapping spans.
    """

    def clean(
        self,
        content: str,
        template: ExtractionTemplateSchema,
        site_profile: Optional[SiteProfileSchema] = None,
    ) -> str:
        """Run the rule pipeline on ``content`` and return the cleaned text.

        Order of application:

        1. Global rules from ``cfg.extraction.global_cleaning_rules`` where
        ``is_active`` is true.
        2. Template-bound rules from ``template.cleaning_rules`` where
        ``is_active`` is true.
        3. If ``site_profile`` carries an ``override_cleaning_rule_ids_json``
        payload, the referenced rule ids replace the template-bound set
        (the global rules still run unconditionally — global rules are
        the floor).

        Within each tier rules are sorted by ``priority`` ascending so the
        seed data controls the strict execution order.
        """
        if not content:
            return content

        rules: list[CleaningRuleSchema] = []
        rules.extend(self._active_global_rules())

        site_overrides = self._site_override_rules(site_profile)
        if site_overrides is not None:
            # Profile completely replaces the template's cleaning set.
            rules.extend(site_overrides)
        else:
            rules.extend(r for r in template.cleaning_rules if r.is_active)

        rules.sort(key=lambda r: r.priority)

        cleaned = content
        for rule in rules:
            cleaned = self._apply_rule(cleaned, rule)
        return cleaned

    # ── rule application ────────────────────────────────────────────

    def _apply_rule(self, content: str, rule: CleaningRuleSchema) -> str:
        """Apply a single rule. Errors are logged and skipped (the rule is
        treated as a no-op) so a single bad seed row never breaks an
        extraction run.
        """
        try:
            pattern_type = (rule.pattern_type or "").lower()
            action = (rule.action or "").lower()

            if pattern_type == "regex":
                return self._apply_regex(content, rule, action)
            if pattern_type == "text":
                return self._apply_text(content, rule, action)
            if pattern_type in ("css_selector", "selector", "css"):
                # Phase 2 doesn't wire BeautifulSoup into the cleaner. Selector
                # rules are skipped with a warning so the operator can see
                # which rules need a Phase 2e/3 follow-up.
                logger.warning(
                    "ContentCleaner skipping selector rule (BeautifulSoup not "
                    "wired in Phase 2)",
                    rule_id=rule.id,
                    rule_name=rule.name,
                )
                return content

            logger.warning(
                "ContentCleaner: unknown pattern_type, skipping rule",
                rule_id=rule.id,
                rule_name=rule.name,
                pattern_type=rule.pattern_type,
            )
            return content
        except Exception as exc:  # pragma: no cover - defensive
            logger.warning(
                "ContentCleaner: rule failed, skipping",
                rule_id=rule.id,
                rule_name=rule.name,
                error=str(exc),
            )
            return content

    def _apply_regex(
        self,
        content: str,
        rule: CleaningRuleSchema,
        action: str,
    ) -> str:
        compiled = re.compile(rule.pattern, re.IGNORECASE | re.DOTALL)
        if action == "remove":
            return compiled.sub("", content)
        if action == "replace":
            replacement = rule.replacement_text or ""
            return compiled.sub(replacement, content)
        logger.warning(
            "ContentCleaner: unknown regex action, skipping rule",
            rule_id=rule.id,
            action=action,
        )
        return content

    def _apply_text(
        self,
        content: str,
        rule: CleaningRuleSchema,
        action: str,
    ) -> str:
        if action == "remove":
            return content.replace(rule.pattern, "")
        if action == "replace":
            return content.replace(rule.pattern, rule.replacement_text or "")
        logger.warning(
            "ContentCleaner: unknown text action, skipping rule",
            rule_id=rule.id,
            action=action,
        )
        return content

    # ── helpers ─────────────────────────────────────────────────────

    @staticmethod
    def _active_global_rules() -> list[CleaningRuleSchema]:
        cfg = get_config()
        return [r for r in cfg.extraction.global_cleaning_rules if r.is_active]

    @staticmethod
    def _site_override_rules(
        site_profile: Optional[SiteProfileSchema],
    ) -> Optional[list[CleaningRuleSchema]]:
        """Resolve a site profile's override rule id list to actual rules.

        Returns None when the profile has no override (so the caller falls
        back to the template-bound rules). Returns an empty list when the
        profile explicitly overrides with an empty set.
        """
        if site_profile is None or not site_profile.override_cleaning_rule_ids_json:
            return None

        try:
            override_ids = json.loads(site_profile.override_cleaning_rule_ids_json)
        except json.JSONDecodeError as exc:
            logger.warning(
                "ContentCleaner: site profile override_cleaning_rule_ids_json is "
                "not valid JSON, ignoring override",
                profile_id=site_profile.id,
                error=str(exc),
            )
            return None

        if not isinstance(override_ids, list):
            logger.warning(
                "ContentCleaner: override_cleaning_rule_ids_json must be a JSON "
                "array, ignoring override",
                profile_id=site_profile.id,
            )
            return None

        cfg = get_config()
        wanted = {int(i) for i in override_ids}
        # Pull from both global and any template-attached rules so seeds can
        # mix and match.
        candidate_pool: list[CleaningRuleSchema] = list(
            cfg.extraction.global_cleaning_rules
        )
        for tpl in cfg.extraction.extraction_templates:
            candidate_pool.extend(tpl.cleaning_rules)

        # De-duplicate by id while preserving an active filter.
        seen: set[int] = set()
        resolved: list[CleaningRuleSchema] = []
        for rule in candidate_pool:
            if rule.id in wanted and rule.id not in seen and rule.is_active:
                resolved.append(rule)
                seen.add(rule.id)
        return resolved
