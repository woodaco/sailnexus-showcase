"""
WorkerInfo class from models.py
"""
from typing import Optional
from datetime import datetime
from .BaseScraperModel import BaseScraperModel
from .ScraperType import ScraperType
from .ScraperStatus import ScraperStatus


class WorkerInfo(BaseScraperModel):
    """Information about a worker"""
    worker_id: str
    scraper_type: ScraperType
    status: ScraperStatus
    created_at: datetime
    last_used: Optional[datetime] = None
    total_requests: int = 0
    successful_requests: int = 0
    failed_requests: int = 0