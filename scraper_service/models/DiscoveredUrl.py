"""
DiscoveredUrl class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class DiscoveredUrl(BaseScraperModel):
    """Discovered URL information"""
    url: str
    score: float
    source: str
    depth: int