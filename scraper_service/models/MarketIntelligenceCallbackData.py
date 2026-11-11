"""
MarketIntelligenceCallbackData class from models.py
"""
from .BaseScraperModel import BaseScraperModel
from .MarketIntelligenceResultData import MarketIntelligenceResultData


class MarketIntelligenceCallbackData(BaseScraperModel):
    """Complete market intelligence callback matching entity-based backend"""
    analysis_id: str
    analysis_type: str = "market_intelligence"
    success: bool = True
    market_intelligence_result: MarketIntelligenceResultData
    processing_time_ms: int = 0
    total_items_analyzed: int = 0
    analysis_scope: str = ""
    timestamp: str