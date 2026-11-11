"""StrictCamelModel base, LoadBalancingStrategy enum, route-dict normalization."""
from __future__ import annotations

from enum import Enum
from typing import Any

from pydantic import BaseModel, ConfigDict
from pydantic.alias_generators import to_camel


class LoadBalancingStrategy(str, Enum):
    """Mirror of the C# LoadBalancingStrategy enum."""

    ROUND_ROBIN = "RoundRobin"
    WEIGHTED_ROUND_ROBIN = "WeightedRoundRobin"
    LEAST_CONNECTIONS = "LeastConnections"
    RESOURCE_BASED = "ResourceBased"
    PERFORMANCE = "Performance"

    @classmethod
    def _missing_(cls, value: object) -> "LoadBalancingStrategy":
        if isinstance(value, str):
            for member in cls:
                if member.value.lower() == value.lower():
                    return member
        raise ValueError(f"Unknown load balancing strategy: {value!r}")


class StrictCamelModel(BaseModel):
    """Base class for every config schema loaded from the .NET backend."""

    model_config = ConfigDict(
        strict=True,
        populate_by_name=True,
        alias_generator=to_camel,
        extra="forbid",
        frozen=True,
    )


_ROUTE_KEY_MAP: dict[str, str] = {
    "id": "id",
    "modelType": "model_type",
    "targetType": "target_type",
    "providerId": "provider_id",
    "serverId": "server_id",
    "serverUrl": "server_url",
    "priority": "priority",
    "isEnabled": "is_enabled",
    "modelName": "model_id",
}


def _normalize_route_dict(raw: dict[str, Any]) -> dict[str, Any]:
    """Convert a bootstrap route dict to the snake_case shape consumers expect."""
    normalized = dict(raw)
    for camel_key, snake_key in _ROUTE_KEY_MAP.items():
        if camel_key in normalized and snake_key not in normalized:
            normalized[snake_key] = normalized[camel_key]

    normalized.setdefault("target_type", "")
    normalized.setdefault("is_enabled", True)
    normalized.setdefault("priority", 10)

    server_url = normalized.get("server_url")
    if server_url:
        try:
            from config import adjust_url_for_docker
            normalized["server_url"] = adjust_url_for_docker(server_url, "llm")
        except Exception:
            pass

    return normalized
