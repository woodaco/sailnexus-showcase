"""Re-export shim for the boat-listing schema sub-package.

The implementation now lives in :mod:`schemas.boat_listing` (split into
``model``, ``json_schema``, and ``parity`` modules). This shim preserves
the historical ``from schemas.boat_listing_schema import ...`` import
path used across the codebase and tests.
"""

from schemas.boat_listing import (
    BoatListing,
    BoatListingPage,
    assert_field_parity,
    get_boat_listing_schema,
)

__all__ = [
    "BoatListing",
    "BoatListingPage",
    "get_boat_listing_schema",
    "assert_field_parity",
]
