"""
CookieConfig class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class CookieConfig(BaseScraperModel):
    """Cookie configuration"""
    name: str
    value: str
    domain: Optional[str] = None
    path: Optional[str] = None
    expires: Optional[float] = None
    httpOnly: Optional[bool] = None
    secure: Optional[bool] = None
    sameSite: Optional[str] = None