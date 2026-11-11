"""
SemanticAnalysisCallbackRequest — the wire envelope from Python → .NET for a
finished semantic analysis run.

The supporting DTOs (AnalysisErrorDto / AnalysisExecutionMetadataDto /
ClusteringResultsDto / AnalysisResultsDto) used to be redefined inline here.
That created two pydantic classes per name — the inline copies and the ones
in their dedicated files — so when the clustering API constructed an
AnalysisResultsDto from the dedicated import and passed it into this
request, pydantic v2 rejected it as `input_type=AnalysisResultsDto` not
matching the field's expected `AnalysisResultsDto`. We now re-export from
the canonical files so the name resolves to a single class throughout.
"""
from typing import Optional
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .AnalysisErrorDto import AnalysisErrorDto
from .AnalysisExecutionMetadataDto import AnalysisExecutionMetadataDto
from .ClusteringResultsDto import ClusteringResultsDto
from .AnalysisResultsDto import AnalysisResultsDto

# Re-export for the existing `from .SemanticAnalysisCallbackRequest import …`
# call sites in models/__init__.py — these are the canonical classes now.
__all__ = [
    "AnalysisErrorDto",
    "AnalysisExecutionMetadataDto",
    "ClusteringResultsDto",
    "AnalysisResultsDto",
    "SemanticAnalysisCallbackRequest",
]


class SemanticAnalysisCallbackRequest(BaseScraperModel):
    """Matches SemanticAnalysisCallbackRequest DTO exactly"""
    run_id: int = Field(alias="RunId")
    scraper_id: int = Field(alias="ScraperId")
    analysis_results: AnalysisResultsDto = Field(alias="AnalysisResults")
    timestamp: str = Field(alias="Timestamp")
    success: Optional[bool] = Field(True, alias="Success")
    error_message: Optional[str] = Field(None, alias="ErrorMessage")