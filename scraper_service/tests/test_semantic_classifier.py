"""
Tests for the Semantic Classifier module.

These tests verify semantic content classification functionality including:
- Content classification (boat vs non-boat)
- Relevance scoring
- Quality assessment
- Classification thresholds
- Edge cases and error handling
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Set test mode before importing modules that check it
os.environ['PYTHON_TEST_MODE'] = 'true'

from extraction.semantic_classifier import SemanticClassifier
from transport.protocol import TransportResponse


class TestSemanticClassifierInitialization:
    """Tests for SemanticClassifier initialization."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_initialization_default(self, classifier):
        """Test classifier initializes with default settings."""
        # Classifier initializes without LLM connection details; those now
        # live behind the transport protocol resolved lazily on request.
        assert classifier.llm_processor is None
        assert classifier.vector_service is None

    def test_initialization_with_llm_processor(self):
        """Test classifier initializes with optional LLM processor."""
        mock_processor = Mock()
        classifier = SemanticClassifier(llm_processor=mock_processor)
        assert classifier.llm_processor == mock_processor

    def test_initialization_with_vector_service(self):
        """Test classifier initializes with optional vector service."""
        mock_vector = Mock()
        classifier = SemanticClassifier(vector_service=mock_vector)
        assert classifier.vector_service == mock_vector


class TestExtractContentForClassification:
    """Tests for content extraction logic."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_extract_from_raw_html_string(self, classifier):
        """Test extraction from raw HTML string input."""
        html_string = "<html><body>Test boat listing content</body></html>"
        result = classifier._extract_content_for_classification(html_string)
        assert result is not None
        assert "Test boat listing content" in result

    def test_extract_from_markdown_attribute(self, classifier):
        """Test extraction from object with markdown attribute."""
        crawl_result = Mock()
        crawl_result.markdown = "# 2005 Catalina 34 For Sale\nGreat condition sailboat"
        crawl_result.cleaned_html = None

        result = classifier._extract_content_for_classification(crawl_result)
        assert result is not None
        assert "Catalina 34" in result

    def test_extract_from_cleaned_html_fallback(self, classifier):
        """Test extraction falls back to cleaned_html when markdown unavailable."""
        crawl_result = Mock()
        crawl_result.markdown = None
        crawl_result.cleaned_html = "<div>Boat specifications and details</div>"

        result = classifier._extract_content_for_classification(crawl_result)
        assert result is not None
        assert "Boat specifications" in result

    def test_extract_returns_none_for_empty_content(self, classifier):
        """Test extraction returns None when no content available."""
        crawl_result = Mock()
        crawl_result.markdown = None
        crawl_result.cleaned_html = None

        result = classifier._extract_content_for_classification(crawl_result)
        assert result is None

    def test_extract_truncates_long_content(self, classifier):
        """Test extraction truncates content to 4000 characters."""
        long_content = "x" * 10000
        result = classifier._extract_content_for_classification(long_content)
        assert len(result) == 4000

    def test_extract_handles_none_input(self, classifier):
        """Test extraction handles None input gracefully."""
        result = classifier._extract_content_for_classification(None)
        assert result is None


class TestBuildClassificationPrompt:
    """Tests for classification prompt building."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_prompt_contains_classification_categories(self, classifier):
        """Test prompt includes all classification categories."""
        prompt = classifier._build_classification_prompt(None)

        assert 'CONTENT TYPE' in prompt
        assert 'CONTENT QUALITY' in prompt
        assert 'SEMANTIC RELEVANCE' in prompt
        assert 'CONTENT DENSITY' in prompt
        assert 'LISTING ANALYSIS' in prompt
        assert 'ACTIONABILITY' in prompt

    def test_prompt_contains_json_structure(self, classifier):
        """Test prompt includes expected JSON structure fields."""
        prompt = classifier._build_classification_prompt(None)

        assert 'content_classification' in prompt
        assert 'quality_assessment' in prompt
        assert 'semantic_relevance' in prompt
        assert 'content_analysis' in prompt
        assert 'actionability' in prompt
        assert 'extraction_priority' in prompt

    def test_prompt_with_architecture_context(self, classifier):
        """Test prompt includes architecture analysis when provided."""
        architecture_analysis = {
            'site_type': 'marketplace',
            'content_types': ['listings', 'categories'],
            'quality_indicators': {'has_images': True}
        }

        prompt = classifier._build_classification_prompt(architecture_analysis)

        assert 'marketplace' in prompt
        assert 'listings' in prompt
        assert 'Website Architecture Context' in prompt

    def test_prompt_without_architecture_context(self, classifier):
        """Test prompt builds correctly without architecture analysis."""
        prompt = classifier._build_classification_prompt(None)

        assert 'Website Architecture Context' not in prompt
        assert 'content_classification' in prompt


class TestContentClassification:
    """Tests for full content classification flow."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    @pytest.mark.asyncio
    async def test_classify_content_success(self, classifier):
        """Test successful content classification."""
        crawl_result = Mock()
        crawl_result.markdown = "2005 Catalina 34 sailboat for sale, excellent condition"
        crawl_result.cleaned_html = None

        llm_response = '''{
            "content_classification": {
                "primary_type": "individual_listing",
                "secondary_types": [],
                "confidence": 0.95
            },
            "quality_assessment": {
                "overall_quality": "high",
                "completeness_score": 0.8,
                "information_density": 0.7,
                "spam_likelihood": 0.1
            },
            "semantic_relevance": {
                "domain_relevance": 0.9,
                "topic_match": 0.85,
                "keyword_density": 0.6
            },
            "content_analysis": {
                "has_pricing_info": true,
                "has_specifications": true,
                "has_contact_info": false,
                "has_images": true,
                "listing_count": 1,
                "navigation_depth": 0
            },
            "actionability": {
                "can_extract_data": true,
                "needs_interaction": false,
                "has_pagination": false,
                "has_load_more": false,
                "interaction_requirements": []
            },
            "extraction_priority": {
                "priority_score": 0.85,
                "extraction_method": "llm",
                "recommended_action": "extract"
            }
        }'''

        with patch.object(classifier, '_send_llm_request', new_callable=AsyncMock) as mock_send:
            mock_send.return_value = llm_response

            result = await classifier.classify_content_semantically(crawl_result)

            assert result is not None
            assert 'content_classification' in result
            assert result['content_classification']['primary_type'] == 'individual_listing'

    @pytest.mark.asyncio
    async def test_classify_content_empty_input(self, classifier):
        """Test classification returns empty dict for empty content."""
        crawl_result = Mock()
        crawl_result.markdown = None
        crawl_result.cleaned_html = None

        result = await classifier.classify_content_semantically(crawl_result)

        assert result == {}

    @pytest.mark.asyncio
    async def test_classify_content_llm_failure(self, classifier):
        """Test classification handles LLM failure gracefully."""
        crawl_result = Mock()
        crawl_result.markdown = "Test content for classification"
        crawl_result.cleaned_html = None

        with patch.object(classifier, '_send_llm_request', new_callable=AsyncMock) as mock_send:
            mock_send.return_value = None

            result = await classifier.classify_content_semantically(crawl_result)

            assert result == {}

    @pytest.mark.asyncio
    async def test_classify_content_invalid_json_response(self, classifier):
        """Test classification handles invalid JSON from LLM."""
        crawl_result = Mock()
        crawl_result.markdown = "Test content"
        crawl_result.cleaned_html = None

        with patch.object(classifier, '_send_llm_request', new_callable=AsyncMock) as mock_send:
            mock_send.return_value = "This is not valid JSON"

            result = await classifier.classify_content_semantically(crawl_result)

            assert result == {}


class TestCalculateContentValueScore:
    """Tests for content value score calculation."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_calculate_score_high_quality_content(self, classifier):
        """Test score calculation for high quality boat listing."""
        classification = {
            'quality_assessment': {
                'completeness_score': 0.9,
                'information_density': 0.85,
                'spam_likelihood': 0.1
            },
            'semantic_relevance': {
                'domain_relevance': 0.95,
                'topic_match': 0.9
            },
            'actionability': {
                'can_extract_data': True
            },
            'content_analysis': {
                'has_pricing_info': True,
                'has_specifications': True,
                'has_contact_info': True,
                'listing_count': 1
            }
        }

        score = classifier.calculate_content_value_score(classification)

        assert score > 0.7  # High quality content should have high score
        assert score <= 1.0

    def test_calculate_score_low_quality_content(self, classifier):
        """Test score calculation for low quality content."""
        classification = {
            'quality_assessment': {
                'completeness_score': 0.2,
                'information_density': 0.1,
                'spam_likelihood': 0.8
            },
            'semantic_relevance': {
                'domain_relevance': 0.1,
                'topic_match': 0.1
            },
            'actionability': {
                'can_extract_data': False
            },
            'content_analysis': {
                'has_pricing_info': False,
                'has_specifications': False,
                'has_contact_info': False,
                'listing_count': 0
            }
        }

        score = classifier.calculate_content_value_score(classification)

        assert score < 0.4  # Low quality content should have low score

    def test_calculate_score_empty_classification(self, classifier):
        """Test score calculation with empty classification."""
        score = classifier.calculate_content_value_score({})

        # Should return default/fallback score
        assert 0.0 <= score <= 1.0

    def test_calculate_score_partial_data(self, classifier):
        """Test score calculation with partial classification data."""
        classification = {
            'quality_assessment': {
                'completeness_score': 0.7
            }
        }

        score = classifier.calculate_content_value_score(classification)

        assert 0.0 <= score <= 1.0

    def test_calculate_score_bonus_from_content_analysis(self, classifier):
        """Test bonus scoring from content analysis features."""
        base_classification = {
            'quality_assessment': {
                'completeness_score': 0.5,
                'information_density': 0.5,
                'spam_likelihood': 0.5
            },
            'semantic_relevance': {
                'domain_relevance': 0.5,
                'topic_match': 0.5
            },
            'actionability': {
                'can_extract_data': True
            },
            'content_analysis': {
                'has_pricing_info': False,
                'has_specifications': False,
                'has_contact_info': False,
                'listing_count': 0
            }
        }

        score_without_bonus = classifier.calculate_content_value_score(base_classification)

        # Add bonus features
        bonus_classification = dict(base_classification)
        bonus_classification['content_analysis'] = {
            'has_pricing_info': True,
            'has_specifications': True,
            'has_contact_info': True,
            'listing_count': 5
        }

        score_with_bonus = classifier.calculate_content_value_score(bonus_classification)

        assert score_with_bonus > score_without_bonus


class TestShouldExtractContent:
    """Tests for extraction decision logic."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_should_extract_high_value_content(self, classifier):
        """Test extraction recommended for high value content."""
        classification = {
            'extraction_priority': {
                'recommended_action': 'extract'
            },
            'quality_assessment': {
                'completeness_score': 0.9,
                'information_density': 0.85,
                'spam_likelihood': 0.1
            },
            'semantic_relevance': {
                'domain_relevance': 0.9,
                'topic_match': 0.85
            },
            'actionability': {
                'can_extract_data': True
            },
            'content_analysis': {
                'has_pricing_info': True,
                'has_specifications': True
            }
        }

        should_extract = classifier.should_extract_content(classification)

        assert should_extract is True

    def test_should_not_extract_skip_recommendation(self, classifier):
        """Test extraction not recommended when action is skip."""
        classification = {
            'extraction_priority': {
                'recommended_action': 'skip'
            },
            'quality_assessment': {
                'completeness_score': 0.9,
                'information_density': 0.85,
                'spam_likelihood': 0.1
            }
        }

        should_extract = classifier.should_extract_content(classification)

        assert should_extract is False

    def test_should_extract_sailboat_mode_low_threshold(self, classifier):
        """Test sailboat mode uses lower extraction threshold."""
        classification = {
            'extraction_priority': {
                'recommended_action': 'extract'
            },
            'quality_assessment': {
                'completeness_score': 0.4,
                'information_density': 0.3,
                'spam_likelihood': 0.3
            },
            'semantic_relevance': {
                'domain_relevance': 0.5,
                'topic_match': 0.4
            },
            'actionability': {
                'can_extract_data': True
            }
        }

        # With sailboat URL, should use lower threshold
        should_extract = classifier.should_extract_content(
            classification,
            min_value_threshold=0.6,
            current_url="https://sailboatlistings.com/boat/12345"
        )

        assert should_extract is True

    def test_should_extract_default_on_error(self, classifier):
        """Test extraction defaults to True on error for various invalid inputs."""
        # Test with None - should default to True (fail-open for scraping)
        should_extract_none = classifier.should_extract_content(None)
        assert should_extract_none is True, "None input should default to True (fail-open behavior)"

        # Test with non-dict type that would cause attribute errors
        should_extract_list = classifier.should_extract_content([1, 2, 3])
        assert should_extract_list is True, "List input should default to True (fail-open behavior)"

        # Test with a string that would cause key access errors
        should_extract_string = classifier.should_extract_content("invalid")
        assert should_extract_string is True, "String input should default to True (fail-open behavior)"

        # Test with malformed classification missing required nested keys
        malformed_classification = {
            'extraction_priority': None,  # This would cause errors when accessing nested keys
            'quality_assessment': "not_a_dict"
        }
        should_extract_malformed = classifier.should_extract_content(malformed_classification)
        assert should_extract_malformed is True, "Malformed classification should default to True"


class TestIsSailboatMode:
    """Tests for sailboat mode detection."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_sailboat_mode_from_sailboat_url(self, classifier):
        """Test sailboat mode detected from URL with sailboat term."""
        is_sailboat = classifier._is_sailboat_mode(
            {},
            current_url="https://example.com/sailboat/listing"
        )
        assert is_sailboat is True

    def test_sailboat_mode_from_yacht_url(self, classifier):
        """Test sailboat mode detected from URL with yacht term."""
        is_sailboat = classifier._is_sailboat_mode(
            {},
            current_url="https://example.com/yacht-for-sale"
        )
        assert is_sailboat is True

    def test_sailboat_mode_from_marine_domain(self, classifier):
        """Test sailboat mode detected from known marine domain."""
        is_sailboat = classifier._is_sailboat_mode(
            {},
            current_url="https://sailboatlistings.com/boats"
        )
        assert is_sailboat is True

    def test_sailboat_mode_from_yachtworld_domain(self, classifier):
        """Test sailboat mode detected from yachtworld domain."""
        is_sailboat = classifier._is_sailboat_mode(
            {},
            current_url="https://www.yachtworld.com/search"
        )
        assert is_sailboat is True

    def test_sailboat_mode_from_semantic_relevance(self, classifier):
        """Test sailboat mode detected from high domain relevance."""
        classification = {
            'semantic_relevance': {
                'domain_relevance': 0.5,
                'topic_match': 0.6
            }
        }
        is_sailboat = classifier._is_sailboat_mode(classification, current_url=None)
        assert is_sailboat is True

    def test_sailboat_mode_defaults_false_when_uncertain(self, classifier):
        """Test sailboat mode defaults to False when no evidence of marine content."""
        # Production explicitly returns False when neither URL patterns nor
        # semantic relevance indicate marine content (see
        # extraction/semantic_classifier.py:322-323).
        is_sailboat = classifier._is_sailboat_mode({}, current_url=None)
        assert is_sailboat is False

    def test_sailboat_mode_handles_exception(self, classifier):
        """Test sailboat mode returns False on exception."""
        # Pass something that causes an error; the except branch returns False.
        is_sailboat = classifier._is_sailboat_mode(None, current_url=None)
        assert is_sailboat is False


class TestGetOptimalExtractionMethod:
    """Tests for extraction method selection."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_get_llm_extraction_method(self, classifier):
        """Test extraction method returns LLM when specified."""
        classification = {
            'extraction_priority': {
                'extraction_method': 'llm'
            }
        }
        method = classifier.get_optimal_extraction_method(classification)
        assert method == 'llm'

    def test_get_css_extraction_method(self, classifier):
        """Test extraction method returns CSS when specified."""
        classification = {
            'extraction_priority': {
                'extraction_method': 'css'
            }
        }
        method = classifier.get_optimal_extraction_method(classification)
        assert method == 'css'

    def test_get_hybrid_extraction_method(self, classifier):
        """Test extraction method returns hybrid when specified."""
        classification = {
            'extraction_priority': {
                'extraction_method': 'hybrid'
            }
        }
        method = classifier.get_optimal_extraction_method(classification)
        assert method == 'hybrid'

    def test_get_default_extraction_method(self, classifier):
        """Test extraction method defaults to LLM."""
        method = classifier.get_optimal_extraction_method({})
        assert method == 'llm'


class TestGetInteractionRequirements:
    """Tests for interaction requirements extraction."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_get_scroll_interaction(self, classifier):
        """Test retrieval of scroll interaction requirement."""
        classification = {
            'actionability': {
                'interaction_requirements': ['scroll', 'click']
            }
        }
        requirements = classifier.get_interaction_requirements(classification)
        assert 'scroll' in requirements
        assert 'click' in requirements

    def test_get_empty_interactions(self, classifier):
        """Test empty interaction requirements."""
        classification = {
            'actionability': {
                'interaction_requirements': []
            }
        }
        requirements = classifier.get_interaction_requirements(classification)
        assert requirements == []

    def test_get_default_interactions(self, classifier):
        """Test default empty list when not specified."""
        requirements = classifier.get_interaction_requirements({})
        assert requirements == []


class TestLlmRequestHandling:
    """Tests for LLM request handling via the transport protocol."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance.

        The classifier resolves the transport lazily inside
        ``_send_llm_request`` via ``from transport import get_transport``,
        so tests patch ``transport.get_transport`` at the module level.
        """
        return SemanticClassifier()

    @pytest.mark.asyncio
    async def test_send_llm_request_success(self, classifier):
        """Test successful LLM request."""
        mock_transport = AsyncMock()
        mock_transport.chat = AsyncMock(return_value=TransportResponse(
            content='{"test": "response"}',
            model='test-model',
            server_url='http://test',
        ))
        with patch('transport.get_transport', return_value=mock_transport):
            result = await classifier._send_llm_request("Test prompt", "test")
            assert result == '{"test": "response"}'

    @pytest.mark.asyncio
    async def test_send_llm_request_error(self, classifier):
        """Test LLM request error handling."""
        mock_transport = AsyncMock()
        mock_transport.chat = AsyncMock(side_effect=Exception("Connection error"))
        with patch('transport.get_transport', return_value=mock_transport):
            result = await classifier._send_llm_request("Test prompt", "test")
            assert result is None


class TestEdgeCases:
    """Tests for edge cases and boundary conditions."""

    @pytest.fixture
    def classifier(self):
        """Create SemanticClassifier instance."""
        return SemanticClassifier()

    def test_empty_string_content(self, classifier):
        """Test classification with empty string content."""
        result = classifier._extract_content_for_classification("")
        assert result == ""

    def test_whitespace_only_content(self, classifier):
        """Test classification with whitespace-only content."""
        result = classifier._extract_content_for_classification("   \n\t  ")
        assert result is not None

    def test_score_boundary_max(self, classifier):
        """Test score never exceeds 1.0."""
        classification = {
            'quality_assessment': {
                'completeness_score': 1.0,
                'information_density': 1.0,
                'spam_likelihood': 0.0
            },
            'semantic_relevance': {
                'domain_relevance': 1.0,
                'topic_match': 1.0
            },
            'actionability': {
                'can_extract_data': True
            },
            'content_analysis': {
                'has_pricing_info': True,
                'has_specifications': True,
                'has_contact_info': True,
                'listing_count': 100
            }
        }

        score = classifier.calculate_content_value_score(classification)

        assert score <= 1.0

    def test_score_boundary_min(self, classifier):
        """Test score never goes below 0.0."""
        classification = {
            'quality_assessment': {
                'completeness_score': 0.0,
                'information_density': 0.0,
                'spam_likelihood': 1.0
            },
            'semantic_relevance': {
                'domain_relevance': 0.0,
                'topic_match': 0.0
            },
            'actionability': {
                'can_extract_data': False
            },
            'content_analysis': {
                'has_pricing_info': False,
                'has_specifications': False,
                'has_contact_info': False,
                'listing_count': 0
            }
        }

        score = classifier.calculate_content_value_score(classification)

        assert score >= 0.0

    def test_ambiguous_content_classification(self, classifier):
        """Test handling of ambiguous content (mid-range scores)."""
        classification = {
            'quality_assessment': {
                'completeness_score': 0.5,
                'information_density': 0.5,
                'spam_likelihood': 0.5
            },
            'semantic_relevance': {
                'domain_relevance': 0.5,
                'topic_match': 0.5
            },
            'actionability': {
                'can_extract_data': True
            }
        }

        score = classifier.calculate_content_value_score(classification)

        # Ambiguous content should have moderate score
        assert 0.3 <= score <= 0.7



if __name__ == "__main__":
    pytest.main([__file__, "-v"])
