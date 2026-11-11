"""Boat listing extraction schemas for marketplace sites.

This sub-package composes the Pydantic models, the JSON schema dict
used by the LLM extractor, and the field-parity drift guard. Public
symbols are re-exported here so legacy
``from schemas.boat_listing_schema import ...`` imports keep working
(via the ``schemas/boat_listing_schema.py`` shim).
"""

from schemas.boat_listing.model import BoatListing, BoatListingPage
from schemas.boat_listing.json_schema import get_boat_listing_schema
from schemas.boat_listing.parity import assert_field_parity

__all__ = [
    "BoatListing",
    "BoatListingPage",
    "get_boat_listing_schema",
    "assert_field_parity",
]
