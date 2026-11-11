"""
CSSExtractionConfig class from models.py
"""
from typing import List, Optional
from .BaseScraperModel import BaseScraperModel
from .CSSField import CSSField


class CSSExtractionConfig(BaseScraperModel):
    """CSS extraction configuration"""
    base_selector: str
    fields: List[CSSField]
    name: Optional[str] = "CSS Extraction"