"""
StopScrapingRequest class from models.py
"""
from typing import Union
from .BaseScraperModel import BaseScraperModel


class StopScrapingRequest(BaseScraperModel):
    """Request to stop scraping"""
    run_id: Union[int, str]  # Match flexible run_id format