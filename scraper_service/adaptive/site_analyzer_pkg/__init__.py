"""Sub-package for :mod:`adaptive.site_analyzer`.

The original 1120-line module was split into focused mixin modules.
The public import path
``from adaptive.site_analyzer import SiteAnalyzer`` keeps working via
re-export.
"""
from .base import _AnalyzerBase
from .structure import _StructureMixin
from .navigation_content import _NavigationContentMixin
from .strategy import _StrategyMixin


class SiteAnalyzer(
    _StructureMixin,
    _NavigationContentMixin,
    _StrategyMixin,
    _AnalyzerBase,
):
    """Deep website structure analysis for adaptive crawling."""


__all__ = ["SiteAnalyzer"]
