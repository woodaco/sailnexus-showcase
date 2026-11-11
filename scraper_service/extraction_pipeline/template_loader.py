"""Template loader — resolves an ``ExtractionTemplateSchema`` for a URL.

Replaces the hardcoded template lookups in:

- ``scraper_service/extraction/llm_processor.py:401-410`` (the
 ``_build_intelligent_prompt`` / ``_build_schema_text`` helpers that
 reached straight into Python constants for the boat-listing schema).
- ``scraper_service/services/sailboatdata_llm_extractor.py:40`` (the
 ``from templates.sailboatdata_template import SAILBOATDATA_TEMPLATE``
 import that pinned the sailboatdata.com path to a Python module).

Everything is now driven by the bootstrap payload's
``cfg.extraction`` section. Lookups are pure functions over the in-memory
``BootstrapPayload`` so there is no per-call DB hit.
"""

from __future__ import annotations

from typing import Optional
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
from config import get_config
from config.schema import ExtractionTemplateSchema, SiteProfileSchema


class TemplateNotFoundError(LookupError):
    """Raised when the requested extraction template key has no active row.

    The exception message always includes the lookup key so the operator can
    map the failure straight to a row in ``ExtractionTemplates``.
    """


class TemplateLoader:
    """Lookups for ``ExtractionTemplateSchema`` rows by key or URL domain.

    The class is intentionally tiny: it holds no state of its own. Every
    lookup hits the frozen ``BootstrapPayload`` snapshot via ``get_config()``,
    so cache invalidation is implicit — when ``ConfigLoader`` swaps the
    snapshot, every subsequent call to this loader sees the new value.
    """

    def get(self, template_key: str) -> ExtractionTemplateSchema:
        """Fetch the active extraction template for the given key.

        Args:
        template_key: The ``key`` column on ``ExtractionTemplates`` (e.g.
        ``"boat_listing"`` or ``"sailboat_specs"``).

        Returns:
        The matching ``ExtractionTemplateSchema``.

        Raises:
        TemplateNotFoundError: When no active row matches ``template_key``.
        """
        cfg = get_config()
        template = cfg.extraction.get_template_by_key(template_key)
        if template is None:
            raise TemplateNotFoundError(
                f"No active ExtractionTemplate row with key={template_key!r}. "
                "Check ExtractionTemplates table seed data and the IsActive flag."
            )
        return template

    def get_for_url(
        self,
        url: str,
        default_key: str = "boat_listing",
    ) -> tuple[ExtractionTemplateSchema, Optional[SiteProfileSchema]]:
        """Resolve the (template, site_profile) pair for the given URL.

        The match strategy is:

        1. Parse the URL's host (``urllib.parse.urlparse``).
        2. Look up a ``SiteProfile`` for that host via the bootstrap helper
        ``ExtractionSetSchema.get_site_profile_for_domain`` — that helper
        does suffix matching so a profile for ``sailboatdata.com`` matches
        ``www.sailboatdata.com`` and ``sub.sailboatdata.com``.
        3. If a profile is found, use its ``extraction_template_id`` to load
        the underlying template (so a profile can re-point an entire
        domain to a different recipe without touching the default).
        4. Otherwise fall back to ``default_key``.

        Args:
        url: The page URL we're about to extract from.
        default_key: The template key to use when no profile matches.

        Returns:
        A tuple of (template, profile_or_None).

        Raises:
        TemplateNotFoundError: When the resolved template id has no
        matching active row, or when the default template is missing.
        """
        cfg = get_config()
        domain = self._extract_domain(url)
        profile: Optional[SiteProfileSchema] = None
        if domain:
            profile = cfg.extraction.get_site_profile_for_domain(domain)

        if profile is not None:
            # The profile points at a specific template id, not a key. Locate
            # the row by id rather than going through ``get_template_by_key``
            # so a profile can override the default mapping wholesale.
            for tpl in cfg.extraction.extraction_templates:
                if tpl.id == profile.extraction_template_id and tpl.is_active:
                    return tpl, profile
            raise TemplateNotFoundError(
                f"SiteProfile {profile.id} for domain {profile.domain!r} references "
                f"extraction_template_id={profile.extraction_template_id} which has "
                "no active ExtractionTemplate row."
            )

        return self.get(default_key), None

    @staticmethod
    def _extract_domain(url: str) -> str:
        """Return the lowercase host portion of ``url``, or empty string."""
        try:
            parsed = urlparse(url)
        except (ValueError, TypeError):
            return ""
        host = (parsed.hostname or "").lower()
        return host
