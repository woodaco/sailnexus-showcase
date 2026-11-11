"""
Client for the strict Python -> .NET writeback contract for
`SemanticAnalysisResults` rows.

Wire format is PascalCase to match the .NET DTO
(`SailNexus.DTOs.Python.SemanticAnalysisWriteRequest`); the Pydantic model
here mirrors the FluentValidation rules on the receiving end so bad payloads
are rejected before they ever leave this process.
"""

from __future__ import annotations

from datetime import datetime
from typing import List, Optional

import httpx

from transport.http_pool import HttpClientKind, get_client
from pydantic import BaseModel, Field, field_validator


class SemanticAnalysisWriteRequest(BaseModel):
    schema_version: str = "v1"
    segment_key: str
    category: str = ""
    analyzed_at: datetime
    insights_summary: str
    confidence_score: float = Field(ge=0.0, le=1.0)
    components_used: List[str]
    tags: List[str] = []
    success: bool = True

    @field_validator("schema_version")
    @classmethod
    def _schema_must_be_v1(cls, v: str) -> str:
        if v != "v1":
            raise ValueError("schema_version must be 'v1'")
        return v

    @field_validator("segment_key")
    @classmethod
    def _segment_key_bounds(cls, v: str) -> str:
        if not v:
            raise ValueError("segment_key must be non-empty")
        if len(v) > 200:
            raise ValueError("segment_key must be <= 200 chars")
        return v

    @field_validator("category")
    @classmethod
    def _category_bounds(cls, v: str) -> str:
        if len(v) > 100:
            raise ValueError("category must be <= 100 chars")
        return v

    @field_validator("insights_summary")
    @classmethod
    def _insights_bounds(cls, v: str) -> str:
        if not v:
            raise ValueError("insights_summary must be non-empty")
        if len(v) > 4000:
            raise ValueError("insights_summary must be <= 4000 chars")
        return v

    @field_validator("components_used")
    @classmethod
    def _components_bounds(cls, v: List[str]) -> List[str]:
        if not v:
            raise ValueError("components_used must contain at least one entry")
        for item in v:
            if not item or len(item) > 100:
                raise ValueError("each component must be 1..100 chars")
        return v

    @field_validator("tags")
    @classmethod
    def _tags_bounds(cls, v: List[str]) -> List[str]:
        if len(v) > 50:
            raise ValueError("tags may contain at most 50 entries")
        for item in v:
            if len(item) > 100:
                raise ValueError("each tag must be <= 100 chars")
        return v


class SemanticAnalysisWriter:
    """Posts validated semantic-analysis rows to the .NET backend."""

    ENDPOINT = "/api/python-callback/semantic-analysis"

    def __init__(
        self,
        base_url: str,
        api_key: str,
        client: Optional[httpx.AsyncClient] = None,
    ) -> None:
        if not base_url:
            raise ValueError("base_url is required")
        if not api_key:
            raise ValueError("api_key is required")
        self._base_url = base_url.rstrip("/")
        self._api_key = api_key
        if client is not None:
            self._client = client
            self._owns_client = False
        else:
            self._client = get_client(HttpClientKind.Internal)
            self._owns_client = False

    async def write(self, req: SemanticAnalysisWriteRequest) -> int:
        # .NET uses PascalCase on the wire — mirror the DTO exactly.
        payload = {
            "SchemaVersion": req.schema_version,
            "SegmentKey": req.segment_key,
            "Category": req.category,
            "AnalyzedAt": req.analyzed_at.isoformat(),
            "InsightsSummary": req.insights_summary,
            "ConfidenceScore": req.confidence_score,
            "ComponentsUsed": req.components_used,
            "Tags": req.tags,
            "Success": req.success,
        }
        resp = await self._client.post(
            f"{self._base_url}{self.ENDPOINT}",
            json=payload,
            headers={"X-API-Key": self._api_key},
        )
        resp.raise_for_status()
        body = resp.json() or {}
        return int(body.get("id", 0))

    async def aclose(self) -> None:
        if self._owns_client:
            await self._client.aclose()
