"""Cache key helpers shared by CachingMiddleware."""

from __future__ import annotations

import hashlib
import json
from typing import Any

from transport.protocol import ChatRequest, EmbedRequest, VisionRequest


# Cache key helpers


def _hash_chat_request(req: ChatRequest) -> str:
    payload = {
        "op": req.operation_type,
        "model": req.model,
        "messages": req.messages,
        "response_format": req.response_format,
        "json_mode": req.json_mode,
        "temperature": req.temperature,
        "top_p": req.top_p,
        "top_k": req.top_k,
        "max_tokens": req.max_tokens,
    }
    return _sha256_of(payload)


def _hash_embed_request(req: EmbedRequest) -> str:
    payload = {
        "op": req.operation_type,
        "model": req.model,
        "texts": req.texts,
    }
    return _sha256_of(payload)


def _hash_vision_request(req: VisionRequest) -> str:
    # Image source might be a giant base64 blob — hash it separately to
    # keep the payload compact.
    image_hash = hashlib.sha256(req.image_source.encode("utf-8", errors="ignore")).hexdigest()
    payload = {
        "op": req.operation_type,
        "model": req.model,
        "prompt": req.prompt,
        "system_prompt": req.system_prompt,
        "max_tokens": req.max_tokens,
        "image_sha": image_hash,
    }
    return _sha256_of(payload)


def _sha256_of(obj: Any) -> str:
    encoded = json.dumps(obj, sort_keys=True, default=str, ensure_ascii=False)
    return hashlib.sha256(encoded.encode("utf-8")).hexdigest()


def _ttl_for_operation(cache: Any, operation_type: str) -> float:
    """Look up the operation's TTL from the cache, falling back to default."""
    ttls = getattr(cache, "DEFAULT_TTLS", None)
    if isinstance(ttls, dict):
        return float(ttls.get(operation_type, ttls.get("default", 1800)))
    return 1800.0


def _is_async(fn: Any) -> bool:
    import inspect

    return inspect.iscoroutinefunction(fn)
