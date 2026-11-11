"""
RepresentativeItemDto class from models.py
"""
from typing import Dict
from decimal import Decimal
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class RepresentativeItemDto(BaseScraperModel):
    """Matches RepresentativeItem DTO"""
    item_id: str = Field(alias="ItemId")
    title: str = Field(alias="Title") 
    similarity_score: Decimal = Field(alias="SimilarityScore")
    properties: Dict[str, str] = Field(default_factory=dict, alias="Properties")