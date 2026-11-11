"""Enums + dataclass for interaction engine."""

from dataclasses import dataclass, field
from enum import Enum
from typing import Any, Dict, Optional


class InteractionType(Enum):
    CLICK = "click"
    SCROLL = "scroll"
    HOVER = "hover"
    TYPE = "type"
    SELECT = "select"
    WAIT = "wait"
    EXECUTE_JS = "execute_js"
    DRAG = "drag"
    SCREENSHOT = "screenshot"
    EXTRACT = "extract"


class ScrollStrategy(Enum):
    SMOOTH = "smooth"
    INSTANT = "instant"
    INCREMENTAL = "incremental"
    LAZY_LOAD = "lazy_load"
    INFINITE = "infinite"


@dataclass
class InteractionResult:
    """Result of an interaction"""
    success: bool
    interaction_type: InteractionType
    data: Any = None
    error: Optional[str] = None
    duration_ms: float = 0
    metadata: Dict[str, Any] = field(default_factory=dict)
