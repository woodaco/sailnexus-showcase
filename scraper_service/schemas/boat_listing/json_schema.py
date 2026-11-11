"""JSON schema dict for boat listing extraction.

Used with LLM extraction (json_mode / structured outputs) to constrain
the model output shape. Mirrors the field set on
:class:`schemas.boat_listing.model.BoatListing`.
"""

from typing import Any, Dict


def get_boat_listing_schema() -> Dict[str, Any]:
    """
    Returns the JSON schema for boat listing extraction.
    Used with LLM extraction to extract boat for-sale listings.
    """
    return {
        "type": "object",
        "properties": {
            "listings": {
                "type": "array",
                "description": "Array of boat listings found on the page",
                "items": {
                    "type": "object",
                    "properties": {
                        "title": {
                            "type": "string",
                            "description": "Full listing title (e.g., '2013 Beneteau Oceanis 45')",
                            "minLength": 1
                        },
                        "price": {
                            "type": "number",
                            "description": "Asking price (numeric, no currency symbol)",
                            "minimum": 0
                        },
                        "price_currency": {
                            "type": "string",
                            "description": "Currency code",
                            "enum": ["USD", "EUR", "GBP", "CAD", "AUD"],
                            "default": "USD"
                        },
                        "price_status": {
                            "type": "string",
                            "description": "Listing price status",
                            "enum": ["listed", "reduced", "contact", "auction"]
                        },
                        "year": {
                            "type": "integer",
                            "description": "Year of manufacture",
                            "minimum": 1800,
                            "maximum": 2030
                        },
                        "make": {
                            "type": "string",
                            "description": "Manufacturer/brand name"
                        },
                        "model": {
                            "type": "string",
                            "description": "Model name"
                        },
                        "length": {
                            "type": "number",
                            "description": "Length overall in feet",
                            "minimum": 1,
                            "maximum": 500
                        },
                        "beam": {
                            "type": "number",
                            "description": "Beam/width in feet",
                            "minimum": 1,
                            "maximum": 100
                        },
                        "draft": {
                            "type": "number",
                            "description": "Draft depth in feet",
                            "minimum": 0.5,
                            "maximum": 50
                        },
                        "boat_class": {
                            "type": "string",
                            "description": "Boat class (monohull, catamaran, etc.)"
                        },
                        "boat_type": {
                            "type": "string",
                            "description": "Boat type",
                            "enum": ["sail", "power", "other"],
                            "default": "sail"
                        },
                        "hull_material": {
                            "type": "string",
                            "description": "Hull material"
                        },
                        "engine_info": {
                            "type": "string",
                            "description": "Engine description"
                        },
                        "engine_make": {
                            "type": "string",
                            "description": "Engine manufacturer (e.g. Yanmar, Volvo, Perkins)"
                        },
                        "engine_model": {
                            "type": "string",
                            "description": "Engine model designation (e.g. 4JH-TE, MD21A)"
                        },
                        "engine_hours": {
                            "type": "integer",
                            "description": "Engine hours",
                            "minimum": 0
                        },
                        "total_power": {
                            "type": "integer",
                            "description": "Total engine power in HP",
                            "minimum": 0
                        },
                        "fuel_type": {
                            "type": "string",
                            "description": "Fuel type",
                            "enum": ["diesel", "gasoline", "electric", "hybrid", "none"]
                        },
                        "condition": {
                            "type": ["string", "null"],
                            "description": "Condition grade (not listing status). null if unknown.",
                            "enum": ["new", "excellent", "good", "fair", "poor", None]
                        },
                        "location": {
                            "type": "string",
                            "description": "Location (city, state/country)"
                        },
                        "country": {
                            "type": "string",
                            "description": "Country code"
                        },
                        "listing_url": {
                            "type": "string",
                            "description": "URL to listing detail page"
                        },
                        "listing_id": {
                            "type": "string",
                            "description": "Unique listing ID from source"
                        },
                        "source_site": {
                            "type": "string",
                            "description": "Source marketplace name (e.g. yachtworld, boattrader, sailboatlistings)"
                        },
                        "main_image_url": {
                            "type": "string",
                            "description": "Primary listing image URL"
                        },
                        "image_urls": {
                            "type": "array",
                            "description": "All listing image URLs",
                            "items": {"type": "string"}
                        },
                        "image_count": {
                            "type": "integer",
                            "description": "Total number of images",
                            "minimum": 0
                        },
                        "description": {
                            "type": ["string", "null"],
                            "description": "Polished 2-4 paragraph marketing synthesis from seller prose + structured fields. Paragraph breaks as '\\n\\n'. No null tokens, no spec dumps, no duplicates, no bullets/headings/markdown. 150-350 words. Ground every claim in seller text or extracted fields."
                        },
                        "seller_name": {
                            "type": "string",
                            "description": "Seller/dealer name"
                        },
                        "seller_type": {
                            "type": "string",
                            "description": "Seller type",
                            "enum": ["dealer", "broker", "private"]
                        },
                        "cabins": {
                            "type": "integer",
                            "description": "Number of cabins/staterooms",
                            "minimum": 0
                        },
                        "berths": {
                            "type": "integer",
                            "description": "Number of berths/sleeping places",
                            "minimum": 0
                        },
                        "heads": {
                            "type": "integer",
                            "description": "Number of heads/bathrooms",
                            "minimum": 0
                        },
                        "water_capacity": {
                            "type": "number",
                            "description": "Fresh water tank capacity in gallons",
                            "minimum": 0
                        },
                        "fuel_capacity": {
                            "type": "number",
                            "description": "Fuel tank capacity in gallons",
                            "minimum": 0
                        },
                        "holding_tank_capacity": {
                            "type": "number",
                            "description": "Holding tank capacity in gallons",
                            "minimum": 0
                        },
                        "bridge_clearance": {
                            "type": "number",
                            "description": "Bridge clearance / mast height in feet",
                            "minimum": 0
                        },
                        "keel_type": {
                            "type": "string",
                            "description": "Keel type (fin keel, full keel, wing keel, etc.)"
                        },
                        "rig_type": {
                            "type": "string",
                            "description": "Rig type (sloop, cutter, ketch, schooner, etc.)"
                        },
                        "cruising_speed": {
                            "type": "number",
                            "description": "Cruising speed in knots",
                            "minimum": 0
                        },
                        "max_speed": {
                            "type": "number",
                            "description": "Maximum speed in knots",
                            "minimum": 0
                        },
                        "equipment": {
                            "type": "array",
                            "items": {"type": "string"},
                            "description": "Mechanical/deck equipment as a list of short strings (e.g. winches, anchors, davits, canvas, rigging). Do not wrap items in objects."
                        },
                        "electronics": {
                            "type": "array",
                            "items": {"type": "string"},
                            "description": "Navigation and electronics as a list of short strings (e.g. chartplotter, radar, AIS, autopilot, VHF). Do not wrap items in objects."
                        },
                        "safety_equipment": {
                            "type": "array",
                            "items": {"type": "string"},
                            "description": "Safety equipment as a list of short strings (e.g. liferaft, EPIRB, flares, fire extinguishers, life jackets). Do not wrap items in objects."
                        }
                    },
                    "required": ["title"]
                }
            },
            "total_count": {
                "type": "integer",
                "description": "Total number of listings available"
            },
            "current_page": {
                "type": "integer",
                "description": "Current page number"
            },
            "total_pages": {
                "type": "integer",
                "description": "Total number of pages"
            },
            "has_more": {
                "type": "boolean",
                "description": "Whether more pages exist"
            },
            "next_page_url": {
                "type": "string",
                "description": "URL to next page"
            }
        },
        "required": ["listings"]
    }
