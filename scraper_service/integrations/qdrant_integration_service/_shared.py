"""Shared imports, retry helpers, types, and dataclasses for Qdrant integration."""

from dataclasses import dataclass, field
from enum import Enum
from typing import Any, Callable, Dict, Optional, TYPE_CHECKING, TypeVar

import structlog

logger = structlog.get_logger(__name__)
from utils.resilience import ResilientExecutor, RetryPolicy, RetryConfig, CircuitBreaker, CircuitBreakerConfig

# Retry configuration for Qdrant operations
QDRANT_MAX_RETRIES = 2
QDRANT_RETRY_BASE_DELAY = 0.5  # seconds

T = TypeVar('T')

# Shared circuit breaker for Qdrant operations (lazily initialized from config)
_qdrant_circuit_breaker: Optional[CircuitBreaker] = None
_qdrant_operation_timeout: Optional[float] = None


def _get_qdrant_circuit_breaker() -> CircuitBreaker:
    """Lazily initialize the Qdrant circuit breaker from config."""
    global _qdrant_circuit_breaker
    if _qdrant_circuit_breaker is None:
        from config import get_config
        config = get_config()
        qdrant_config = config.qdrant
        _qdrant_circuit_breaker = CircuitBreaker(
            CircuitBreakerConfig(
                name="qdrant",
                failure_threshold=qdrant_config.failure_threshold,
                recovery_timeout=qdrant_config.recovery_timeout
            )
        )
    return _qdrant_circuit_breaker


def _get_qdrant_operation_timeout() -> float:
    """Get Qdrant operation timeout from config."""
    global _qdrant_operation_timeout
    if _qdrant_operation_timeout is None:
        from config import get_config
        config = get_config()
        _qdrant_operation_timeout = config.qdrant.operation_timeout
    return _qdrant_operation_timeout


async def retry_with_backoff(
    operation: Callable[[], Any],
    max_retries: int = QDRANT_MAX_RETRIES,
    base_delay: float = QDRANT_RETRY_BASE_DELAY,
    operation_name: str = "operation"
) -> Any:
    """
    Retry an async operation with exponential backoff.
    Delegates to ResilientExecutor from utils.resilience.

    Args:
    operation: Async callable to retry
    max_retries: Maximum number of retry attempts
    base_delay: Base delay between retries (doubles each attempt)
    operation_name: Name for logging purposes

    Returns:
    Result of the operation if successful

    Raises:
    Last exception if all retries fail
    """
    executor = ResilientExecutor(
        circuit_breaker=_get_qdrant_circuit_breaker(),
        retry_policy=RetryPolicy(RetryConfig(
            max_retries=max_retries,
            base_delay=base_delay,
            max_delay=base_delay * (2 ** max_retries),
            exponential_base=2.0,
        )),
        timeout=_get_qdrant_operation_timeout(),
        name=f"qdrant_{operation_name}"
    )
    return await executor.execute(operation)


# Use TYPE_CHECKING to avoid circular import at runtime
# VectorService is only needed for type hints here
if TYPE_CHECKING:
    pass


class IntegrationType(Enum):
    CONTENT_INDEXING = "content_indexing"
    PATTERN_MATCHING = "pattern_matching"
    SIMILARITY_SEARCH = "similarity_search"
    KNOWLEDGE_GRAPH = "knowledge_graph"
    SEMANTIC_CLUSTERING = "semantic_clustering"
    DUPLICATE_DETECTION = "duplicate_detection"


@dataclass
class QdrantCollection:
    """Qdrant collection configuration"""
    name: str
    vector_size: int
    distance: str = "cosine"
    description: str = ""
    metadata_schema: Dict[str, Any] = field(default_factory=dict)
    optimization_config: Dict[str, Any] = field(default_factory=dict)
