"""
AnalysisErrorDto class from models.py
"""
from typing import Dict
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class AnalysisErrorDto(BaseScraperModel):
    """Matches AnalysisError DTO exactly"""
    error_type: str = Field(alias="ErrorType")
    error_message: str = Field(alias="ErrorMessage")
    error_code: str = Field(alias="ErrorCode")
    component_failed: str = Field(alias="ComponentFailed")
    error_details: Dict[str, str] = Field(default_factory=dict, alias="ErrorDetails")
    error_timestamp: str = Field(alias="ErrorTimestamp")