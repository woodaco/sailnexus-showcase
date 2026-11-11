"""Site structure: URL patterns, type classification, hierarchy, content organization, density."""
from __future__ import annotations

from collections import Counter, defaultdict
from typing import Any, Dict, List
from urllib.parse import parse_qs, urljoin, urlparse

import structlog

logger = structlog.get_logger(__name__)
class _StructureMixin:
    async def _analyze_site_structure(
        self, base_url: str, sample_urls: List[str] = None, crawl_result=None
    ) -> Dict[str, Any]:
        """Analyze the overall structure of the website"""
        try:
            structure = {
                'site_type': 'unknown',
                'depth_levels': {},
                'url_patterns': {},
                'hierarchy_analysis': {},
                'content_organization': {}
            }

            urls_to_analyze = sample_urls or [base_url]
            if crawl_result and hasattr(crawl_result, 'links'):
                extracted_links = self._extract_internal_links(crawl_result.links, base_url)
                urls_to_analyze.extend(extracted_links[:20])

            url_analysis = self._analyze_url_patterns(urls_to_analyze, base_url)
            structure['url_patterns'] = url_analysis

            site_type = self._classify_site_type(urls_to_analyze, crawl_result)
            structure['site_type'] = site_type

            hierarchy = self._analyze_site_hierarchy(urls_to_analyze, base_url)
            structure['hierarchy_analysis'] = hierarchy

            content_org = self._analyze_content_organization(urls_to_analyze, crawl_result)
            structure['content_organization'] = content_org

            return structure

        except Exception as e:
            logger.error(f"Failed to analyze site structure: {e}")
            return {'error': str(e)}

    def _extract_internal_links(self, links: List[str], base_url: str) -> List[str]:
        """Extract internal links from crawl result"""
        try:
            base_domain = urlparse(base_url).netloc
            internal_links = []

            for link in links:
                try:
                    if isinstance(link, dict):
                        link_url = link.get('href', link.get('url', ''))
                    else:
                        link_url = str(link)

                    if link_url.startswith('/'):
                        link_url = urljoin(base_url, link_url)
                    elif link_url.startswith('http'):
                        link_domain = urlparse(link_url).netloc
                        if link_domain != base_domain:
                            continue
                    else:
                        continue

                    internal_links.append(link_url)

                except Exception as e:
                    logger.debug(f"Failed to process link {link}: {e}")
                    continue

            return list(set(internal_links))

        except Exception as e:
            logger.debug(f"Failed to extract internal links: {e}")
            return []

    def _analyze_url_patterns(self, urls: List[str], base_url: str) -> Dict[str, Any]:
        """Analyze URL patterns to understand site structure"""
        try:
            patterns = {
                'common_paths': Counter(),
                'parameter_usage': {},
                'depth_distribution': Counter(),
                'file_extensions': Counter(),
                'dynamic_indicators': []
            }

            for url in urls:
                try:
                    parsed_url = urlparse(url)
                    path = parsed_url.path.strip('/')

                    if path:
                        path_segments = path.split('/')
                        patterns['depth_distribution'][len(path_segments)] += 1

                        for i, segment in enumerate(path_segments):
                            patterns['common_paths'][f"level_{i}_{segment}"] += 1

                    if parsed_url.query:
                        query_params = parse_qs(parsed_url.query)
                        for param in query_params.keys():
                            if param not in patterns['parameter_usage']:
                                patterns['parameter_usage'][param] = 0
                            patterns['parameter_usage'][param] += 1

                    if '.' in path:
                        extension = path.split('.')[-1].lower()
                        if len(extension) <= 5:
                            patterns['file_extensions'][extension] += 1

                    dynamic_indicators = ['id=', 'page=', 'offset=', 'limit=', 'search=']
                    for indicator in dynamic_indicators:
                        if indicator in url:
                            patterns['dynamic_indicators'].append(indicator)

                except Exception as e:
                    logger.debug(f"Failed to analyze URL {url}: {e}")
                    continue

            patterns['common_paths'] = dict(patterns['common_paths'].most_common(20))
            patterns['depth_distribution'] = dict(patterns['depth_distribution'])
            patterns['file_extensions'] = dict(patterns['file_extensions'])
            patterns['dynamic_indicators'] = list(set(patterns['dynamic_indicators']))

            return patterns

        except Exception as e:
            logger.debug(f"Failed to analyze URL patterns: {e}")
            return {}

    def _classify_site_type(self, urls: List[str], crawl_result=None) -> str:
        """Classify the type of website based on patterns"""
        try:
            all_text = ' '.join(urls)
            if crawl_result:
                if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
                    all_text += ' ' + str(crawl_result.markdown)
                elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
                    all_text += ' ' + str(crawl_result.cleaned_html)

            all_text = all_text.lower()

            boat_indicators = [
                'boat', 'yacht', 'sailboat', 'powerboat', 'vessel',
                'marina', 'for sale', 'broker', 'dealer', 'listing'
            ]
            boat_score = sum(1 for indicator in boat_indicators if indicator in all_text)

            commerce_indicators = [
                'cart', 'checkout', 'price', 'buy', 'shop', 'product',
                'inventory', 'catalog', 'store'
            ]
            commerce_score = sum(1 for indicator in commerce_indicators if indicator in all_text)

            directory_indicators = [
                'search', 'browse', 'category', 'filter', 'sort',
                'results', 'listings', 'directory'
            ]
            directory_score = sum(1 for indicator in directory_indicators if indicator in all_text)

            corporate_indicators = [
                'about', 'contact', 'services', 'company', 'team',
                'news', 'blog', 'article'
            ]
            corporate_score = sum(1 for indicator in corporate_indicators if indicator in all_text)

            scores = {
                'boat_marketplace': boat_score + commerce_score,
                'boat_directory': boat_score + directory_score,
                'e_commerce': commerce_score,
                'directory': directory_score,
                'corporate': corporate_score,
                'blog': all_text.count('blog') + all_text.count('article')
            }

            if max(scores.values()) > 0:
                return max(scores, key=scores.get)
            else:
                return 'general_website'

        except Exception as e:
            logger.debug(f"Failed to classify site type: {e}")
            return 'unknown'

    def _analyze_site_hierarchy(self, urls: List[str], base_url: str) -> Dict[str, Any]:
        """Analyze the hierarchical structure of the website"""
        try:
            hierarchy = {
                'max_depth': 0,
                'avg_depth': 0,
                'breadcrumb_patterns': [],
                'category_structure': {},
                'navigation_levels': {}
            }

            depths = []
            category_paths = defaultdict(list)

            for url in urls:
                try:
                    parsed_url = urlparse(url)
                    path = parsed_url.path.strip('/')

                    if path:
                        path_segments = path.split('/')
                        depth = len(path_segments)
                        depths.append(depth)

                        if depth > 1:
                            category = path_segments[0]
                            subcategory_path = '/'.join(path_segments[1:])
                            category_paths[category].append(subcategory_path)

                        for i, segment in enumerate(path_segments):
                            level_key = f"level_{i}"
                            if level_key not in hierarchy['navigation_levels']:
                                hierarchy['navigation_levels'][level_key] = set()
                            hierarchy['navigation_levels'][level_key].add(segment)

                except Exception as e:
                    logger.debug(f"Failed to analyze hierarchy for URL {url}: {e}")
                    continue

            if depths:
                hierarchy['max_depth'] = max(depths)
                hierarchy['avg_depth'] = sum(depths) / len(depths)

            for level in hierarchy['navigation_levels']:
                hierarchy['navigation_levels'][level] = list(hierarchy['navigation_levels'][level])

            hierarchy['category_structure'] = dict(category_paths)

            return hierarchy

        except Exception as e:
            logger.debug(f"Failed to analyze site hierarchy: {e}")
            return {}

    def _analyze_content_organization(self, urls: List[str], crawl_result=None) -> Dict[str, Any]:
        """Analyze how content is organized on the site"""
        try:
            organization = {
                'listing_pages': [],
                'detail_pages': [],
                'navigation_pages': [],
                'content_density': 'unknown',
                'pagination_indicators': [],
                'search_functionality': False
            }

            for url in urls:
                url_lower = url.lower()

                if any(pattern in url_lower for pattern in ['/listing', '/boat/', '/yacht/', '/details']):
                    organization['detail_pages'].append(url)
                elif any(pattern in url_lower for pattern in ['/search', '/browse', '/category', '/boats']):
                    if any(param in url for param in ['?', '&']):
                        organization['listing_pages'].append(url)
                    else:
                        organization['navigation_pages'].append(url)
                elif any(pattern in url_lower for pattern in ['/page=', '/offset=', '/p=']):
                    organization['pagination_indicators'].append(url)

                if 'search' in url_lower or 'q=' in url or 'query=' in url:
                    organization['search_functionality'] = True

            if crawl_result:
                content_analysis = self._analyze_content_density(crawl_result)
                organization['content_density'] = content_analysis

            return organization

        except Exception as e:
            logger.debug(f"Failed to analyze content organization: {e}")
            return {}

    def _analyze_content_density(self, crawl_result) -> str:
        """Analyze content density from crawl result"""
        try:
            content = ''
            if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
                content = str(crawl_result.markdown)
            elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
                content = str(crawl_result.cleaned_html)

            if not content:
                return 'no_content'

            word_count = len(content.split())

            if word_count > 2000:
                return 'high_density'
            elif word_count > 500:
                return 'medium_density'
            else:
                return 'low_density'

        except Exception as e:
            logger.debug(f"Failed to analyze content density: {e}")
            return 'unknown'
