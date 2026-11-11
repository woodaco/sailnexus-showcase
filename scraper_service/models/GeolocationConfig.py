"""
GeolocationConfig class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class GeolocationConfig(BaseScraperModel):
    """Geolocation configuration"""
    latitude: float
    longitude: float
    accuracy: float = 100.0