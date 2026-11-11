"""URL pattern learning and storage for URLDiscoveryService."""

import hashlib
import re
from urllib.parse import urlparse
from datetime import datetime, timezone
from collections import defaultdict
from typing import Any, Dict, List

import structlog

logger = structlog.get_logger(__name__)
class PatternsMixin:
    async def _learn_url_success_patterns(self, url: str, quality_score: float):
        """Learn from successful URL patterns for future discovery optimization"""
        try:
            if quality_score < 0.6:  # Only learn from high-quality extractions
                return

            domain = urlparse(url).netloc.lower()
            path_segments = [seg for seg in urlparse(url).path.split('/') if seg]

            # Store successful URL pattern
            success_pattern = {
                'domain': domain,
                'path_segments': path_segments,
                'quality_score': quality_score,
                'timestamp': datetime.now(timezone.utc),
                'url_structure': self._analyze_url_structure(url)
            }

            # Add to local success patterns cache
            if not hasattr(self, 'success_patterns'):
                self.success_patterns = defaultdict(list)

            self.success_patterns[domain].append(success_pattern)

            # Keep only recent patterns (last 100 per domain)
            self.success_patterns[domain] = self.success_patterns[domain][-100:]

            logger.debug(f"Learned URL success pattern for {domain} with quality {quality_score:.2f}")

        except Exception as e:
            logger.debug(f"Failed to learn URL success pattern: {e}")

    def _learn_url_patterns(
        self,
        filtered_urls: List[Dict[str, Any]],
        base_url: str
    ) -> List[Dict[str, Any]]:
        """Learn URL patterns for future prioritization"""
        patterns = []
        domain = urlparse(base_url).netloc

        try:
            # Group URLs by category
            category_groups = defaultdict(list)
            for url_info in filtered_urls:
                category_groups[url_info['category']].append(url_info['url'])

            # Extract patterns for each category
            for category, urls in category_groups.items():
                if len(urls) >= 3:  # Need at least 3 URLs to identify pattern
                    category_patterns = self._extract_url_patterns(urls, category)
                    patterns.extend(category_patterns)

            # Store patterns for domain
            if domain not in self.url_patterns:
                self.url_patterns[domain] = {}

            for pattern in patterns:
                pattern_key = pattern['pattern']
                if pattern_key not in self.url_patterns[domain]:
                    self.url_patterns[domain][pattern_key] = {
                        'category': pattern['category'],
                        'examples': [],
                        'success_rate': 0.5,
                        'last_updated': datetime.now(timezone.utc).isoformat()
                    }

                self.url_patterns[domain][pattern_key]['examples'].extend(
                    pattern['examples'][:5]  # Keep max 5 examples
                )

        except Exception as e:
            logger.error(f"Failed to learn URL patterns: {e}")

        return patterns

    def _extract_url_patterns(self, urls: List[str], category: str) -> List[Dict[str, Any]]:
        """Extract common patterns from a list of URLs"""
        patterns = []

        try:
            # Extract path patterns
            path_parts_list = []
            for url in urls:
                parsed = urlparse(url)
                path_parts = [part for part in parsed.path.split('/') if part]
                path_parts_list.append(path_parts)

            # Find common path structures
            if path_parts_list:
                max_depth = max(len(parts) for parts in path_parts_list)

                for depth in range(1, min(max_depth + 1, 6)):  # Check up to depth 5
                    common_parts = []
                    for i in range(depth):
                        parts_at_depth = []
                        for parts in path_parts_list:
                            if i < len(parts):
                                # Generalize numeric IDs
                                part = parts[i]
                                if re.match(r'^\d+$', part):
                                    part = '{ID}'
                                elif re.search(r'\d{3,}', part):
                                    part = re.sub(r'\d{3,}', '{ID}', part)
                                parts_at_depth.append(part)

                        if parts_at_depth:
                            # Find most common part at this depth
                            from collections import Counter
                            most_common = Counter(parts_at_depth).most_common(1)
                            if most_common and most_common[0][1] >= len(urls) * 0.6:  # 60% match (count, not len)
                                common_parts.append(most_common[0][0])
                            else:
                                break

                    if common_parts:
                        pattern_str = '/' + '/'.join(common_parts)
                        if len(pattern_str) > 3:  # Avoid too generic patterns
                            patterns.append({
                                'pattern': pattern_str,
                                'category': category,
                                'examples': urls[:3],
                                'confidence': len(common_parts) / max_depth
                            })

        except Exception as e:
            logger.debug(f"Failed to extract URL patterns: {e}")

        return patterns

    def _store_discovered_urls(self, filtered_urls: List[Dict[str, Any]], base_url: str):
        """Store discovered URLs for tracking and analysis"""
        domain = urlparse(base_url).netloc

        if domain not in self.discovered_urls:
            self.discovered_urls[domain] = {
                'urls': {},
                'discovery_history': [],
                'last_crawl': None
            }

        current_time = datetime.now(timezone.utc).isoformat()

        for url_info in filtered_urls:
            url = url_info['url']
            url_hash = hashlib.md5(url.encode()).hexdigest()

            self.discovered_urls[domain]['urls'][url_hash] = {
                'url': url,
                'category': url_info['category'],
                'priority_score': url_info['priority_score'],
                'discovered_at': current_time,
                'crawl_attempts': 0,
                'last_crawled': None,
                'success_rate': None
            }

        # Update discovery history
        self.discovered_urls[domain]['discovery_history'].append({
            'timestamp': current_time,
            'base_url': base_url,
            'urls_discovered': len(filtered_urls)
        })

        self.discovered_urls[domain]['last_crawl'] = current_time

    async def get_next_priority_urls(
        self,
        domain: str,
        count: int = 10,
        min_priority: float = 0.5
    ) -> List[Dict[str, Any]]:
        """Get next high-priority URLs to crawl for a domain"""
        try:
            if domain not in self.discovered_urls:
                return []

            domain_data = self.discovered_urls[domain]
            priority_urls = []

            for url_hash, url_data in domain_data['urls'].items():
                # Skip already crawled URLs (unless they failed)
                if (url_data.get('last_crawled') and
                    url_data.get('success_rate', 0) > 0.5):
                    continue

                # Check priority threshold
                if url_data['priority_score'] < min_priority:
                    continue

                priority_urls.append(url_data)

            # Sort by priority and return top count
            priority_urls.sort(key=lambda x: x['priority_score'], reverse=True)
            return priority_urls[:count]

        except Exception as e:
            logger.error(f"Failed to get next priority URLs: {e}")
            return []

    def update_url_crawl_result(
        self,
        url: str,
        success: bool,
        content_quality: float = 0.5
    ):
        """Update URL with crawl result for learning"""
        try:
            url_hash = hashlib.md5(url.encode()).hexdigest()
            domain = urlparse(url).netloc

            if (domain in self.discovered_urls and
                url_hash in self.discovered_urls[domain]['urls']):

                url_data = self.discovered_urls[domain]['urls'][url_hash]
                url_data['crawl_attempts'] += 1
                url_data['last_crawled'] = datetime.now(timezone.utc).isoformat()

                # Update success rate
                current_success_rate = url_data.get('success_rate', 0.5)
                if success:
                    url_data['success_rate'] = min(1.0, current_success_rate + 0.1)
                    # Learn from successful patterns
                    self._learn_from_successful_crawl(url, content_quality)
                else:
                    url_data['success_rate'] = max(0.0, current_success_rate - 0.1)

        except Exception as e:
            logger.debug(f"Failed to update URL crawl result: {e}")

    def _learn_from_successful_crawl(self, url: str, content_quality: float):
        """Learn from successful crawl to improve future URL prioritization"""
        try:
            domain = urlparse(url).netloc

            if domain in self.url_patterns:
                # Update pattern success rates
                for pattern, pattern_info in self.url_patterns[domain].items():
                    if re.search(pattern, url, re.IGNORECASE):
                        current_rate = pattern_info.get('success_rate', 0.5)
                        # Weight by content quality
                        improvement = content_quality * 0.1
                        pattern_info['success_rate'] = min(1.0, current_rate + improvement)
                        pattern_info['last_updated'] = datetime.now(timezone.utc).isoformat()

        except Exception as e:
            logger.debug(f"Failed to learn from successful crawl: {e}")
