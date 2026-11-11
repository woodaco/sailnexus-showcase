"""Init, top-level analyze_site / analyze_site_deep / analyze_website_structure, fetch, profile mgmt."""
from __future__ import annotations

import re
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
class _AnalyzerBase:
    def __init__(self, vector_service=None, llm_processor=None):
        self.vector_service = vector_service
        self.llm_processor = llm_processor
        self.site_profiles = {}
        self.analysis_cache = {}

    async def analyze_site_deep(
        self,
        base_url: str,
        sample_urls: List[str] = None,
        crawl_result=None
    ) -> Dict[str, Any]:
        """Perform deep site analysis"""
        try:
            logger.info(f"Starting deep analysis of site: {base_url}")

            site_domain = urlparse(base_url).netloc

            cache_key = f"site_analysis_{site_domain}"
            if cache_key in self.analysis_cache:
                cached_result = self.analysis_cache[cache_key]
                cache_age = datetime.now(timezone.utc) - datetime.fromisoformat(cached_result['analyzed_at'])
                if cache_age.total_seconds() < 3600:
                    logger.info("Using cached site analysis")
                    return cached_result

            analysis_result = {
                'base_url': base_url,
                'domain': site_domain,
                'analyzed_at': datetime.now(timezone.utc).isoformat(),
                'site_structure': {},
                'navigation_analysis': {},
                'content_patterns': {},
                'crawling_strategy': {},
                'technical_analysis': {},
                'performance_characteristics': {},
                'recommended_settings': {}
            }

            structure_analysis = await self._analyze_site_structure(base_url, sample_urls, crawl_result)
            analysis_result['site_structure'] = structure_analysis

            nav_analysis = await self._analyze_navigation_patterns(base_url, sample_urls, crawl_result)
            analysis_result['navigation_analysis'] = nav_analysis

            content_patterns = await self._identify_content_patterns(base_url, sample_urls, crawl_result)
            analysis_result['content_patterns'] = content_patterns

            crawling_strategy = await self._determine_crawling_strategy(analysis_result)
            analysis_result['crawling_strategy'] = crawling_strategy

            technical_analysis = await self._perform_technical_analysis(base_url, crawl_result)
            analysis_result['technical_analysis'] = technical_analysis

            performance_analysis = await self._analyze_performance_characteristics(base_url, crawl_result)
            analysis_result['performance_characteristics'] = performance_analysis

            recommended_settings = self._generate_recommended_settings(analysis_result)
            analysis_result['recommended_settings'] = recommended_settings

            self.analysis_cache[cache_key] = analysis_result
            self.site_profiles[site_domain] = analysis_result

            logger.info(f"Site analysis completed for {site_domain}")
            return analysis_result

        except Exception as e:
            logger.error(f"Failed to analyze site {base_url}: {e}")
            return {'error': str(e), 'base_url': base_url}

    async def analyze_site(self, url: str) -> Dict[str, Any]:
        """Analyze a website and return site analysis."""
        try:
            logger.info(f"Analyzing site: {url}")

            domain = urlparse(url).netloc
            if domain in self.analysis_cache:
                logger.debug(f"Returning cached analysis for {domain}")
                return self.analysis_cache[domain]

            crawl_result = await self._lightweight_fetch(url)

            analysis_result = await self.analyze_website_structure(url, crawl_result=crawl_result)

            self.analysis_cache[domain] = analysis_result

            if domain not in self.site_profiles:
                self.site_profiles[domain] = {}

            self.site_profiles[domain].update({
                'last_analyzed': datetime.now(timezone.utc).isoformat(),
                'analysis_result': analysis_result
            })

            logger.info(f"Site analysis completed for {domain}")
            return analysis_result

        except Exception as e:
            logger.error(f"Failed to analyze site {url}: {e}")
            return {
                'error': str(e),
                'url': url,
                'analyzed_at': datetime.now(timezone.utc).isoformat(),
                'site_structure': {},
                'navigation_analysis': {},
                'content_patterns': {},
                'crawling_strategy': {'primary_strategy': 'adaptive'},
                'technical_analysis': {},
                'performance_characteristics': {},
                'recommended_settings': {}
            }

    async def _lightweight_fetch(self, url: str):
        """Fetch a page to provide real HTML content for site analysis."""
        try:
            import httpx
            from transport.http_pool import HttpClientKind, get_client
            headers = {
                'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36'
            }
            session = get_client(HttpClientKind.Discovery)
            response = await session.get(
                url,
                headers=headers,
                timeout=httpx.Timeout(connect=5.0, read=15.0, write=10.0, pool=5.0),
            )
            if response.status_code != 200:
                logger.warning(f"Site analysis fetch got status {response.status_code} for {url}")
                return None
            html = response.text

            links = re.findall(r'href=["\']([^"\']+)["\']', html)

            class _LightweightCrawlResult:
                def __init__(self, html_content, found_links):
                    self.cleaned_html = html_content
                    self.markdown = None
                    self.links = found_links

            return _LightweightCrawlResult(html, links)
        except Exception as e:
            logger.warning(f"Lightweight fetch failed for {url}: {e}")
            return None

    async def analyze_website_structure(
        self,
        base_url: str,
        sample_urls: List[str] = None,
        crawl_result=None
    ) -> Dict[str, Any]:
        """Website structure analysis."""
        try:
            site_domain = urlparse(base_url).netloc
            logger.info(f"Analyzing website structure for {site_domain}")

            cache_key = f"site_analysis_{site_domain}"
            if cache_key in self.analysis_cache:
                cached_result = self.analysis_cache[cache_key]
                cache_age = datetime.now(timezone.utc) - datetime.fromisoformat(cached_result['analyzed_at'])
                if cache_age.total_seconds() < 3600:
                    logger.info("Using cached site analysis")
                    return cached_result

            analysis_result = {
                'base_url': base_url,
                'domain': site_domain,
                'analyzed_at': datetime.now(timezone.utc).isoformat(),
                'site_structure': {},
                'navigation_analysis': {},
                'content_patterns': {},
                'crawling_strategy': {},
                'technical_analysis': {},
                'performance_characteristics': {},
                'recommended_settings': {}
            }

            structure_analysis = await self._analyze_site_structure(base_url, sample_urls, crawl_result)
            analysis_result['site_structure'] = structure_analysis

            nav_analysis = await self._analyze_navigation_patterns(base_url, sample_urls, crawl_result)
            analysis_result['navigation_analysis'] = nav_analysis

            content_patterns = await self._identify_content_patterns(base_url, sample_urls, crawl_result)
            analysis_result['content_patterns'] = content_patterns

            crawling_strategy = await self._determine_crawling_strategy(analysis_result)
            analysis_result['crawling_strategy'] = crawling_strategy

            technical_analysis = await self._perform_technical_analysis(base_url, crawl_result)
            analysis_result['technical_analysis'] = technical_analysis

            performance_analysis = await self._analyze_performance_characteristics(base_url, crawl_result)
            analysis_result['performance_characteristics'] = performance_analysis

            recommended_settings = self._generate_recommended_settings(analysis_result)
            analysis_result['recommended_settings'] = recommended_settings

            self.analysis_cache[cache_key] = analysis_result

            logger.info(f"Website structure analysis completed for {site_domain}")
            return analysis_result

        except Exception as e:
            logger.error(f"Failed to analyze website structure for {base_url}: {e}")
            return {
                'error': str(e),
                'base_url': base_url,
                'domain': urlparse(base_url).netloc,
                'analyzed_at': datetime.now(timezone.utc).isoformat(),
                'site_structure': {},
                'navigation_analysis': {},
                'content_patterns': {},
                'crawling_strategy': {'primary_strategy': 'adaptive'},
                'technical_analysis': {},
                'performance_characteristics': {},
                'recommended_settings': {}
            }

    def get_site_profile(self, domain: str) -> Optional[Dict[str, Any]]:
        return self.site_profiles.get(domain)

    def update_site_profile(self, domain: str, profile_updates: Dict[str, Any]):
        try:
            if domain in self.site_profiles:
                self.site_profiles[domain].update(profile_updates)
                self.site_profiles[domain]['last_updated'] = datetime.now(timezone.utc).isoformat()
                logger.info(f"Updated site profile for {domain}")
            else:
                logger.warning(f"No existing profile found for {domain}")

        except Exception as e:
            logger.error(f"Failed to update site profile for {domain}: {e}")

    def clear_analysis_cache(self):
        self.analysis_cache.clear()
        logger.info("Analysis cache cleared")

    def get_analysis_metrics(self) -> Dict[str, Any]:
        return {
            'profiles_cached': len(self.site_profiles),
            'analysis_cache_size': len(self.analysis_cache),
            'last_analysis': max(
                [profile.get('analyzed_at', '') for profile in self.site_profiles.values()],
                default='none'
            )
        }
