"""URL extraction + normalization helpers for URLDiscoveryService."""

import json
import re
from urllib.parse import urlparse, urljoin, parse_qs, urlunparse
from typing import Any, List

from extraction.json_repair import parse_llm_json

import structlog

logger = structlog.get_logger(__name__)
def is_valid_url(url: str) -> bool:
    """
    Validate that a URL is well-formed and doesn't contain HTML encoding artifacts.

    Rejects URLs containing:
    - JSON unicode escapes for HTML (u003C, u003E)
    - HTML entities (&lt;, &gt;, &amp;)
    - Raw HTML tags (< or >)

    These patterns indicate that HTML was incorrectly parsed as a URL,
    which can happen when URL extraction regex matches HTML attributes incorrectly.

    Args:
    url: The URL string to validate

    Returns:
    True if the URL appears valid, False if it contains HTML artifacts
    """
    if not url:
        return False

    # Patterns that indicate HTML was incorrectly parsed as URL
    invalid_patterns = [
        'u003C', 'u003E', 'u003c', 'u003e',  # JSON unicode escapes for < >
        '\\u003C', '\\u003E', '\\u003c', '\\u003e',  # Escaped JSON unicode
        '&lt;', '&gt;', '&amp;', '&quot;',  # HTML entities
        '</', '/>', '<<', '>>',  # HTML tag fragments
    ]

    for pattern in invalid_patterns:
        if pattern in url:
            return False

    return True


class ExtractionMixin:
    def _extract_urls_from_content(self, crawl_result: Any, base_url: str) -> List[str]:
        """Extract all URLs from crawled content"""
        urls = set()

        try:
            # Get content from crawl result
            content = self._get_content_for_extraction(crawl_result)
            if not content:
                logger.warning(f"No content available for URL extraction from {base_url}")
                return []

            content_str = str(content)

            # Extract URLs using multiple patterns
            url_patterns = [
                ('href', r'href=["\']([^"\']+)["\']'),  # href attributes (HTML)
                ('src', r'src=["\']([^"\']+)["\']'),   # src attributes (HTML)
                ('action', r'action=["\']([^"\']+)["\']'), # form actions (HTML)
                ('markdown', r'\[([^\]]+)\]\(([^\)]+)\)'),  # markdown links [text](url)
                ('css', r'url\(["\']?([^"\')\s]+)["\']?\)'), # CSS urls
                ('direct', r'https?://[^\s<>"\']+'),     # Direct HTTP URLs
            ]

            total_matches = 0
            for pattern_name, pattern in url_patterns:
                matches = re.findall(pattern, content_str, re.IGNORECASE)
                if matches:
                    total_matches += len(matches)

                # Handle markdown links which return tuples (text, url)
                for match in matches:
                    if isinstance(match, tuple):
                        # Markdown link format: (text, url) - take the url part
                        url = match[1] if len(match) > 1 else match[0]
                        if url and is_valid_url(url):
                            urls.add(url)
                    else:
                        if match and is_valid_url(match):
                            urls.add(match)

            logger.info(f"Extracted {len(urls)} unique URLs from {len(content_str)} chars")

            # Also extract from JSON-LD structured data if present
            json_ld_urls = self._extract_urls_from_structured_data(content_str)
            if json_ld_urls:
                urls.update(json_ld_urls)

            return list(urls)

        except Exception as e:
            logger.error(f"Failed to extract URLs from content: {e}")
            return []

    def _extract_urls_from_structured_data(self, content: str) -> List[str]:
        """Extract URLs from structured data (JSON-LD, microdata)"""
        urls = []

        try:
            # Extract from JSON-LD
            json_ld_pattern = r'<script[^>]*type="application/ld\+json"[^>]*>(.*?)</script>'
            json_ld_matches = re.findall(json_ld_pattern, content, re.DOTALL | re.IGNORECASE)

            for json_str in json_ld_matches:
                try:
                    data = parse_llm_json(json_str)
                    urls.extend(self._extract_urls_from_json(data))
                except (json.JSONDecodeError, ValueError):
                    continue

            # Extract from microdata url properties
            microdata_pattern = r'itemProp=["\']url["\'][^>]*content=["\']([^"\']+)["\']'
            microdata_urls = re.findall(microdata_pattern, content, re.IGNORECASE)
            urls.extend(microdata_urls)

        except Exception as e:
            logger.debug(f"Failed to extract structured data URLs: {e}")

        return urls

    def _extract_urls_from_json(self, data: Any) -> List[str]:
        """Recursively extract URLs from JSON data"""
        urls = []

        if isinstance(data, dict):
            for key, value in data.items():
                if key in ['url', 'sameAs', 'mainEntityOfPage', '@id'] and isinstance(value, str):
                    if value.startswith('http'):
                        urls.append(value)
                elif isinstance(value, (dict, list)):
                    urls.extend(self._extract_urls_from_json(value))
        elif isinstance(data, list):
            for item in data:
                urls.extend(self._extract_urls_from_json(item))

        return urls

    def _normalize_and_filter_urls(
        self,
        raw_urls: List[str],
        base_url: str,
        include_external: bool
    ) -> List[str]:
        """Normalize and filter URLs"""
        normalized_urls = set()
        base_domain = urlparse(base_url).netloc.lower()

        filtered_counts = {
            'empty': 0,
            'fragment': 0,
            'javascript': 0,
            'external': 0,
            'file_type': 0,
            'duplicate': 0,
            'kept': 0
        }

        for url in raw_urls:
            try:
                # Skip empty or invalid URLs
                if not url:
                    filtered_counts['empty'] += 1
                    continue

                # Reject URLs with HTML encoding artifacts
                if not is_valid_url(url):
                    filtered_counts['empty'] += 1  # Count as filtered
                    continue

                if url.startswith('#'):
                    filtered_counts['fragment'] += 1
                    continue

                if url.startswith('javascript:'):
                    filtered_counts['javascript'] += 1
                    continue

                # Strip backslashes (common HTML parsing artifact)
                url = url.replace('\\', '')

                # Reject URLs with spaces (malformed)
                if ' ' in url:
                    filtered_counts['empty'] += 1
                    continue

                # Convert relative URLs to absolute
                if url.startswith('/'):
                    url = urljoin(base_url, url)
                elif not url.startswith('http'):
                    url = urljoin(base_url, url)

                parsed = urlparse(url)

                # Filter by domain
                if not include_external and parsed.netloc.lower() != base_domain:
                    filtered_counts['external'] += 1
                    continue

                # Skip certain file types (static assets, media, documents)
                skip_extensions = [
                    # JavaScript and CSS
                    '.js', '.css', '.scss', '.sass', '.less',
                    # Images
                    '.jpg', '.jpeg', '.png', '.gif', '.svg', '.webp', '.ico', '.bmp', '.tiff',
                    # Documents
                    '.pdf', '.doc', '.docx', '.xls', '.xlsx', '.ppt', '.pptx',
                    # Media
                    '.mp4', '.avi', '.mov', '.mp3', '.wav', '.ogg', '.webm',
                    # Archives
                    '.zip', '.rar', '.tar', '.gz', '.7z',
                    # Fonts
                    '.woff', '.woff2', '.ttf', '.eot', '.otf',
                    # Maps and data
                    '.json', '.xml', '.map', '.csv',
                ]
                if any(parsed.path.lower().endswith(ext) for ext in skip_extensions):
                    filtered_counts['file_type'] += 1
                    continue

                # Clean the URL
                cleaned_url = self._clean_url(url)

                # Avoid duplicates
                if cleaned_url not in normalized_urls:
                    normalized_urls.add(cleaned_url)
                    filtered_counts['kept'] += 1
                else:
                    filtered_counts['duplicate'] += 1
                    self.discovery_metrics['duplicate_urls_filtered'] += 1

            except Exception as e:
                logger.debug(f"Failed to normalize URL {url}: {e}")
                continue

        logger.info(f"Kept {filtered_counts['kept']} URLs (filtered {filtered_counts['empty']} malformed, {filtered_counts['external']} external, {filtered_counts['file_type']} files, {filtered_counts['duplicate']} dupes)")

        return list(normalized_urls)

    def _clean_url(self, url: str) -> str:
        """Clean and normalize URL"""
        try:
            parsed = urlparse(url)

            # Remove fragment
            parsed = parsed._replace(fragment='')

            # Sort query parameters for consistency
            if parsed.query:
                query_params = parse_qs(parsed.query, keep_blank_values=False)
                # Remove tracking parameters
                tracking_params = ['utm_source', 'utm_medium', 'utm_campaign', 'fbclid', 'gclid']
                for param in tracking_params:
                    query_params.pop(param, None)

                # Reconstruct query
                sorted_params = []
                for key in sorted(query_params.keys()):
                    for value in query_params[key]:
                        sorted_params.append(f"{key}={value}")

                new_query = '&'.join(sorted_params)
                parsed = parsed._replace(query=new_query)

            return urlunparse(parsed)

        except Exception as e:
            logger.debug(f"Failed to clean URL {url}: {e}")
            return url

    def _get_content_for_extraction(self, crawl_result: Any) -> str:
        """Extract content from crawl result for URL discovery"""
        # Priority: HTML > cleaned_html > markdown
        # HTML has ALL the links, markdown may strip dynamic content
        content = None
        content_type = None

        if hasattr(crawl_result, 'html') and crawl_result.html:
            content = str(crawl_result.html)
            content_type = 'html'
        elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
            content = str(crawl_result.cleaned_html)
            content_type = 'cleaned_html'
        elif hasattr(crawl_result, 'markdown') and crawl_result.markdown:
            content = str(crawl_result.markdown)
            content_type = 'markdown'
        elif isinstance(crawl_result, str):
            content = crawl_result
            content_type = 'string'
        else:
            content = ""
            content_type = 'empty'

        if content:
            logger.info(f"Using {content_type} content ({len(content)} chars) for URL extraction")
            logger.debug(f"Content preview: {content[:500]}...")
        else:
            logger.warning("No content available for URL extraction")

        return content
