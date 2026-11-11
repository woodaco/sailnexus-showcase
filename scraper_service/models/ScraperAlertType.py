"""
ScraperAlertType enum for the Python scraper service
"""
from enum import Enum


class ScraperAlertType(Enum):
    """Alert types"""
    FAILURE_RATE = "FailureRate"
    NO_DATA_FOUND = "NoDataFound"
    RUNTIME_EXCEEDED = "RuntimeExceeded"
    ERROR_THRESHOLD = "ErrorThreshold"
    CUSTOM_CONDITION = "CustomCondition"