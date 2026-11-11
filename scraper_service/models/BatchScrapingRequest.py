"""
BatchScrapingRequest class from models.py
"""
from typing import List, Optional, Union
from .BaseScraperModel import BaseScraperModel
from .CrawlerRunConfig import CrawlerRunConfig
from .BrowserConfig import BrowserConfig


class DispatcherConfig(BaseScraperModel):
    """Dispatcher configuration for batch processing"""
    dispatcher_type: str = "auto"  # auto, memory_adaptive, semaphore, fallback
    memory_threshold_percent: float = 70.0
    max_concurrent_sessions: int = 10
    memory_check_interval: float = 1.0
    dispatcher_grace_period: float = 5.0
    dispatcher_aggressive_mode: bool = False
    memory_recovery_threshold: float = 60.0
    dispatcher_burst_allowance: int = 3


class BatchScrapingRequest(BaseScraperModel):
    """Request for batch scraping multiple URLs"""
    run_id: Union[int, str]  # Match flexible run_id format
    urls: List[str]
    config: Optional[CrawlerRunConfig] = None
    data_type: str = "generic"
    max_concurrent: Optional[int] = 5
    browser_config: Optional[BrowserConfig] = None
    dispatcher_config: Optional[DispatcherConfig] = None
    enable_streaming: bool = False