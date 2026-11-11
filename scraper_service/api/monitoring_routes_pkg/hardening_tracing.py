"""Production hardening, circuit breakers, and request tracing endpoints."""

from datetime import datetime, timezone
from fastapi import HTTPException

from ._shared import router


@router.get("/production-hardening")
async def get_production_hardening_status():
    """Get production hardening status"""
    try:
        from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
        from middleware.security_headers import get_security_metrics
        from middleware.request_tracing import get_distributed_tracer
        from optimization.production_optimizer import get_production_optimizer

        hardening_status = {}

        # Circuit breaker status
        try:
            aspnet_client = get_aspnet_client()
            hardening_status['circuit_breakers'] = {
                'aspnet_client': aspnet_client.get_circuit_breaker_status() if hasattr(aspnet_client, 'get_circuit_breaker_status') else {'status': 'not_implemented'},
                'vector_service': {},  # Will be filled if available
                'flaresolverr': {}     # Will be filled if available
            }
        except Exception as e:
            hardening_status['circuit_breakers'] = {'error': str(e)}

        # Rate limiting status
        try:
            from middleware.rate_limiter import domain_rate_limiter
            hardening_status['rate_limiting'] = {
                'domain_stats': domain_rate_limiter.get_stats(),
                'status': 'active'
            }
        except Exception as e:
            hardening_status['rate_limiting'] = {'error': str(e)}

        # Security metrics
        try:
            hardening_status['security'] = {
                'metrics': get_security_metrics(),
                'headers_enabled': True,
                'input_validation_enabled': True
            }
        except Exception as e:
            hardening_status['security'] = {'error': str(e)}

        # Connection pool status
        try:
            optimizer = get_production_optimizer()
            if hasattr(optimizer, 'connection_pool'):
                pool_stats = await optimizer.connection_pool.get_stats()
                hardening_status['connection_pools'] = pool_stats
            else:
                hardening_status['connection_pools'] = {'status': 'not_available'}
        except Exception as e:
            hardening_status['connection_pools'] = {'error': str(e)}

        # Request tracing status
        try:
            tracer = get_distributed_tracer()
            hardening_status['request_tracing'] = {
                'tracer_available': tracer is not None,
                'redis_backend': hasattr(tracer, 'redis_client') and tracer.redis_client is not None,
                'status': 'active'
            }
        except Exception as e:
            hardening_status['request_tracing'] = {'error': str(e)}

        # Overall hardening score
        active_features = 0
        total_features = 5  # circuit_breakers, rate_limiting, security, connection_pools, request_tracing

        for feature, status in hardening_status.items():
            if isinstance(status, dict) and 'error' not in status:
                active_features += 1

        hardening_score = (active_features / total_features) * 100

        return {
            "success": True,
            "data": {
                "hardening_score": hardening_score,
                "active_features": active_features,
                "total_features": total_features,
                "status": "production_ready" if hardening_score >= 80 else "needs_attention",
                "features": hardening_status,
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        }

    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get production hardening status.")

@router.get("/circuit-breakers")
async def get_circuit_breaker_status():
    """Get status of all circuit breakers"""
    try:
        from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client

        circuit_breakers = {}

        # ASP.NET client circuit breaker
        try:
            aspnet_client = get_aspnet_client()
            if hasattr(aspnet_client, 'get_circuit_breaker_status'):
                circuit_breakers['aspnet_client'] = aspnet_client.get_circuit_breaker_status()
            else:
                circuit_breakers['aspnet_client'] = {'status': 'not_implemented'}
        except Exception as e:
            circuit_breakers['aspnet_client'] = {'error': str(e)}

        return {
            "success": True,
            "data": {
                "circuit_breakers": circuit_breakers,
                "timestamp": datetime.now(timezone.utc).isoformat()
            }
        }

    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get circuit breaker status.")

@router.get("/tracing/{trace_id}")
async def get_trace(trace_id: str):
    """Get trace details by trace ID"""
    try:
        from middleware.request_tracing import get_distributed_tracer

        tracer = get_distributed_tracer()
        trace_data = await tracer.get_trace(trace_id)

        if not trace_data:
            raise HTTPException(status_code=404, detail="Trace not found")

        return {
            "success": True,
            "data": trace_data
        }

    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get trace.")

@router.get("/tracing/correlation/{correlation_id}")
async def get_traces_by_correlation_id(correlation_id: str):
    """Get all traces by correlation ID"""
    try:
        from middleware.request_tracing import get_distributed_tracer

        tracer = get_distributed_tracer()
        traces = await tracer.get_trace_by_correlation_id(correlation_id)

        return {
            "success": True,
            "data": {
                "correlation_id": correlation_id,
                "traces": traces,
                "trace_count": len(traces)
            }
        }

    except Exception as e:
        raise HTTPException(status_code=500, detail="Failed to get traces.")
