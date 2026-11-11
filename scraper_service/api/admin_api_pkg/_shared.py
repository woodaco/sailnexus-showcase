"""Shared router, auth dependency, logger, and Pydantic models for admin routes."""

import hmac
import os
from typing import Optional, Dict, Any, List
from datetime import datetime

from fastapi import APIRouter, HTTPException, Depends, Header
from pydantic import BaseModel, Field

import structlog

logger = structlog.get_logger(__name__)
from constants.config_keys import ConfigKeys
from constants.http_headers import HttpHeaders


async def verify_admin_api_key(x_api_key: str = Header(..., alias=HttpHeaders.API_KEY)):
    """Defense-in-depth API key check for admin endpoints (global middleware also checks)."""
    expected_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")
    if not expected_key or not hmac.compare_digest(x_api_key, expected_key):
        raise HTTPException(status_code=403, detail="Invalid API key")


router = APIRouter(
    prefix="/api/v1/admin",
    tags=["admin"],
    dependencies=[Depends(verify_admin_api_key)]
)


class ResetRequest(BaseModel):
    """Request model for reset operations"""
    clear_qdrant: bool = True
    clear_redis: bool = True
    clear_patterns: bool = True
    clear_visited_urls: bool = True
    preserve_collections: Optional[List[str]] = Field(default=None, max_length=100)  # Collections to preserve


class ResetResponse(BaseModel):
    """Response model for reset operations"""
    success: bool
    message: str
    details: Dict[str, Any]
    timestamp: datetime
