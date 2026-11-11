"""Field-parity drift guard between Pydantic ``BoatListing`` and the
seeded ``FieldSchemas`` catalog (``Data/ExtractionTemplatesSeeder.cs``).
"""

from schemas.boat_listing.model import BoatListing


def _pydantic_wire_name(name: str, field) -> str:
    """Resolve the wire name a Pydantic field will serialize to.

    Prefers ``serialization_alias``, then falls back to the Python attr
    name. This is the name that ends up in JSON — and therefore the name
    that must match the seeded FieldSchema row.
    """
    alias = getattr(field, "serialization_alias", None)
    return alias if alias else name


def assert_field_parity(seeded_field_names: set[str]) -> None:
    """Fail loud on Python ↔ C# seeder field-catalog drift.

    The production prompt catalog lives in `Data/ExtractionTemplatesSeeder.cs`
    (`BoatListingFields`). It drives the ``{{field_list}}`` the LLM sees
    and the keys the DB-driven ``JsonValidator`` looks up. The Pydantic
    ``BoatListing`` model is used by the fixtures tool and by the Pydantic
    test suite — so its serialized JSON must use the same wire names as
    the seeded catalog, or round-trips silently drop values.

    Call once at service startup after the bootstrap pulls FieldSchemas.

    Checks (in order):

    1. Every REQUIRED Pydantic field (by wire name, i.e.
    ``serialization_alias`` when set, else attr name) must be present
    in the seeded catalog. Missing a required field means the LLM is
    never told to emit it.
    2. Every OPTIONAL Pydantic field's wire name that *is* matched to a
    real attribute concept in the seeder (i.e. not a Pydantic-only
    side field) must share a name with a seeded row. We detect that
    by walking the attr→wire mapping and flagging any wire name that
    would collide with a seeded row under a *different* attr name —
    that's the fingerprint of a rename-in-one-place drift.

    Args:
    seeded_field_names: Set of ``field_name`` strings from the
    backend's FieldSchemas table (the C# source of truth for
    what the LLM is told to emit).

    Raises:
    RuntimeError: On any of the drift classes above. Message names
    the divergent fields so the operator can identify which
    side (C# vs Python) is out of sync.
    """
    required_missing: list[str] = []
    for name, field in BoatListing.model_fields.items():
        if not field.is_required():
            continue
        wire = _pydantic_wire_name(name, field)
        if wire not in seeded_field_names:
            required_missing.append(wire)
    if required_missing:
        raise RuntimeError(
            "Boat-listing field-schema drift: Pydantic BoatListing requires "
            f"fields {sorted(required_missing)} (by wire name) that are not "
            "present in the backend FieldSchemas catalog. Check "
            "Data/ExtractionTemplatesSeeder.cs BoatListingFields — add/rename "
            "rows to match the Python model, or set a serialization_alias on "
            "the Pydantic field that matches the seeded name."
        )

    # Rename-drift probe: if a Pydantic attr name matches a seeded row
    # but the attr's wire name (via serialization_alias) does NOT, that
    # means someone aliased one side without updating the other.
    rename_drifts: list[str] = []
    for name, field in BoatListing.model_fields.items():
        wire = _pydantic_wire_name(name, field)
        if wire == name:
            continue  # no alias in play
        # Attr name is in seeded catalog but wire name is not → seed
        # catalog still uses the old name.
        if name in seeded_field_names and wire not in seeded_field_names:
            rename_drifts.append(f"{name}→{wire}")
        # Wire name is seeded but attr name is also seeded under a
        # different row (double-seeded) — operator confusion hazard.
        if wire in seeded_field_names and name in seeded_field_names and wire != name:
            rename_drifts.append(f"{name} and {wire} both seeded")
    if rename_drifts:
        raise RuntimeError(
            "Boat-listing field-schema drift: Pydantic aliases do not line "
            f"up with the seeded catalog: {sorted(set(rename_drifts))}. "
            "Either update Data/ExtractionTemplatesSeeder.cs BoatListingFields "
            "to use the wire name the alias points to, or remove the stale alias."
        )
