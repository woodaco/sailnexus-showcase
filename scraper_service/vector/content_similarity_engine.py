"""Content Similarity Engine — re-export shim.

The implementation lives in :mod:`vector.content_similarity_pkg`, split
across focused mixin modules:

- ``base``: init/lifecycle, find_similar_content, helpers, metrics, cache
- ``search``: per-content-type vector-search backends, safe collection scroll
- ``clustering``: cluster_content_semantically, find_or_create_cluster
- ``analysis``: detect_duplicates, analyze_content_relationships, outliers
- ``pipelines``: cross-collection links, dup-detection / quality-prediction
  setup, statistical validation against similar boats
"""
from vector.content_similarity_pkg import ContentSimilarityEngine

__all__ = ["ContentSimilarityEngine"]
