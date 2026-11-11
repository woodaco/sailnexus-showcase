"""Crawl4AIEngine class — completes the public engine API used by the FastAPI layer."""

import json
import logging
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional

from config import config as _config

from .functions import (
    adaptive_crawl_site,
    analyze_website_architecture,
    cleanup_orchestrator,
    get_orchestrator,
    sailboat_discovery,
    scrape_multiple_urls,
    scrape_single_url,
)

logger = logging.getLogger(__name__)


class Crawl4AIEngine:
    """
    Complete Crawl4AI Engine implementation with full functionality.
    Provides all the methods needed by the API with real implementations.
    """

    def __init__(self, config: Optional[Dict[str, Any]] = None):
        """Initialize the Crawl4AI engine with full setup"""
        self.config = config or {}
        self.is_initialized = False
        self._orchestrator = None
        self._sessions = {}
        self._session_counter = 0

    async def initialize(self) -> bool:
        """Initialize the engine and orchestrator"""
        try:
            if not self.is_initialized:
                self._orchestrator = await get_orchestrator()
                self.is_initialized = self._orchestrator.is_initialized
                logger.info(f"Crawl4AI Engine initialized: {self.is_initialized}")
            return self.is_initialized
        except Exception as e:
            logger.error(f"Engine initialization failed: {e}")
            self.is_initialized = False
            return False

    async def _ensure_initialized(self):
        """Ensure engine is initialized before operations"""
        if not self.is_initialized:
            await self.initialize()
        if not self.is_initialized:
            raise RuntimeError("Engine failed to initialize")

    async def scrape_single(self, request: Any) -> Optional[Dict[str, Any]]:
        """Scrape a single URL with full implementation"""
        await self._ensure_initialized()

        try:
            # Extract request parameters
            url = getattr(request, 'url', '')
            if not url:
                raise ValueError("URL is required")

            # Get config parameters
            config = getattr(request, 'config', None)
            run_id = getattr(request, 'run_id', None)
            scraper_id = getattr(request, 'scraper_id', None)
            data_type = getattr(request, 'data_type', 'general').lower()
            strategy = "comprehensive"
            quality_threshold = _config.get_sailboat_threshold()  # Use config-based threshold
            enable_enrichment = True
            # Thread the wire-format anti_bot_strategy through to the
            # orchestrator's domain model via kwargs so PageNavigator
            # can pass it into AntiBotFetcher.fetch(strategy=...).
            anti_bot_strategy = getattr(request, 'anti_bot_strategy', None) or "auto"

            # Choose scraping mode based on data type
            # Use discovery for boat listings to find all listings on the website
            use_discovery = False
            discovery_mode = None

            if data_type in ['boat_discovery', 'sailboat_discovery', 'boat_listings', 'sailboat_listings']:
                use_discovery = True
                discovery_mode = 'sailboat'
                logger.info("[DISCOVERY MODE] Detected boat/sailboat data type - will use SAILBOAT DISCOVERY")
            elif 'discovery' in data_type or 'listing' in data_type or 'search' in data_type:
                use_discovery = True
                discovery_mode = 'adaptive'
                logger.info("[DISCOVERY MODE] Detected discovery/listing data type - will use ADAPTIVE DISCOVERY")

            # Use appropriate scraping mode
            if use_discovery:
                logger.info(f"Using discovery mode '{discovery_mode}' for URL: {url}")

                # For boat discovery, use sailboat discovery
                if discovery_mode == 'sailboat':
                    # Extract discovery config from request if available
                    discovery_config = getattr(request, 'discovery_config', None)
                    max_pages = 50  # Default
                    max_depth = 3   # Default

                    if discovery_config:
                        if hasattr(discovery_config, 'max_pages') and discovery_config.max_pages:
                            max_pages = discovery_config.max_pages
                        if hasattr(discovery_config, 'max_depth') and discovery_config.max_depth:
                            max_depth = discovery_config.max_depth
                        if hasattr(discovery_config, 'strategy') and discovery_config.strategy:
                            strategy = discovery_config.strategy

                    # Log discovery config being passed to sailboat_discovery
                    logger.debug(f"[ENGINE] Calling sailboat discovery: base_url={url}, max_pages={max_pages}, max_depth={max_depth}, strategy={strategy}, run_id={run_id}, scraper_id={scraper_id}")

                    result = await sailboat_discovery(
                        base_url=url,
                        max_pages=max_pages,
                        max_depth=max_depth,
                        strategy=strategy,
                        quality_threshold=quality_threshold,
                        config=config,
                        run_id=run_id,
                        scraper_id=scraper_id
                    )
                else:
                    # Use adaptive crawling for generic discovery
                    # Extract discovery config from request if available
                    discovery_config = getattr(request, 'discovery_config', None)
                    adaptive_max_pages = 50  # Default
                    adaptive_max_depth = 3   # Default

                    if discovery_config:
                        if hasattr(discovery_config, 'max_pages') and discovery_config.max_pages:
                            adaptive_max_pages = discovery_config.max_pages
                        if hasattr(discovery_config, 'max_depth') and discovery_config.max_depth:
                            adaptive_max_depth = discovery_config.max_depth

                    result = await adaptive_crawl_site(
                        base_url=url,
                        max_pages=adaptive_max_pages,
                        max_depth=adaptive_max_depth,
                        strategy=strategy,
                        quality_threshold=quality_threshold,
                        config=config
                    )
            else:
                logger.info(f"Using single URL mode for URL: {url}")
                # Call the single URL scraping function
                result = await scrape_single_url(
                    url=url,
                    strategy=strategy,
                    quality_threshold=quality_threshold,
                    enable_enrichment=enable_enrichment,
                    anti_bot_strategy=anti_bot_strategy,
                    config=config
                )

            # Convert to API response format
            try:
                from models import ScrapingResponse

                # Extract the data for JSON serialization
                extracted_data = result.get('data') if result.get('data') else result.get('results', [])

                response = ScrapingResponse(
                    success=result.get('success', False),
                    url=url,
                    extracted_content=json.dumps(extracted_data) if extracted_data else None,
                    metadata=result.get('metadata', {}),
                    error_message=result.get('errors', [None])[0] if result.get('errors') else None,
                    processing_time_ms=float(result.get('metadata', {}).get('processing_time_ms', 0))
                )

                logger.info(f"Single URL scrape completed: success={response.success}")
                return response

            except ImportError:
                # Fallback if models not available
                logger.warning("Models not available, returning raw result")
                return {
                    'success': result.get('success', False),
                    'url': url,
                    'extracted_content': json.dumps(extracted_data) if extracted_data else None,
                    'metadata': result.get('metadata', {}),
                    'error_message': result.get('errors', [None])[0] if result.get('errors') else None,
                    'processing_time_ms': float(result.get('metadata', {}).get('processing_time_ms', 0))
                }

        except Exception as e:
            logger.error(f"Single URL scraping failed: {e}")

            try:
                from models import ScrapingResponse
                return ScrapingResponse(
                    success=False,
                    url=getattr(request, 'url', ''),
                    extracted_content=None,
                    metadata={'error': str(e)},
                    error_message=str(e),
                    processing_time_ms=0
                )
            except ImportError:
                return {
                    'success': False,
                    'url': getattr(request, 'url', ''),
                    'extracted_content': None,
                    'metadata': {'error': str(e)},
                    'error_message': str(e),
                    'processing_time_ms': 0
                }

    async def scrape_batch(self, request) -> List[Any]:
        """Scrape multiple URLs with full implementation"""
        await self._ensure_initialized()

        try:
            urls = getattr(request, 'urls', [])
            if not urls:
                raise ValueError("URLs list is required")

            config = getattr(request, 'config', None)
            strategy = "comprehensive"
            quality_threshold = _config.get_sailboat_threshold()  # Use config-based threshold
            enable_deduplication = True

            logger.info(f"Starting batch scrape for {len(urls)} URLs")

            # Call the actual batch scraping function
            result = await scrape_multiple_urls(
                urls=urls,
                strategy=strategy,
                quality_threshold=quality_threshold,
                enable_deduplication=enable_deduplication,
                config=config
            )

            # Convert to list of API responses
            responses = []

            try:
                from models import ScrapingResponse

                if result.get('success') and result.get('results'):
                    for i, item in enumerate(result['results']):
                        url = item.get('url', urls[i] if i < len(urls) else '')
                        responses.append(ScrapingResponse(
                            success=True,
                            url=url,
                            extracted_content=json.dumps(item) if item else None,
                            metadata=result.get('metadata', {}),
                            error_message=None,
                            processing_time_ms=float(result.get('metadata', {}).get('processing_time_ms', 0))
                        ))
                else:
                    # Create failed responses for all URLs
                    error_msg = result.get('errors', ['Unknown error'])[0] if result.get('errors') else 'Batch processing failed'
                    for url in urls:
                        responses.append(ScrapingResponse(
                            success=False,
                            url=url,
                            extracted_content=None,
                            metadata=result.get('metadata', {}),
                            error_message=error_msg,
                            processing_time_ms=0
                        ))

            except ImportError:
                # Fallback if models not available
                if result.get('success') and result.get('results'):
                    for i, item in enumerate(result['results']):
                        url = item.get('url', urls[i] if i < len(urls) else '')
                        responses.append({
                            'success': True,
                            'url': url,
                            'extracted_content': json.dumps(item) if item else None,
                            'metadata': result.get('metadata', {}),
                            'error_message': None,
                            'processing_time_ms': float(result.get('metadata', {}).get('processing_time_ms', 0))
                        })
                else:
                    error_msg = result.get('errors', ['Unknown error'])[0] if result.get('errors') else 'Batch processing failed'
                    for url in urls:
                        responses.append({
                            'success': False,
                            'url': url,
                            'extracted_content': None,
                            'metadata': result.get('metadata', {}),
                            'error_message': error_msg,
                            'processing_time_ms': 0
                        })

            logger.info(f"Batch scrape completed: {len(responses)} responses")
            return responses

        except Exception as e:
            logger.error(f"Batch scraping failed: {e}")

            urls = getattr(request, 'urls', [])
            error_responses = []

            try:
                from models import ScrapingResponse
                for url in urls:
                    error_responses.append(ScrapingResponse(
                        success=False,
                        url=url,
                        extracted_content=None,
                        metadata={'error': str(e)},
                        error_message=str(e),
                        processing_time_ms=0
                    ))
            except ImportError:
                for url in urls:
                    error_responses.append({
                        'success': False,
                        'url': url,
                        'extracted_content': None,
                        'metadata': {'error': str(e)},
                        'error_message': str(e),
                        'processing_time_ms': 0
                    })

            return error_responses

    async def scrape_adaptive(self, request) -> Dict[str, Any]:
        """Adaptive scraping with full implementation"""
        await self._ensure_initialized()

        try:
            start_url = getattr(request, 'start_url', '')
            if not start_url:
                raise ValueError("start_url is required")

            max_pages = getattr(request, 'max_pages', 50)
            max_depth = getattr(request, 'max_depth', 3)


            logger.info(f"Starting adaptive crawl: {start_url}, max_pages={max_pages}, max_depth={max_depth}")

            # Call the actual adaptive crawling function
            result = await adaptive_crawl_site(
                base_url=start_url,
                max_pages=max_pages,
                max_depth=max_depth,
                strategy="comprehensive",
                quality_threshold=None  # Will use config value
            )

            logger.info(f"Adaptive crawl completed: success={result.get('success')}, items={result.get('total_items', 0)}")
            return result

        except Exception as e:
            logger.error(f"Adaptive scraping failed: {e}")
            return {
                'success': False,
                'error': str(e),
                'results': [],
                'total_items': 0,
                'metadata': {'error': str(e)}
            }

    async def discover_urls(self, domain: str, config: Optional[Dict[str, Any]] = None) -> List[str]:
        """URL discovery with full implementation"""
        await self._ensure_initialized()

        try:
            if not domain:
                raise ValueError("Domain is required")

            logger.info(f"Starting URL discovery for domain: {domain}")

            # Use the orchestrator's URL discovery service
            max_urls = config.get('max_urls', 50) if config else 50
            max_depth = config.get('max_depth', 2) if config else 2

            discovered_result = await self._orchestrator.url_discovery.discover_urls(
                seed_url=f"https://{domain}",
                max_urls=max_urls,
                max_depth=max_depth
            )

            # URLDiscoveryService returns a dict payload. Be defensive for older shapes.
            if isinstance(discovered_result, dict):
                urls = discovered_result.get('discovered_urls', []) or []
            elif hasattr(discovered_result, 'discovered_urls'):
                urls = getattr(discovered_result, 'discovered_urls') or []
            else:
                urls = []
            logger.info(f"URL discovery completed: found {len(urls)} URLs")

            return urls

        except Exception as e:
            logger.error(f"URL discovery failed: {e}")
            return []

    async def analyze_website(self, url: str, config=None, scraper_id: int = 0) -> Dict[str, Any]:
        """Website analysis with full implementation"""
        await self._ensure_initialized()

        try:
            if not url:
                raise ValueError("URL is required")

            logger.info(f"Starting website analysis: {url}")

            # Call the actual website analysis function
            result = await analyze_website_architecture(url)

            logger.info(f"Website analysis completed: success={result.get('success')}")
            return result

        except Exception as e:
            logger.error(f"Website analysis failed: {e}")
            return {
                'success': False,
                'error': str(e),
                'analysis': {},
                'url': url
            }

    async def create_session(self, session_id: str, config: Dict[str, Any]) -> bool:
        """Create session with full implementation"""
        await self._ensure_initialized()

        try:
            if not session_id:
                raise ValueError("Session ID is required")

            logger.info(f"Creating session: {session_id}")

            # Store session configuration
            self._sessions[session_id] = {
                'id': session_id,
                'config': config,
                'created_at': datetime.now(timezone.utc),
                'status': 'active',
                'scraper_id': config.get('scraper_id', 0),
                'target_url': config.get('target_url', '')
            }

            logger.info(f"Session created successfully: {session_id}")
            return True

        except Exception as e:
            logger.error(f"Session creation failed for {session_id}: {e}")
            return False

    async def destroy_session(self, session_id: str) -> bool:
        """Destroy session with full implementation"""
        try:
            if not session_id:
                raise ValueError("Session ID is required")

            logger.info(f"Destroying session: {session_id}")

            # Remove session from tracking
            if session_id in self._sessions:
                del self._sessions[session_id]
                logger.info(f"Session destroyed successfully: {session_id}")
                return True
            else:
                logger.warning(f"Session not found for destruction: {session_id}")
                return False

        except Exception as e:
            logger.error(f"Session destruction failed for {session_id}: {e}")
            return False

    async def close(self):
        """Cleanup on shutdown with full implementation"""
        try:
            logger.info("Closing Crawl4AI Engine")

            # Clean up all sessions
            session_count = len(self._sessions)
            if session_count > 0:
                logger.info(f"Cleaning up {session_count} active sessions")
                self._sessions.clear()

            # Cleanup orchestrator
            if self._orchestrator:
                await cleanup_orchestrator()
                self._orchestrator = None

            self.is_initialized = False
            logger.info("Crawl4AI Engine closed successfully")

        except Exception as e:
            logger.error(f"Engine cleanup failed: {e}")

    async def fetch_html(self, url: str, wait_for_selector: Optional[str] = None) -> str:
        """
        Fetch raw HTML from a URL using Crawl4AI browser automation.

        This method bypasses LLM extraction and just returns the rendered HTML.
        Useful for services that want to do their own parsing (like enrichment_service).

        Args:
        url: The URL to fetch
        wait_for_selector: Optional CSS selector to wait for before returning

        Returns:
        Raw HTML content as string

        Raises:
        RuntimeError: If fetching fails
        """
        await self._ensure_initialized()

        try:
            from crawl4ai import AsyncWebCrawler
            from utils.crawl4ai_config_factory import create_crawl4ai_config

            logger.info(f"Fetching HTML from: {url}")

            # Create minimal config for just fetching HTML
            config = create_crawl4ai_config(
                url=url,  # Required positional argument
                wait_until="networkidle",
                page_timeout=45000,
                simulate_user=True,
                magic=True,
                extraction_strategy=None,  # No extraction, just HTML
            )

            if wait_for_selector:
                config.wait_for = wait_for_selector

            async with AsyncWebCrawler() as crawler:
                result = await crawler.arun(url, config=config)

                if not result.success:
                    error_msg = getattr(result, 'error_message', 'Unknown error')
                    raise RuntimeError(f"Failed to fetch {url}: {error_msg}")

                html = getattr(result, 'html', '') or ''
                if not html:
                    raise RuntimeError(f"No HTML content returned from {url}")

                logger.info(f"Successfully fetched {len(html)} bytes of HTML from {url}")
                return html

        except Exception as e:
            logger.error(f"Failed to fetch HTML from {url}: {e}")
            raise RuntimeError(f"HTML fetch failed: {e}")

    def get_session_count(self) -> int:
        """Get count of active sessions"""
        return len(self._sessions)

    def get_session_info(self, session_id: str) -> Optional[Dict[str, Any]]:
        """Get session information"""
        return self._sessions.get(session_id)


# Global engine instance
_engine_instance = None


def get_crawl4ai_engine() -> Crawl4AIEngine:
    """Get singleton crawl4ai engine instance"""
    global _engine_instance

    if _engine_instance is None:
        _engine_instance = Crawl4AIEngine()

    return _engine_instance
