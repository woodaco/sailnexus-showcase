"""
Base model configuration for the Python scraper service
"""
from pydantic import BaseModel, ConfigDict


class BaseScraperModel(BaseModel):
    """Base model with common Pydantic configuration"""
    model_config = ConfigDict(
        use_enum_values=True,
        validate_assignment=True,
        arbitrary_types_allowed=True,
        extra='allow',
        populate_by_name=True
    )