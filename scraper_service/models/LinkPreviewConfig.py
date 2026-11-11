"""
LinkPreviewConfig class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class LinkPreviewConfig(BaseScraperModel):
    """Link preview configuration"""
    enabled: bool = True
    query: str
    score_threshold: float = 0.3
    max_links: int = 50
    concurrent_requests: int = 10
    timeout: int = 10