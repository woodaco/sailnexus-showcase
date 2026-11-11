"""
ValidationConfig class from models.py
"""
from typing import List
from pydantic import BaseModel, Field


class ValidationConfig(BaseModel):
    """Content validation configuration"""
    required_fields: List[str] = Field(default_factory=list)
    min_description_length: int = 50
    max_description_length: int = 50000
    forbidden_indicators: List[str] = Field(default_factory=list)
    quality_indicators: List[str] = Field(default_factory=list)
    min_quality_score: int = 2
    min_numeric_fields: int = 2
    min_price: float = 1000
    max_price: float = 50000000