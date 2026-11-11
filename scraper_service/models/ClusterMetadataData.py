"""
ClusterMetadataData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class ClusterMetadataData(BaseScraperModel):
    """Matches ClusterMetadata entity"""
    metadata_type: str = ""
    metadata_value: Optional[str] = None
    metadata_description: Optional[str] = None
    confidence_score: Optional[float] = None