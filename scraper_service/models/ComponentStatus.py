"""
ComponentStatus class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class ComponentStatus(BaseScraperModel):
    """Component health status"""
    status: str
    details: str