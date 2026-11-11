"""
DiscoveredBoatModelProperties class from models.py
"""
from pydantic import Field
from .SchemaProperty import SchemaProperty
from .BaseScraperModel import BaseScraperModel


class DiscoveredBoatModelProperties(BaseScraperModel):
    """Properties for discovered boat model schema"""
    make: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Boat manufacturer/brand name"))
    model: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Boat model name"))
    detail_url: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="URL to detailed specifications page"))
    category: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Boat category (sailboat, motor yacht, catamaran, etc.)"))
    year_introduced: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Year the model was introduced"))
    year_discontinued: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Year the model was discontinued"))
    length_overall: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Overall length in feet"))
    designer: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Boat designer"))
    builder: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Boat builder/manufacturer"))
    is_discontinued: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="boolean", description="Whether the model is discontinued"))
    thumbnail_url: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="URL to thumbnail image"))
    description: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Brief description of the boat model"))