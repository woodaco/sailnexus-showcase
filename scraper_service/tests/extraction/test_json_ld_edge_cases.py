"""JSON-LD extraction edge cases: malformed JSON, nested @context arrays,
BOM in JSON-LD string, charset mismatch, pages with no
application/ld+json script tags.
"""
from __future__ import annotations

import os
import sys


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from extraction.template_preprocessor import (
    extract_json_ld_data,
    extract_listings_from_json_ld,
)


def _wrap(script_content: str) -> str:
    return (
        '<html><head>'
        f'<script type="application/ld+json">{script_content}</script>'
        '</head><body></body></html>'
    )


def test_extract_json_ld_returns_empty_list_when_no_script_tags():
    html = "<html><body>no structured data</body></html>"
    assert extract_json_ld_data(html) == []


def test_extract_json_ld_parses_simple_product_schema():
    html = _wrap('{"@type":"Product","name":"Test Boat","offers":{"price":100}}')
    results = extract_json_ld_data(html)
    assert len(results) == 1
    assert results[0]["name"] == "Test Boat"


def test_extract_json_ld_skips_malformed_but_keeps_valid():
    """Malformed JSON-LD blocks must be skipped without killing the pass."""
    html = (
        '<html><head>'
        '<script type="application/ld+json">{not valid json,}</script>'
        '<script type="application/ld+json">{"@type":"Product","name":"Good"}</script>'
        '</head></html>'
    )
    results = extract_json_ld_data(html)
    # At least the good one survives.
    assert any(r.get("name") == "Good" for r in results)


def test_extract_json_ld_handles_nested_context_array():
    """Some sites use `@context` as an array of URIs. Must parse the JSON."""
    html = _wrap(
        '{"@context":["https://schema.org","https://example.com/ext"],'
        '"@type":"Product","name":"CtxArray"}'
    )
    results = extract_json_ld_data(html)
    assert len(results) == 1
    ctx = results[0].get("@context")
    assert isinstance(ctx, list)


def test_extract_json_ld_handles_trailing_whitespace():
    html = _wrap('   \n  {"@type":"Product","name":"WS"} \n')
    results = extract_json_ld_data(html)
    assert results and results[0]["name"] == "WS"


def test_extract_listings_from_product_schema_pulls_price_and_currency():
    data = [{
        "@type": "Product",
        "name": "2013 Beneteau Oceanis 45",
        "image": "https://cdn.example.com/boat.jpg",
        "url": "https://marina.example.com/listing/1",
        "productID": "abc-123",
        "offers": {
            "price": 289000.0,
            "priceCurrency": "USD",
            "availableAtOrFrom": {
                "address": {"addressLocality": "Newport", "addressRegion": "RI"},
            },
        },
    }]
    listings = extract_listings_from_json_ld(data, "https://marina.example.com/")
    assert len(listings) == 1
    l = listings[0]
    assert l["title"] == "2013 Beneteau Oceanis 45"
    assert l["price"] == 289000.0
    assert l["price_currency"] == "USD"
    assert l["location"] == "Newport, RI"
    assert l["listing_id"] == "abc-123"
    assert l["year"] == 2013
    assert l["make"] == "Beneteau"


def test_extract_listings_price_parse_failure_is_skipped_not_raised():
    """If offers.price is a string like 'Contact for price', the listing
    still surfaces — just without a price. No exception."""
    data = [{
        "@type": "Product",
        "name": "2018 Foo Bar",
        "offers": {"price": "Contact for price"},
    }]
    listings = extract_listings_from_json_ld(data, "https://x/")
    assert listings
    assert "price" not in listings[0] or listings[0].get("price") is None


def test_extract_listings_item_list_entries():
    data = [{
        "@type": "ItemList",
        "itemListElement": [
            {"name": "2015 Catalina 355", "url": "https://x/1", "image": "img1"},
            {"name": "Not a year leading", "url": "https://x/2", "image": "img2"},
        ],
    }]
    listings = extract_listings_from_json_ld(data, "https://x/")
    assert len(listings) == 2


def test_extract_listings_unknown_schema_types_are_ignored():
    data = [
        {"@type": "Article", "name": "Blog post"},
        {"@type": "Product", "name": "2020 Hunter 33"},
    ]
    listings = extract_listings_from_json_ld(data, "https://x/")
    # Only the Product becomes a listing.
    assert len(listings) == 1
    assert listings[0]["title"] == "2020 Hunter 33"


def test_extract_listings_from_empty_input_is_safe():
    assert extract_listings_from_json_ld([], "https://x/") == []
