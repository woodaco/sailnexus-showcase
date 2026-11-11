"""Site Analyzer — re-export shim.

The implementation lives in :mod:`adaptive.site_analyzer_pkg`, split into
focused mixin modules:

- ``base``              : init, top-level analyze entry points, lightweight
                          fetch, profile + cache management
- ``structure``         : URL-pattern analysis, site-type classification,
                          hierarchy + content-organization analysis
- ``navigation_content``: navigation pattern analysis, content pattern
                          identification, specification extraction
- ``strategy``          : crawl-strategy selection, technical + performance
                          analysis, recommended-settings generator
"""
from adaptive.site_analyzer_pkg import SiteAnalyzer

__all__ = ["SiteAnalyzer"]
