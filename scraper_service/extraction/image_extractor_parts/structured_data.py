"""JSON-LD + OpenGraph / Twitter image extraction mixin."""

import json
import logging
from typing import List, Optional

from bs4 import BeautifulSoup

from extraction.json_repair import parse_llm_json

logger = logging.getLogger(__name__)


class StructuredDataMixin:
    """Extract images from structured-data sources on a page."""

    def _extract_from_jsonld(self, soup: BeautifulSoup, page_url: str) -> List[str]:
        """Extract images from JSON-LD structured data"""
        images = []

        for script in soup.find_all('script', type='application/ld+json'):
            try:
                result = parse_llm_json(script.string or '{}')
                if not result.success:
                    continue
                data = result.data
                urls = self._extract_images_from_dict(data)
                for url in urls:
                    resolved = self._resolve_url(url, page_url)
                    if resolved and self._is_valid_listing_image(resolved):
                        images.append(resolved)
            except (json.JSONDecodeError, TypeError):
                continue

        return images

    def _extract_images_from_dict(self, data, depth=0) -> List[str]:
        """Recursively extract image URLs from dictionary"""
        if depth > 5:
            return []

        urls = []

        if isinstance(data, dict):
            for key in ['image', 'images', 'photo', 'photos', 'thumbnail', 'thumbnailUrl', 'contentUrl']:
                if key in data:
                    value = data[key]
                    if isinstance(value, str):
                        urls.append(value)
                    elif isinstance(value, list):
                        for item in value:
                            if isinstance(item, str):
                                urls.append(item)
                            elif isinstance(item, dict):
                                if 'url' in item:
                                    urls.append(item['url'])
                                elif 'contentUrl' in item:
                                    urls.append(item['contentUrl'])
                    elif isinstance(value, dict):
                        if 'url' in value:
                            urls.append(value['url'])

            for value in data.values():
                urls.extend(self._extract_images_from_dict(value, depth + 1))

        elif isinstance(data, list):
            for item in data:
                urls.extend(self._extract_images_from_dict(item, depth + 1))

        return urls

    def _extract_og_image(self, soup: BeautifulSoup, page_url: str) -> Optional[str]:
        """Extract OpenGraph image"""
        # Try og:image
        og = soup.find('meta', property='og:image')
        if og:
            url = og.get('content')
            if url:
                resolved = self._resolve_url(url, page_url)
                if resolved and self._is_valid_listing_image(resolved):
                    return resolved

        # Try twitter:image
        twitter = soup.find('meta', attrs={'name': 'twitter:image'})
        if twitter:
            url = twitter.get('content')
            if url:
                resolved = self._resolve_url(url, page_url)
                if resolved and self._is_valid_listing_image(resolved):
                    return resolved

        return None
