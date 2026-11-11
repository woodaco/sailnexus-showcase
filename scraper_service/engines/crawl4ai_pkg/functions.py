"""Module-level scrape functions + orchestrator singleton accessor."""

import asyncio
import logging
import os
import sys
from datetime import datetime, timezone
from typing import Any, Dict, List, Union

# Set up Windows-safe encoding
if sys.platform.startswith('win'):
    os.environ['PYTHONIOENCODING'] = 'utf-8'
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(encoding='utf-8', errors='ignore')
    if hasattr(sys.stderr, 'reconfigure'):
        sys.stderr.reconfigure(encoding='utf-8', errors='ignore')

logger = logging.getLogger(__name__)

# Import config for centralized threshold values (use global singleton)
from config import config as _config

# Import the orchestrator
from ..scraping_orchestrator import (
    ScrapingOrchestrator,
    ScrapingRequest,
    ScrapingMode,
)

# Global orchestrator instance for singleton behavior
_orchestrator_instance = None
_orchestrator_lock = asyncio.Lock()


async def get_orchestrator() -> ScrapingOrchestrator:
    """Get singleton orchestrator instance.

    Thread-safe via asyncio.Lock to prevent race conditions when multiple
    concurrent scrape requests arrive before the orchestrator is initialized.
    If initialization fails, the instance is discarded so the next call
    can retry from scratch rather than returning a broken orchestrator.
    """
    global _orchestrator_instance

    if _orchestrator_instance is not None:
        return _orchestrator_instance

    async with _orchestrator_lock:
        # Double-check after acquiring lock (another coroutine may have initialized it)
        if _orchestrator_instance is not None:
            return _orchestrator_instance

        orchestrator = ScrapingOrchestrator()
        try:
            await orchestrator.initialize()
        except Exception as e:
            logger.error(f"Orchestrator initialization failed: {e}", exc_info=True)
            # Don't cache a failed orchestrator — let the next call retry
            raise
        _orchestrator_instance = orchestrator
        return _orchestrator_instance


async def cleanup_orchestrator():
    """Cleanup orchestrator instance"""
    global _orchestrator_instance

    if _orchestrator_instance:
        await _orchestrator_instance.shutdown()
        _orchestrator_instance = None


# Backward compatibility functions that match the old engine API

async def scrape_single_url(
    url: str,
    strategy: str = "comprehensive",
    quality_threshold: float = None,  # Will use config value if not specified
    enable_enrichment: bool = True,
    anti_bot_strategy: str = "auto",
    **kwargs
) -> Dict[str, Any]:
    """
    Scrape a single URL with full intelligence pipeline.
    Maintains backward compatibility with the old engine.
    """
    try:
        # Use config threshold if not specified
        if quality_threshold is None:
            quality_threshold = _config.get_sailboat_threshold()

        logger.info(f"Scraping single URL with new engine: {url}")

        orchestrator = await get_orchestrator()

        # Map old strategy to new enum
        strategy_map = {
            "fast": "fast",
            "comprehensive": "comprehensive",
            "stealth": "stealth",
            "quality": "quality_focused"
        }

        request = ScrapingRequest(
            urls=url,
            mode=ScrapingMode.SINGLE_URL,
            strategy=strategy_map.get(strategy, "comprehensive"),
            quality_threshold=quality_threshold,
            enable_enrichment=enable_enrichment,
            enable_deduplication=False,
            enable_semantic_analysis=True,
            anti_bot_strategy=anti_bot_strategy,
            custom_config=kwargs
        )

        result = await orchestrator.scrape(request)

        # Return in old format
        return {
            'success': result.success,
            'data': result.extracted_data[0] if result.extracted_data else None,
            'results': result.extracted_data,
            'metadata': {
                **result.metadata,
                'quality_score': result.quality_scores.get('avg_quality_score', 0),
                'validation_score': result.quality_scores.get('avg_validation_score', 0),
                'processing_time_ms': result.processing_time_ms,
                'engine_version': 'intelligent_orchestrator_v1.0'
            },
            'errors': result.errors,
            'warnings': result.warnings,
            'quality_assessment': result.quality_scores
        }

    except Exception as e:
        logger.error(f"Single URL scraping failed: {e}")
        return {
            'success': False,
            'data': None,
            'results': [],
            'metadata': {'error': str(e)},
            'errors': [str(e)],
            'warnings': [],
            'quality_assessment': {}
        }


async def scrape_multiple_urls(
    urls: List[str],
    strategy: str = "comprehensive",
    max_concurrent: int = None,  # Will use config value if not specified
    quality_threshold: float = None,  # Will use config value if not specified
    enable_deduplication: bool = True,
    **kwargs
) -> Dict[str, Any]:
    """
    Scrape multiple URLs efficiently with pattern reuse.
    Maintains backward compatibility with the old engine.
    """
    try:
        # Use config values if not specified
        if quality_threshold is None:
            quality_threshold = _config.get_sailboat_threshold()

        if max_concurrent is None:
            max_concurrent = _config.get_int('MAX_CONCURRENT_REQUESTS', 5)

        logger.info(f"Scraping {len(urls)} URLs with new engine")

        orchestrator = await get_orchestrator()

        strategy_map = {
            "fast": "fast",
            "comprehensive": "comprehensive",
            "stealth": "stealth",
            "quality": "quality_focused"
        }

        request = ScrapingRequest(
            urls=urls,
            mode=ScrapingMode.BATCH_URLS,
            strategy=strategy_map.get(strategy, "comprehensive"),
            quality_threshold=quality_threshold,
            enable_deduplication=enable_deduplication,
            enable_enrichment=True,
            enable_semantic_analysis=True,
            custom_config={**kwargs, 'max_concurrent': max_concurrent}
        )

        result = await orchestrator.scrape(request)

        return {
            'success': result.success,
            'results': result.extracted_data,
            'total_items': len(result.extracted_data),
            'metadata': {
                **result.metadata,
                'avg_quality_score': result.quality_scores.get('avg_quality_score', 0),
                'processing_time_ms': result.processing_time_ms,
                'urls_processed': len(urls),
                'engine_version': 'intelligent_orchestrator_v1.0'
            },
            'errors': result.errors,
            'warnings': result.warnings,
            'quality_summary': result.quality_scores,
            'deduplication_stats': {
                'enabled': enable_deduplication,
                'original_count': len(urls),
                'final_count': len(result.extracted_data)
            }
        }

    except Exception as e:
        logger.error(f"Multiple URL scraping failed: {e}")
        return {
            'success': False,
            'results': [],
            'total_items': 0,
            'metadata': {'error': str(e)},
            'errors': [str(e)],
            'warnings': [],
            'quality_summary': {},
            'deduplication_stats': {}
        }


async def adaptive_crawl_site(
    base_url: str,
    max_pages: int = None,  # Will use config value if not specified
    max_depth: int = None,  # Will use config value if not specified
    strategy: str = "comprehensive",
    quality_threshold: float = None,  # Will use config value if not specified
    **kwargs
) -> Dict[str, Any]:
    """
    Perform adaptive crawling with intelligent URL discovery.
    This is the main function that replaces the old adaptive crawling.
    """
    try:
        # Use config values if not specified
        if quality_threshold is None:
            quality_threshold = _config.get_sailboat_threshold()

        if max_pages is None:
            max_pages = _config.get_int('MAX_PAGES_PER_SCRAPER', 50)

        if max_depth is None:
            max_depth = _config.get_int('MAX_DEPTH', 3)

        logger.info(f"Starting adaptive crawl of {base_url} with new engine")

        orchestrator = await get_orchestrator()

        strategy_map = {
            "fast": "fast",
            "comprehensive": "comprehensive",
            "stealth": "stealth",
            "quality": "quality_focused"
        }

        request = ScrapingRequest(
            urls=base_url,
            mode=ScrapingMode.ADAPTIVE_DISCOVERY,
            strategy=strategy_map.get(strategy, "comprehensive"),
            max_pages=max_pages,
            max_depth=max_depth,
            quality_threshold=quality_threshold,
            enable_deduplication=True,
            enable_enrichment=True,
            enable_semantic_analysis=True,
            custom_config=kwargs
        )

        result = await orchestrator.scrape(request)

        # Return result in old format
        return {
            'success': result.success,
            'results': result.extracted_data,
            'total_items': len(result.extracted_data),
            'metadata': {
                **result.metadata,
                'base_url': base_url,
                'pages_discovered': result.metadata.get('urls_discovered', 0),
                'pages_scraped': result.metadata.get('pages_scraped', 0),
                'avg_quality_score': result.quality_scores.get('avg_quality_score', 0),
                'high_quality_items': result.quality_scores.get('high_quality_items', 0),
                'processing_time_ms': result.processing_time_ms,
                'crawl_depth_achieved': max_depth,
                'engine_version': 'intelligent_orchestrator_v1.0'
            },
            'quality_summary': result.quality_scores,
            'discovery_stats': {
                'urls_discovered': result.metadata.get('urls_discovered', 0),
                'pages_scraped': result.metadata.get('pages_scraped', 0),
                'max_pages_limit': max_pages,
                'quality_threshold': quality_threshold
            },
            'errors': result.errors,
            'warnings': result.warnings,
            'performance_metrics': result.performance_metrics
        }

    except Exception as e:
        logger.error(f"Adaptive crawling failed: {e}")
        return {
            'success': False,
            'results': [],
            'total_items': 0,
            'metadata': {'base_url': base_url, 'error': str(e)},
            'quality_summary': {},
            'discovery_stats': {},
            'errors': [str(e)],
            'warnings': [],
            'performance_metrics': {}
        }


async def deep_crawl_site(
    base_url: str,
    max_pages: int = None,  # Will use config value if not specified
    max_depth: int = None,  # Will use config value if not specified
    strategy: str = "comprehensive",
    **kwargs
) -> Dict[str, Any]:
    """
    Perform deep crawling with site coverage.
    Replaces the old deep crawling functionality.
    """
    try:
        # Use config values if not specified, with multipliers for deep crawl
        if max_pages is None:
            max_pages = _config.get_int('MAX_PAGES_PER_SCRAPER', 50) * 2  # Double for deep crawl

        if max_depth is None:
            max_depth = _config.get_int('MAX_DEPTH', 3) + 2  # +2 for deep crawl

        logger.info(f"Starting deep crawl of {base_url} with new engine")

        orchestrator = await get_orchestrator()

        strategy_map = {
            "fast": "fast",
            "comprehensive": "comprehensive",
            "stealth": "stealth",
            "quality": "quality_focused"
        }

        request = ScrapingRequest(
            urls=base_url,
            mode=ScrapingMode.DEEP_CRAWL,
            strategy=strategy_map.get(strategy, "comprehensive"),
            max_pages=max_pages,
            max_depth=max_depth,
            quality_threshold=_config.get_general_threshold() * 0.7,  # Lower threshold for deep crawl (70% of general)
            enable_deduplication=True,
            enable_enrichment=True,
            enable_semantic_analysis=True,
            custom_config=kwargs
        )

        result = await orchestrator.scrape(request)

        return {
            'success': result.success,
            'results': result.extracted_data,
            'total_items': len(result.extracted_data),
            'metadata': {
                **result.metadata,
                'crawl_type': 'deep_crawl',
                'max_pages': max_pages,
                'max_depth': max_depth,
                'processing_time_ms': result.processing_time_ms,
                'engine_version': 'intelligent_orchestrator_v1.0'
            },
            'coverage_stats': {
                'pages_analyzed': result.metadata.get('pages_scraped', 0),
                'depth_achieved': max_depth,
                'quality_items': result.quality_scores.get('high_quality_items', 0)
            },
            'errors': result.errors,
            'warnings': result.warnings
        }

    except Exception as e:
        logger.error(f"Deep crawling failed: {e}")
        return {
            'success': False,
            'results': [],
            'total_items': 0,
            'metadata': {'base_url': base_url, 'error': str(e)},
            'coverage_stats': {},
            'errors': [str(e)],
            'warnings': []
        }


async def sailboat_discovery(
    base_url: str,
    max_pages: int = None,  # Will use config value if not specified
    max_depth: int = None,  # Will use config value if not specified
    strategy: str = "comprehensive",
    quality_threshold: float = None,  # Will use config value if not specified
    **kwargs
) -> Dict[str, Any]:
    """
    sailboat listing discovery and scraping.
    Uses the new SAILBOAT_DISCOVERY mode with intelligent URL discovery.
    """
    try:
        # Use config values if not specified
        if quality_threshold is None:
            quality_threshold = _config.get_sailboat_threshold()

        if max_pages is None:
            max_pages = _config.get_int('MAX_PAGES_PER_SCRAPER', 50) * 2  # Double for comprehensive discovery

        if max_depth is None:
            max_depth = _config.get_int('MAX_DEPTH', 3) + 1  # +1 for comprehensive discovery

        logger.info(f"Starting comprehensive sailboat discovery of {base_url} with new engine")

        # Log config received by sailboat_discovery
        logger.debug(f"[SAILBOAT_FUNC] Received config: base_url={base_url}, max_pages={max_pages}, max_depth={max_depth}, strategy={strategy}, quality_threshold={quality_threshold}, run_id={kwargs.get('run_id')}, scraper_id={kwargs.get('scraper_id')}")

        orchestrator = await get_orchestrator()

        strategy_map = {
            "fast": "fast",
            "comprehensive": "comprehensive",
            "stealth": "stealth",
            "quality": "quality_focused"
        }

        # Log ScrapingRequest being created
        logger.debug(f"[SAILBOAT_FUNC] Creating ScrapingRequest: mode=SAILBOAT_DISCOVERY, max_pages={max_pages}, max_depth={max_depth}, run_id={kwargs.get('run_id')}, scraper_id={kwargs.get('scraper_id')}")

        request = ScrapingRequest(
            urls=base_url,
            mode=ScrapingMode.SAILBOAT_DISCOVERY,
            strategy=strategy_map.get(strategy, "comprehensive"),
            max_pages=max_pages,
            max_depth=max_depth,
            quality_threshold=quality_threshold,
            enable_deduplication=True,
            enable_enrichment=True,
            enable_semantic_analysis=True,
            custom_config=kwargs,
            run_id=kwargs.get('run_id'),
            scraper_id=kwargs.get('scraper_id')
        )

        result = await orchestrator.scrape(request)

        # Return result in backward-compatible format
        return {
            'success': result.success,
            'results': result.extracted_data,
            'total_items': len(result.extracted_data),
            'metadata': {
                **result.metadata,
                'base_url': base_url,
                'discovery_type': 'comprehensive_sailboat_discovery',
                'sailboat_focused': True,
                'discovery_stats': result.metadata.get('discovery_stats', {}),
                'avg_quality_score': result.quality_scores.get('avg_quality_score', 0),
                'sailboat_listings_found': len(result.extracted_data),
                'processing_time_ms': result.processing_time_ms,
                'engine_version': 'intelligent_orchestrator_sailboat_v1.0'
            },
            'discovery_stats': result.metadata.get('discovery_stats', {}),
            'sailboat_quality': {
                'avg_sailboat_confidence': result.quality_scores.get('avg_sailboat_confidence', 0),
                'sailboat_completeness': result.quality_scores.get('sailboat_completeness', 0),
                'high_quality_items': result.quality_scores.get('high_quality_items', 0)
            },
            'quality_summary': result.quality_scores,
            'errors': result.errors,
            'warnings': result.warnings,
            'performance_metrics': result.performance_metrics
        }

    except Exception as e:
        logger.error(f"Sailboat discovery failed: {e}")
        return {
            'success': False,
            'results': [],
            'total_items': 0,
            'metadata': {
                'base_url': base_url,
                'discovery_type': 'comprehensive_sailboat_discovery',
                'error': str(e)
            },
            'discovery_stats': {},
            'sailboat_quality': {},
            'quality_summary': {},
            'errors': [str(e)],
            'warnings': [],
            'performance_metrics': {}
        }


async def get_engine_status() -> Dict[str, Any]:
    """Get engine status"""
    try:
        if _orchestrator_instance:
            return await _orchestrator_instance.get_orchestrator_status()
        else:
            return {
                'status': 'not_initialized',
                'message': 'Orchestrator not yet initialized'
            }
    except Exception as e:
        return {
            'status': 'error',
            'error': str(e)
        }


async def analyze_website_architecture(url: str) -> Dict[str, Any]:
    """
    Analyze website architecture using the new site analyzer.
    Replaces the old site analysis functionality.
    """
    try:
        orchestrator = await get_orchestrator()
        analysis = await orchestrator.site_analyzer.analyze_site(url)

        return {
            'success': True,
            'analysis': analysis,
            'url': url,
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"Website architecture analysis failed: {e}")
        return {
            'success': False,
            'analysis': {},
            'url': url,
            'error': str(e)
        }


# Main interface function that maintains full backward compatibility
async def crawl_website(
    urls: Union[str, List[str]],
    mode: str = "adaptive",
    strategy: str = "comprehensive",
    max_pages: int = 50,
    max_depth: int = 3,
    quality_threshold: float = None,  # Will use config value if not specified
    enable_deduplication: bool = True,
    enable_enrichment: bool = True,
    **kwargs
) -> Dict[str, Any]:
    """
    Main crawling function that replaces the old engine interface.
    Automatically determines the best approach based on inputs.
    """
    try:
        # Use config threshold if not specified
        if quality_threshold is None:
            quality_threshold = _config.get_sailboat_threshold()

        # Handle string URLs
        if isinstance(urls, str):
            if mode == "single" or max_pages == 1:
                return await scrape_single_url(
                    urls, strategy, quality_threshold, enable_enrichment, **kwargs
                )
            elif mode == "adaptive":
                return await adaptive_crawl_site(
                    urls, max_pages, max_depth, strategy, quality_threshold, **kwargs
                )
            elif mode == "deep":
                return await deep_crawl_site(
                    urls, max_pages, max_depth, strategy, **kwargs
                )
            elif mode == "sailboat":
                return await sailboat_discovery(
                    urls, max_pages, max_depth, strategy, quality_threshold, **kwargs
                )
            else:
                # Default to adaptive for single URL
                return await adaptive_crawl_site(
                    urls, max_pages, max_depth, strategy, quality_threshold, **kwargs
                )

        # Handle list of URLs
        else:
            return await scrape_multiple_urls(
                urls, strategy, 5, quality_threshold, enable_deduplication, **kwargs
            )

    except Exception as e:
        logger.error(f"Website crawling failed: {e}")
        return {
            'success': False,
            'results': [],
            'metadata': {'error': str(e)},
            'errors': [str(e)],
            'warnings': []
        }
