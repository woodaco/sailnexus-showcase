"""
AnalysisExecutionMetadataDto class from models.py
"""
from typing import Optional, Dict, List
from decimal import Decimal
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class AnalysisExecutionMetadataDto(BaseScraperModel):
    """Matches AnalysisExecutionMetadata DTO exactly"""
    start_time: str = Field(alias="StartTime")
    end_time: Optional[str] = Field(None, alias="EndTime")
    execution_environment: str = Field(alias="ExecutionEnvironment")
    version: str = Field(alias="Version")
    system_info: Dict[str, str] = Field(default_factory=dict, alias="SystemInfo")
    processing_steps: List[str] = Field(default_factory=list, alias="ProcessingSteps")
    performance_metrics: Dict[str, Decimal] = Field(default_factory=dict, alias="PerformanceMetrics")