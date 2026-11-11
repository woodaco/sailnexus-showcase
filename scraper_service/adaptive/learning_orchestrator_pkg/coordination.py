"""High-level coordination: cross-component learning, discovery wiring, backend callback."""
from __future__ import annotations

import logging
from datetime import datetime, timezone
from typing import Any, Dict, List
from urllib.parse import urlparse

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from constants.callback_endpoints import CallbackEndpoints


class _CoordinationMixin:
    async def coordinate_adaptive_learning(
        self,
        extraction_result: Dict[str, Any],
        url: str,
        content: str = "",
        instruction: str = "",
        metadata: Dict[str, Any] = None
    ) -> bool:
        """Coordinate adaptive learning across all components after a successful extraction."""
        try:
            if not extraction_result.get('success', False):
                return False

            logger.info(f"🧠 Coordinating adaptive learning for {url}")

            # 1. Pattern Learning
            if self.pattern_learning:
                await self.pattern_learning.learn_from_extraction(
                    url=url,
                    content=content,
                    instruction=instruction,
                    extraction_result=extraction_result,
                    extraction_metadata=metadata or {}
                )

            # 2. Update crawling strategy performance
            if self.crawling_strategy:
                strategy_used = metadata.get('strategy_used') if metadata else None
                if strategy_used:
                    self.crawling_strategy._update_strategy_performance(
                        strategy_used,
                        {'success': True, 'performance': metadata}
                    )

            # 3. Update URL discovery patterns
            if self.url_discovery:
                extracted_items = extraction_result.get('extracted_items', [])
                for item in extracted_items:
                    if isinstance(item, dict) and item.get('source_url'):
                        await self.url_discovery._learn_url_success_patterns(
                            item['source_url'],
                            extraction_result.get('extraction_quality', 0.7)
                        )

            # 4. Update semantic knowledge graph
            if self.knowledge_graph:
                extracted_items = extraction_result.get('extracted_items', [])
                for item in extracted_items:
                    if self._is_boat_listing(item):
                        await self.knowledge_graph.add_boat_entity(item, url)

            # 5. Send adaptive learning results to ASP.NET backend
            await self._send_learning_update_to_backend(extraction_result, url, metadata)

            # 6. Update global metrics
            self.global_metrics.successful_adaptations += 1
            self.performance_metrics['successful_adaptations'] += 1

            logger.info(f"✅ Adaptive learning coordination completed for {url}")
            return True

        except Exception as e:
            logger.error(f"Failed to coordinate adaptive learning for {url}: {e}")
            return False

    async def coordinate_discovery(
        self,
        target_url: str,
        extraction_config: Dict[str, Any] = None,
        use_adaptive_strategy: bool = True
    ) -> Dict[str, Any]:
        """Coordinate discovery using existing components."""
        try:
            logger.info(f"🎯 Starting intelligent discovery for {target_url}")

            site_analysis = None
            if self.site_analyzer:
                site_analysis = await self.site_analyzer.analyze_site_deep(target_url)

            strategy_selection = None
            if self.crawling_strategy and site_analysis:
                strategy_selection = await self.crawling_strategy.select_optimal_strategy(
                    target_url, site_analysis
                )

            discovered_urls: List[str] = []
            if self.url_discovery:
                discovery_result = await self.url_discovery.discover_urls(
                    target_url,
                    content_type='sailboat_listing',
                    max_urls=self.discovery_batch_size,
                    use_adaptive_patterns=use_adaptive_strategy
                )

                if isinstance(discovery_result, dict):
                    discovered_urls = discovery_result.get('discovered_urls', []) or []
                elif isinstance(discovery_result, list):
                    discovered_urls = discovery_result
                else:
                    discovered_urls = []

            unique_urls = discovered_urls
            if self.similarity_engine and len(discovered_urls) > 1:
                unique_urls = await self.similarity_engine.filter_duplicate_urls(discovered_urls)
                duplicates_filtered = len(discovered_urls) - len(unique_urls)
                logger.info(f"🔍 Filtered {duplicates_filtered} duplicate URLs")

            self.global_metrics.total_sites_analyzed += 1
            domain = urlparse(target_url).netloc
            self.discovered_domains.add(domain)

            discovery_result = {
                'target_url': target_url,
                'site_analysis': site_analysis,
                'strategy_selection': strategy_selection,
                'discovered_urls': unique_urls,
                'total_discovered': len(unique_urls),
                'duplicates_filtered': len(discovered_urls) - len(unique_urls) if discovered_urls else 0,
                'adaptive_patterns_used': use_adaptive_strategy
            }

            logger.info(f"✅ Intelligent discovery completed: {len(unique_urls)} unique URLs found")
            return discovery_result

        except Exception as e:
            logger.error(f"Intelligent discovery failed for {target_url}: {e}")
            return {'error': str(e), 'target_url': target_url}

    async def _send_learning_update_to_backend(
        self,
        extraction_result: Dict[str, Any],
        url: str,
        metadata: Dict[str, Any] = None
    ):
        """Send adaptive learning updates to ASP.NET backend using AspNetHttpClient."""
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client

            learning_data = {
                'url': url,
                'extraction_quality': extraction_result.get('extraction_quality', 0.0),
                'success': extraction_result.get('success', False),
                'total_items': len(extraction_result.get('extracted_items', [])),
                'domain': urlparse(url).netloc,
                'timestamp': datetime.now(timezone.utc).isoformat(),
                'adaptive_improvements': {
                    'strategy_used': metadata.get('strategy_used') if metadata else None,
                    'pattern_learning_applied': True,
                    'quality_threshold_used': metadata.get('quality_threshold') if metadata else None
                }
            }

            aspnet_client = get_aspnet_http_client()
            client = await aspnet_client._get_client()

            callback_url = f"{aspnet_client.aspnet_base_url}{CallbackEndpoints.ADAPTIVE_LEARNING}"
            response = await client.post(
                callback_url,
                json=learning_data,
                timeout=30.0
            )

            if response.status_code == 200:
                logger.debug(f"Learning update sent to backend for {url}")
            else:
                logger.warning(
                    f"Backend learning update failed: {response.status_code}",
                    extra={'url': url, 'status_code': response.status_code}
                )

        except Exception as e:
            logger.debug(f"Failed to send learning update to backend: {e}")

    def _is_boat_listing(self, item: Dict[str, Any]) -> bool:
        """Check if item is a boat listing"""
        if not isinstance(item, dict):
            return False

        boat_indicators = ['price', 'make', 'model', 'year', 'length']
        return sum(1 for field in boat_indicators if field in item) >= 3

    async def _get_default_sailboat_seed_urls(self) -> List[str]:
        """Get seed URLs for sailboat discovery."""
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client

            aspnet_client = get_aspnet_http_client()
            seed_urls = await aspnet_client.get_seed_urls()
            if seed_urls:
                logger.info(f"Using {len(seed_urls)} seed URLs from database")
                return seed_urls
        except Exception as e:
            logger.debug(f"Failed to get seed URLs from database: {e}")

        logger.info("Using default seed URLs (database not available or empty)")
        return [
            'https://www.yachtworld.com/boats-for-sale/',
            'https://www.boats.com/boats-for-sale/',
            'https://www.sailboatlistings.com/',
            'https://www.boattrader.com/boats/type-sail/',
            'https://www.sailboatdata.com/',
            'https://www.theyachtmarket.com/boats-for-sale/sail/',
            'https://www.rightboat.com/boats-for-sale/sailing-boats',
            'https://www.boat24.com/en/sailingboats/',
            'https://www.apolloduck.com/sailing-boats-for-sale',
            'https://www.bandofboats.com/en/sailboats-for-sale'
        ]
