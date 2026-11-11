"""
BoatSpecsSchema class from models.py
"""
from typing import List
from pydantic import BaseModel, Field
from .BoatSpecsProperties import BoatSpecsProperties


class BoatSpecsSchema(BaseModel):
    """Schema definition for boat specifications extraction"""
    type: str = "object"
    properties: BoatSpecsProperties = Field(default_factory=BoatSpecsProperties)
    required: List[str] = ["make", "model"]