"""
BoatSpecsDataType enum for the Python scraper service
"""
from enum import Enum


class BoatSpecsDataType(Enum):
    """Data types for boat specifications scraping"""
    BOAT_SPECS = "boat_specs"
    SAILBOAT_LISTING = "sailboat_listing"
    BOAT_REVIEW = "boat_review"
    BOAT_IMAGES = "boat_images"