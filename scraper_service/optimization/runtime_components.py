"""Runtime components extracted from production_optimizer.py.

Houses the LoadBalancer, ConnectionPool, and CacheManager — the three
Redis-backed runtime helpers ProductionOptimizer composes. Behavior is
unchanged; this split keeps both files under the 1500-LOC cap.
"""

from __future__ import annotations

import asyncio
import json
import logging
from datetime import datetime, timezone
from typing import Any, Dict, Optional

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

import httpx

from config import config
from models.enums import ServiceStatus
from transport.http_pool import HttpClientKind, get_client




# Real optimization components with Redis backing

class LoadBalancer:
    """Redis-backed load balancer for distributing requests across workers"""
    
    def __init__(self):
        self.redis_client = None
        self.worker_nodes = []
        self.current_strategy = 'round_robin'
        self.health_check_interval = 30
        self._health_check_task = None
        
    async def initialize(self):
        """Initialize load balancer with Redis backend"""
        try:
            from config.redis_client import create_async_redis
            self.redis_client = create_async_redis(
                config.get('REDIS_URL'),
                decode_responses=True
            )

            # Test Redis connection
            await self.redis_client.ping()

            # Initialize worker registry
            await self.redis_client.delete('lb:workers')
            await self.redis_client.delete('lb:worker_health')
            
            # Register local worker
            # Register local worker using configured base URL
            local_worker_url = config.get('LOCAL_WORKER_URL', config.get('ASPNET_BASE_URL'))
            await self._register_worker('local', local_worker_url, 1.0)
            
            # Start health checking
            self._health_check_task = asyncio.create_task(self._health_check_loop())
            
            logger.info("✅ Load balancer initialized with Redis backend")
            
        except Exception as e:
            logger.error(f"Failed to initialize load balancer: {e}")
            raise
    
    async def _register_worker(self, worker_id: str, endpoint: str, weight: float = 1.0):
        """Register a worker node"""
        worker_data = {
            'endpoint': endpoint,
            'weight': weight,
            'status': ServiceStatus.HEALTHY.value,
            'last_seen': datetime.now(timezone.utc).isoformat(),
            'request_count': 0,
            'error_count': 0
        }

        await self.redis_client.hset('lb:workers', worker_id, json.dumps(worker_data))
        await self.redis_client.hset('lb:worker_health', worker_id, ServiceStatus.HEALTHY.value)
        
    async def get_next_worker(self) -> Optional[str]:
        """Get next worker using load balancing strategy"""
        try:
            workers = await self.redis_client.hgetall('lb:workers')
            healthy_workers = []
            
            for worker_id, worker_data_str in workers.items():
                worker_data = json.loads(worker_data_str)
                health = await self.redis_client.hget('lb:worker_health', worker_id)
                
                if health == ServiceStatus.HEALTHY.value:
                    healthy_workers.append((worker_id, worker_data))
            
            if not healthy_workers:
                return None
                
            if self.current_strategy == 'round_robin':
                # Simple round robin
                current_index = await self.redis_client.get('lb:round_robin_index') or '0'
                index = int(current_index) % len(healthy_workers)
                await self.redis_client.set('lb:round_robin_index', str(index + 1))
                return healthy_workers[index][0]
                
            elif self.current_strategy == 'weighted':
                # Weighted random selection
                import random
                weights = [worker[1]['weight'] for worker in healthy_workers]
                selected = random.choices(healthy_workers, weights=weights)[0]
                return selected[0]
                
            return healthy_workers[0][0]  # Default to first healthy worker
            
        except Exception as e:
            logger.error(f"Failed to get next worker: {e}")
            return None
    
    async def record_request(self, worker_id: str, success: bool, response_time: float):
        """Record request statistics for load balancing decisions"""
        try:
            # Update request count
            await self.redis_client.hincrby('lb:worker_stats', f'{worker_id}:requests', 1)
            
            if not success:
                await self.redis_client.hincrby('lb:worker_stats', f'{worker_id}:errors', 1)
            
            # Update response time (exponential moving average)
            current_avg = await self.redis_client.hget('lb:worker_stats', f'{worker_id}:avg_response_time')
            if current_avg:
                new_avg = float(current_avg) * 0.9 + response_time * 0.1
            else:
                new_avg = response_time
                
            await self.redis_client.hset('lb:worker_stats', f'{worker_id}:avg_response_time', str(new_avg))
            
        except Exception as e:
            logger.debug(f"Failed to record request stats: {e}")
    
    async def _health_check_loop(self):
        """Periodic health check for workers via real HTTP requests."""

        while True:
            try:
                workers = await self.redis_client.hgetall('lb:workers')

                for worker_id, worker_data_str in workers.items():
                    worker_data = json.loads(worker_data_str)
                    endpoint = worker_data.get('endpoint', '')

                    # Perform a real HTTP health check against the worker endpoint
                    worker_health_val = ServiceStatus.UNHEALTHY.value
                    if endpoint:
                        health_url = endpoint.rstrip('/') + '/api/v1/health'
                        try:
                            client = get_client(HttpClientKind.Internal)
                            resp = await client.get(
                                health_url,
                                timeout=httpx.Timeout(
                                    connect=5.0, read=10.0, write=5.0, pool=5.0,
                                ),
                            )
                            if resp.status_code == 200:
                                worker_health_val = ServiceStatus.HEALTHY.value
                            else:
                                logger.warning(
                                    f"Worker {worker_id} health check returned HTTP {resp.status_code}"
                                )
                        except Exception as check_err:
                            logger.warning(f"Worker {worker_id} health check failed: {check_err}")
                    else:
                        logger.debug(f"Worker {worker_id} has no endpoint configured, marking unhealthy")

                    await self.redis_client.hset('lb:worker_health', worker_id, worker_health_val)

                await asyncio.sleep(self.health_check_interval)

            except Exception as e:
                logger.error(f"Health check loop error: {e}")
                await asyncio.sleep(self.health_check_interval)
    
    async def get_stats(self) -> Dict[str, Any]:
        """Get load balancer statistics"""
        try:
            workers = await self.redis_client.hgetall('lb:workers')
            stats = await self.redis_client.hgetall('lb:worker_stats')
            health = await self.redis_client.hgetall('lb:worker_health')
            
            return {
                'total_workers': len(workers),
                'healthy_workers': len([h for h in health.values() if h == ServiceStatus.HEALTHY.value]),
                'strategy': self.current_strategy,
                'worker_stats': stats,
                'worker_health': health
            }
            
        except Exception as e:
            logger.error(f"Failed to get load balancer stats: {e}")
            return {}
    
    async def cleanup(self):
        """Cleanup load balancer"""
        try:
            if self._health_check_task:
                self._health_check_task.cancel()
                
            if self.redis_client:
                await self.redis_client.close()
                
            logger.info("✅ Load balancer cleaned up")
            
        except Exception as e:
            logger.error(f"Load balancer cleanup error: {e}")


class ConnectionPool:
    """Redis-backed HTTP connection pool manager"""
    
    def __init__(self):
        self.redis_client = None
        self.pools = {}
        self.max_pool_size = 100
        self.max_connections_per_host = 20
        self.connection_timeout = 30.0
        
    async def initialize(self):
        """Initialize connection pool with Redis tracking"""
        try:
            from config.redis_client import create_async_redis
            import httpx

            self.redis_client = create_async_redis(
                config.get('REDIS_URL'),
                decode_responses=True
            )
            
            # Test Redis connection
            await self.redis_client.ping()
            
            # Initialize connection pools for different domains
            # Explicit connect/read/write/pool — connect+pool are short bound
            # by self.connection_timeout; read covers slow upstream responses.
            self.pools['default'] = httpx.AsyncClient(
                limits=httpx.Limits(
                    max_keepalive_connections=self.max_connections_per_host,
                    max_connections=self.max_pool_size
                ),
                timeout=httpx.Timeout(
                    connect=self.connection_timeout,
                    read=max(self.connection_timeout * 3, 30.0),
                    write=self.connection_timeout,
                    pool=self.connection_timeout,
                )
            )
            
            # Initialize Redis tracking
            await self.redis_client.delete('cp:connections')
            await self.redis_client.delete('cp:stats')
            
            logger.info("✅ Connection pool initialized with Redis tracking")
            
        except Exception as e:
            logger.error(f"Failed to initialize connection pool: {e}")
            raise
    
    async def get_client(self, domain: str = 'default') -> 'httpx.AsyncClient':
        """Get HTTP client for specific domain"""
        try:
            if domain not in self.pools:
                import httpx
                
                # Create domain-specific pool
                self.pools[domain] = httpx.AsyncClient(
                    limits=httpx.Limits(
                        max_keepalive_connections=self.max_connections_per_host,
                        max_connections=self.max_pool_size
                    ),
                    timeout=httpx.Timeout(
                        connect=self.connection_timeout,
                        read=max(self.connection_timeout * 3, 30.0),
                        write=self.connection_timeout,
                        pool=self.connection_timeout,
                    )
                )
                
                # Track new pool creation
                await self.redis_client.hset('cp:pools', domain, datetime.now(timezone.utc).isoformat())
            
            # Record connection request
            await self.redis_client.hincrby('cp:stats', f'{domain}:requests', 1)
            
            return self.pools[domain]
            
        except Exception as e:
            logger.error(f"Failed to get HTTP client for {domain}: {e}")
            return self.pools.get('default')
    
    async def record_response(self, domain: str, success: bool, response_time: float):
        """Record response statistics"""
        try:
            if success:
                await self.redis_client.hincrby('cp:stats', f'{domain}:success', 1)
            else:
                await self.redis_client.hincrby('cp:stats', f'{domain}:errors', 1)
            
            # Update average response time
            current_avg = await self.redis_client.hget('cp:stats', f'{domain}:avg_response_time')
            if current_avg:
                new_avg = float(current_avg) * 0.9 + response_time * 0.1
            else:
                new_avg = response_time
                
            await self.redis_client.hset('cp:stats', f'{domain}:avg_response_time', str(new_avg))
            
        except Exception as e:
            logger.debug(f"Failed to record response stats: {e}")
    
    async def get_stats(self) -> Dict[str, Any]:
        """Get connection pool statistics"""
        try:
            pools = await self.redis_client.hgetall('cp:pools')
            stats = await self.redis_client.hgetall('cp:stats')
            
            return {
                'active_pools': len(self.pools),
                'max_pool_size': self.max_pool_size,
                'max_connections_per_host': self.max_connections_per_host,
                'pool_creation_times': pools,
                'connection_stats': stats
            }
            
        except Exception as e:
            logger.error(f"Failed to get connection pool stats: {e}")
            return {}
    
    async def cleanup(self):
        """Cleanup connection pools"""
        logger.info("Cleaning up connection pools...")
        
        try:
            for domain, client in self.pools.items():
                try:
                    await client.aclose()
                    logger.debug(f"Closed connection pool for {domain}")
                except Exception as e:
                    logger.error(f"Error closing HTTP client for {domain}: {e}")
            
            self.pools.clear()
            self.pool_health.clear()
            self.last_recycled.clear()
            
            if self.redis_client:
                try:
                    await self.redis_client.close()
                except Exception as e:
                    logger.error(f"Error closing Redis client: {e}")
            
            logger.info("✅ Connection pools cleaned up")
            
        except Exception as e:
            logger.error(f"Connection pool cleanup error: {e}")


class CacheManager:
    """Redis-backed intelligent cache management system"""
    
    def __init__(self):
        self.redis_client = None
        self.cache_policies = {}
        self.default_ttl = 3600  # 1 hour
        self.max_cache_size_mb = config.get_int('MEMORY_CACHE_SIZE_MB', 500)
        
    async def initialize(self):
        """Initialize cache manager with Redis backend"""
        try:
            from config.redis_client import create_async_redis

            self.redis_client = create_async_redis(
                config.get('REDIS_URL'),
                decode_responses=False  # Keep binary for complex objects
            )
            
            # Test Redis connection
            await self.redis_client.ping()
            
            # Initialize cache policies
            self.cache_policies = {
                'url_content': {'ttl': 1800, 'max_size': 1000},  # 30 minutes
                'predictions': {'ttl': 3600, 'max_size': 5000},   # 1 hour
                'boat_specs': {'ttl': 7200, 'max_size': 2000},    # 2 hours
                'embeddings': {'ttl': 14400, 'max_size': 1000},   # 4 hours
                'patterns': {'ttl': 86400, 'max_size': 500}       # 24 hours
            }
            
            # Initialize cache statistics
            await self.redis_client.delete('cache:stats')
            for cache_type in self.cache_policies.keys():
                await self.redis_client.hset('cache:stats', f'{cache_type}:hits', '0')
                await self.redis_client.hset('cache:stats', f'{cache_type}:misses', '0')
            
            logger.info("✅ Cache manager initialized with Redis backend")
            
        except Exception as e:
            logger.error(f"Failed to initialize cache manager: {e}")
            raise
    
    async def get(self, cache_type: str, key: str) -> Optional[Any]:
        """Get value from cache"""
        try:
            cache_key = f'cache:{cache_type}:{key}'
            value = await self.redis_client.get(cache_key)

            if value is not None:
                # Cache hit
                await self.redis_client.hincrby('cache:stats', f'{cache_type}:hits', 1)

                # SECURITY: Use JSON deserialization instead of pickle
                # JSON is safe and doesn't allow arbitrary code execution
                import json
                try:
                    return json.loads(value)
                except json.JSONDecodeError:
                    # Handle legacy pickle data during migration
                    # Log warning but don't deserialize pickle for security
                    logger.warning(f"Cache value for {cache_type}:{key} is not valid JSON (possibly legacy pickle data). Returning None for security.")
                    # Invalidate the cache entry to force refresh with JSON
                    await self.redis_client.delete(cache_key)
                    return None
            else:
                # Cache miss
                await self.redis_client.hincrby('cache:stats', f'{cache_type}:misses', 1)
                return None

        except Exception as e:
            logger.debug(f"Cache get error for {cache_type}:{key}: {e}")
            await self.redis_client.hincrby('cache:stats', f'{cache_type}:misses', 1)
            return None

    async def set(self, cache_type: str, key: str, value: Any, ttl: Optional[int] = None) -> bool:
        """Set value in cache"""
        try:
            # SECURITY: Use JSON serialization instead of pickle
            # JSON is safe and prevents arbitrary code execution on deserialization
            import json

            cache_key = f'cache:{cache_type}:{key}'
            policy = self.cache_policies.get(cache_type, {'ttl': self.default_ttl})
            effective_ttl = ttl or policy['ttl']

            # Serialize value using JSON (safe serialization)
            # Note: Complex objects (datetime, custom classes) need to be converted first
            try:
                serialized_value = json.dumps(value, default=str)
            except (TypeError, ValueError) as e:
                logger.warning(f"Cache set failed for {cache_type}:{key}: Value is not JSON serializable: {e}")
                return False

            # Check cache size limit
            await self._enforce_cache_limits(cache_type)

            # Set with expiration
            success = await self.redis_client.setex(cache_key, effective_ttl, serialized_value)

            if success:
                await self.redis_client.hincrby('cache:stats', f'{cache_type}:sets', 1)
                return True
            else:
                return False

        except Exception as e:
            logger.debug(f"Cache set error for {cache_type}:{key}: {e}")
            return False
    
    async def delete(self, cache_type: str, key: str) -> bool:
        """Delete value from cache"""
        try:
            cache_key = f'cache:{cache_type}:{key}'
            result = await self.redis_client.delete(cache_key)
            
            if result > 0:
                await self.redis_client.hincrby('cache:stats', f'{cache_type}:deletes', 1)
                return True
            else:
                return False
                
        except Exception as e:
            logger.debug(f"Cache delete error for {cache_type}:{key}: {e}")
            return False
    
    async def _enforce_cache_limits(self, cache_type: str):
        """Enforce cache size limits using LRU eviction"""
        try:
            policy = self.cache_policies.get(cache_type)
            if not policy or 'max_size' not in policy:
                return
            
            pattern = f'cache:{cache_type}:*'
            keys = await self.redis_client.keys(pattern)
            
            if len(keys) >= policy['max_size']:
                # Remove oldest 10% of entries
                evict_count = max(1, len(keys) // 10)
                
                # Get keys with TTL information to identify oldest
                key_ttls = []
                for key in keys[:evict_count * 2]:  # Check more keys than we need
                    ttl = await self.redis_client.ttl(key)
                    if ttl > 0:
                        key_ttls.append((key, ttl))
                
                # Sort by TTL (oldest first) and evict
                key_ttls.sort(key=lambda x: x[1], reverse=True)
                keys_to_evict = [key for key, _ in key_ttls[:evict_count]]
                
                if keys_to_evict:
                    await self.redis_client.delete(*keys_to_evict)
                    await self.redis_client.hincrby('cache:stats', f'{cache_type}:evictions', len(keys_to_evict))
                    
        except Exception as e:
            logger.debug(f"Cache limit enforcement error: {e}")
    
    async def clear_cache(self, cache_type: Optional[str] = None) -> int:
        """Clear cache entries"""
        try:
            if cache_type:
                pattern = f'cache:{cache_type}:*'
            else:
                pattern = 'cache:*'
                
            keys = await self.redis_client.keys(pattern)
            
            if keys:
                deleted = await self.redis_client.delete(*keys)
                await self.redis_client.hincrby('cache:stats', 'manual_clears', deleted)
                return deleted
            else:
                return 0
                
        except Exception as e:
            logger.error(f"Cache clear error: {e}")
            return 0
    
    async def get_stats(self) -> Dict[str, Any]:
        """Get cache statistics"""
        try:
            stats = await self.redis_client.hgetall('cache:stats')
            
            # Calculate hit rates
            cache_stats = {}
            for cache_type in self.cache_policies.keys():
                hits = int(stats.get(f'{cache_type}:hits', 0))
                misses = int(stats.get(f'{cache_type}:misses', 0))
                total = hits + misses
                
                cache_stats[cache_type] = {
                    'hits': hits,
                    'misses': misses,
                    'hit_rate': (hits / total * 100) if total > 0 else 0,
                    'sets': int(stats.get(f'{cache_type}:sets', 0)),
                    'deletes': int(stats.get(f'{cache_type}:deletes', 0)),
                    'evictions': int(stats.get(f'{cache_type}:evictions', 0))
                }
            
            # Get Redis memory info
            memory_info = await self.redis_client.info('memory')
            
            return {
                'cache_policies': self.cache_policies,
                'cache_stats': cache_stats,
                'redis_memory_used': memory_info.get('used_memory_human', 'N/A'),
                'redis_memory_peak': memory_info.get('used_memory_peak_human', 'N/A'),
                'manual_clears': int(stats.get('manual_clears', 0))
            }
            
        except Exception as e:
            logger.error(f"Failed to get cache stats: {e}")
            return {}
    
    async def cleanup(self):
        """Cleanup cache manager"""
        try:
            if self.redis_client:
                await self.redis_client.close()
                
            logger.info("✅ Cache manager cleaned up")
            
        except Exception as e:
            logger.error(f"Cache manager cleanup error: {e}")


