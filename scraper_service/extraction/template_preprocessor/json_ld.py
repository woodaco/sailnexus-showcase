"""JSON-LD extraction helpers — independent of template selection."""

import logging
import re
from typing import Any, Dict, List, Optional
from urllib.parse import urlparse

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)


def extract_json_ld_data(html: str) -> List[Dict[str, Any]]:
    """
    Extract JSON-LD structured data from HTML.

    JSON-LD is the most reliable data source when available.
    BoatTrader in particular has excellent JSON-LD with Product schemas.

    Args:
    html: Raw HTML content

    Returns:
    List of parsed JSON-LD objects
    """
    import json
    json_ld_data = []

    try:
        from bs4 import BeautifulSoup
        soup = BeautifulSoup(html, 'lxml')

        for script in soup.find_all('script', type='application/ld+json'):
            try:
                data = json.loads(script.string)
                json_ld_data.append(data)
            except (json.JSONDecodeError, TypeError):
                continue

    except ImportError:
        # BeautifulSoup not available, try regex
        pattern = r'<script[^>]*type="application/ld\+json"[^>]*>(.*?)</script>'
        matches = re.findall(pattern, html, re.DOTALL | re.IGNORECASE)
        for match in matches:
            try:
                data = json.loads(match)
                json_ld_data.append(data)
            except (json.JSONDecodeError, TypeError):
                continue

    if json_ld_data:
        logger.info(f"Extracted {len(json_ld_data)} JSON-LD objects")

    return json_ld_data


def extract_listings_from_json_ld(
    json_ld_data: List[Dict[str, Any]],
    base_url: str
) -> List[Dict[str, Any]]:
    """
    Extract boat listings from JSON-LD structured data.

    Handles:
    - ItemList schema (listing pages)
    - Product schema (detail pages)
    - Vehicle schema (aggregate info)

    Args:
    json_ld_data: List of parsed JSON-LD objects
    base_url: Base URL for context

    Returns:
    List of extracted listing dictionaries
    """
    listings = []

    for data in json_ld_data:
        schema_type = data.get('@type', '')

        # ItemList - listing pages
        if schema_type == 'ItemList':
            items = data.get('itemListElement', [])
            for item in items:
                listing = _extract_item_list_entry(item, base_url)
                if listing:
                    listings.append(listing)

        # Product - detail pages
        elif schema_type == 'Product':
            listing = _extract_product_schema(data, base_url)
            if listing:
                listings.append(listing)

    if listings:
        logger.info(f"Extracted {len(listings)} listings from JSON-LD")

    return listings


def _extract_item_list_entry(item: Dict, base_url: str) -> Optional[Dict[str, Any]]:
    """Extract listing from ItemList entry."""
    listing = {
        'title': item.get('name', ''),
        'listing_url': item.get('url', ''),
        'main_image_url': item.get('image', ''),
        'source_site': urlparse(base_url).netloc,
    }

    # Parse year/make/model from title
    title = listing['title']
    match = re.match(r'(\d{4})\s+(.+?)\s+(.+)$', title)
    if match:
        listing['year'] = int(match.group(1))
        listing['make'] = match.group(2)
        listing['model'] = match.group(3)

    return listing if listing['title'] else None


def _extract_product_schema(data: Dict, base_url: str) -> Optional[Dict[str, Any]]:
    """Extract listing from Product schema."""
    listing = {
        'title': data.get('name', ''),
        'description': data.get('description', ''),
        'main_image_url': data.get('image', ''),
        'listing_url': data.get('url', ''),
        'listing_id': str(data.get('productID', '')),
        'source_site': urlparse(base_url).netloc,
    }

    # Parse title
    title = listing['title']
    match = re.match(r'(\d{4})\s+(.+?)\s+(.+)$', title)
    if match:
        listing['year'] = int(match.group(1))
        listing['make'] = match.group(2)
        listing['model'] = match.group(3)

    # Extract price from offers
    offers = data.get('offers', {})
    if isinstance(offers, dict):
        price = offers.get('price')
        if price is not None:
            try:
                listing['price'] = float(price)
            except (ValueError, TypeError):
                pass
        listing['price_currency'] = offers.get('priceCurrency', 'USD')

        # Location
        location = offers.get('availableAtOrFrom', {})
        if isinstance(location, dict):
            address = location.get('address', {})
            if isinstance(address, dict):
                city = address.get('addressLocality', '')
                region = address.get('addressRegion', '')
                if city and region:
                    listing['location'] = f"{city}, {region}"
                elif city:
                    listing['location'] = city

    # Brand
    brand = data.get('brand', {})
    if isinstance(brand, dict):
        listing['make'] = brand.get('name', listing.get('make', ''))

    # Condition
    condition = data.get('itemCondition', '')
    if 'used' in condition.lower():
        listing['condition'] = 'used'
    elif 'new' in condition.lower():
        listing['condition'] = 'new'

    return listing if listing.get('title') else None
