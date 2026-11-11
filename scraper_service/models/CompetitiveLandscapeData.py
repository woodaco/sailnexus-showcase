"""
CompetitiveLandscapeData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class CompetitiveLandscapeData(BaseScraperModel):
    """Matches CompetitiveLandscape entity"""
    competitive_factor: str = ""
    market_position: str = ""
    competitive_advantage: Optional[str] = None
    threat_level: str = ""
    mitigation_strategy: Optional[str] = None