"""
SemanticAnalysisCallbackData class from models.py
"""
from .BaseScraperModel import BaseScraperModel
from .SemanticAnalysisResultData import SemanticAnalysisResultData


class SemanticAnalysisCallbackData(BaseScraperModel):
    """Complete semantic analysis callback data"""
    analysis_id: str
    analysis_type: str = "clustering"
    success: bool = True
    semantic_analysis_result: SemanticAnalysisResultData
    timestamp: str