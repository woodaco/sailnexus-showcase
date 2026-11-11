"""
ExtractionSchema class from models.py
"""
from typing import Dict, List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class ExtractionSchema(BaseScraperModel):
    """Schema for data extraction"""
    fields: Dict[str, str]
    required_fields: List[str] = Field(default_factory=list)
    optional_fields: List[str] = Field(default_factory=list)