"""
ExtractionConfig class from models.py
"""
from typing import Dict, List
from pydantic import BaseModel, Field


class ExtractionConfig(BaseModel):
    """Content extraction configuration"""
    css_selectors: Dict[str, str] = Field(default_factory=dict)
    xpath_selectors: Dict[str, str] = Field(default_factory=dict)
    content_areas: List[str] = Field(default_factory=list)
    exclude_areas: List[str] = Field(default_factory=list)