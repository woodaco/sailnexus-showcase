"""
SchemaProperty class from models.py
"""
from pydantic import BaseModel


class SchemaProperty(BaseModel):
    """Schema property definition"""
    type: str
    description: str