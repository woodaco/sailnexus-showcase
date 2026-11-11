"""
ScraperRunStatus class from models.py
"""
from typing import Union, Optional
from datetime import datetime
from .BaseScraperModel import BaseScraperModel
from .ScraperRunStatusEnum import ScraperRunStatusEnum


class ScraperRunStatus(BaseScraperModel):
    """Status of a scraper run"""
    run_id: Union[int, str]  # Match flexible run_id format
    status: ScraperRunStatusEnum
    started_at: datetime
    completed_at: Optional[datetime] = None
    error: Optional[str] = None
    url: Optional[str] = None