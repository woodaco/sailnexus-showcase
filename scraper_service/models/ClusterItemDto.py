"""
ClusterItemDto — one row of a cluster's full membership.

Sent to .NET in the v2 cluster envelope so the Market Map can render
per-boat data (boat-to-segment lookup, outlier ranking) without losing
items that aren't representatives.
"""
from decimal import Decimal
from typing import Optional

from pydantic import Field

from .BaseScraperModel import BaseScraperModel


class ClusterItemDto(BaseScraperModel):
    """Matches .NET DTOs/Semantic/AnalysisResults.cs::ClusterItemDto exactly."""
    item_id: str = Field(alias="ItemId")
    title: Optional[str] = Field(default=None, alias="Title")
    similarity_score: Decimal = Field(alias="SimilarityScore")
    price: Optional[Decimal] = Field(default=None, alias="Price")
    is_representative: bool = Field(default=False, alias="IsRepresentative")
