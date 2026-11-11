"""Learning subsystem mixins composed by `LearningSystem`.

Each module below is a single-responsibility mixin. The concrete
`LearningSystem` class in `..learning_system` inherits from all of them
to assemble the full surface. State lives on `LearningSystem` itself;
mixins are pure behavior.
"""

from .feature_extraction import FeatureExtractionMixin
from .supervised import SupervisedLearningMixin
from .unsupervised import UnsupervisedLearningMixin
from .reinforcement import ReinforcementLearningMixin
from .adaptation_rules import AdaptationRulesMixin
from .pattern_discovery import PatternDiscoveryMixin
from .strategy_prediction import StrategyPredictionMixin
from .adaptation_engine import AdaptationEngineMixin
from .metrics import LearningMetricsMixin
from .persistence import PersistenceMixin

__all__ = [
    "FeatureExtractionMixin",
    "SupervisedLearningMixin",
    "UnsupervisedLearningMixin",
    "ReinforcementLearningMixin",
    "AdaptationRulesMixin",
    "PatternDiscoveryMixin",
    "StrategyPredictionMixin",
    "AdaptationEngineMixin",
    "LearningMetricsMixin",
    "PersistenceMixin",
]
