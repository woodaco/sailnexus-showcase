"""LLM server / provider / route / seed-URL fetch endpoints."""
from __future__ import annotations

import logging
from typing import Any, Dict, List

import httpx

logger = logging.getLogger(__name__)

_HTTP_ERRORS = (httpx.HTTPError, OSError, ValueError, KeyError, TypeError)


class _LlmRoutingMixin:
    async def get_llm_servers(self) -> List[Dict[str, Any]]:
        try:
            client = await self._get_client()
            response = await client.get(
                f"{self.aspnet_base_url}/api/llmserver/for-python"
            )
            if response.status_code != 200:
                logger.warning(
                    "Failed to fetch LLM servers: %d", response.status_code
                )
                return []
            servers_data = response.json()
            servers: List[Dict[str, Any]] = []
            for server in servers_data:
                def _get(*keys, default=None, _s=server):
                    for k in keys:
                        if isinstance(_s, dict) and k in _s:
                            return _s.get(k)
                    return default

                raw_model_configs = _get("modelConfigs", "ModelConfigs", default=[]) or []
                model_configs = []
                for mc in raw_model_configs:
                    if isinstance(mc, dict):
                        model_configs.append({
                            "model_name": mc.get("modelName") or mc.get("ModelName") or "",
                            "model_type": mc.get("modelType") or mc.get("ModelType") or 0,
                            "list_mode": mc.get("listMode") or mc.get("ListMode") or 0,
                            "is_enabled": mc.get("isEnabled") if mc.get("isEnabled") is not None else mc.get("IsEnabled", True),
                            "priority": mc.get("priority") or mc.get("Priority") or 10,
                        })

                # The .NET `for-python` contract always emits maxConcurrentRequests
                # as a positive int (clamped server-side). Never substitute an
                # optimistic default — an unknown server must not be hit with
                # concurrency it can't handle. Floor to 1 and log loudly if the
                # contract is ever violated, so the misconfig is visible, not silent.
                _raw_mcr = _get("maxConcurrentRequests", "MaxConcurrentRequests", default=None)
                _mcr = _raw_mcr if isinstance(_raw_mcr, int) and not isinstance(_raw_mcr, bool) else None
                if _mcr is None or _mcr < 1:
                    logger.error(
                        "[llm_routing] server id=%s name=%r sent invalid "
                        "maxConcurrentRequests=%r (contract violation) — flooring to 1",
                        _get("id", "Id"), _get("name", "Name", default=""), _raw_mcr,
                    )
                    _mcr = 1

                transformed = {
                    "id": _get("id", "Id"),
                    "name": _get("name", "Name", default="") or "",
                    "url": _get("url", "Url", default="") or "",
                    "api_key": _get("apiKey", "ApiKey", default="") or "",
                    "priority": _get("priority", "Priority", default=10) or 10,
                    "weight": _get("weight", "Weight", default=100) or 100,
                    "max_concurrent_requests": _mcr,
                    # Resource group: servers in the same group share a
                    # cross-server concurrency cap (e.g. CPU-bound servers that
                    # can't all run at once). Null/empty = ungrouped.
                    "resource_group": (_get("resourceGroup", "ResourceGroup", default=None) or None),
                    "resource_group_max_concurrent": _get(
                        "resourceGroupMaxConcurrent", "ResourceGroupMaxConcurrent", default=None
                    ),
                    "is_enabled": _get("isEnabled", "IsEnabled", default=True),
                    "tags": _get("tags", "Tags", default="") or "",
                    "loaded_models": _get("loadedModels", "LoadedModels", default="") or "",
                    "use_model_whitelist": _get("useModelWhitelist", "UseModelWhitelist", default=False) or False,
                    "use_model_blacklist": _get("useModelBlacklist", "UseModelBlacklist", default=False) or False,
                    "model_configs": model_configs,
                    "serverType": _get("serverType", "ServerType", default="OpenAICompatible") or "OpenAICompatible",
                }
                try:
                    from config import adjust_url_for_docker
                    transformed["url"] = adjust_url_for_docker(
                        transformed.get("url", ""), "llm"
                    )
                except (ImportError, AttributeError):
                    pass
                servers.append(transformed)
            return servers
        except _HTTP_ERRORS as e:
            logger.warning("Error fetching LLM servers: %s", e)
            return []

    async def get_llm_providers(self) -> List[Dict[str, Any]]:
        try:
            client = await self._get_client()
            response = await client.get(
                f"{self.aspnet_base_url}/api/llmprovider/for-python"
            )
            if response.status_code == 404:
                return []
            if response.status_code != 200:
                logger.warning(
                    "Failed to fetch LLM providers: %d", response.status_code
                )
                return []
            providers_data = response.json()
            providers: List[Dict[str, Any]] = []
            for provider in providers_data:
                def _get(*keys, default=None, _p=provider):
                    for k in keys:
                        if isinstance(_p, dict) and k in _p:
                            return _p.get(k)
                    return default

                providers.append({
                    "id": _get("id", "Id"),
                    "name": _get("name", "Name", default="") or "",
                    "provider_type": _get("providerType", "ProviderType", default="Local") or "Local",
                    "base_url": _get("baseUrl", "BaseUrl", default="") or "",
                    "api_key": _get("apiKey", "ApiKey", default="") or "",
                    "is_enabled": _get("isEnabled", "IsEnabled", default=True),
                    "is_default": _get("isDefault", "IsDefault", default=False),
                    "priority": _get("priority", "Priority", default=10) or 10,
                    "default_model_id": _get("defaultModelId", "DefaultModelId", default="") or "",
                    "organization_id": _get("organizationId", "OrganizationId", default="") or "",
                    "azure_deployment_name": _get("azureDeploymentName", "AzureDeploymentName", default="") or "",
                    "azure_api_version": _get("azureApiVersion", "AzureApiVersion", default="") or "",
                    "rate_limit_requests_per_minute": _get("rateLimitRequestsPerMinute", "RateLimitRequestsPerMinute"),
                    "rate_limit_tokens_per_minute": _get("rateLimitTokensPerMinute", "RateLimitTokensPerMinute"),
                    "default_input_cost_per_1k": _get("defaultInputCostPer1k", "DefaultInputCostPer1k"),
                    "default_output_cost_per_1k": _get("defaultOutputCostPer1k", "DefaultOutputCostPer1k"),
                    "max_retries": _get("maxRetries", "MaxRetries", default=3) or 3,
                    "timeout_seconds": _get("timeoutSeconds", "TimeoutSeconds", default=120) or 120,
                    "models": _get("models", "Models", default=[]) or [],
                })
            return providers
        except _HTTP_ERRORS as e:
            logger.warning("Error fetching LLM providers: %s", e)
            return []

    async def get_model_type_routes(self) -> List[Dict[str, Any]]:
        try:
            client = await self._get_client()
            response = await client.get(
                f"{self.aspnet_base_url}/api/modeltyperoute/for-python"
            )
            if response.status_code == 404:
                return []
            if response.status_code != 200:
                logger.warning(
                    "Failed to fetch model type routes: %d", response.status_code
                )
                return []
            routes_data = response.json()
            routes: List[Dict[str, Any]] = []
            for route in routes_data:
                def _get(*keys, default=None, _r=route):
                    for k in keys:
                        if isinstance(_r, dict) and k in _r:
                            return _r.get(k)
                    return default

                transformed = {
                    "id": _get("id", "Id"),
                    "model_type": _get("modelType", "ModelType", default="") or "",
                    "target_type": _get("targetType", "TargetType", default="") or "",
                    "server_id": _get("serverId", "ServerId"),
                    "server_url": _get("serverUrl", "ServerUrl"),
                    "provider_id": _get("providerId", "ProviderId"),
                    "priority": _get("priority", "Priority", default=10) or 10,
                    "is_enabled": _get("isEnabled", "IsEnabled", default=True),
                    "model_id": _get("modelId", "ModelId") or None,
                }
                if transformed.get("server_url"):
                    try:
                        from config import adjust_url_for_docker
                        transformed["server_url"] = adjust_url_for_docker(
                            transformed["server_url"], "llm"
                        )
                    except (ImportError, AttributeError):
                        pass
                routes.append(transformed)
            return routes
        except _HTTP_ERRORS as e:
            logger.warning("Error fetching model type routes: %s", e)
            return []

    async def get_seed_urls(self) -> List[str]:
        try:
            client = await self._get_client()
            response = await client.get(
                f"{self.aspnet_base_url}/api/scrapers/seed-urls"
            )
            if response.status_code != 200:
                return []
            data = response.json()
            if isinstance(data, list):
                return data
            return data.get("urls", data.get("Urls", [])) or []
        except _HTTP_ERRORS as e:
            logger.debug("Failed to fetch seed URLs: %s", e)
            return []
