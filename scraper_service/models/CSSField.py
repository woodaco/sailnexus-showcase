"""
CSSField class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class CSSField(BaseScraperModel):
    """CSS field configuration"""
    name: str
    selector: str
    attribute: Optional[str] = None
    required: bool = True