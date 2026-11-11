"""
tests for the SiteAnalyzer module.

Tests cover:
1. Initialization and state management
2. URL pattern analysis
3. Site type classification
4. Site hierarchy analysis
5. Content organization analysis
6. Navigation pattern analysis
7. Technical analysis
8. Performance characteristics
9. Recommended settings generation
10. Caching and profile management
11. Error handling
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock, Mock, patch

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.site_analyzer import SiteAnalyzer


# Fixtures

@pytest.fixture
def analyzer():
    """Create a fresh SiteAnalyzer for each test."""
    return SiteAnalyzer()


@pytest.fixture
def sample_urls():
    """Provide sample boat marketplace URLs."""
    return [
        'https://www.yachtworld.com/boats-for-sale/',
        'https://www.yachtworld.com/yacht/1979-formosa-51-10000871/',
        'https://www.yachtworld.com/boats-for-sale/?page=2',
        'https://www.yachtworld.com/search?make=catalina&model=34',
        'https://www.yachtworld.com/boat/details/12345',
    ]


@pytest.fixture
def boat_crawl_result():
    """Create a mock crawl result with boat marketplace content."""
    result = Mock()
    result.markdown = (
        "# Boats for Sale\n"
        "Browse our selection of sailboats, yachts, and vessels for sale.\n"
        "Contact our yacht broker for pricing. Listing details: year, make, model.\n"
        "Search by category, filter by price range, sort results.\n"
        "Length: 34 ft, Beam: 11.5 ft, Draft: 5.5 ft\n"
        "Engine: Diesel, Fuel capacity: 50 gallons\n"
        "Hull material: Fiberglass\n"
        "Phone: 555-1234, Email: broker@example.com\n"
        "Gallery of photos and images\n"
    )
    result.cleaned_html = result.markdown
    result.html = f"<html><body>{result.markdown}</body></html>"
    result.links = [
        '/boats/catalina-34',
        '/boats/beneteau-38',
        'https://www.yachtworld.com/yacht/hunter-33',
    ]
    return result


# Initialization Tests

class TestSiteAnalyzerInit:
    """Tests for SiteAnalyzer initialization."""

    def test_init_default_state(self, analyzer):
        """Verify default state after initialization."""
        assert analyzer.site_profiles == {}
        assert analyzer.analysis_cache == {}
        assert analyzer.vector_service is None
        assert analyzer.llm_processor is None

    def test_init_with_vector_service(self):
        """Verify vector service is stored."""
        mock_vs = Mock()
        a = SiteAnalyzer(vector_service=mock_vs)
        assert a.vector_service is mock_vs

    def test_init_with_llm_processor(self):
        """Verify LLM processor is stored."""
        mock_llm = Mock()
        a = SiteAnalyzer(llm_processor=mock_llm)
        assert a.llm_processor is mock_llm


# URL Pattern Analysis Tests

class TestUrlPatternAnalysis:
    """Tests for _analyze_url_patterns method."""

    def test_analyze_url_patterns_basic(self, analyzer, sample_urls):
        """Verify URL patterns are analyzed correctly."""
        result = analyzer._analyze_url_patterns(sample_urls, 'https://www.yachtworld.com')
        assert 'common_paths' in result
        assert 'depth_distribution' in result
        assert 'file_extensions' in result
        assert 'dynamic_indicators' in result

    def test_analyze_url_patterns_depth_distribution(self, analyzer):
        """Verify depth distribution is calculated correctly."""
        urls = [
            'https://example.com/a/',
            'https://example.com/a/b/',
            'https://example.com/a/b/c/',
        ]
        result = analyzer._analyze_url_patterns(urls, 'https://example.com')
        assert 1 in result['depth_distribution']
        assert 2 in result['depth_distribution']
        assert 3 in result['depth_distribution']

    def test_analyze_url_patterns_query_params(self, analyzer):
        """Verify query parameters are tracked."""
        urls = ['https://example.com/search?make=catalina&page=2']
        result = analyzer._analyze_url_patterns(urls, 'https://example.com')
        assert 'make' in result['parameter_usage']
        assert 'page' in result['parameter_usage']

    def test_analyze_url_patterns_dynamic_indicators(self, analyzer):
        """Verify dynamic URL indicators are detected."""
        urls = ['https://example.com/boats?id=123&page=2&offset=10']
        result = analyzer._analyze_url_patterns(urls, 'https://example.com')
        assert 'id=' in result['dynamic_indicators']
        assert 'page=' in result['dynamic_indicators']

    def test_analyze_url_patterns_empty_list(self, analyzer):
        """Verify empty URL list returns empty patterns."""
        result = analyzer._analyze_url_patterns([], 'https://example.com')
        assert result['depth_distribution'] == {}


# Site Type Classification Tests

class TestSiteTypeClassification:
    """Tests for _classify_site_type method."""

    def test_classify_boat_marketplace(self, analyzer, boat_crawl_result):
        """Verify boat marketplace classification."""
        urls = ['https://yachtworld.com/boats-for-sale/']
        result = analyzer._classify_site_type(urls, boat_crawl_result)
        assert 'boat' in result

    def test_classify_directory(self, analyzer):
        """Verify directory site classification."""
        crawl = Mock()
        crawl.markdown = "Search and browse our directory. Filter by category. Sort results listings."
        crawl.cleaned_html = crawl.markdown
        urls = ['https://example.com/search', 'https://example.com/browse']
        result = analyzer._classify_site_type(urls, crawl)
        assert result in ('directory', 'boat_directory', 'boat_marketplace')

    def test_classify_general_website(self, analyzer):
        """Verify general website classification when no patterns match."""
        urls = ['https://example.com']
        result = analyzer._classify_site_type(urls, None)
        assert result == 'general_website'

    def test_classify_unknown_on_error(self, analyzer):
        """Verify 'unknown' returned on classification error."""
        # Pass something that causes internal error but is handled
        result = analyzer._classify_site_type([], None)
        assert result in ('general_website', 'unknown')


# Site Hierarchy Analysis Tests

class TestSiteHierarchyAnalysis:
    """Tests for _analyze_site_hierarchy method."""

    def test_hierarchy_max_depth(self, analyzer):
        """Verify max depth calculation."""
        urls = [
            'https://example.com/a/',
            'https://example.com/a/b/',
            'https://example.com/a/b/c/d/',
        ]
        result = analyzer._analyze_site_hierarchy(urls, 'https://example.com')
        assert result['max_depth'] == 4

    def test_hierarchy_avg_depth(self, analyzer):
        """Verify average depth calculation."""
        urls = [
            'https://example.com/a/',
            'https://example.com/a/b/',
        ]
        result = analyzer._analyze_site_hierarchy(urls, 'https://example.com')
        assert result['avg_depth'] == 1.5

    def test_hierarchy_category_structure(self, analyzer):
        """Verify category structure is built correctly."""
        urls = [
            'https://example.com/boats/sailboat/details',
            'https://example.com/boats/powerboat/details',
        ]
        result = analyzer._analyze_site_hierarchy(urls, 'https://example.com')
        assert 'boats' in result['category_structure']

    def test_hierarchy_empty_urls(self, analyzer):
        """Verify empty URLs returns zero depths."""
        result = analyzer._analyze_site_hierarchy([], 'https://example.com')
        assert result['max_depth'] == 0
        assert result['avg_depth'] == 0


# Content Organization Tests

class TestContentOrganization:
    """Tests for _analyze_content_organization method."""

    def test_content_organization_detail_pages(self, analyzer):
        """Verify detail page URLs are identified."""
        urls = ['https://example.com/boat/123', 'https://example.com/yacht/456']
        result = analyzer._analyze_content_organization(urls)
        assert len(result['detail_pages']) == 2

    def test_content_organization_search_functionality(self, analyzer):
        """Verify search functionality is detected."""
        urls = ['https://example.com/search?q=sailboat']
        result = analyzer._analyze_content_organization(urls)
        assert result['search_functionality'] is True

    def test_content_organization_listing_pages(self, analyzer):
        """Verify listing pages with query params are identified."""
        urls = ['https://example.com/boats?category=sail&page=1']
        result = analyzer._analyze_content_organization(urls)
        assert len(result['listing_pages']) == 1

    def test_content_density_high(self, analyzer):
        """Verify high density classification for long content."""
        crawl = Mock()
        crawl.markdown = 'word ' * 3000
        crawl.cleaned_html = crawl.markdown
        result = analyzer._analyze_content_density(crawl)
        assert result == 'high_density'

    def test_content_density_medium(self, analyzer):
        """Verify medium density classification."""
        crawl = Mock()
        crawl.markdown = 'word ' * 1000
        crawl.cleaned_html = crawl.markdown
        result = analyzer._analyze_content_density(crawl)
        assert result == 'medium_density'

    def test_content_density_low(self, analyzer):
        """Verify low density classification for short content."""
        crawl = Mock()
        crawl.markdown = 'word ' * 100
        crawl.cleaned_html = crawl.markdown
        result = analyzer._analyze_content_density(crawl)
        assert result == 'low_density'

    def test_content_density_no_content(self, analyzer):
        """Verify no_content for empty crawl result."""
        crawl = Mock()
        crawl.markdown = None
        crawl.cleaned_html = None
        result = analyzer._analyze_content_density(crawl)
        assert result == 'no_content'


# Navigation Pattern Analysis Tests

class TestNavigationPatterns:
    """Tests for navigation pattern analysis."""

    @pytest.mark.asyncio
    async def test_navigation_analysis_with_crawl(self, analyzer, boat_crawl_result):
        """Verify navigation analysis from crawl result."""
        result = await analyzer._analyze_navigation_patterns(
            'https://example.com', None, boat_crawl_result
        )
        assert 'navigation_complexity' in result

    @pytest.mark.asyncio
    async def test_navigation_analysis_url_patterns(self, analyzer, sample_urls):
        """Verify URL-based navigation analysis."""
        result = await analyzer._analyze_navigation_patterns(
            'https://yachtworld.com', sample_urls, None
        )
        assert 'url_patterns' in result

    def test_extract_navigation_elements(self, analyzer, boat_crawl_result):
        """Verify navigation elements extraction."""
        result = analyzer._extract_navigation_elements(boat_crawl_result)
        assert 'pagination_detected' in result
        assert result['search_form'] is True  # "Search" in content
        assert 'filter' in result['filters_detected']

    def test_navigation_from_urls(self, analyzer, sample_urls):
        """Verify navigation analysis from URL structure."""
        result = analyzer._analyze_navigation_from_urls(sample_urls)
        assert 'parameter_patterns' in result
        assert 'path_patterns' in result


# Technical Analysis Tests

class TestTechnicalAnalysis:
    """Tests for technical analysis."""

    @pytest.mark.asyncio
    async def test_javascript_detection(self, analyzer):
        """Verify JavaScript-heavy site detection."""
        crawl = Mock()
        crawl.markdown = 'This site uses react and ajax for dynamic content'
        crawl.cleaned_html = crawl.markdown
        result = await analyzer._perform_technical_analysis('https://example.com', crawl)
        assert result['javascript_heavy'] is True

    @pytest.mark.asyncio
    async def test_spa_detection(self, analyzer):
        """Verify SPA indicator detection."""
        crawl = Mock()
        crawl.markdown = 'Single page application with hash routing and router'
        crawl.cleaned_html = crawl.markdown
        result = await analyzer._perform_technical_analysis('https://example.com', crawl)
        assert result['spa_indicators'] is True

    @pytest.mark.asyncio
    async def test_cdn_detection(self, analyzer):
        """Verify CDN usage detection from URL."""
        result = await analyzer._perform_technical_analysis('https://cdn.cloudflare.com/site', None)
        assert result['cdn_usage'] is True

    @pytest.mark.asyncio
    async def test_auth_detection(self, analyzer):
        """Verify authentication requirement detection."""
        crawl = Mock()
        crawl.markdown = 'Please login to your account. Sign in required. Enter password.'
        crawl.cleaned_html = crawl.markdown
        result = await analyzer._perform_technical_analysis('https://example.com', crawl)
        assert result['authentication_required'] is True


# Performance Characteristics Tests

class TestPerformanceCharacteristics:
    """Tests for performance characteristics analysis."""

    @pytest.mark.asyncio
    async def test_large_content_detection(self, analyzer):
        """Verify large content size category."""
        crawl = Mock()
        crawl.markdown = 'x' * 60000
        crawl.cleaned_html = crawl.markdown
        result = await analyzer._analyze_performance_characteristics('https://example.com', crawl)
        assert result['content_size_category'] == 'large'

    @pytest.mark.asyncio
    async def test_small_content_detection(self, analyzer):
        """Verify small content size category."""
        crawl = Mock()
        crawl.markdown = 'x' * 5000
        crawl.cleaned_html = crawl.markdown
        result = await analyzer._analyze_performance_characteristics('https://example.com', crawl)
        assert result['content_size_category'] == 'small'

    @pytest.mark.asyncio
    async def test_image_heavy_detection(self, analyzer):
        """Verify image-heavy site detection."""
        crawl = Mock()
        crawl.markdown = 'image photo picture gallery img ' * 20
        crawl.cleaned_html = crawl.markdown
        result = await analyzer._analyze_performance_characteristics('https://example.com', crawl)
        assert result['image_heavy'] is True

    @pytest.mark.asyncio
    async def test_optimization_score_calculated(self, analyzer):
        """Verify optimization score is calculated."""
        result = await analyzer._analyze_performance_characteristics('https://example.com', None)
        assert 'optimization_score' in result
        assert 0.0 <= result['optimization_score'] <= 1.0


# Recommended Settings Tests

class TestRecommendedSettings:
    """Tests for recommended settings generation."""

    def test_js_heavy_browser_settings(self, analyzer):
        """Verify JS-heavy sites get appropriate browser settings."""
        analysis = {
            'technical_analysis': {'javascript_heavy': True},
            'performance_characteristics': {},
            'crawling_strategy': {'primary_strategy': 'adaptive', 'crawl_depth': 3, 'concurrent_requests': 5, 'delay_between_requests': 1.0},
            'navigation_analysis': {},
        }
        result = analyzer._generate_recommended_settings(analysis)
        assert result['browser_settings']['js_enabled'] is True
        assert result['browser_settings']['page_timeout'] == 30000

    def test_static_browser_settings(self, analyzer):
        """Verify static sites get appropriate browser settings."""
        analysis = {
            'technical_analysis': {'javascript_heavy': False},
            'performance_characteristics': {},
            'crawling_strategy': {'primary_strategy': 'basic', 'crawl_depth': 2, 'concurrent_requests': 3, 'delay_between_requests': 2.0},
            'navigation_analysis': {},
        }
        result = analyzer._generate_recommended_settings(analysis)
        assert result['browser_settings']['js_enabled'] is False

    def test_pagination_extraction_settings(self, analyzer):
        """Verify pagination extraction settings when pagination detected."""
        analysis = {
            'technical_analysis': {},
            'performance_characteristics': {},
            'crawling_strategy': {'primary_strategy': 'adaptive', 'crawl_depth': 3, 'concurrent_requests': 5, 'delay_between_requests': 1.0},
            'navigation_analysis': {'pagination_detected': True},
        }
        result = analyzer._generate_recommended_settings(analysis)
        assert result['extraction_settings']['extract_pagination'] is True

    def test_monitoring_settings_always_present(self, analyzer):
        """Verify monitoring settings are always generated."""
        analysis = {
            'technical_analysis': {},
            'performance_characteristics': {},
            'crawling_strategy': {'primary_strategy': 'basic', 'crawl_depth': 2, 'concurrent_requests': 3, 'delay_between_requests': 1.0},
            'navigation_analysis': {},
        }
        result = analyzer._generate_recommended_settings(analysis)
        assert result['monitoring_settings']['metrics_enabled'] is True


# Caching and Profile Management Tests

class TestCachingAndProfiles:
    """Tests for caching and site profile management."""

    def test_get_site_profile_returns_none_for_unknown(self, analyzer):
        """Verify None returned for unknown domain."""
        assert analyzer.get_site_profile('unknown.com') is None

    def test_get_site_profile_returns_stored_profile(self, analyzer):
        """Verify stored profile is returned."""
        analyzer.site_profiles['example.com'] = {'site_type': 'marketplace'}
        result = analyzer.get_site_profile('example.com')
        assert result['site_type'] == 'marketplace'

    def test_update_site_profile(self, analyzer):
        """Verify profile can be updated."""
        analyzer.site_profiles['example.com'] = {'old_key': 'old_value'}
        analyzer.update_site_profile('example.com', {'new_key': 'new_value'})
        profile = analyzer.get_site_profile('example.com')
        assert profile['new_key'] == 'new_value'
        assert 'last_updated' in profile

    def test_update_nonexistent_profile(self, analyzer):
        """Verify update of non-existent profile logs warning."""
        # Should not crash
        analyzer.update_site_profile('nonexistent.com', {'key': 'val'})
        assert 'nonexistent.com' not in analyzer.site_profiles

    def test_clear_analysis_cache(self, analyzer):
        """Verify cache clearing."""
        analyzer.analysis_cache['key1'] = 'val1'
        analyzer.analysis_cache['key2'] = 'val2'
        analyzer.clear_analysis_cache()
        assert len(analyzer.analysis_cache) == 0

    def test_get_analysis_metrics(self, analyzer):
        """Verify analysis metrics reporting."""
        analyzer.site_profiles['a.com'] = {'analyzed_at': '2024-01-01T00:00:00'}
        analyzer.analysis_cache['key'] = 'val'
        metrics = analyzer.get_analysis_metrics()
        assert metrics['profiles_cached'] == 1
        assert metrics['analysis_cache_size'] == 1


# Full Analysis Flow Tests

class TestFullAnalysisFlow:
    """Tests for site analysis."""

    @pytest.mark.asyncio
    async def test_analyze_site_deep_returns_all_sections(self, analyzer, boat_crawl_result):
        """Verify analysis returns all sections."""
        result = await analyzer.analyze_site_deep(
            'https://www.yachtworld.com',
            sample_urls=['https://www.yachtworld.com/boats/'],
            crawl_result=boat_crawl_result
        )
        assert 'site_structure' in result
        assert 'navigation_analysis' in result
        assert 'content_patterns' in result
        assert 'crawling_strategy' in result
        assert 'technical_analysis' in result
        assert 'recommended_settings' in result
        assert result['domain'] == 'www.yachtworld.com'

    @pytest.mark.asyncio
    async def test_analyze_site_deep_caches_result(self, analyzer, boat_crawl_result):
        """Verify analysis result is cached."""
        await analyzer.analyze_site_deep(
            'https://www.yachtworld.com',
            crawl_result=boat_crawl_result
        )
        cache_key = 'site_analysis_www.yachtworld.com'
        assert cache_key in analyzer.analysis_cache

    @pytest.mark.asyncio
    async def test_analyze_site_returns_error_on_failure(self, analyzer):
        """Verify error dict returned on analysis failure."""
        with patch.object(analyzer, '_analyze_site_structure', new_callable=AsyncMock, side_effect=Exception("boom")):
            result = await analyzer.analyze_site_deep('https://bad-url.com')
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_analyze_site_public_method(self, analyzer):
        """Verify the public analyze_site method works."""
        with patch.object(analyzer, 'analyze_website_structure', new_callable=AsyncMock, return_value={'test': True}):
            result = await analyzer.analyze_site('https://example.com')
        assert result == {'test': True}

    @pytest.mark.asyncio
    async def test_analyze_site_caches_by_domain(self, analyzer):
        """Verify analyze_site caches by domain."""
        analyzer.analysis_cache['example.com'] = {'cached': True}
        result = await analyzer.analyze_site('https://example.com/boats')
        assert result == {'cached': True}


# Internal Links Extraction Tests

class TestInternalLinksExtraction:
    """Tests for _extract_internal_links method."""

    def test_extract_relative_links(self, analyzer):
        """Verify relative links are converted to absolute."""
        links = ['/boats/catalina', '/boats/beneteau']
        result = analyzer._extract_internal_links(links, 'https://example.com')
        assert all(url.startswith('https://example.com') for url in result)

    def test_extract_absolute_internal_links(self, analyzer):
        """Verify absolute internal links are kept."""
        links = ['https://example.com/boats/catalina']
        result = analyzer._extract_internal_links(links, 'https://example.com')
        assert len(result) == 1

    def test_extract_filters_external_links(self, analyzer):
        """Verify external links are filtered out."""
        links = ['https://other.com/boats/', 'https://example.com/boats/']
        result = analyzer._extract_internal_links(links, 'https://example.com')
        assert len(result) == 1
        assert 'example.com' in result[0]

    def test_extract_dict_links(self, analyzer):
        """Verify dict-format links are handled."""
        links = [{'href': '/boats/1'}, {'url': '/boats/2'}]
        result = analyzer._extract_internal_links(links, 'https://example.com')
        assert len(result) == 2

    def test_extract_deduplicates_links(self, analyzer):
        """Verify duplicate links are removed."""
        links = ['/boats/1', '/boats/1', '/boats/1']
        result = analyzer._extract_internal_links(links, 'https://example.com')
        assert len(result) == 1


# Specification Pattern Extraction Tests

class TestSpecificationPatterns:
    """Tests for _extract_specification_patterns method."""

    def test_extract_spec_fields(self, analyzer):
        """Verify common specification fields are found."""
        content = "Length: 34ft, Beam: 11.5ft, Draft: 5.5ft, Engine: Diesel"
        result = analyzer._extract_specification_patterns(content)
        assert 'length' in result['common_fields']
        assert 'beam' in result['common_fields']
        assert 'engine' in result['common_fields']

    def test_extract_structured_data_indicators(self, analyzer):
        """Verify structured data indicators are detected."""
        content = "Length: 34 ft | Displacement: 11000 lbs | Fuel: 50 gallons"
        result = analyzer._extract_specification_patterns(content)
        assert result['structured_data'] is True

    def test_extract_no_specs(self, analyzer):
        """Verify empty result for non-spec content."""
        content = "Welcome to our website. Click here for more info."
        result = analyzer._extract_specification_patterns(content)
        assert len(result['common_fields']) == 0
