"""Admin config-reload endpoint."""

from datetime import datetime, timezone
from fastapi import HTTPException

from config import config

from ._shared import router, logger


@router.post("/config/reload")
async def reload_all_config():
    """
    Reload all configuration from the database.

    This endpoint is called by ASP.NET when system settings are updated.
    It triggers:
    1. Config module reload from database
    2. LoadBalancer config reload (concurrency limits, strategy)
    3. LLM server list refresh

    Returns detailed status of each reload operation.
    """
    results = {
        "config_reloaded": False,
        "load_balancer_reloaded": False,
        "llm_servers_refreshed": False,
        "errors": [],
        "old_values": {},
        "new_values": {}
    }

    try:
        # 1. Reload main config from database (with force_reload to invalidate all caches)
        try:
            old_max_scrapers = config.get_int('MAX_CONCURRENT_SCRAPERS', -1)
            old_strategy = config.get('LOAD_BALANCING_STRATEGY', 'unknown')
            results["old_values"] = {
                "max_concurrent_scrapers": old_max_scrapers,
                "load_balancing_strategy": old_strategy
            }

            # Force reload invalidates all config provider caches and fetches fresh data
            await config.load_from_database(force_reload=True)
            results["config_reloaded"] = True

            new_max_scrapers = config.get_int('MAX_CONCURRENT_SCRAPERS', -1)
            new_strategy = config.get('LOAD_BALANCING_STRATEGY', 'unknown')
            results["new_values"]["config"] = {
                "max_concurrent_scrapers": new_max_scrapers,
                "load_balancing_strategy": new_strategy
            }
            logger.debug(f"Config reloaded: max_concurrent_scrapers={new_max_scrapers}, strategy={new_strategy}")
        except Exception as e:
            logger.error(f"Failed to reload config: {e}")
            results["errors"].append(f"Config reload failed: {str(e)}")

        # 2. Reload LoadBalancer config (concurrency limits and strategy)
        try:
            from integrations.load_balancer import get_load_balancer, OperationType
            from transport.transport_lifecycle import get_active_router, reconfigure_transport

            lb = get_load_balancer()
            await lb.reload_config()
            await reconfigure_transport()
            router_instance = get_active_router()
            results["load_balancer_reloaded"] = True

            router_snapshot = router_instance.snapshot() if router_instance else {"workers": []}
            results["new_values"]["load_balancer"] = {
                "strategy": lb._strategy.value,
                "scraping_limit": lb._limits.get(OperationType.SCRAPING),
                "llm_router": router_snapshot,
            }
            logger.debug(f"LoadBalancer reloaded: strategy={lb._strategy.value}, "
                       f"scraping={lb._limits.get(OperationType.SCRAPING)}, "
                       f"llm_workers={router_instance.worker_count() if router_instance else 0}")
        except Exception as e:
            logger.error(f"Failed to reload LoadBalancer: {e}")
            results["errors"].append(f"LoadBalancer reload failed: {str(e)}")

        # 3. Reload anti-bot configuration (session pool size, rate limiter,
        # circuit breaker thresholds, UA strings — all DB-driven now via
        # AntiBotConfig). On reload, the existing AntiBotFetcher components
        # pick up the new values automatically because they read from the
        # anti_bot_config_provider singleton.
        results["anti_bot_reloaded"] = False
        try:
            # ConfigLoader.reload() re-fetches the full bootstrap payload
            # atomically — there is no per-provider cache invalidation.
            from config import get_config_loader

            payload = await get_config_loader().reload()
            anti_bot_cfg = payload.anti_bot
            results["anti_bot_reloaded"] = True
            results["new_values"]["anti_bot"] = {
                "default_fetch_strategy": anti_bot_cfg.default_fetch_strategy,
                "rate_limit_min_delay_ms": anti_bot_cfg.rate_limit_min_delay_ms,
                "rate_limit_max_delay_ms": anti_bot_cfg.rate_limit_max_delay_ms,
                "max_concurrent_per_domain": anti_bot_cfg.rate_limit_max_concurrent_per_domain,
                "session_ttl_seconds": anti_bot_cfg.session_ttl_seconds,
                "protected_domains_count": len(anti_bot_cfg.protected_domains),
            }
            logger.debug(
                "Anti-bot config reloaded: strategy=%s, rate_limit=%s-%sms",
                anti_bot_cfg.default_fetch_strategy,
                anti_bot_cfg.rate_limit_min_delay_ms,
                anti_bot_cfg.rate_limit_max_delay_ms,
            )
        except Exception as e:
            logger.warning(f"Could not reload anti-bot config: {e}")
            results["errors"].append(f"Anti-bot config reload warning: {str(e)}")

        # 4. Refresh LLM model + servers (in case model or servers changed)
        try:
            from transport import get_transport
            from config import get_config
            transport = get_transport()
            old_model = get_config().llm.model_name
            await transport.reload_config()
            new_model = get_config().llm.model_name
            results["llm_servers_refreshed"] = True
            results["llm_model_refreshed"] = True
            results["new_values"]["llm"] = {
                "old_model": old_model,
                "new_model": new_model,
            }
            logger.debug(f"LLM refreshed: model={new_model}")
        except Exception as e:
            logger.warning(f"Could not refresh LLM servers: {e}")
            results["errors"].append(f"LLM refresh warning: {str(e)}")

        # 5. Reset VisionClient so it picks up updated model name and server URL
        try:
            from api.vision_endpoints import reset_vision_client
            reset_vision_client()
            results["vision_client_reset"] = True
        except Exception as e:
            logger.debug(f"Could not reset VisionClient: {e}")
            results["vision_client_reset"] = False

        success = results["config_reloaded"] and results["load_balancer_reloaded"]

        return {
            "success": success,
            "message": "Configuration reloaded successfully" if success else "Configuration reload completed with errors",
            "results": results,
            "timestamp": datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"Config reload failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")
