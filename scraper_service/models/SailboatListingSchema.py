"""
SailboatListingSchema class from models.py
"""
from typing import List
from pydantic import BaseModel, Field
from .SailboatListingProperties import SailboatListingProperties


class SailboatListingItem(BaseModel):
    """Schema item for sailboat listing"""
    type: str = "object"
    properties: SailboatListingProperties = Field(default_factory=SailboatListingProperties)
    required: List[str] = Field(default_factory=lambda: ["title", "source_url"])


class SailboatListingSchema(BaseModel):
    """Strongly-typed schema for sailboat listings"""
    type: str = "array"
    items: SailboatListingItem = Field(default_factory=SailboatListingItem)