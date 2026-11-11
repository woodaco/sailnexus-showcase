"""Backing helper functions for admin reset / status routes.

These talk to Qdrant, Redis, and in-memory caches directly so the
routes themselves stay small and request/response oriented.
"""

from typing import Optional, Dict, Any, List

from ._shared import logger

# Connection timeouts
QDRANT_TIMEOUT_S = 30
QDRANT_STATUS_TIMEOUT_S = 10
REDIS_TIMEOUT_S = 10
REDIS_STATUS_TIMEOUT_S = 5


async def _clear_qdrant_collections(
    preserve: Optional[List[str]] = None,
    clear_visited_urls: bool = True,
    clear_patterns: bool = True
) -> Dict[str, Any]:
    """Clear Qdrant collections - handles cases where Qdrant is unavailable"""
    result = {
        "qdrant_cleared": False,
        "collections_cleared": [],
        "collections_preserved": preserve or [],
        "visited_urls_cleared": False,
        "patterns_cleared": False
    }

    try:
        from qdrant_client import AsyncQdrantClient
        from config import get_config, ConfigLoaderError as ServiceUrlConfigurationError
        try:
            _svc_cfg = get_config().service_urls
            qdrant_url = _svc_cfg.qdrant_url

            if not _svc_cfg.qdrant_enabled:
                result["error"] = "Qdrant is disabled in configuration"
                return result
        except ServiceUrlConfigurationError as e:
            result["error"] = f"Service URL configuration not loaded: {e}"
            return result

        if not qdrant_url:
            result["error"] = "Qdrant URL not configured"
            return result

        client = AsyncQdrantClient(url=qdrant_url, timeout=QDRANT_TIMEOUT_S)

        # Get all collections
        collections_response = await client.get_collections()
        all_collections = [c.name for c in collections_response.collections]

        preserve_set = set(preserve or [])

        for collection_name in all_collections:
            # Skip preserved collections
            if collection_name in preserve_set:
                continue

            # Handle visited_urls
            if collection_name == "visited_urls":
                if clear_visited_urls:
                    await client.delete_collection(collection_name)
                    result["visited_urls_cleared"] = True
                    result["collections_cleared"].append(collection_name)
                    logger.info(f"Cleared collection: {collection_name}")
                continue

            # Handle pattern collections
            if "pattern" in collection_name.lower():
                if clear_patterns:
                    await client.delete_collection(collection_name)
                    result["patterns_cleared"] = True
                    result["collections_cleared"].append(collection_name)
                    logger.info(f"Cleared collection: {collection_name}")
                continue

            # Clear other collections (embeddings, etc.)
            await client.delete_collection(collection_name)
            result["collections_cleared"].append(collection_name)
            logger.info(f"Cleared collection: {collection_name}")

        await client.close()
        result["qdrant_cleared"] = True
        logger.info(f"Qdrant reset complete. Cleared {len(result['collections_cleared'])} collections")

    except Exception as e:
        logger.error(f"Failed to clear Qdrant: {e}")
        result["error"] = str(e)

    return result


async def _clear_qdrant_collection(collection_name: str) -> Dict[str, Any]:
    """Clear a specific Qdrant collection - handles cases where Qdrant is unavailable"""
    try:
        from qdrant_client import AsyncQdrantClient
        from config import get_config, ConfigLoaderError as ServiceUrlConfigurationError
        try:
            _svc_cfg = get_config().service_urls
            qdrant_url = _svc_cfg.qdrant_url

            if not _svc_cfg.qdrant_enabled:
                return {"success": False, "error": "Qdrant is disabled in configuration"}
        except ServiceUrlConfigurationError as e:
            return {"success": False, "error": f"Service URL configuration not loaded: {e}"}

        if not qdrant_url:
            return {"success": False, "error": "Qdrant URL not configured"}

        client = AsyncQdrantClient(url=qdrant_url, timeout=QDRANT_TIMEOUT_S)

        # Check if collection exists
        collections_response = await client.get_collections()
        exists = any(c.name == collection_name for c in collections_response.collections)

        if exists:
            # Get point count before deletion
            collection_info = await client.get_collection(collection_name)
            points_count = collection_info.points_count

            # Delete collection
            await client.delete_collection(collection_name)
            await client.close()

            return {
                "success": True,
                "points_deleted": points_count
            }
        else:
            await client.close()
            return {
                "success": True,
                "points_deleted": 0,
                "note": "Collection did not exist"
            }

    except Exception as e:
        logger.error(f"Failed to clear collection {collection_name}: {e}")
        return {
            "success": False,
            "error": str(e)
        }


async def _clear_redis_cache() -> Dict[str, Any]:
    """Clear Redis cache using pattern-based SCAN deletion (avoids dangerous flushdb)."""
    try:
        from config.redis_client import create_async_redis
        from config import get_config, ConfigLoaderError as ServiceUrlConfigurationError
        try:
            _svc_cfg = get_config().service_urls
            redis_url = _svc_cfg.redis_url

            if not _svc_cfg.redis_enabled:
                return {"success": False, "error": "Redis is disabled in configuration"}
        except ServiceUrlConfigurationError as e:
            return {"success": False, "error": f"Service URL configuration not loaded: {e}"}

        if not redis_url:
            return {"success": False, "error": "Redis URL not configured"}

        client = create_async_redis(redis_url, socket_timeout=REDIS_TIMEOUT_S)

        try:
            deleted_count = 0
            prefixes = [
                "scraper:*", "llm:*", "extraction:*",
                "crawl:*", "session:*", "capture:*",
            ]
            for pattern in prefixes:
                cursor = 0
                while True:
                    cursor, keys = await client.scan(cursor, match=pattern, count=200)
                    if keys:
                        await client.delete(*keys)
                        deleted_count += len(keys)
                    if cursor == 0:
                        break

            logger.info(f"Redis cleared: {deleted_count} keys deleted via pattern scan")
            return {
                "success": True,
                "keys_deleted": deleted_count
            }
        finally:
            await client.close()

    except Exception as e:
        logger.error(f"Failed to clear Redis: {e}")
        return {
            "success": False,
            "error": str(e)
        }


async def _clear_memory_caches() -> Dict[str, Any]:
    """Clear in-memory caches and learned data"""
    caches_cleared = []

    try:
        # Clear template detector fingerprints
        try:
            from boilerplate.template_detector import get_template_detector
            detector = get_template_detector()
            if hasattr(detector, 'fingerprints'):
                detector.fingerprints.clear()
                caches_cleared.append("template_fingerprints")
        except Exception as e:
            logger.debug(f"Could not clear template detector: {e}")

        # Clear pattern learning caches
        try:
            from vector.pattern_learning_service import get_pattern_learning_service
            pattern_service = get_pattern_learning_service()
            if pattern_service and hasattr(pattern_service, 'pattern_cache'):
                pattern_service.pattern_cache.clear()
                caches_cleared.append("pattern_cache")
        except Exception as e:
            logger.debug(f"Could not clear pattern cache: {e}")

        # Clear error history
        try:
            from utils.error_handling import reset_error_history
            reset_error_history()
            caches_cleared.append("error_history")
        except Exception as e:
            logger.debug(f"Could not clear error history: {e}")

        logger.info(f"Memory caches cleared: {caches_cleared}")

    except Exception as e:
        logger.error(f"Error clearing memory caches: {e}")

    return {
        "caches_cleared": caches_cleared
    }


async def _get_qdrant_status() -> Dict[str, Any]:
    """Get Qdrant status - handles cases where service URL config isn't loaded or Qdrant is unavailable"""
    try:
        from qdrant_client import AsyncQdrantClient
        from config import get_config, ConfigLoaderError as ServiceUrlConfigurationError
        try:
            _svc_cfg = get_config().service_urls
            qdrant_url = _svc_cfg.qdrant_url

            if not _svc_cfg.qdrant_enabled:
                logger.debug("Qdrant is disabled in configuration")
                return {
                    "connected": False,
                    "error": "Qdrant is disabled in configuration"
                }
        except ServiceUrlConfigurationError as e:
            logger.warning(f"Service URL configuration not loaded for Qdrant status: {e}")
            return {
                "connected": False,
                "error": f"Service URL configuration not loaded: {e}"
            }

        if not qdrant_url:
            logger.warning("Qdrant URL not configured")
            return {
                "connected": False,
                "error": "Qdrant URL not configured"
            }

        logger.debug(f"Checking Qdrant status at {qdrant_url}")
        client = AsyncQdrantClient(url=qdrant_url, timeout=QDRANT_STATUS_TIMEOUT_S)

        try:
            # Just get collections list - simpler and faster
            collections_response = await client.get_collections()
            collection_names = [c.name for c in collections_response.collections]

            logger.debug(f"Qdrant connected, found {len(collection_names)} collections")

            return {
                "connected": True,
                "collections_count": len(collection_names),
                "collection_names": collection_names
            }
        finally:
            await client.close()

    except Exception as e:
        error_msg = str(e)
        logger.warning(f"Qdrant status check failed: {error_msg}")
        if "Connection refused" in error_msg or "Cannot connect" in error_msg:
            error_msg = "Qdrant service is not running or not accessible"
        return {
            "connected": False,
            "error": error_msg
        }


async def _get_redis_status() -> Dict[str, Any]:
    """Get Redis status - handles cases where service URL config isn't loaded or Redis is unavailable"""
    try:
        from config.redis_client import create_async_redis
        from config import get_config, ConfigLoaderError as ServiceUrlConfigurationError
        try:
            _svc_cfg = get_config().service_urls
            redis_url = _svc_cfg.redis_url

            if not _svc_cfg.redis_enabled:
                return {
                    "connected": False,
                    "error": "Redis is disabled in configuration"
                }
        except ServiceUrlConfigurationError as e:
            return {
                "connected": False,
                "error": f"Service URL configuration not loaded: {e}"
            }

        if not redis_url:
            return {
                "connected": False,
                "error": "Redis URL not configured"
            }

        client = create_async_redis(redis_url, socket_timeout=REDIS_STATUS_TIMEOUT_S)

        # Test basic connectivity with PING (works in protected mode)
        await client.ping()

        # Get key count (also works in protected mode)
        keys_count = await client.dbsize()

        # Try to get additional info, but don't fail if INFO is restricted
        used_memory = "unknown"
        version = "unknown"
        try:
            info = await client.info()
            used_memory = info.get("used_memory_human", "unknown")
            version = info.get("redis_version", "unknown")
        except Exception as e:
            # INFO command may be restricted in protected mode - that's OK
            logger.debug(f"Redis INFO command restricted (protected mode?) - basic health passed: {e}")

        await client.close()

        return {
            "connected": True,
            "keys_count": keys_count,
            "used_memory": used_memory,
            "version": version
        }

    except Exception as e:
        error_msg = str(e)
        if "Connection refused" in error_msg or "Cannot connect" in error_msg:
            error_msg = "Redis service is not running or not accessible"
        return {
            "connected": False,
            "error": error_msg
        }


async def _get_memory_status() -> Dict[str, Any]:
    """Get memory cache status"""
    import gc

    return {
        "gc_counts": gc.get_count(),
        "gc_thresholds": gc.get_threshold()
    }
