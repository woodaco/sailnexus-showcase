"""
Content Analysis Service

Performs website architecture analysis using LLM intelligence.
Analyzes site structure, content patterns, and interaction requirements.
"""

import json
from typing import Dict, List, Optional, Any
from urllib.parse import urlparse

from extraction.json_repair import parse_llm_json

import structlog

logger = structlog.get_logger(__name__)
class ContentAnalyzer:
    """Advanced website architecture and content analysis.

    LLM calls go through the transport protocol (``transport.get_transport``).
    Instances are constructed via the DI container with no args and
    resolve the transport lazily on first request.
    """

    def __init__(self):
        """Initialize ContentAnalyzer.

        No construction-time dependencies — the transport is resolved
        lazily when an analysis call is made.
        """
        pass

    async def analyze_website_architecture(self, crawl_result) -> Dict[str, Any]:
        """ website architecture analysis using LLM"""
        try:
            # Extract content sources for analysis
            content_sources = self._extract_content_sources(crawl_result)
            if not content_sources:
                logger.warning("No content available for architecture analysis")
                return {}

            # Build analysis prompt
            architecture_prompt = self._build_architecture_analysis_prompt()
            combined_content = "\n\n".join([f"=== {source_type.upper()} ===\n{content}" for source_type, content in content_sources])
            full_prompt = f"{architecture_prompt}\n\n{combined_content}"

            # Send to LLM for analysis
            analysis_result = await self._send_llm_request(full_prompt, "architecture analysis")

            if analysis_result:
                architecture_analysis = self._parse_json_response(analysis_result, "architecture analysis")
                if architecture_analysis:
                    logger.info(f"Website architecture analyzed: {architecture_analysis.get('site_type', 'unknown')} with {len(architecture_analysis.get('content_types', []))} content types")
                    return architecture_analysis

            return {}

        except Exception as e:
            logger.error(f"Website architecture analysis failed: {e}")
            return {}

    def _extract_content_sources(self, crawl_result) -> List[tuple]:
        """Extract multiple content sources for analysis"""
        content_sources = []

        if hasattr(crawl_result, 'html') and crawl_result.html:
            content_sources.append(('html', crawl_result.html[:5000]))

        if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
            content_sources.append(('markdown', str(crawl_result.markdown)[:3000]))

        if hasattr(crawl_result, 'links') and crawl_result.links:
            internal_links = crawl_result.links.get('internal', [])[:20]
            link_analysis = [{'url': link.get('href', ''), 'text': link.get('text', '')} for link in internal_links]
            content_sources.append(('links', json.dumps(link_analysis)))

        return content_sources

    def _build_architecture_analysis_prompt(self) -> str:
        """Build architecture analysis prompt"""
        return """Analyze this website's architecture and content patterns. Examine the HTML structure, navigation patterns, and content organization.

        Identify:
        1. CONTENT TYPES: What types of content does this site contain? (listings, categories, articles, navigation, etc.)
        2. NAVIGATION PATTERNS: How is the site structured? (hierarchical, flat, filtered search, infinite scroll, etc.)
        3. DYNAMIC LOADING: Does the site use dynamic loading? (infinite scroll, load more buttons, pagination, AJAX, etc.)
        4. CONTENT INDICATORS: What HTML patterns indicate valuable content vs navigation?
        5. LISTING PATTERNS: If this site has listings/products, what HTML patterns contain the actual items?
        6. INTERACTION REQUIREMENTS: What user interactions are needed to access content? (clicking, scrolling, form submission, etc.)

        Return your analysis as JSON:
        {
        "site_type": "marketplace|catalog|directory|blog|hybrid",
        "content_types": ["listings", "categories", "navigation", "articles"],
        "navigation_pattern": "hierarchical|flat|search_based|filtered",
        "dynamic_loading": {
        "has_infinite_scroll": boolean,
        "has_load_more_buttons": boolean,
        "has_pagination": boolean,
        "scroll_container": "css_selector_or_body",
        "load_trigger": "scroll|button|pagination"
        },
        "content_indicators": {
        "listing_selectors": ["css_selector1", "css_selector2"],
        "category_selectors": ["css_selector1", "css_selector2"],
        "navigation_selectors": ["css_selector1", "css_selector2"],
        "content_areas": ["css_selector1", "css_selector2"]
        },
        "quality_indicators": {
        "high_value_patterns": ["pattern1", "pattern2"],
        "low_value_patterns": ["pattern1", "pattern2"],
        "spam_indicators": ["pattern1", "pattern2"]
        },
        "interaction_strategy": {
        "required_interactions": ["scroll", "click_load_more", "submit_search"],
        "wait_conditions": ["css_selector", "js_condition"],
        "scroll_config": {
        "container": "css_selector",
        "max_scrolls": number,
        "wait_between_scrolls": milliseconds
        }
        }
        }

        Analyze this content:"""

    async def _send_llm_request(self, prompt: str, request_type: str) -> Optional[str]:
        """Send request to the LLM via the transport protocol.

        Analysis is best-effort — any transport error is caught and
        logged so the caller can degrade gracefully rather than
        aborting the whole crawl.
        """
        from config import get_config
        from transport import ChatRequest, TokenBudget, get_transport

        system_message = (
            "You are a webpage structure analyzer. You MUST respond with ONLY valid JSON. "
            "No markdown, no explanations, no code blocks. Just the raw JSON."
        )
        try:
            cfg = get_config().llm
            context_window = cfg.context_window_size or 32768
            response_tokens = cfg.num_predict if (cfg.num_predict and cfg.num_predict > 0) else 2048
            budget = TokenBudget(
                context_window=context_window,
                response_tokens=response_tokens,
                prompt_overhead=2000,
                content_tokens=max(1, context_window - response_tokens - 2000 - 256),
                safety_margin=256,
            )
            req = ChatRequest(
                messages=[
                    {"role": "system", "content": system_message},
                    {"role": "user", "content": prompt},
                ],
                model=cfg.model_name or "",
                budget=budget,
                operation_type="architecture_analysis",
                response_format={"type": "json_object"},
            )
            resp = await get_transport().chat(req)
            if resp.error:
                logger.error(f"LLM request failed for {request_type}: {resp.error}")
                return None
            return resp.content
        except Exception as e:
            logger.error(f"LLM request failed for {request_type}: {e}")
            return None

    def _parse_json_response(self, response_text: str, analysis_type: str) -> Optional[Dict[str, Any]]:
        """Parse JSON response from LLM"""
        result = parse_llm_json(response_text)
        if result.success:
            if result.repair_notes:
                logger.debug(f"{analysis_type} JSON parsed with repairs: {result.repair_notes}")
            return result.data
        else:
            logger.error(f"Failed to parse {analysis_type} JSON: {result.original_error}")
            logger.debug(f"Raw {analysis_type} response: {response_text}")
            return None

    def analyze_site_structure_from_urls(self, discovered_urls: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Analyze site structure patterns from discovered URLs"""
        patterns = {
            'listing_patterns': [],
            'category_patterns': [],
            'common_paths': {}
        }

        if not discovered_urls:
            return patterns

        all_paths = []
        listing_paths = []
        category_paths = []

        for url_info in discovered_urls:
            url = url_info.get('url', '')
            if not url:
                continue

            path = urlparse(url).path.lower()
            all_paths.append(path)

            # Classify URLs using heuristics
            head_data = url_info.get('head_data', {})
            title = head_data.get('title', '').lower()

            # Individual vs category indicators
            individual_score = self._calculate_individual_score(title, path)
            category_score = self._calculate_category_score(title, path)

            if individual_score > category_score:
                listing_paths.append(path)
            elif category_score > individual_score:
                category_paths.append(path)

        # Extract patterns
        patterns['listing_patterns'] = self._extract_path_patterns(listing_paths)
        patterns['category_patterns'] = self._extract_path_patterns(category_paths)
        patterns['common_paths'] = self._analyze_path_depths(all_paths)

        logger.debug("Site structure analysis:")
        logger.debug(f"   Listing patterns: {patterns['listing_patterns']}")
        logger.debug(f"   Category patterns: {patterns['category_patterns']}")
        logger.debug(f"   Path depth distribution: {patterns['common_paths']}")

        return patterns

    def _calculate_individual_score(self, title: str, path: str) -> int:
        """Calculate score indicating individual item likelihood"""
        import re

        indicators = [
            len(title.split()) > 6,  # Detailed titles
            bool(re.search(r'\d+', title)),  # Numbers in title
            '$' in title or '€' in title or '£' in title,  # Price symbols
            len([seg for seg in path.split('/') if seg]) >= 3,  # Deep path
            bool(re.search(r'\d+$', path.rstrip('/'))),  # Path ending in number
        ]

        return sum(indicators)

    def _calculate_category_score(self, title: str, path: str) -> int:
        """Calculate score indicating category page likelihood"""
        import re

        indicators = [
            len(title.split()) < 4,  # Short titles
            'page' in title and bool(re.search(r'\d+', title)),  # Pagination
            len([seg for seg in path.split('/') if seg]) <= 2,  # Shallow path
            title.count('|') > 2,  # Many separators
        ]

        return sum(indicators)

    def _extract_path_patterns(self, paths: List[str]) -> List[str]:
        """Extract common patterns from paths"""
        from collections import Counter

        segments = []
        for path in paths:
            segments.extend([seg for seg in path.split('/') if seg])

        patterns = []
        counter = Counter(segments)

        for segment, count in counter.most_common(10):
            if count >= 2:
                patterns.append(f'/{segment}/')

        return patterns

    def _analyze_path_depths(self, paths: List[str]) -> Dict[int, int]:
        """Analyze path depth distribution"""
        depth_counts = {}

        for path in paths:
            depth = len([seg for seg in path.split('/') if seg])
            depth_counts[depth] = depth_counts.get(depth, 0) + 1

        return depth_counts
