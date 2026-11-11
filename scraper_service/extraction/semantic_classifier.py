"""
Semantic Content Classification Service

Performs semantic content classification using LLM intelligence.
Analyzes content quality, relevance, and actionability for intelligent extraction.
"""

from typing import Dict, List, Optional, Any

from extraction.json_repair import parse_llm_json

import structlog

logger = structlog.get_logger(__name__)
class SemanticClassifier:
    """Advanced semantic content classification and quality assessment.

    LLM calls go through the transport protocol (``transport.get_transport``).
    Instances are constructed via the DI container with no args and resolve
    the transport lazily on first request.
    """

    def __init__(self, llm_processor=None, vector_service=None):
        """Initialize SemanticClassifier.

        Args:
        llm_processor: Optional LLMProcessor reference (kept for DI
        compatibility; not required by the classification path).
        vector_service: Optional vector service reference.
        """
        self.llm_processor = llm_processor
        self.vector_service = vector_service

    async def classify_content_semantically(self, crawl_result, architecture_analysis: Optional[Dict[str, Any]] = None) -> Dict[str, Any]:
        """ semantic content classification using LLM and architecture analysis"""
        try:
            # Extract content for classification
            content_to_analyze = self._extract_content_for_classification(crawl_result)
            if not content_to_analyze:
                logger.warning("No content available for semantic classification")
                return {}

            # Build classification prompt with architecture context
            classification_prompt = self._build_classification_prompt(architecture_analysis)
            full_prompt = f"{classification_prompt}\n\nContent to analyze:\n{content_to_analyze}"

            # Send to LLM for classification
            classification_result = await self._send_llm_request(full_prompt, "content classification")

            if classification_result:
                semantic_classification = self._parse_json_response(classification_result, "content classification")
                if semantic_classification:
                    self._log_classification_results(semantic_classification)
                    return semantic_classification

            return {}

        except Exception as e:
            logger.error(f"Semantic content classification failed: {e}")
            return {}

    def _extract_content_for_classification(self, crawl_result) -> Optional[str]:
        """Extract content for semantic classification"""
        # Handle raw HTML string input (fixes current data flow issue)
        if isinstance(crawl_result, str):
            return crawl_result[:4000]  # Use raw HTML directly

        # Handle object with attributes (existing functionality)
        if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
            return str(crawl_result.markdown)[:4000]  # Limit for analysis
        elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
            return crawl_result.cleaned_html[:4000]
        return None

    def _build_classification_prompt(self, architecture_analysis: Optional[Dict[str, Any]]) -> str:
        """Build classification prompt"""
        architecture_context = ""
        if architecture_analysis:
            architecture_context = f"""
            Website Architecture Context:
            - Site Type: {architecture_analysis.get('site_type', 'unknown')}
            - Content Types: {', '.join(architecture_analysis.get('content_types', []))}
            - Quality Indicators: {architecture_analysis.get('quality_indicators', {})}
            """

        return f"""Analyze this web page content and classify it semantically.{architecture_context}

        Perform content classification:

        1. CONTENT TYPE: Determine what type of content this is
        2. CONTENT QUALITY: Assess the value and completeness of the content
        3. SEMANTIC RELEVANCE: How relevant is this to the target domain (sailboats/boats/yachts)
        4. CONTENT DENSITY: How much actual valuable information is present vs fluff
        5. LISTING ANALYSIS: If this contains listings/products, analyze their completeness
        6. ACTIONABILITY: What actions can be taken on this page

        Return detailed classification as JSON:
        {{
        "content_classification": {{
        "primary_type": "individual_listing|category_page|search_results|navigation|article|homepage|other",
        "secondary_types": ["type1", "type2"],
        "confidence": 0.0-1.0
        }},
        "quality_assessment": {{
        "overall_quality": "high|medium|low",
        "completeness_score": 0.0-1.0,
        "information_density": 0.0-1.0,
        "spam_likelihood": 0.0-1.0
        }},
        "semantic_relevance": {{
        "domain_relevance": 0.0-1.0,
        "topic_match": 0.0-1.0,
        "keyword_density": 0.0-1.0
        }},
        "content_analysis": {{
        "has_pricing_info": boolean,
        "has_specifications": boolean,
        "has_contact_info": boolean,
        "has_images": boolean,
        "listing_count": number,
        "navigation_depth": number
        }},
        "actionability": {{
        "can_extract_data": boolean,
        "needs_interaction": boolean,
        "has_pagination": boolean,
        "has_load_more": boolean,
        "interaction_requirements": ["scroll", "click", "form_submit"]
        }},
        "extraction_priority": {{
        "priority_score": 0.0-1.0,
        "extraction_method": "llm|css|hybrid",
        "recommended_action": "extract|explore_further|skip"
        }}
        }}"""

    async def _send_llm_request(self, prompt: str, request_type: str) -> Optional[str]:
        """Send request to the LLM via the transport protocol.

        Classification is best-effort — any transport error is caught
        and logged so the caller can degrade gracefully rather than
        aborting the whole extraction flow.
        """
        from config import get_config
        from transport import ChatRequest, TokenBudget, get_transport

        system_message = (
            "You are a content classification assistant. You MUST respond with ONLY valid JSON. "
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
                operation_type="content_classification",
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
        """Parse JSON response from LLM using JSON repair"""
        result = parse_llm_json(response_text)

        if result.success:
            if result.repair_notes:
                logger.debug(f"{analysis_type} JSON parsed with repairs: {result.repair_notes}")
            return result.data
        else:
            logger.error(f"Failed to parse {analysis_type} JSON: {result.original_error}")
            logger.debug(f"Raw {analysis_type} response: {response_text}")
            return None

    def _log_classification_results(self, semantic_classification: Dict[str, Any]):
        """Log classification results for monitoring"""
        content_type = semantic_classification.get('content_classification', {}).get('primary_type', 'unknown')
        quality = semantic_classification.get('quality_assessment', {}).get('overall_quality', 'unknown')
        priority = semantic_classification.get('extraction_priority', {}).get('priority_score', 0)
        logger.info(f"Content classified as '{content_type}' with quality '{quality}' and priority {priority:.2f}")

    def calculate_content_value_score(self, semantic_classification: Dict[str, Any]) -> float:
        """Calculate overall content value score"""
        try:
            score = 0.0

            # Quality assessment (40% weight)
            quality_assessment = semantic_classification.get('quality_assessment', {})
            completeness = quality_assessment.get('completeness_score', 0.5)
            information_density = quality_assessment.get('information_density', 0.5)
            spam_likelihood = quality_assessment.get('spam_likelihood', 0.5)
            quality_score = (completeness * 0.5 + information_density * 0.3 + (1 - spam_likelihood) * 0.2)
            score += quality_score * 0.4

            # Semantic relevance (30% weight)
            semantic_relevance = semantic_classification.get('semantic_relevance', {})
            domain_relevance = semantic_relevance.get('domain_relevance', 0.5)
            topic_match = semantic_relevance.get('topic_match', 0.5)
            relevance_score = (domain_relevance * 0.6 + topic_match * 0.4)
            score += relevance_score * 0.3

            # Actionability (20% weight)
            actionability = semantic_classification.get('actionability', {})
            can_extract = 1.0 if actionability.get('can_extract_data', False) else 0.0
            action_score = can_extract
            score += action_score * 0.2

            # Content analysis bonuses (10% weight)
            content_analysis = semantic_classification.get('content_analysis', {})
            bonus_score = 0.0
            if content_analysis.get('has_pricing_info', False):
                bonus_score += 0.3
            if content_analysis.get('has_specifications', False):
                bonus_score += 0.3
            if content_analysis.get('has_contact_info', False):
                bonus_score += 0.2
            if content_analysis.get('listing_count', 0) > 0:
                bonus_score += 0.2

            score += min(bonus_score, 1.0) * 0.1

            return min(score, 1.0)

        except Exception as e:
            logger.warning(f"Failed to calculate content value score: {e}")
            # Use partial metrics if available from semantic_classification
            try:
                if semantic_classification:
                    quality_assessment = semantic_classification.get('quality_assessment', {})
                    completeness = quality_assessment.get('completeness_score', 0.4)
                    info_density = quality_assessment.get('information_density', 0.4)
                    # Calculate fallback score from available metrics
                    partial_score = (completeness * 0.5 + info_density * 0.5)
                    return max(0.3, min(partial_score, 0.7))  # Bounded fallback score
            except Exception as e:
                logger.debug(f"Content value partial scoring failed: {e}")
            return 0.4  # Conservative default when no metrics available

    def should_extract_content(self, semantic_classification: Dict[str, Any], min_value_threshold: float = 0.6, current_url: str = None) -> bool:
        """Determine if content should be extracted based on classification"""
        try:
            # Check extraction priority recommendation
            extraction_priority = semantic_classification.get('extraction_priority', {})
            recommended_action = extraction_priority.get('recommended_action', 'extract')

            if recommended_action == 'skip':
                return False

            # Calculate value score
            value_score = self.calculate_content_value_score(semantic_classification)

            # SAILBOAT DISCOVERY: Use much lower threshold to ensure extraction
            sailboat_mode = self._is_sailboat_mode(semantic_classification, current_url)
            actual_threshold = 0.25 if sailboat_mode else min_value_threshold

            # Apply threshold
            should_extract = value_score >= actual_threshold

            logger.debug(f"Content value score: {value_score:.3f}, threshold: {actual_threshold}, sailboat_mode: {sailboat_mode}, should extract: {should_extract}")

            return should_extract

        except Exception as e:
            logger.warning(f"Failed to determine if content should be extracted: {e}")
            return True  # Default to extract on error

    def get_optimal_extraction_method(self, semantic_classification: Dict[str, Any]) -> str:
        """Get optimal extraction method based on classification"""
        try:
            extraction_priority = semantic_classification.get('extraction_priority', {})
            return extraction_priority.get('extraction_method', 'llm')
        except (KeyError, TypeError, AttributeError):
            return 'llm'

    def get_interaction_requirements(self, semantic_classification: Dict[str, Any]) -> List[str]:
        """Get required interactions for content extraction"""
        try:
            actionability = semantic_classification.get('actionability', {})
            return actionability.get('interaction_requirements', [])
        except (KeyError, TypeError, AttributeError):
            return []

    def _is_sailboat_mode(self, semantic_classification: Dict[str, Any], current_url: str = None) -> bool:
        """Detect if we're in sailboat discovery mode based on URL patterns and content"""
        try:
            # First check URL patterns - most reliable indicator
            if current_url:
                url_lower = current_url.lower()

                # Check for marine-related terms in URL
                marine_terms = ['sailboat', 'yacht', 'boat', 'marine', 'vessel', 'watercraft']
                if any(term in url_lower for term in marine_terms):
                    return True

                # Check for known marine domains
                marine_domains = [
                    'sailboatlistings.com', 'sailboatdata.com', 'yachtworld.com',
                    'boats.com', 'boattrader.com', 'yachting.com', 'sailboat.com'
                ]
                if any(domain in url_lower for domain in marine_domains):
                    return True

            # Fallback to content analysis if available
            semantic_relevance = semantic_classification.get('semantic_relevance', {})
            domain_relevance = semantic_relevance.get('domain_relevance', 0)
            topic_match = semantic_relevance.get('topic_match', 0)

            # If domain relevance is above 0.3 or topic match indicates marine content
            if domain_relevance > 0.3 or topic_match > 0.3:
                return True

            # No evidence of marine content - do not assume sailboat mode
            return False

        except (KeyError, TypeError, AttributeError):
            # If we can't determine, do not assume sailboat mode
            return False
