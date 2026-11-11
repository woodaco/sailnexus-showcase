"""URL categorization, prioritization, and semantic-relevance scoring."""

import re
from urllib.parse import urlparse, parse_qs
from typing import Any, Dict, List

import structlog

logger = structlog.get_logger(__name__)
class PrioritizationMixin:
    async def _categorize_and_prioritize_urls(
        self,
        urls: List[str],
        base_url: str
    ) -> List[Dict[str, Any]]:
        """
        Basic URL filtering and preparation for LLM categorization.

        IMPORTANT: This method does NOT attempt to categorize URLs into detail/listing/etc.
        That categorization is done by the LLM link selector in the scraping orchestrator.

        This method only:
        1. Filters out obviously excluded URLs (login, privacy, etc.)
        2. Calculates URL depth
        3. Applies semantic and keyword boosting if available
        4. Returns URLs for LLM to categorize
        """
        categorized_urls = []
        base_depth = len(urlparse(base_url).path.strip('/').split('/')) if urlparse(base_url).path.strip('/') else 0

        for url in urls:
            try:
                url_info = {
                    'url': url,
                    'category': 'pending_llm_categorization',  # LLM will categorize
                    'priority_score': 0.5,  # Default neutral score
                    'depth': 0,
                    'reasons': [],
                    'metadata': {}
                }

                # Calculate URL depth
                parsed_url = urlparse(url)
                url_depth = len(parsed_url.path.strip('/').split('/')) if parsed_url.path.strip('/') else 0
                url_info['depth'] = url_depth - base_depth

                # Check database-driven exclusion rules (login, privacy, terms, etc.).
                # Replaces the hardcoded keyword/path-pattern list that used to live
                # in _initialize_priority_rules; rules are now admin-editable in the
                # UrlExclusionRules table and fetched by UrlExclusionService.
                if await self.url_exclusion_service.is_excluded(url):
                    url_info['category'] = 'excluded'
                    url_info['priority_score'] = 0.0
                    url_info['reasons'].append('Excluded URL (matched UrlExclusionRule)')
                    categorized_urls.append(url_info)
                    continue

                # Apply semantic boosting if vector service available
                if self.vector_service:
                    semantic_boost = await self._calculate_semantic_relevance(url)
                    url_info['priority_score'] += semantic_boost
                    if semantic_boost > 0:
                        url_info['reasons'].append(f"Semantic relevance boost: +{semantic_boost:.2f}")

                # Apply keyword relevance boost if scorer is configured
                if self.keyword_scorer:
                    keyword_score = self.keyword_scorer.score(url)
                    if keyword_score > 0:
                        keyword_boost = keyword_score * 0.2
                        url_info['priority_score'] += keyword_boost
                        url_info['reasons'].append(f"Keyword relevance boost: +{keyword_boost:.2f}")
                        url_info['metadata']['keyword_score'] = keyword_score

                # Apply learned pattern adjustments (numeric ID boost, deep URL penalty, etc.)
                pattern_adjustment = self._apply_pattern_adjustments(url, base_url)
                if pattern_adjustment != 0:
                    url_info['priority_score'] += pattern_adjustment
                    url_info['reasons'].append(f"Pattern adjustment: {pattern_adjustment:+.2f}")

                # Depth penalty (deeper URLs are slightly lower priority)
                depth_penalty = url_info['depth'] * 0.05
                url_info['priority_score'] = max(0.1, url_info['priority_score'] - depth_penalty)

                # Cap priority score
                url_info['priority_score'] = min(1.0, max(0.0, url_info['priority_score']))

                categorized_urls.append(url_info)

            except Exception as e:
                logger.debug(f"Failed to process URL {url}: {e}")
                continue

        # Sort by priority score (descending) - LLM will re-categorize these
        categorized_urls.sort(key=lambda x: x['priority_score'], reverse=True)

        return categorized_urls

    async def _calculate_semantic_relevance(self, url: str) -> float:
        """Calculate semantic relevance boost using vector similarity"""
        try:
            if not self.vector_service:
                return 0.0

            # Extract meaningful terms from URL for semantic analysis
            url_terms = self._extract_semantic_terms_from_url(url)
            if not url_terms:
                return 0.0

            # Create embedding for URL terms
            url_text = ' '.join(url_terms)
            embedding = await self.vector_service._get_embedding(url_text)

            if not embedding:
                return 0.0

            # Search for similar high-quality content
            # NOTE: VectorService.search_similar_vectors expects the concrete collection name
            # (e.g. "sailboat_listings_embeddings"), not the logical key.
            similar_content = await self.vector_service.search_similar_vectors(
                collection_name=self.vector_service.collections.get('sailboat_listings', 'sailboat_listings_embeddings'),
                query_vector=embedding,
                limit=5,
                score_threshold=0.6
            )

            if similar_content:
                # Calculate relevance boost based on similarity scores
                avg_similarity = sum(item.get('score', 0) for item in similar_content) / len(similar_content)
                return min(avg_similarity * 0.3, 0.3)  # Cap boost at 0.3

        except Exception as e:
            logger.debug(f"Failed to calculate semantic relevance for {url}: {e}")

        return 0.0

    def _analyze_url_structure(self, url: str) -> Dict[str, Any]:
        """Analyze URL structure for pattern learning"""
        parsed_url = urlparse(url)

        return {
            'has_query_params': bool(parsed_url.query),
            'path_depth': len([seg for seg in parsed_url.path.split('/') if seg]),
            'has_numeric_segments': bool(re.search(r'/\d+/', parsed_url.path)),
            'boat_keywords_in_path': sum(1 for keyword in ['boat', 'yacht', 'sail', 'vessel']
                                       if keyword in parsed_url.path.lower()),
            'listing_indicators': sum(1 for keyword in ['listing', 'for-sale', 'details', 'view']
                                    if keyword in parsed_url.path.lower())
        }

    def _extract_semantic_terms_from_url(self, url: str) -> List[str]:
        """Extract meaningful terms from URL for semantic analysis"""
        try:
            parsed_url = urlparse(url)

            # Extract from path
            path_parts = [part for part in parsed_url.path.split('/') if part]

            # Extract from query parameters
            query_terms = []
            if parsed_url.query:
                query_params = parse_qs(parsed_url.query)
                for key, values in query_params.items():
                    query_terms.append(key)
                    query_terms.extend(str(v) for v in values)

            # Combine and clean terms
            all_terms = path_parts + query_terms

            # Filter out common non-semantic terms
            stop_terms = {'www', 'com', 'net', 'org', 'html', 'htm', 'php', 'asp', 'jsp', 'the', 'and', 'or', 'of', 'in', 'on', 'at', 'to', 'for', 'with', 'by'}

            semantic_terms = []
            for term in all_terms:
                # Clean term
                clean_term = re.sub(r'[^a-zA-Z0-9\s]', ' ', term.lower()).strip()
                if clean_term and clean_term not in stop_terms and len(clean_term) > 2:
                    semantic_terms.append(clean_term)

            return semantic_terms

        except Exception as e:
            logger.debug(f"Failed to extract semantic terms from URL {url}: {e}")
            return []

    def _apply_pattern_adjustments(self, url: str, base_url: str) -> float:
        """Apply pattern-based priority adjustments"""
        adjustment = 0.0

        try:
            # Boost URLs that follow successful patterns
            domain = urlparse(base_url).netloc
            if domain in self.url_patterns:
                domain_patterns = self.url_patterns[domain]

                for pattern, pattern_info in domain_patterns.items():
                    if re.search(pattern, url, re.IGNORECASE):
                        success_rate = pattern_info.get('success_rate', 0.5)
                        adjustment += (success_rate - 0.5) * 0.2

            # Penalty for very deep URLs
            url_depth = len(urlparse(url).path.strip('/').split('/')) if urlparse(url).path.strip('/') else 0
            if url_depth > 6:
                adjustment -= (url_depth - 6) * 0.05

            # Boost for URLs with numeric IDs (often detail pages)
            if re.search(r'/\d{3,}/', url) or re.search(r'/\d{3,}$', url):
                adjustment += 0.1

            # Penalty for URLs with many query parameters (often filters/searches)
            query_param_count = len(parse_qs(urlparse(url).query)) if urlparse(url).query else 0
            if query_param_count > 5:
                adjustment -= query_param_count * 0.02

        except Exception as e:
            logger.debug(f"Failed to apply pattern adjustments for {url}: {e}")

        return adjustment

    def _apply_filtering(
        self,
        categorized_urls: List[Dict[str, Any]],
        max_urls: int
    ) -> List[Dict[str, Any]]:
        """
        Apply filtering to reduce URL set to most valuable.

        IMPORTANT: This method does NOT do category-based quotas anymore.
        The old regex-based categories (boat_listings, boat_details, etc.) were removed
        because they don't work across different websites.

        Filtering is now based on:
        1. Excluding obviously irrelevant URLs (login, privacy, etc.)
        2. Priority score (from semantic/keyword boosts)
        3. URL depth (shallower URLs prioritized)

        The actual categorization into detail/listing/pagination is done by the LLM
        in the scraping_orchestrator._categorize_sailboat_urls() method.
        """
        filtered_urls = []

        for url_info in categorized_urls:
            # Skip excluded URLs
            if url_info.get('category') == 'excluded':
                continue

            # Skip URLs with zero priority
            if url_info.get('priority_score', 0) <= 0:
                continue

            filtered_urls.append(url_info)

        # Sort by priority score (descending)
        filtered_urls.sort(key=lambda x: x['priority_score'], reverse=True)

        # Return up to max_urls
        return filtered_urls[:max_urls]
