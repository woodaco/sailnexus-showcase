"""ASP.NET client wire-format stability.

Round-trips Pydantic BoatListing to JSON and asserts the keys match
the JsonPropertyName attributes on the .NET ExtractedListingData DTO.
"""
from __future__ import annotations

import json
import os
import sys


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from schemas.boat_listing_schema import BoatListing


def _dump_wire(listing: BoatListing) -> dict:
    return json.loads(listing.model_dump_json(by_alias=True, exclude_none=False))


def test_length_serializes_as_length_overall():
    listing = BoatListing(title="Test", length=41.5)
    wire = _dump_wire(listing)
    assert "length_overall" in wire
    assert wire["length_overall"] == 41.5
    assert "length" not in wire


def test_round_trip_via_wire_name_preserves_value():
    incoming_wire = {"title": "Test", "length_overall": 29.5}
    listing = BoatListing(**incoming_wire)
    assert listing.length == 29.5
    out = _dump_wire(listing)
    assert out["length_overall"] == 29.5


def test_populate_by_name_still_accepts_python_attr_name():
    listing = BoatListing(title="T", length=33)
    assert listing.length == 33.0


def test_title_required_field_is_present_on_wire():
    listing = BoatListing(title="1976 Westsail 32 Ketch")
    wire = _dump_wire(listing)
    assert wire["title"] == "1976 Westsail 32 Ketch"


def test_price_strips_currency_symbols_from_string_input():
    listing = BoatListing(title="T", price="$289,000")
    wire = _dump_wire(listing)
    assert wire["price"] == 289000.0


def test_serialization_omits_nothing_by_default():
    listing = BoatListing(title="T")
    wire = _dump_wire(listing)
    assert wire["title"] == "T"
    assert "price" in wire
    assert wire["price"] is None


def test_listing_url_serialises_as_source_url():
    listing = BoatListing(title="T", listing_url="https://marina.example/1")
    wire = _dump_wire(listing)
    assert wire["source_url"] == "https://marina.example/1"
    assert "listing_url" not in wire


def test_listing_url_accepts_wire_name_on_input():
    listing = BoatListing(title="T", source_url="https://marina.example/1")  # type: ignore[call-arg]
    assert listing.listing_url == "https://marina.example/1"


def test_listing_id_serialises_as_external_listing_id():
    listing = BoatListing(title="T", listing_id="abc-123")
    wire = _dump_wire(listing)
    assert wire["external_listing_id"] == "abc-123"
    assert "listing_id" not in wire


def test_listing_id_accepts_wire_name_on_input():
    listing = BoatListing(title="T", external_listing_id="abc-123")  # type: ignore[call-arg]
    assert listing.listing_id == "abc-123"


def test_source_site_serialises_as_source():
    listing = BoatListing(title="T", source_site="yachtworld")
    wire = _dump_wire(listing)
    assert wire["source"] == "yachtworld"
    assert "source_site" not in wire


def test_source_site_accepts_wire_name_on_input():
    listing = BoatListing(title="T", source="yachtworld")  # type: ignore[call-arg]
    assert listing.source_site == "yachtworld"


def test_image_urls_serialises_as_images():
    listing = BoatListing(
        title="T",
        image_urls=["https://cdn/1.jpg", "https://cdn/2.jpg"],
    )
    wire = _dump_wire(listing)
    assert wire["images"] == ["https://cdn/1.jpg", "https://cdn/2.jpg"]
    assert "image_urls" not in wire


def test_image_urls_accepts_wire_name_on_input():
    listing = BoatListing(title="T", images=["a"])  # type: ignore[call-arg]
    assert listing.image_urls == ["a"]


def test_full_round_trip_uses_only_seeder_wire_names():
    listing = BoatListing(
        title="1976 Westsail 32 Ketch",
        make="Westsail",
        model="32",
        year=1976,
        price=65000,
        length=32,
        listing_url="https://marina.example/westsail-32",
        listing_id="ws-32-001",
        source_site="YachtWorld",
        main_image_url="https://cdn/1.jpg",
        image_urls=["https://cdn/1.jpg", "https://cdn/2.jpg"],
    )
    wire = _dump_wire(listing)

    assert wire["length_overall"] == 32.0
    assert wire["source_url"] == "https://marina.example/westsail-32"
    assert wire["external_listing_id"] == "ws-32-001"
    assert wire["source"] == "YachtWorld"
    assert wire["images"] == ["https://cdn/1.jpg", "https://cdn/2.jpg"]

    for python_only in ("length", "listing_url", "listing_id",
                         "source_site", "image_urls"):
        assert python_only not in wire, (
            f"attr name {python_only!r} leaked to wire"
        )
