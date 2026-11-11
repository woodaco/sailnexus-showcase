"""DOM capture creation, key element extraction, image extraction, search-result parsing.

Auto-extracted from sailboatdata_navigator.py during the navigator split.
Behavior unchanged. State (self.* attributes) lives on SailboatDataNavigator.
"""

import base64
import gzip
import json
import re
from typing import Any, Dict, List, Optional
from urllib.parse import urljoin

from bs4 import BeautifulSoup

import structlog

logger = structlog.get_logger(__name__)

from services.sailboatdata_navigator import DomCapture


def __getattr__(name):
    # Forward attribute lookup to services.sailboatdata_navigator so
    # mock.patch('services.sailboatdata_navigator.NAME', ...) reaches
    # mixin call sites (config, _is_cloudflare_challenge, ...).
    if name in ('config', '_is_cloudflare_challenge'):
        from services import sailboatdata_navigator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class DomMixin:
    def _create_dom_capture(
        self,
        url: str,
        html: str,
        page_title: str,
        extracted_specs: Optional[Dict[str, Any]] = None
    ) -> DomCapture:
        """
        Create a compressed DOM capture from HTML.

        If extracted_specs is provided, uses ElementTracker to create proper
        XPath/CSS selector mappings for each spec field, enabling DOM highlighting
        in the frontend moderation UI.
        """
        # Inline external CSS so the capture renders correctly in sandboxed iframes
        from extraction.dom_capture import inline_external_css
        html = inline_external_css(
            html, source_url=url,
            cookies=self._last_flare_cookies,
            user_agent=self._last_flare_user_agent,
        )

        original_size = len(html.encode('utf-8'))

        # Compress with gzip
        compressed = gzip.compress(html.encode('utf-8'))
        compressed_size = len(compressed)

        # Base64 encode for storage
        html_base64 = base64.b64encode(compressed).decode('ascii')

        # Use ElementTracker for proper field tracking if we have extracted specs
        extracted_elements_json = None
        if extracted_specs:
            tracked_elements = self._track_extracted_elements(html, extracted_specs)
            if tracked_elements:
                extracted_elements_json = json.dumps(tracked_elements)
        else:
            # Fallback to legacy element extraction
            extracted_elements = self._extract_key_elements(html)
            extracted_elements_json = json.dumps(extracted_elements) if extracted_elements else None

        return DomCapture(
            url=url,
            page_title=page_title,
            full_html_base64=html_base64,
            original_size=original_size,
            compressed_size=compressed_size,
            extracted_elements_json=extracted_elements_json
        )

    def _track_extracted_elements(
        self,
        html: str,
        extracted_specs: Dict[str, Any]
    ) -> List[Dict[str, Any]]:
        """
        Use ElementTracker to map each extracted spec value back to its DOM element.
        Returns list of tracked elements in ExtractedElementDto format for frontend.
        """
        from extraction.element_tracker import ElementTracker

        tracker = ElementTracker()
        tracker.set_html(html)

        # Track each extracted spec value
        tracked_elements = tracker.track_elements_from_extracted_data(
            extracted_data=extracted_specs,
            stage="sailboatdata_extraction",
            step_number=1,
            confidence_map=None
        )

        # Convert to dict format expected by frontend
        elements_list = [el.to_dict() for el in tracked_elements]

        logger.info(
            f"Element tracking complete | "
            f"Specs: {len(extracted_specs)} | "
            f"Tracked: {len(elements_list)} | "
            f"Failed: {len(extracted_specs) - len(elements_list)}"
        )

        return elements_list

    def _extract_key_elements(self, html: str) -> Dict[str, Any]:
        """Extract key elements from HTML for quick reference"""
        try:
            soup = BeautifulSoup(html, 'lxml')

            elements = {
                'title': None,
                'h1': None,
                'spec_table_rows': [],
                'images': []
            }

            # Title
            title = soup.find('title')
            if title:
                elements['title'] = title.get_text(strip=True)

            # H1
            h1 = soup.find('h1')
            if h1:
                elements['h1'] = h1.get_text(strip=True)

            # Spec tables (first 20 rows)
            tables = soup.find_all('table')
            for table in tables:
                rows = table.find_all('tr')
                for row in rows[:20]:
                    cells = row.find_all(['th', 'td'])
                    if len(cells) >= 2:
                        label = cells[0].get_text(strip=True)
                        value = cells[1].get_text(strip=True)
                        if label and value:
                            elements['spec_table_rows'].append({
                                'label': label[:100],
                                'value': value[:200]
                            })

            # Extract boat images — use container selectors when available
            images_list = []
            try:
                from extraction.template_preprocessor import (
                    _extract_images_from_containers,
                )
                from templates.sailboatdata_template import SAILBOATDATA_TEMPLATE

                container_selectors = getattr(SAILBOATDATA_TEMPLATE, 'image_container_selectors', [])
                if container_selectors:
                    image_urls = _extract_images_from_containers(
                        soup, self.base_url, container_selectors
                    )
                    images_list = [
                        {'src': url[:500], 'alt': ''}
                        for url in image_urls[:20]
                    ]
            except Exception as img_exc:
                logger.debug("container-selector image extraction failed; will fall back to full-page scan: %s", img_exc)

            # Fallback: keyword-filtered full-page scan
            if not images_list:
                skip_patterns = [
                    'logo', 'icon', 'banner', 'social', 'tracking',
                    'pixel', 'button', 'badge', 'sprite', 'avatar', 'spinner',
                    'loading', 'thumb_up', 'thumb_down', 'star', 'rating',
                    'facebook', 'twitter', 'instagram', 'pinterest', 'youtube',
                    'google', 'analytics', 'doubleclick', 'cloudflare'
                ]
                seen_urls = set()
                for img in soup.find_all('img', src=True):
                    src = img.get('src', '')
                    alt = img.get('alt', '').lower()
                    if not src or len(src) < 10:
                        continue
                    src_lower = src.lower()
                    if any(p in src_lower or p in alt for p in skip_patterns):
                        continue
                    if src.startswith('data:'):
                        continue
                    try:
                        w = img.get('width', '')
                        h = img.get('height', '')
                        if w and int(w) < 50:
                            continue
                        if h and int(h) < 50:
                            continue
                    except (ValueError, TypeError):
                        pass
                    full_url = urljoin(self.base_url, src)
                    if full_url in seen_urls:
                        continue
                    seen_urls.add(full_url)
                    images_list.append({
                        'src': full_url[:500],
                        'alt': alt[:100] if alt else ''
                    })
                    if len(images_list) >= 20:
                        break

            elements['images'] = images_list

            return elements

        except Exception as e:
            logger.error(f"Error extracting key elements: {e}")
            return {}

    def _extract_image_urls(self, html: str) -> List[str]:
        """Extract boat image URLs from HTML.

        Uses template image_container_selectors when available for precise
        targeting (e.g., sailboatdata boat photo + sail plan). Falls back to
        full-page scan with keyword filtering for other sites.
        """
        try:
            from extraction.template_preprocessor import (
                _extract_images_from_containers,
                _extract_images_from_soup,
            )
            from templates.sailboatdata_template import SAILBOATDATA_TEMPLATE

            soup = BeautifulSoup(html, 'lxml')

            # Use container selectors when available
            container_selectors = getattr(SAILBOATDATA_TEMPLATE, 'image_container_selectors', [])
            if container_selectors:
                images = _extract_images_from_containers(soup, self.base_url, container_selectors)
                if images:
                    return images[:20]

            # Fallback: full-page scan via the shared preprocessor function
            return _extract_images_from_soup(soup, self.base_url, None)[:20]

        except Exception as e:
            logger.error(f"Error extracting image URLs: {e}")
            return []

    def _parse_search_results(self, html: str) -> List[Dict[str, str]]:
        """Parse search results to extract boat links.

        Uses header-based column detection for tables: reads <th> elements to
        build a column index map, then extracts cell values by position. This is
        more than regex-based content matching because it handles column
        reordering across different sailboatdata.com table layouts.

        Falls back to regex-based heuristics for tables without headers.
        """
        boats = []
        seen_urls = set()

        try:
            soup = BeautifulSoup(html, 'lxml')

            # sailboatdata.com shows results in a table format
            # Look for links to /sailboat/{slug}/ pages

            # Method 1: Table rows with header-based column detection
            tables = soup.find_all('table')
            for table in tables:
                rows = table.find_all('tr')
                column_map = self._build_column_index_map(table)

                for row in rows:
                    # Skip header rows
                    if row.find('th'):
                        continue

                    link = row.find('a', href=True)
                    if link and '/sailboat/' in link.get('href', ''):
                        href = link.get('href')
                        name = link.get_text(strip=True)

                        cells = row.find_all('td')
                        loa = None
                        year = None

                        if column_map:
                            # Header-based extraction: use column positions
                            loa_idx = column_map.get('loa')
                            year_idx = column_map.get('year')

                            if loa_idx is not None and loa_idx < len(cells):
                                loa = cells[loa_idx].get_text(strip=True) or None
                            if year_idx is not None and year_idx < len(cells):
                                year = cells[year_idx].get_text(strip=True) or None
                        else:
                            # Fallback: regex-based heuristic for tables without headers
                            for cell in cells:
                                text = cell.get_text(strip=True)
                                if re.match(r"^\d+['\"]?(\.\d+)?$", text):
                                    loa = text
                                elif re.match(r"^(19|20)\d{2}$", text):
                                    year = text

                        full_url = urljoin(self.base_url, href)

                        if full_url not in seen_urls and name and len(name) >= 3:
                            seen_urls.add(full_url)
                            boats.append({
                                'name': name,
                                'url': full_url,
                                'loa_preview': loa,
                                'year_preview': year
                            })

            # Method 2: Direct links (fallback)
            if not boats:
                links = soup.find_all('a', href=True)
                for link in links:
                    href = link.get('href', '')
                    if '/sailboat/' in href and href not in seen_urls:
                        name = link.get_text(strip=True)

                        # Filter out navigation/generic links
                        skip_texts = ['home', 'search', 'login', 'register', 'about',
                                     'contact', 'back', 'next', 'previous', 'more']
                        if name.lower() in skip_texts:
                            continue

                        if name and len(name) >= 3:
                            full_url = urljoin(self.base_url, href)
                            if full_url not in seen_urls:
                                seen_urls.add(full_url)
                                boats.append({
                                    'name': name,
                                    'url': full_url
                                })

        except Exception as e:
            logger.error(f"Error parsing search results: {e}")

        return boats

    def _build_column_index_map(self, table) -> Dict[str, int]:
        """Build a column index map from table headers.

        Parses <th> elements in the table to determine which column index
        contains name, LOA, year, etc. Returns a mapping like:
        {"name": 0, "loa": 2, "year": 1}

        Args:
        table: BeautifulSoup table element

        Returns:
        Dict mapping field names to column indices. Empty dict if no
        headers found.
        """
        column_map: Dict[str, int] = {}

        header_row = table.find('tr')
        if not header_row:
            return column_map

        headers = header_row.find_all('th')
        if not headers:
            return column_map

        # Mapping of known header text patterns to field names
        header_patterns = {
            'name': ['boat', 'name', 'model', 'sailboat'],
            'loa': ['loa', 'length', 'loa (ft)', 'length overall', 'ft'],
            'year': ['year', 'built', 'first built', 'year built'],
            'designer': ['designer', 'design'],
            'builder': ['builder', 'manufacturer'],
        }

        for idx, th in enumerate(headers):
            header_text = th.get_text(strip=True).lower()
            if not header_text:
                continue

            for field_name, patterns in header_patterns.items():
                if field_name in column_map:
                    continue  # Already mapped
                for pattern in patterns:
                    if pattern in header_text:
                        column_map[field_name] = idx
                        break

        if column_map:
            logger.debug(f"Header-based column map: {column_map}")

        return column_map
