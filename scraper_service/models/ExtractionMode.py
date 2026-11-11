"""
Extraction mode enumeration for configurable scraping strategies.
"""
from enum import Enum


class ExtractionMode(str, Enum):
    """
    Defines the extraction strategy to use for scraping.

    LLM: Use LLM for extraction - the ONLY supported method
    """
    LLM = "llm"

    @classmethod
    def from_string(cls, value: str) -> "ExtractionMode":
        """Convert string to ExtractionMode, always returns LLM."""
        return cls.LLM
