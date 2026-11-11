"""
ClusterRepresentativeItemData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class ClusterRepresentativeItemData(BaseScraperModel):
    """Matches ClusterRepresentativeItem entity"""
    item_id: str = ""
    title: str = ""
    price: Optional[float] = None
    length: Optional[float] = None
    year: Optional[int] = None
    make: Optional[str] = None
    model: Optional[str] = None
    representativeness_score: float = 0.0