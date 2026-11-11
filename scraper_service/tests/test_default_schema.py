"""Tests that the default sailboat schema includes all important BoatListing fields."""
from engines.page_navigator import PageNavigator

def test_default_schema_has_critical_fields():
    nav = PageNavigator()
    schema = nav._get_default_sailboat_schema()
    properties = schema["items"]["properties"]
    critical_fields = [
        "title", "price", "currency", "year", "make", "model",
        "length_overall", "beam", "draft", "displacement",
        "hull_material", "keel_type", "rig_type",
        "engine_type", "engine_horsepower", "engine_hours", "fuel_type",
        "fuel_capacity", "water_capacity",
        "cabins", "berths", "heads",
        "city", "state", "country",
        "condition", "description",
        "broker_name", "broker_phone",
        "source_url", "main_image", "images",
    ]
    missing = [f for f in critical_fields if f not in properties]
    assert not missing, f"Default schema missing critical fields: {missing}"
