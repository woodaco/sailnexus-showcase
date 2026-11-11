"""Shared imports and logger for vector optimization sub-package."""

# Initialize logger first before using it
import structlog

logger = structlog.get_logger(__name__)

# Re-exported for sub-modules (discovery.py, etc.) — do not remove.
from config import health_status  # noqa: F401

try:
    from qdrant_client.models import Distance, VectorParams, UpdateStatus
    from qdrant_client.http import models
except ImportError:
    logger.warning("Qdrant client not available")
    Distance = None
    VectorParams = None
    UpdateStatus = None
    models = None
