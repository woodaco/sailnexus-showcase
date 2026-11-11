"""Signature + feature-extraction helpers for PatternLearningService."""

import json
import re
from typing import Dict, List, Any
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
class SignatureMixin:
    def _create_pattern_signature(self, url: str, content: str, instruction: str) -> str:
        """Create pattern signature for similarity matching"""
        try:
            # URL pattern analysis
            url_patterns = self._extract_url_patterns(url)

            # Content structure analysis
            content_patterns = self._extract_content_patterns(content)

            # Instruction semantic analysis
            instruction_patterns = self._extract_instruction_patterns(instruction)

            # Technical patterns
            technical_patterns = self._extract_technical_patterns(content, url)

            # Combine all patterns
            signature_components = [
                f"URL: {url_patterns}",
                f"Content: {content_patterns}",
                f"Instruction: {instruction_patterns}",
                f"Technical: {technical_patterns}"
            ]

            return " | ".join(signature_components)

        except Exception as e:
            logger.error(f"Error creating pattern signature: {e}")
            return f"URL: {url} | Instruction: {instruction}"

    def _extract_url_patterns(self, url: str) -> str:
        """Extract URL patterns"""
        try:
            parsed_url = urlparse(url)

            patterns = {
                'domain': parsed_url.netloc.lower(),
                'scheme': parsed_url.scheme,
                'path_structure': self._analyze_path_structure(parsed_url.path),
                'query_presence': bool(parsed_url.query),
                'fragment_presence': bool(parsed_url.fragment)
            }

            return json.dumps(patterns, sort_keys=True)

        except Exception as e:
            logger.debug(f"Error extracting URL patterns: {e}")
            return f"domain:{urlparse(url).netloc}"

    def _analyze_path_structure(self, path: str) -> Dict[str, Any]:
        """Analyze URL path structure in detail"""

        if not path or path == '/':
            return {'type': 'root', 'depth': 0}

        # Clean path and extract segments
        clean_path = path.strip('/')
        segments = [seg for seg in clean_path.split('/') if seg]

        # Pattern analysis
        patterns = {
            'depth': len(segments),
            'has_numbers': bool(re.search(r'\d+', path)),
            'has_extensions': bool(re.search(r'\.[a-zA-Z]{2,4}$', path)),
            'segment_types': []
        }

        # Analyze each segment
        for segment in segments:
            if re.match(r'^\d+$', segment):
                patterns['segment_types'].append('numeric_id')
            elif re.search(r'\d', segment):
                patterns['segment_types'].append('mixed')
            else:
                patterns['segment_types'].append('text')

        # Create generalized pattern
        if patterns['depth'] <= 2:
            patterns['category'] = 'shallow'
        elif patterns['depth'] <= 4:
            patterns['category'] = 'medium'
        else:
            patterns['category'] = 'deep'

        return patterns

    def _extract_content_patterns(self, content: str) -> str:
        """Extract content patterns for matching"""
        try:
            content_str = str(content)

            patterns = {
                'length_category': self._categorize_content_length(len(content_str)),
                'structural_elements': self._identify_structural_elements(content_str),
                'domain_indicators': self._identify_domain_indicators(content_str),
                'data_density': self._calculate_data_density(content_str),
                'language_patterns': self._identify_language_patterns(content_str)
            }

            return json.dumps(patterns, sort_keys=True)

        except Exception as e:
            logger.debug(f"Error extracting content patterns: {e}")
            return f"length:{len(str(content))}"

    def _categorize_content_length(self, length: int) -> str:
        """Categorize content length"""
        if length < 1000:
            return 'short'
        elif length < 5000:
            return 'medium'
        elif length < 15000:
            return 'long'
        else:
            return 'very_long'

    def _identify_structural_elements(self, content: str) -> Dict[str, int]:
        """Identify structural elements in content"""

        elements = {
            'tables': len(re.findall(r'<table|Table:', content, re.IGNORECASE)),
            'lists': len(re.findall(r'<[uo]l>|[-*+]\s|\d+\.\s', content, re.IGNORECASE)),
            'links': len(re.findall(r'<a\s|http[s]?://', content, re.IGNORECASE)),
            'images': len(re.findall(r'<img|!\[.*\]', content, re.IGNORECASE)),
            'headings': len(re.findall(r'<h[1-6]>|#{1,6}\s', content, re.IGNORECASE)),
            'paragraphs': len(re.findall(r'<p>|\n\n', content))
        }

        return elements

    def _identify_domain_indicators(self, content: str) -> Dict[str, bool]:
        """Identify domain-specific indicators"""
        content_lower = content.lower()

        boat_indicators = [
            'boat', 'yacht', 'sailboat', 'vessel', 'marina', 'sailing',
            'length', 'beam', 'draft', 'displacement', 'keel', 'mast',
            'berth', 'cabin', 'galley', 'cockpit', 'hull', 'rigging'
        ]

        commerce_indicators = [
            'price', 'cost', '$', '€', '£', 'sale', 'buy', 'purchase',
            'contact', 'phone', 'email', 'dealer', 'broker', 'offer'
        ]

        indicators = {
            'has_boat_terms': any(term in content_lower for term in boat_indicators),
            'has_commerce_terms': any(term in content_lower for term in commerce_indicators),
            'has_specifications': any(term in content_lower for term in ['length', 'beam', 'draft', 'year']),
            'has_pricing': any(symbol in content for symbol in ['$', '€', '£']) or 'price' in content_lower
        }

        return indicators

    def _calculate_data_density(self, content: str) -> float:
        """Calculate data density score"""
        try:
            # Count numeric values, structured data indicators

            numeric_matches = len(re.findall(r'\b\d+(?:\.\d+)?\b', content))
            structured_indicators = len(re.findall(r':\s*[^:]+(?:\n|$)', content))
            total_words = len(content.split())

            if total_words == 0:
                return 0.0

            # Calculate density as ratio of structured content to total content
            density = (numeric_matches + structured_indicators) / total_words
            return min(density, 1.0)  # Cap at 1.0

        except Exception as e:
            # On error, attempt basic calculation
            logger.debug(f"Error calculating data density, using fallback: {e}")
            try:
                # Fallback: basic ratio of non-whitespace to total chars
                if not content or len(content) == 0:
                    return 0.0
                non_whitespace = len(content.replace(' ', '').replace('\n', '').replace('\t', ''))
                return min(non_whitespace / len(content), 1.0)
            except (ZeroDivisionError, TypeError):
                return 0.0  # Ultimate fallback

    def _identify_language_patterns(self, content: str) -> Dict[str, Any]:
        """Identify language and formatting patterns"""

        patterns = {
            'has_markdown': bool(re.search(r'[#*`]|\[.*\]\(.*\)', content)),
            'has_html': bool(re.search(r'<[^>]+>', content)),
            'has_json': bool(re.search(r'[{}\[\]]', content)),
            'line_count': len(content.split('\n')),
            'avg_line_length': len(content) // max(1, len(content.split('\n'))),
            'has_urls': bool(re.search(r'https?://', content))
        }

        return patterns

    def _extract_instruction_patterns(self, instruction: str) -> str:
        """Extract patterns from instruction text"""
        try:
            patterns = {
                'length': len(instruction),
                'has_schema_ref': 'schema' in instruction.lower(),
                'has_json_ref': 'json' in instruction.lower(),
                'has_specific_fields': bool(re.search(r'extract.*(?:price|name|contact|specification)', instruction.lower())),
                'instruction_type': self._classify_instruction_type(instruction)
            }

            return json.dumps(patterns, sort_keys=True)

        except Exception as e:
            logger.debug(f"Error extracting instruction patterns: {e}")
            return f"instruction:{instruction[:50]}"

    def _classify_instruction_type(self, instruction: str) -> str:
        """Classify instruction type"""
        instruction_lower = instruction.lower()

        if 'listing' in instruction_lower or 'product' in instruction_lower:
            return 'listing_extraction'
        elif 'navigation' in instruction_lower or 'link' in instruction_lower:
            return 'navigation_extraction'
        elif 'specification' in instruction_lower or 'detail' in instruction_lower:
            return 'specification_extraction'
        elif 'contact' in instruction_lower:
            return 'contact_extraction'
        else:
            return 'general_extraction'

    def _extract_technical_patterns(self, content: str, url: str) -> str:
        """Extract technical patterns"""
        try:
            patterns = {
                'url_complexity': self._calculate_url_complexity(url),
                'content_encoding': self._detect_content_encoding(content),
                'structure_complexity': self._calculate_structure_complexity(content),
                'data_richness': self._calculate_data_richness(content)
            }

            return json.dumps(patterns, sort_keys=True)

        except Exception as e:
            logger.debug(f"Error extracting technical patterns: {e}")
            return "technical:unknown"

    def _calculate_url_complexity(self, url: str) -> str:
        """Calculate URL complexity level"""
        parsed_url = urlparse(url)

        complexity_score = 0
        complexity_score += len(parsed_url.path.split('/'))
        complexity_score += len(parsed_url.query.split('&')) if parsed_url.query else 0
        complexity_score += 1 if parsed_url.fragment else 0

        if complexity_score <= 3:
            return 'simple'
        elif complexity_score <= 7:
            return 'moderate'
        else:
            return 'complex'

    def _detect_content_encoding(self, content: str) -> str:
        """Detect content encoding/format"""
        content_str = str(content)

        if content_str.strip().startswith('<'):
            return 'html'
        elif content_str.strip().startswith('#') or '*' in content_str:
            return 'markdown'
        elif content_str.strip().startswith('{') or content_str.strip().startswith('['):
            return 'json'
        else:
            return 'plain_text'

    def _calculate_structure_complexity(self, content: str) -> str:
        """Calculate content structure complexity"""

        # Count different types of structural elements
        html_tags = len(re.findall(r'<[^>]+>', content))
        markdown_elements = len(re.findall(r'[#*`]|\[.*\]\(.*\)', content))
        nested_structures = len(re.findall(r'[{}\[\]]', content))

        total_complexity = html_tags + markdown_elements + nested_structures

        if total_complexity < 10:
            return 'simple'
        elif total_complexity < 50:
            return 'moderate'
        else:
            return 'complex'

    def _calculate_data_richness(self, content: str) -> str:
        """Calculate data richness level"""

        # Count data-rich patterns
        numbers = len(re.findall(r'\d+', content))
        currency = len(re.findall(r'[$€£]', content))
        dates = len(re.findall(r'\b\d{1,2}[/-]\d{1,2}[/-]\d{2,4}\b', content))
        structured_data = len(re.findall(r':\s*[^:]+', content))

        richness_score = numbers + (currency * 2) + (dates * 3) + structured_data

        if richness_score < 10:
            return 'low'
        elif richness_score < 30:
            return 'medium'
        else:
            return 'high'

    # --- helpers used by AdaptiveLearningMixin ---

    def _analyze_url_path_structure(self, path: str) -> Dict[str, Any]:
        """Analyze URL path structure for pattern learning"""

        if not path or path == '/':
            return {'type': 'root', 'depth': 0, 'segments': []}

        clean_path = path.strip('/')
        segments = [seg for seg in clean_path.split('/') if seg]

        return {
            'depth': len(segments),
            'segments': segments,
            'has_numbers': bool(re.search(r'\d+', path)),
            'has_extensions': bool(re.search(r'\.[a-zA-Z]{2,4}$', path)),
            'numeric_segments': [seg for seg in segments if re.match(r'^\d+$', seg)],
            'text_segments': [seg for seg in segments if re.match(r'^[a-zA-Z-_]+$', seg)]
        }

    def _classify_extracted_content_type(self, extracted_items: List[Dict[str, Any]]) -> str:
        """Classify the type of content that was extracted"""
        if not extracted_items:
            return 'unknown'

        # Analyze first few items to determine type
        sample_items = extracted_items[:3]

        for item in sample_items:
            if isinstance(item, dict):
                # Check for boat listing indicators
                boat_listing_fields = ['price', 'make', 'model', 'year', 'length']
                if sum(1 for field in boat_listing_fields if field in item) >= 3:
                    return 'boat_listing'

                # Check for boat specification indicators
                spec_fields = ['length_overall', 'beam', 'draft', 'displacement']
                if sum(1 for field in spec_fields if field in item) >= 2:
                    return 'boat_specification'

                # Check for dealer/broker indicators
                dealer_fields = ['contact', 'phone', 'email', 'address']
                if sum(1 for field in dealer_fields if field in item) >= 2:
                    return 'dealer_info'

        return 'general_content'

    def _detect_structured_data_indicators(self, content: str) -> List[str]:
        """Detect indicators of structured data in content"""
        indicators = []

        # JSON indicators
        if '{' in content and '}' in content:
            indicators.append('json_structure')

        # Table indicators
        if 'table' in content.lower() or '|' in content:
            indicators.append('table_structure')

        # List indicators
        if re.search(r'^\s*[-*+]\s', content, re.MULTILINE):
            indicators.append('list_structure')

        # Key-value indicators
        if re.search(r':\s*[^:]+(?:\n|$)', content, re.MULTILINE):
            indicators.append('key_value_pairs')

        # Numeric data indicators
        if re.search(r'\b\d+(?:\.\d+)?\b', content):
            indicators.append('numeric_data')

        return indicators

    def _calculate_content_data_density(self, content: str) -> float:
        """Calculate the density of structured data in content"""
        try:
            total_chars = len(content)
            if total_chars == 0:
                return 0.0

            # Count structured data characters
            structured_chars = 0

            # Count numbers
            structured_chars += len(re.findall(r'\d', content))

            # Count structural punctuation
            structured_chars += content.count(':')
            structured_chars += content.count('|')
            structured_chars += content.count('{')
            structured_chars += content.count('}')

            return min(structured_chars / total_chars, 1.0)

        except (ZeroDivisionError, TypeError, AttributeError) as e:
            logger.debug(f"Structured data ratio calculation failed: {e}")
            return 0.0

    def _identify_extraction_markers(self, content: str) -> List[str]:
        """Identify markers that indicate extraction opportunities"""
        markers = []

        # Price markers
        if re.search(r'\$[\d,]+', content):
            markers.append('price_data')

        # Contact markers
        if re.search(r'\b\d{3}[-.]?\d{3}[-.]?\d{4}\b', content):
            markers.append('phone_number')

        # Email markers
        if re.search(r'\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,}\b', content):
            markers.append('email_address')

        # Location markers
        if re.search(r'\b[A-Z]{2}\b', content) or 'zip' in content.lower():
            markers.append('location_data')

        # Year markers
        if re.search(r'\b(19|20)\d{2}\b', content):
            markers.append('year_data')

        return markers

    def _create_content_pattern_signature(
        self,
        content_structure: Dict[str, Any],
        extracted_items: List[Dict[str, Any]]
    ) -> str:
        """Create a signature for content patterns"""
        signature_parts = [
            f"length:{content_structure['length']}",
            f"words:{content_structure['word_count']}",
            f"density:{content_structure['data_density']:.2f}",
            f"items:{len(extracted_items)}",
            f"structured:{len(content_structure['has_structured_data'])}"
        ]

        return "|".join(signature_parts)

    def _calculate_url_complexity_score(self, url: str) -> float:
        """Calculate complexity score for URL"""
        try:
            from urllib.parse import parse_qs
            parsed_url = urlparse(url)

            score = 0.0

            # Path complexity
            path_segments = len(parsed_url.path.split('/')) if parsed_url.path else 0
            score += min(path_segments / 10, 1.0) * 0.4

            # Query complexity
            query_params = len(parse_qs(parsed_url.query)) if parsed_url.query else 0
            score += min(query_params / 5, 1.0) * 0.3

            # URL length
            score += min(len(url) / 200, 1.0) * 0.3

            return score

        except Exception as e:
            # Fallback: basic URL length-based complexity
            logger.debug(f"Error calculating URL complexity, using fallback: {e}")
            try:
                if not url:
                    return 0.0
                # Simple heuristic: longer URLs are more complex, cap at 300 chars
                return min(len(url) / 300, 1.0)
            except (ZeroDivisionError, TypeError):
                return 0.0  # Ultimate fallback
