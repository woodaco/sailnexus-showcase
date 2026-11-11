"""
LLMExtractionStrategy class from models.py
"""
from typing import Optional, Union, Dict, Any
from pydantic import BaseModel


class LLMExtractionStrategy(BaseModel):
    provider: str
    model: str
    base_url: str
    instruction: str
    temperature: float = 0.1
    extraction_schema: Optional[Union[Dict[str, Any]]] = None