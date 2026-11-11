"""Core Config class — legacy flat-dict entry point for configuration access.

**Phase 1 refactor note:** this class used to orchestrate 11 individual
``integrations/*_config_provider.py`` modules through
``database_config.load_all_from_database()`` and
``provider_registry.invalidate_all_caches()``. Those provider files have
been deleted and replaced by the single :class:`config.loader.ConfigLoader`
+ strict Pydantic :class:`BootstrapPayload` snapshot.

This class remains as a thin backwards-compat adapter for the ~40 call sites
that still use ``config.get('LLM_URL')``-style flat dict access. The flat
``_db_config`` dict is now populated by a single call to
``ConfigLoader.startup_load()`` via ``database_config.load_all_from_database``
which flattens the typed snapshot into the legacy dict shape.

New code should use :func:`config.get_config` to get the typed snapshot
directly — ``get_config().llm.model_name`` instead of
``config.get('LLM_MODEL')``.

The class itself was split across :mod:`config.core_pkg` for size; this
module re-exports :class:`Config` and the singleton instance.
"""

from .core_pkg import Config

__all__ = ["Config", "config"]


# Create global config instance
config = Config()
