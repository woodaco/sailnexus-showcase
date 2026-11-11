"""
Boilerplate Detection Module

Provides intelligent template detection and content extraction using
page comparison across a domain. Learns what's template (common across pages)
vs unique content (different per page - the actual boat listings).
"""

from .template_detector import TemplateDetector, get_template_detector

__all__ = ['TemplateDetector', 'get_template_detector']
