"""SailboatDataNavigator mixins composed by
`services.sailboatdata_navigator.SailboatDataNavigator`.

Each module is single-responsibility. The concrete class inherits
from all mixins; state lives on the navigator instance.
"""

from .fetch_mixin import FetchMixin
from .dom_mixin import DomMixin
from .matching_mixin import MatchingMixin

__all__ = ["FetchMixin", "DomMixin", "MatchingMixin"]
