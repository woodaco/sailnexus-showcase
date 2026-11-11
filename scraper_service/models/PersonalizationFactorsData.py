"""
PersonalizationFactorsData class from models.py
"""
from typing import Optional, List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class PersonalizationFactorsData(BaseScraperModel):
    """Matches PersonalizationFactors entity"""
    profile_id: Optional[str] = None
    personalization_level: Optional[str] = None
    preferred_boat_types: List[str] = Field(default_factory=list)
    budget_min: Optional[float] = None
    budget_max: Optional[float] = None
    preferred_locations: List[str] = Field(default_factory=list)
    min_length: Optional[float] = None
    max_length: Optional[float] = None
    experience_level: Optional[str] = None