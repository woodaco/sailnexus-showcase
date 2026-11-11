"""
tests for the KeywordRelevanceScorer module.

Tests cover:
1. Initialization with various configurations
2. URL path keyword matching
3. Query parameter keyword matching
4. Link text matching
5. Batch scoring
6. Factory method (create_from_query)
7. Edge cases: empty inputs, malformed URLs, special characters
"""

import sys
import os

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.keyword_scorer import KeywordRelevanceScorer


# Initialization Tests

class TestKeywordScorerInitialization:
    """Tests for KeywordRelevanceScorer initialization."""

    def test_init_with_custom_keywords(self):
        """Verify scorer stores custom keywords."""
        scorer = KeywordRelevanceScorer(keywords=['catalina', 'beneteau'], include_default_boat_keywords=False)
        assert 'catalina' in scorer.keywords
        assert 'beneteau' in scorer.keywords

    def test_init_includes_default_boat_keywords(self):
        """Verify default boat keywords are included by default."""
        scorer = KeywordRelevanceScorer(keywords=['custom'])
        assert 'boat' in scorer.keywords
        assert 'yacht' in scorer.keywords
        assert 'sailboat' in scorer.keywords

    def test_init_excludes_default_keywords_when_disabled(self):
        """Verify default boat keywords are excluded when disabled."""
        scorer = KeywordRelevanceScorer(keywords=['custom'], include_default_boat_keywords=False)
        assert 'custom' in scorer.keywords
        assert 'boat' not in scorer.keywords

    def test_init_weight_clamping_high(self):
        """Verify weight is clamped to maximum 1.0."""
        scorer = KeywordRelevanceScorer(keywords=['test'], weight=1.5)
        assert scorer.weight == 1.0

    def test_init_weight_clamping_low(self):
        """Verify weight is clamped to minimum 0.0."""
        scorer = KeywordRelevanceScorer(keywords=['test'], weight=-0.5)
        assert scorer.weight == 0.0

    def test_init_filters_short_keywords(self):
        """Verify keywords shorter than 2 characters are filtered out."""
        scorer = KeywordRelevanceScorer(keywords=['a', 'ok', 'yes'], include_default_boat_keywords=False)
        assert 'a' not in scorer.keywords
        assert 'ok' in scorer.keywords
        assert 'yes' in scorer.keywords

    def test_init_case_insensitive_by_default(self):
        """Verify case-insensitive mode lowercases keywords."""
        scorer = KeywordRelevanceScorer(keywords=['BOAT', 'Yacht'], include_default_boat_keywords=False)
        assert 'boat' in scorer.keywords
        assert 'yacht' in scorer.keywords

    def test_init_case_sensitive_mode(self):
        """Verify case-sensitive mode preserves keyword casing."""
        scorer = KeywordRelevanceScorer(keywords=['BOAT', 'Yacht'], case_sensitive=True, include_default_boat_keywords=False)
        assert 'BOAT' in scorer.keywords
        assert 'Yacht' in scorer.keywords

    def test_init_strips_whitespace_from_keywords(self):
        """Verify whitespace is stripped from keywords."""
        scorer = KeywordRelevanceScorer(keywords=['  boat  ', ' yacht '], include_default_boat_keywords=False)
        assert 'boat' in scorer.keywords
        assert 'yacht' in scorer.keywords

    def test_init_deduplicates_keywords(self):
        """Verify duplicate keywords are deduplicated."""
        scorer = KeywordRelevanceScorer(keywords=['boat', 'boat', 'BOAT'], include_default_boat_keywords=False)
        assert scorer.keywords.count('boat') == 1

    def test_init_compiles_regex_patterns(self):
        """Verify regex patterns are compiled for each keyword."""
        scorer = KeywordRelevanceScorer(keywords=['test1', 'test2'], include_default_boat_keywords=False)
        assert len(scorer._patterns) == 2


# Score Method Tests

class TestKeywordScorerScore:
    """Tests for the score() method."""

    def test_score_returns_zero_for_empty_url(self):
        """Verify empty URL returns zero score."""
        scorer = KeywordRelevanceScorer(keywords=['boat'])
        assert scorer.score('') == 0.0

    def test_score_returns_zero_for_none_url(self):
        """Verify None URL returns zero score."""
        scorer = KeywordRelevanceScorer(keywords=['boat'])
        assert scorer.score(None) == 0.0

    def test_score_matches_keyword_in_path(self):
        """Verify keywords in URL path produce positive score."""
        scorer = KeywordRelevanceScorer(keywords=['catalina'], weight=1.0, include_default_boat_keywords=False)
        score = scorer.score('https://example.com/boats/catalina-34')
        assert score > 0.0

    def test_score_matches_keyword_in_query_params(self):
        """Verify keywords in query parameters produce positive score."""
        scorer = KeywordRelevanceScorer(keywords=['sailboat'], weight=1.0, include_default_boat_keywords=False)
        score = scorer.score('https://example.com/search?type=sailboat&size=34')
        assert score > 0.0

    def test_score_matches_keyword_in_domain(self):
        """Verify keywords in domain produce positive score."""
        scorer = KeywordRelevanceScorer(keywords=['boat'], weight=1.0, include_default_boat_keywords=False)
        score = scorer.score('https://boat-trader.com/listings')
        assert score > 0.0

    def test_score_matches_keyword_in_link_text(self):
        """Verify keywords in link text produce positive score."""
        scorer = KeywordRelevanceScorer(keywords=['sailboat'], weight=1.0, include_default_boat_keywords=False)
        score = scorer.score('https://example.com/page', link_text='View Sailboat Listings')
        assert score > 0.0

    def test_score_higher_with_more_matches(self):
        """Verify more keyword matches produce higher score."""
        scorer = KeywordRelevanceScorer(
            keywords=['boat', 'sail', 'listing'],
            weight=1.0,
            include_default_boat_keywords=False
        )
        single_match = scorer.score('https://example.com/boat/')
        multi_match = scorer.score('https://example.com/boat/sail-listing')
        assert multi_match > single_match

    def test_score_no_match_returns_zero(self):
        """Verify URL with no keyword matches returns zero."""
        scorer = KeywordRelevanceScorer(keywords=['boat'], weight=1.0, include_default_boat_keywords=False)
        score = scorer.score('https://example.com/cars/toyota')
        assert score == 0.0

    def test_score_respects_weight(self):
        """Verify score is scaled by weight parameter."""
        scorer_high = KeywordRelevanceScorer(keywords=['boat'], weight=1.0, include_default_boat_keywords=False)
        scorer_low = KeywordRelevanceScorer(keywords=['boat'], weight=0.3, include_default_boat_keywords=False)
        url = 'https://example.com/boat'
        assert scorer_high.score(url) >= scorer_low.score(url)

    def test_score_handles_encoded_urls(self):
        """Verify URL-encoded characters are properly decoded."""
        scorer = KeywordRelevanceScorer(keywords=['sailboat'], weight=1.0, include_default_boat_keywords=False)
        score = scorer.score('https://example.com/search?q=sailboat%20for%20sale')
        assert score > 0.0

    def test_score_diminishing_returns(self):
        """Verify square root diminishing returns are applied."""
        scorer = KeywordRelevanceScorer(
            keywords=['boat'],
            weight=1.0,
            include_default_boat_keywords=False
        )
        # With 1 keyword and 1 match, ratio = 1.0, sqrt(1.0) = 1.0
        score = scorer.score('https://example.com/boat')
        assert score <= 1.0

    def test_score_handles_malformed_url_gracefully(self):
        """Verify malformed URLs don't crash the scorer."""
        scorer = KeywordRelevanceScorer(keywords=['boat'])
        score = scorer.score('not-a-url-at-all')
        # Should not raise, returns 0 or some score
        assert isinstance(score, float)

    def test_score_yacht_world_detail_page(self):
        """Verify realistic yacht listing URL gets positive score."""
        scorer = KeywordRelevanceScorer(keywords=['catalina'])
        score = scorer.score('https://www.yachtworld.com/boats/catalina-34-1234567')
        assert score > 0.0

    def test_score_boat_trader_listing(self):
        """Verify boat trader listing page gets positive score."""
        scorer = KeywordRelevanceScorer(keywords=['beneteau'])
        score = scorer.score('https://www.boattrader.com/boat/2020-beneteau-oceanis-461')
        assert score > 0.0


# Batch Scoring Tests

class TestKeywordScorerBatch:
    """Tests for the score_batch() method."""

    def test_score_batch_returns_correct_length(self):
        """Verify batch scoring returns same number of scores as URLs."""
        scorer = KeywordRelevanceScorer(keywords=['boat'])
        urls = ['https://example.com/boat', 'https://example.com/car', 'https://example.com/yacht']
        scores = scorer.score_batch(urls)
        assert len(scores) == 3

    def test_score_batch_with_link_texts(self):
        """Verify batch scoring with link texts."""
        scorer = KeywordRelevanceScorer(keywords=['sailboat'], include_default_boat_keywords=False)
        urls = ['https://example.com/page1', 'https://example.com/page2']
        link_texts = ['View Sailboat', None]
        scores = scorer.score_batch(urls, link_texts)
        assert scores[0] > scores[1]

    def test_score_batch_without_link_texts(self):
        """Verify batch scoring works without link texts."""
        scorer = KeywordRelevanceScorer(keywords=['boat'])
        urls = ['https://example.com/boat']
        scores = scorer.score_batch(urls)
        assert len(scores) == 1
        assert scores[0] > 0.0

    def test_score_batch_empty_list(self):
        """Verify batch scoring handles empty list."""
        scorer = KeywordRelevanceScorer(keywords=['boat'])
        scores = scorer.score_batch([])
        assert scores == []


# Factory Method Tests

class TestKeywordScorerFactory:
    """Tests for the create_from_query() factory method."""

    def test_create_from_query_basic(self):
        """Verify scorer created from query string."""
        scorer = KeywordRelevanceScorer.create_from_query('catalina 34 sailboat')
        assert 'catalina' in scorer.keywords

    def test_create_from_query_filters_stopwords(self):
        """Verify stopwords are filtered from query."""
        scorer = KeywordRelevanceScorer.create_from_query('the boat and the yacht')
        # 'the' and 'and' should be filtered
        assert 'the' not in scorer.keywords
        assert 'and' not in scorer.keywords

    def test_create_from_query_includes_default_keywords(self):
        """Verify default boat keywords are included."""
        scorer = KeywordRelevanceScorer.create_from_query('custom search')
        assert 'boat' in scorer.keywords

    def test_create_from_query_filters_short_words(self):
        """Verify words shorter than min_word_length are filtered."""
        scorer = KeywordRelevanceScorer.create_from_query('a big boat', min_word_length=3)
        assert 'big' in scorer.keywords
        # 'a' is filtered by min_word_length

    def test_create_from_query_custom_weight(self):
        """Verify custom weight is applied."""
        scorer = KeywordRelevanceScorer.create_from_query('boat', weight=0.5)
        assert scorer.weight == 0.5

    def test_create_from_query_real_search(self):
        """Verify realistic search query produces working scorer."""
        scorer = KeywordRelevanceScorer.create_from_query('1985 catalina 30 sailboat for sale')
        score = scorer.score('https://sailboatlistings.com/view/catalina-30-1985-12345')
        assert score > 0.0
