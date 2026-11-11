"""DB-driven extraction pipeline package.

Replaces the deleted hardcoded modules from Phase 2:

- ``scraper_service/extraction/llm_processor.py`` (1558 lines) — old
 ``LLMProcessor`` class that hardcoded the prompt template, schema text,
 truncation policy, cleaning rules, and token-budget clamping.
- ``scraper_service/services/sailboatdata_llm_extractor.py`` (789 lines) —
 old ``SailboatDataLLMExtractor`` class with site-specific prompt + schema
 baked into Python.

Everything those modules did is now driven by the seed data in the .NET
backend's ``ExtractionTemplate`` / ``PromptTemplate`` / ``FieldSchema`` /
``CleaningRule`` / ``EnumMapping`` / ``SiteProfile`` tables, fetched once at
startup via ``config.ConfigLoader`` and cached on the in-memory
``BootstrapPayload``.

Public API
----------
- :class:`ExtractionPipeline` — single entry point. Build one at startup,
 call :meth:`ExtractionPipeline.extract` per page.
- :class:`ExtractionResult` — the dataclass returned by ``extract``.

Sub-modules (not part of the public API but useful for tests):

- ``template_loader`` — fetch + cache ``ExtractionTemplateSchema`` rows.
- ``content_cleaner`` — apply DB ``CleaningRule`` rows in priority order.
- ``truncation`` — apply ``TruncationPolicy`` against a ``TokenBudget``.
- ``prompt_assembler`` — render prompt template placeholders.
- ``json_validator`` — repair / coerce / enum-normalize the LLM response.
- ``quality_scorer`` — score the extraction against the template weights.
"""

from extraction_pipeline.pipeline import ExtractionPipeline, ExtractionResult

__all__ = [
    "ExtractionPipeline",
    "ExtractionResult",
]
