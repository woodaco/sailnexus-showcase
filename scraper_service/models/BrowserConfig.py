"""
BrowserConfig class from models.py
"""
from typing import Optional
from pydantic import BaseModel


class BrowserConfig(BaseModel):
    """Browser configuration for Crawl4AI"""
    headless: bool = True
    java_script_enabled: bool = True
    user_agent: str = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"
    user_agent_mode: Optional[str] = None