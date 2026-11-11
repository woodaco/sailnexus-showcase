"""
HealthComponents class from models.py
"""
from .BaseScraperModel import BaseScraperModel
from .ComponentStatus import ComponentStatus


class HealthComponents(BaseScraperModel):
    """Health check components"""
    database: ComponentStatus
    flaresolverr: ComponentStatus
    llm: ComponentStatus
    crawl4ai: ComponentStatus
    scrapers: ComponentStatus