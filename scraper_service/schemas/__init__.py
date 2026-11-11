"""
Schemas Package

The old ``boat_extraction_schema`` and ``simple_boat_schema`` modules
were deleted in Phase 2e when the DB-driven
:mod:`extraction_pipeline` replaced the hardcoded Pydantic models,
prompts, and JSON schemas they exported. Extraction templates, field
schemas, and prompt text now live in the .NET backend's seed data and
are loaded at startup via ``config.ConfigLoader``.

This package is kept only for :mod:`schemas.boat_listing_schema`,
which holds the production ``BoatListing`` Pydantic model used by the
marketplace listing persistence path.
"""

__all__: list[str] = []
