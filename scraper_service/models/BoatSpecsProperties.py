"""
BoatSpecsProperties class from models.py
"""
from pydantic import BaseModel, Field
from .SchemaProperty import SchemaProperty


class BoatSpecsProperties(BaseModel):
    """Properties for boat specifications schema - sailboatdata.com style"""
    # IDENTIFICATION
    make: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Boat manufacturer (e.g., Catalina, Hunter)"))
    model: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Boat model name"))
    year_introduced: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Year first built/introduced"))
    year_discontinued: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Year production ended"))
    units_built: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="integer", description="Total number of boats built"))
    
    # DIMENSIONS
    loa: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Length Overall in feet"))
    lwl: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Length at Waterline in feet"))
    beam: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Beam width in feet"))
    draft: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Draft depth in feet"))
    displacement: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Displacement in pounds"))
    ballast: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Ballast weight in pounds"))
    
    # HULL CONFIGURATION
    hull_type: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Hull type description (e.g., 'Fin with rudder on skeg')"))
    construction: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Construction method/material"))
    ballast_type: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Ballast material (Iron, Lead, etc.)"))
    
    # RIGGING
    rigging_type: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Rigging configuration (e.g., 'Fractional Sloop')"))
    sail_area_reported: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Reported sail area in square feet"))
    
    # PERFORMANCE CALCULATIONS
    sail_area_displacement_ratio: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="S.A. / Displ. ratio"))
    ballast_displacement_ratio: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Bal. / Displ. ratio"))
    displacement_length_ratio: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Disp: / Len ratio"))
    comfort_ratio: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Comfort ratio"))
    capsize_screening_formula: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Capsize screening value"))
    hull_speed: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Hull speed in knots"))
    pounds_per_inch_immersion: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="number", description="Pounds/Inch Immersion"))
    
    # BUILDER/DESIGNER INFO
    designer: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Designer name"))
    builder_history: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Builder names and locations"))
    last_known_builder: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Most recent builder"))
    
    # ADDITIONAL INFO
    associations: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Class associations or websites"))
    historical_notes: SchemaProperty = Field(default_factory=lambda: SchemaProperty(type="string", description="Historical information and notes"))