"""Site-specific pre-extraction hook registry.

A "site hook" is the escape hatch for pages whose structure is so
predictable that a deterministic parser beats an LLM call. The hook is
referenced by string id from the ``SiteProfiles.PreExtractionHook`` column
(e.g. ``"services.site_hooks.sailboatdata.extract_spec_table"``) and is
resolved at extraction time via :func:`importlib.import_module`.

The hook signature is::

 def extract_spec_table(html: str, url: str) -> dict:
...

It runs *before* the LLM, and any keys it returns are merged into the
final extraction result, with LLM-extracted values taking precedence by
default. The merge policy lives in
:class:`extraction_pipeline.pipeline.ExtractionPipeline`.

Each module under this package is one hook. Add a new hook by:

1. Creating a new file (e.g. ``yachtworld.py``) with a top-level
 function whose signature matches the one above.
2. Adding a row to ``SiteProfiles`` with ``PreExtractionHook`` set to
 the dotted import path.

There is no auto-discovery — the SiteProfile row is the source of truth
for which hook gets called.
"""
