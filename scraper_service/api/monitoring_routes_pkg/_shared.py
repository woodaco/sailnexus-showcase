"""Shared router, logger, and request models for the monitoring routes."""

import logging
from typing import Optional, Dict, Any

from fastapi import APIRouter
from pydantic import BaseModel, Field

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/monitoring", tags=["monitoring"])


class LogQuery(BaseModel):
    level: Optional[str] = Field(default=None, min_length=1, max_length=16)
    category: Optional[str] = Field(default=None, min_length=1, max_length=64)
    component: Optional[str] = Field(default=None, min_length=1, max_length=128)
    time_window_hours: Optional[int] = Field(default=1, ge=1, le=24 * 30)


class ErrorReport(BaseModel):
    error_type: str = Field(min_length=1, max_length=128)
    message: str = Field(min_length=1, max_length=10_000)
    component: str = Field(min_length=1, max_length=128)
    severity: str = Field(default="ERROR", min_length=1, max_length=16)
    context: Optional[Dict[str, Any]] = None
