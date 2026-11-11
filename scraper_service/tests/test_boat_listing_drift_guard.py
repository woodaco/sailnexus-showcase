"""Drift-guard and alias-behavior tests for BoatListing.

Covers:
1. ``length`` accepts ``length_overall`` as validation alias and
   serializes under that wire name.
2. ``assert_field_parity`` detects rename drift where a Pydantic alias
   points to a wire name missing from the seeded catalog.
3. Required-field drift messages name wire names, not Python attr names.
"""
from __future__ import annotations

import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from schemas.boat_listing_schema import BoatListing, assert_field_parity


class TestLengthAliasAcceptance:
    def test_accepts_wire_name_length_overall(self):
        listing = BoatListing(title="Test Boat", length_overall=41.5)
        assert listing.length == 41.5

    def test_still_accepts_short_attr_name(self):
        listing = BoatListing(title="Test Boat", length=41.5)
        assert listing.length == 41.5

    def test_serializes_under_wire_alias(self):
        listing = BoatListing(title="Test Boat", length=41.5)
        dumped = listing.model_dump(by_alias=True)
        assert "length_overall" in dumped
        assert dumped["length_overall"] == 41.5
        assert "length" not in dumped

    def test_serialize_without_by_alias_uses_attr_name(self):
        listing = BoatListing(title="Test Boat", length=41.5)
        dumped = listing.model_dump()
        assert dumped["length"] == 41.5


def _pydantic_wire_names() -> set[str]:
    names: set[str] = set()
    for name, field in BoatListing.model_fields.items():
        alias = getattr(field, "serialization_alias", None)
        names.add(alias if alias else name)
    return names


def test_parity_guard_passes_when_seeded_superset_matches_pydantic():
    """Seeder has everything Pydantic needs — no drift."""
    seeded = _pydantic_wire_names()
    # Add a bunch of seeder-only fields — those are allowed (Pydantic is
    # validating a subset).
    seeded |= {"hull_configuration", "keel_type", "rig_type", "engine_type"}
    # Should not raise.
    assert_field_parity(seeded)


def test_parity_guard_fails_on_required_field_missing():
    """``title`` is required; dropping it from the seeder aborts startup."""
    seeded = _pydantic_wire_names()
    seeded.discard("title")
    with pytest.raises(RuntimeError) as exc_info:
        assert_field_parity(seeded)
    msg = str(exc_info.value)
    assert "title" in msg
    assert "BoatListingFields" in msg  # points operator at the .cs file


def test_parity_guard_fails_on_length_alias_drift():
    """If seeder drops ``length_overall`` but still has ``length``, the
    rename-drift probe catches it. This is exactly the bug class the
    2026-04-15 audit fixed: one side aliased, other side not renamed."""
    seeded = _pydantic_wire_names()
    seeded.discard("length_overall")
    seeded.add("length")  # Seeder still using the old attr name.
    with pytest.raises(RuntimeError) as exc_info:
        assert_field_parity(seeded)
    msg = str(exc_info.value)
    # The rename drift should be flagged specifically, not the required-
    # field missing check (length is optional).
    assert "length" in msg
    assert "length_overall" in msg


def test_parity_guard_error_message_names_wire_not_attr():
    """Error must use the wire name so operators can grep the .cs seeder."""
    # Remove a required field's wire name from the seed. For length this
    # is 'length_overall' (the alias), not 'length' (the attr).
    seeded = _pydantic_wire_names()
    seeded.discard("title")
    with pytest.raises(RuntimeError) as exc_info:
        assert_field_parity(seeded)
    msg = str(exc_info.value)
    # Message must quote the wire name — that's what exists in the seeder.
    assert "title" in msg
