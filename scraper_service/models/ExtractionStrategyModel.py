"""
ExtractionStrategyModel class from models.py
"""
from typing import Dict
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .ExtractionType import ExtractionType


class ExtractionStrategyModel(BaseScraperModel):
    """Base extraction strategy configuration"""
    type: ExtractionType
    config: Dict[str, str] = Field(default_factory=dict)  # Keep simple for strategy configs