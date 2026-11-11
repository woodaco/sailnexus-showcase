"""
Keyword-based URL relevance scoring for discovery prioritization.

This module provides intelligent URL ranking based on keyword matching,
helping prioritize URLs that are more likely to contain relevant boat listings
during web crawling and discovery operations.

Features:
- URL path keyword matching with word boundary detection
- Query parameter keyword matching
- Link text (anchor text) keyword matching
- Configurable weighting and case sensitivity
- Domain-specific sailboat terminology boosting
"""
import re
import logging
from typing import List, Optional, Set
from urllib.parse import urlparse, parse_qs, unquote

logger = logging.getLogger(__name__)

# Minimum keyword length accepted by the scorer (single-letter "keywords" are
# never useful and bloat the regex pattern set).
MIN_KEYWORD_LENGTH = 2

# Square-root exponent applied to the match-ratio for diminishing returns —
# prevents URLs matching every keyword from dominating ranking.
DIMINISHING_RETURNS_EXPONENT = 0.5

# Number of matches above which a URL is considered "high-relevance" and
# logged at debug level.
HIGH_RELEVANCE_MATCH_THRESHOLD = 3

# Maximum number of matched keywords to include in high-relevance debug logs.
MATCHED_KEYWORD_LOG_LIMIT = 5


class KeywordRelevanceScorer:
    """
    Scores URLs based on keyword relevance for prioritization in discovery.

    This scorer analyzes:
    - URL path segments (e.g., /boats/sailboat-listing)
    - Query parameters (e.g., ?type=sailboat&category=yachts)
    - Link/anchor text (e.g., "View Sailboat Details")

    The resulting score (0.0-1.0) indicates how relevant the URL is likely
    to be for finding boat listings.
    """

    # Default sailboat-related keywords for domain-specific scoring
    DEFAULT_BOAT_KEYWORDS = [
        'boat', 'yacht', 'sailboat', 'sailing', 'sail',
        'listing', 'sale', 'price', 'buy', 'sell',
        'vessel', 'marine', 'nautical', 'cruiser', 'racer',
        'ketch', 'sloop', 'catamaran', 'trimaran', 'monohull',
        'specifications', 'specs', 'details', 'view', 'search'
    ]

    def __init__(
        self,
        keywords: List[str],
        weight: float = 0.7,
        case_sensitive: bool = False,
        include_default_boat_keywords: bool = True
    ):
        """
        Initialize the keyword relevance scorer.

        Args:
        keywords: List of keywords to search for in URLs
        weight: Maximum weight to apply for keyword matches (0.0-1.0)
        case_sensitive: Whether keyword matching is case-sensitive
        include_default_boat_keywords: Whether to include default boat-related keywords
        """
        self.weight = max(0.0, min(1.0, weight))  # Clamp to 0.0-1.0
        self.case_sensitive = case_sensitive

        # Build keyword set
        all_keywords: Set[str] = set()

        # Add user-provided keywords
        for kw in keywords:
            kw = kw.strip()
            if len(kw) >= MIN_KEYWORD_LENGTH:
                if not case_sensitive:
                    kw = kw.lower()
                all_keywords.add(kw)

        # Optionally add default boat keywords
        if include_default_boat_keywords:
            for kw in self.DEFAULT_BOAT_KEYWORDS:
                if not case_sensitive:
                    kw = kw.lower()
                all_keywords.add(kw)

        self.keywords = list(all_keywords)

        # Compile regex patterns for efficient matching
        # Use word boundary matching for accuracy
        flags = 0 if case_sensitive else re.IGNORECASE
        self._patterns = []
        for kw in self.keywords:
            try:
                pattern = re.compile(rf'\b{re.escape(kw)}\b', flags)
                self._patterns.append(pattern)
            except re.error as e:
                logger.warning(f"Invalid keyword pattern '{kw}': {e}")

        logger.debug(f"KeywordRelevanceScorer initialized with {len(self._patterns)} keyword patterns")

    def score(self, url: str, link_text: Optional[str] = None) -> float:
        """
        Calculate relevance score for a URL based on keyword matches.

        Args:
        url: The URL to score
        link_text: Optional anchor/link text associated with the URL

        Returns:
        Relevance score from 0.0 (no matches) to weight (all keywords match)
        """
        if not url or not self._patterns:
            return 0.0

        try:
            # Parse URL components
            parsed = urlparse(url)

            # Build searchable text from URL components
            searchable_parts = []

            # Add path (replace separators with spaces for word matching)
            if parsed.path:
                path_text = unquote(parsed.path)
                path_text = path_text.replace('/', ' ').replace('-', ' ').replace('_', ' ')
                searchable_parts.append(path_text)

            # Add query parameters (both keys and values)
            if parsed.query:
                query_params = parse_qs(parsed.query)
                for key, values in query_params.items():
                    searchable_parts.append(key.replace('_', ' ').replace('-', ' '))
                    for val in values:
                        searchable_parts.append(unquote(val).replace('_', ' ').replace('-', ' '))

            # Add hostname (for domain-specific matching)
            if parsed.netloc:
                # Extract domain without TLD for matching
                domain_parts = parsed.netloc.split('.')
                for part in domain_parts[:-1]:  # Exclude TLD
                    searchable_parts.append(part.replace('-', ' '))

            # Add link text if provided
            if link_text:
                searchable_parts.append(link_text)

            # Combine all parts into searchable string
            searchable = ' '.join(searchable_parts)
            if not self.case_sensitive:
                searchable = searchable.lower()

            # Count keyword matches
            matches = 0
            matched_keywords = []
            for i, pattern in enumerate(self._patterns):
                if pattern.search(searchable):
                    matches += 1
                    matched_keywords.append(self.keywords[i])

            if matches == 0:
                return 0.0

            # Calculate score as proportion of keywords matched, scaled by weight
            # Use diminishing returns: first matches are worth more
            # This prevents URLs with ALL keywords from being over-prioritized
            match_ratio = matches / len(self._patterns)

            # Apply square root for diminishing returns (e.g., 4 of 16 keywords = 0.5 score, not 0.25)
            adjusted_ratio = match_ratio ** DIMINISHING_RETURNS_EXPONENT

            final_score = min(1.0, adjusted_ratio * self.weight)

            if matches >= HIGH_RELEVANCE_MATCH_THRESHOLD:
                logger.debug(
                    f"URL scored {final_score:.3f} ({matches} matches: "
                    f"{matched_keywords[:MATCHED_KEYWORD_LOG_LIMIT]}...): {url[:80]}"
                )

            return final_score

        except Exception as e:
            logger.warning(f"Error scoring URL '{url[:50]}...': {e}")
            return 0.0

    def score_batch(self, urls: List[str], link_texts: Optional[List[Optional[str]]] = None) -> List[float]:
        """
        Score multiple URLs efficiently.

        Args:
        urls: List of URLs to score
        link_texts: Optional list of corresponding link texts

        Returns:
        List of relevance scores in the same order as input URLs
        """
        if link_texts is None:
            link_texts = [None] * len(urls)

        return [
            self.score(url, link_text)
            for url, link_text in zip(urls, link_texts)
        ]

    @classmethod
    def create_from_query(
        cls,
        query: str,
        weight: float = 0.7,
        min_word_length: int = 3
    ) -> 'KeywordRelevanceScorer':
        """
        Create a scorer from a natural language search query.

        Args:
        query: Search query string (e.g., "1980 catalina 27 sailboat")
        weight: Maximum score weight
        min_word_length: Minimum word length to include as keyword

        Returns:
        KeywordRelevanceScorer configured with query keywords
        """
        # Extract meaningful words from query
        words = query.split()
        keywords = [
            word.strip().lower()
            for word in words
            if len(word.strip()) >= min_word_length
        ]

        # Remove common stopwords that aren't useful for URL matching
        stopwords = {'the', 'and', 'for', 'with', 'from', 'that', 'this', 'are', 'was', 'has'}
        keywords = [kw for kw in keywords if kw not in stopwords]

        logger.debug(f"Created scorer from query '{query}' with keywords: {keywords}")

        return cls(
            keywords=keywords,
            weight=weight,
            case_sensitive=False,
            include_default_boat_keywords=True
        )
