"""
DiscoveredBoatModelItem class from models.py
"""
from typing import List
from pydantic import Field
from pydantic import BaseModel
from .DiscoveredBoatModelProperties import DiscoveredBoatModelProperties


class DiscoveredBoatModelItem(BaseModel):
    """Schema item for discovered boat model"""
    type: str = "object"
    properties: DiscoveredBoatModelProperties = Field(default_factory=DiscoveredBoatModelProperties)
    required: List[str] = Field(default_factory=lambda: ["make", "model"])