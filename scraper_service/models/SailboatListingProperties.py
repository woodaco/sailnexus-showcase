"""
SailboatListingProperties class from models.py
"""
from pydantic import BaseModel, Field
from .SchemaProperty import SchemaProperty


class SailboatListingProperties(BaseModel):
    """Properties for sailboat listing schema"""
    # REQUIRED FIELDS
    title: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="The listing title/name"))
    price: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="The asking price (numeric value only, remove currency symbols and commas)"))
    make: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="The manufacturer/builder (e.g., Catalina, Beneteau, Hunter)"))
    model: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="The model name (e.g., 380, Oceanis 41)"))
    year: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="The year of manufacture"))
    length_overall: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="The overall length in feet (numeric, remove 'ft')"))
    source_url: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="The URL to the full listing details"))
    source: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Website name (YachtWorld, Boats.com, etc.)"))
    
    # IDENTIFICATION
    external_listing_id: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Listing ID from the source website"))
    boat_type: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Sailboat, Motorboat, etc."))
    
    # LOCATION DETAILS
    city: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="The city location"))
    state: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="The state/province"))
    country: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="The country"))
    latitude: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="GPS latitude coordinate"))
    longitude: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="GPS longitude coordinate"))
    
    # PHYSICAL SPECIFICATIONS
    beam: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Width in feet (numeric)"))
    draft: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Depth in feet (numeric)"))
    displacement: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Weight in pounds (numeric)"))
    
    # CONSTRUCTION
    hull_material: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Hull construction material (Fiberglass, Steel, Wood, etc.)"))
    hull_configuration: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Hull type (Monohull, Catamaran, Trimaran)"))
    keel_type: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Keel configuration (Full keel, Fin keel, Wing keel, etc.)"))
    
    # SAIL CONFIGURATION
    rig_type: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Sail rig type (Sloop, Cutter, Ketch, etc.)"))
    mainsail_area: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Mainsail area in square feet"))
    jib_area: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Jib area in square feet"))
    total_sail_area: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Total sail area in square feet"))
    
    # ENGINE DETAILS
    engine_type: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Engine fuel type (Diesel, Gas, Electric, Outboard, etc.)"))
    engine_make: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Engine manufacturer"))
    engine_horsepower: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Engine horsepower (numeric)"))
    engine_year: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Engine year (numeric)"))
    engine_hours: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Engine hours (numeric)"))

    # DESCRIPTION & CONTENT
    description: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="The full listing description text - extract ALL paragraphs completely, do not truncate or summarize"))
    short_description: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="A brief 1-2 sentence summary of the boat"))
    condition: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Boat condition (Excellent, Good, Fair, Project, etc.)"))

    # IMAGES
    main_image_url: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="URL of the primary/hero image for the listing"))
    images: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="array", description="Array of all image URLs found on the listing page"))

    # BROKER/SELLER INFO
    broker_name: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Name of the broker or seller"))
    broker_phone: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Contact phone number"))
    broker_email: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Contact email address"))
    broker_company: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Brokerage or dealer company name"))

    # EQUIPMENT & FEATURES
    equipment: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="array", description="List of equipment and features included with the boat"))
    recent_upgrades: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="array", description="List of recent upgrades or improvements made to the boat"))

    # ADDITIONAL SPECIFICATIONS
    fuel_capacity: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Fuel tank capacity in gallons"))
    water_capacity: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Water tank capacity in gallons"))
    holding_tank: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Holding tank capacity in gallons"))
    berths: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Number of berths/sleeping positions"))
    heads: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Number of heads/bathrooms"))
    cabins: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Number of cabins"))