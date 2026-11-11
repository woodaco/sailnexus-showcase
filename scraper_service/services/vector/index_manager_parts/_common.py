"""Shared imports + module-level logger for the index_manager_parts mixins."""

import logging

import httpx  # noqa: F401  (re-exported for leaf modules)

try:
    from qdrant_client.models import (  # noqa: F401
        Distance,
        VectorParams,
        PointStruct,
        Filter,
        FieldCondition,
        MatchValue,
    )
    QDRANT_AVAILABLE = True
except ImportError:
    QDRANT_AVAILABLE = False

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)
