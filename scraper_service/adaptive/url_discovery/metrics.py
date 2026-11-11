"""Metrics, summaries, and recommendation helpers for URLDiscoveryService."""

from urllib.parse import urlparse
from collections import defaultdict
from typing import Any, Dict, List

import structlog

logger = structlog.get_logger(__name__)
class MetricsMixin:
    def _group_urls_by_category(self, urls: List[Dict[str, Any]]) -> Dict[str, List[str]]:
        """Group URLs by category"""
        categories = defaultdict(list)

        for url_info in urls:
            categories[url_info['category']].append(url_info['url'])

        return dict(categories)

    def _analyze_priority_distribution(self, urls: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Analyze priority score distribution"""
        if not urls:
            return {}

        scores = [url_info['priority_score'] for url_info in urls]

        return {
            'mean_priority': sum(scores) / len(scores),
            'max_priority': max(scores),
            'min_priority': min(scores),
            'high_priority_count': len([s for s in scores if s > 0.7]),
            'medium_priority_count': len([s for s in scores if 0.4 <= s <= 0.7]),
            'low_priority_count': len([s for s in scores if s < 0.4])
        }

    def _generate_discovery_recommendations(
        self,
        urls: List[Dict[str, Any]],
        base_url: str
    ) -> List[str]:
        """Generate recommendations based on URL discovery analysis"""
        recommendations = []

        try:
            # Analyze URL distribution
            priority_dist = self._analyze_priority_distribution(urls)

            # High-value content recommendations
            # NOTE: Actual categorization is done by LLM in scraping_orchestrator
            # These are just general recommendations based on URL counts

            # Crawling strategy recommendations
            if priority_dist.get('high_priority_count', 0) > 100:
                recommendations.append("Many high-priority URLs discovered - consider parallel crawling")

            # Pattern-based recommendations
            domain = urlparse(base_url).netloc
            if domain in self.url_patterns and len(self.url_patterns[domain]) > 3:
                recommendations.append("Strong URL patterns learned - can optimize future discoveries")

            # Quality recommendations
            depth_analysis = [url_info['depth'] for url_info in urls]
            if depth_analysis and max(depth_analysis) > 6:
                recommendations.append("Deep URL structure detected - monitor crawl depth limits")

        except Exception as e:
            logger.debug(f"Failed to generate recommendations: {e}")

        return recommendations

    def get_discovery_metrics(self) -> Dict[str, Any]:
        """Get URL discovery metrics"""
        total_discovered = sum(len(domain_data['urls']) for domain_data in self.discovered_urls.values())
        total_patterns = sum(len(patterns) for patterns in self.url_patterns.values())

        return {
            **self.discovery_metrics,
            'total_urls_stored': total_discovered,
            'domains_analyzed': len(self.discovered_urls),
            'total_patterns_learned': total_patterns,
            'discovery_efficiency': (
                self.discovery_metrics['high_priority_urls'] /
                max(1, self.discovery_metrics['urls_discovered'])
            )
        }

    def get_domain_analysis(self, domain: str) -> Dict[str, Any]:
        """Get detailed analysis for a specific domain"""
        if domain not in self.discovered_urls:
            return {'error': f'No data for domain {domain}'}

        domain_data = self.discovered_urls[domain]
        urls = list(domain_data['urls'].values())

        analysis = {
            'domain': domain,
            'total_urls': len(urls),
            'categories': defaultdict(int),
            'priority_distribution': {
                'high': 0, 'medium': 0, 'low': 0
            },
            'crawl_statistics': {
                'crawled': 0,
                'successful': 0,
                'failed': 0,
                'never_attempted': 0
            },
            'patterns_learned': len(self.url_patterns.get(domain, {})),
            'last_discovery': domain_data.get('last_crawl'),
            'discovery_history_count': len(domain_data.get('discovery_history', []))
        }

        # Analyze URLs
        for url_data in urls:
            # Category distribution
            analysis['categories'][url_data['category']] += 1

            # Priority distribution
            priority = url_data['priority_score']
            if priority > 0.7:
                analysis['priority_distribution']['high'] += 1
            elif priority > 0.4:
                analysis['priority_distribution']['medium'] += 1
            else:
                analysis['priority_distribution']['low'] += 1

            # Crawl statistics
            if url_data.get('last_crawled'):
                analysis['crawl_statistics']['crawled'] += 1
                if url_data.get('success_rate', 0) > 0.5:
                    analysis['crawl_statistics']['successful'] += 1
                else:
                    analysis['crawl_statistics']['failed'] += 1
            else:
                analysis['crawl_statistics']['never_attempted'] += 1

        return analysis

    def clear_domain_data(self, domain: str):
        """Clear discovery data for a specific domain"""
        if domain in self.discovered_urls:
            del self.discovered_urls[domain]

        if domain in self.url_patterns:
            del self.url_patterns[domain]

        logger.info(f"Cleared discovery data for domain: {domain}")
