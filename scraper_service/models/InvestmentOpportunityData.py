"""
InvestmentOpportunityData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class InvestmentOpportunityData(BaseScraperModel):
    """Matches InvestmentOpportunity entity"""
    opportunity_type: str = ""
    description: str = ""
    investment_potential: float = 0.0
    risk_level: str = ""
    expected_return: Optional[float] = None
    time_horizon: Optional[str] = None