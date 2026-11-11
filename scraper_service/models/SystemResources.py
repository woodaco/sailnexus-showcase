"""
SystemResources class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class SystemResources(BaseScraperModel):
    """System resource information"""
    cpu_percent: float = 0.0
    memory_percent: float = 0.0
    disk_percent: float = 0.0