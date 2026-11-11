"""
BoatDiscoverySchema class from models.py
"""
from typing import Dict, Any, List
from pydantic import BaseModel, Field
from .DiscoveredBoatModelItem import DiscoveredBoatModelItem


class BoatDiscoverySchema(BaseModel):
    """Schema for boat discovery results"""
    type: str = "object"
    properties: Dict[str, Any] = Field(default_factory=lambda: {
        "boats": {
            "type": "array",
            "items": DiscoveredBoatModelItem().model_dump(),
            "description": "Array of discovered boat models"
        }
    })
    required: List[str] = Field(default_factory=lambda: ["boats"])