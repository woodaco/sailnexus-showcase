"""Core validation rule implementations + numeric extraction helpers."""

import re
from typing import Any, Dict, Optional

from utils.data_utils import text_similarity

import structlog

logger = structlog.get_logger(__name__)
class CoreValidatorsMixin:
    # Validation rule implementations

    def _validate_not_error_page(self, data: Dict[str, Any]) -> bool:
        """
        Detect if content is an error page, blocked page, or access denied response.
        Returns True if content is VALID (not an error page), False if it IS an error page.
        """
        # Combine all text content for analysis
        text_fields = []
        for key, value in data.items():
            if isinstance(value, str):
                text_fields.append(value)
        all_text = ' '.join(text_fields).lower()

        # Also check raw_content if available
        raw_content = str(data.get('raw_content', '') or data.get('content', '') or data.get('html', '')).lower()
        combined_text = all_text + ' ' + raw_content

        # Error page indicators - if ANY of these are found, it's likely an error page
        error_indicators = [
            # Access denied / blocked
            'this resource is not available',
            'resource is not available in your area',
            'not authorized to view this resource',
            'access denied',
            'access forbidden',
            'you have been blocked',
            'your ip has been blocked',
            'ip address has been blocked',
            'temporarily blocked',
            'your access to this site has been limited',
            'your request has been blocked',

            # Geo-blocking
            'not available in your region',
            'not available in your country',
            'not available in your area',
            'unavailable in your location',
            'this content is not available in your area',
            'please visit our international site',
            'blocked in your country',
            'geo-restriction',
            'geographically restricted',

            # Bot detection
            'bot detected',
            'automated access',
            'suspicious activity detected',
            'unusual traffic',
            'please verify you are human',
            'are you a robot',
            'captcha required',
            'prove you are not a robot',

            # Rate limiting
            'too many requests',
            'rate limit exceeded',
            'slow down',
            'please try again later',

            # Generic errors
            'page not found',
            '404 error',
            '403 forbidden',
            '401 unauthorized',
            '500 internal server error',
            'something went wrong',
            'an error occurred',
            'unable to process your request',
            'service unavailable',
            'temporarily unavailable',
            'under maintenance',
            'site is down',

            # AWS/Cloud blocking (specific to sailboatlistings.com)
            'aws/ec2 ip ranges have had to be temporarily blocked',
            'amazon aws/ec2',
            'cloud ip blocked',
            'datacenter ip blocked',

            # Cloudflare / Protection
            'checking your browser',
            'just a moment',
            'ddos protection',
            'ray id:',
            'cloudflare',
            'enable javascript and cookies',

            # Empty/Minimal content indicators
            'sorry',  # Often starts error messages
        ]

        # Check for error indicators
        for indicator in error_indicators:
            if indicator in combined_text:
                logger.warning(
                    f"Error page detected: found '{indicator}' in content",
                    indicator=indicator,
                    content_length=len(combined_text)
                )
                return False

        # Check for suspiciously short content (error pages are usually short)
        # Only if we have very little actual data
        meaningful_fields = ['title', 'description', 'price', 'make', 'model', 'year', 'location']
        meaningful_content = sum(
            len(str(data.get(f, '')).strip())
            for f in meaningful_fields
            if f in data
        )

        if meaningful_content < 50 and len(combined_text) > 100:
            # Very little meaningful data but some content - might be error page
            # Check if it looks like an error page structure
            error_structure_words = ['sorry', 'error', 'denied', 'blocked', 'unavailable', 'not found']
            if any(word in combined_text for word in error_structure_words):
                logger.warning(
                    f"Possible error page: minimal meaningful content ({meaningful_content} chars) "
                    "with error-like structure"
                )
                return False

        return True

    def _validate_required_fields(self, data: Dict[str, Any]) -> bool:
        """Check if all required fields are present"""
        # Use boat-specific validation if detected
        if self._is_boat_content(data):
            # For boats, use flexible field names and require fewer fields
            required_checks = [
                # Title: flexible naming
                any(field in data and data[field] for field in ['title', 'name', 'listing_title']),
                # Price: flexible naming
                any(field in data and data[field] for field in ['price', 'asking_price', 'list_price']),
                # Year: flexible types
                any(field in data and data[field] for field in ['year', 'model_year', 'built_year']),
                # Length: flexible naming
                any(field in data and data[field] for field in ['length', 'length_overall', 'loa']),
                # URL: flexible naming
                any(field in data and data[field] for field in ['url', 'source_url', 'listing_url']),
            ]
            return sum(required_checks) >= 4  # At least 4 out of 5 core fields
        else:
            # Standard validation
            required = self.sailboat_schema['required_fields']
            return all(field in data and data[field] is not None and str(data[field]).strip() for field in required)

    def _is_boat_content(self, data: Dict[str, Any]) -> bool:
        """Detect if content is boat-related"""
        # Check for boat-specific fields
        boat_fields = ['beam', 'draft', 'displacement', 'length_overall', 'hull_material', 'keel_type', 'rigging_type']
        boat_field_count = sum(1 for field in boat_fields if field in data)

        # Check for boat-related text content
        text_content = ' '.join([
            str(data.get('title', '')),
            str(data.get('description', '')),
            str(data.get('make', '')),
            str(data.get('model', ''))
        ]).lower()

        boat_terms = ['boat', 'yacht', 'sailboat', 'catamaran', 'vessel', 'hull', 'sail', 'marina', 'nautical']
        boat_term_count = sum(1 for term in boat_terms if term in text_content)

        # Consider it boat content if it has boat fields or boat terms
        return boat_field_count >= 2 or boat_term_count >= 2

    def _validate_title_quality(self, data: Dict[str, Any]) -> bool:
        """Validate title completeness and quality"""
        title = str(data.get('title', '')).strip()

        if len(title) < 5:
            return False

        # Check for common quality indicators
        quality_indicators = 0

        # Has year
        if re.search(r'\b(19|20)\d{2}\b', title):
            quality_indicators += 1

        # Has length
        if re.search(r'\b\d+[\'"ft\s]*(?:ft|foot|feet|\')|\b\d+\s*(?:m|meter|metre)', title, re.IGNORECASE):
            quality_indicators += 1

        # Has boat type or make
        boat_types = ['yacht', 'sailboat', 'catamaran', 'trimaran', 'sloop', 'ketch', 'schooner']
        if any(boat_type in title.lower() for boat_type in boat_types):
            quality_indicators += 1

        # Not just placeholder text — flag titles that consist only of generic placeholder terms
        placeholder_terms = ['tbd', 'coming soon', 'n/a', 'test', 'placeholder', 'sample', 'untitled', 'no title']
        title_lower = title.lower().strip()
        if not any(title_lower == term or title_lower == f"{term} listing" for term in placeholder_terms):
            quality_indicators += 1

        return quality_indicators >= 2

    def _validate_price_format(self, data: Dict[str, Any]) -> bool:
        """Validate price format and range"""
        price = data.get('price')

        if price is None:
            return False

        # Try to extract numeric value
        price_num = self._extract_numeric_price(price)

        if price_num is None:
            return False

        # Check range
        constraints = self.sailboat_schema['value_constraints']['price']
        return constraints['min'] <= price_num <= constraints['max']

    def _validate_price_reasonableness(self, data: Dict[str, Any]) -> bool:
        """Check if price is reasonable for boat specifications"""
        # Extract price with flexible field names
        price = None
        for price_field in ['price', 'asking_price', 'list_price']:
            if price_field in data:
                price = self._extract_numeric_price(data.get(price_field))
                if price:
                    break

        # Extract year with flexible field names
        year = None
        for year_field in ['year', 'model_year', 'built_year']:
            if year_field in data:
                year = self._extract_year(data.get(year_field))
                if year:
                    break

        # Extract length with flexible field names
        length = None
        for length_field in ['length', 'length_overall', 'loa']:
            if length_field in data:
                length = self._extract_numeric_dimension(data.get(length_field))
                if length:
                    break

        if not all([price, year, length]):
            return True  # Can't validate without complete data - pass by default for boats

        # More relaxed reasonableness checks for boats
        price_per_foot = price / length

        # Very generous ranges for boats (broader than original)
        if year < 1980:
            reasonable_price_per_foot = (50, 3000)  # Very old boats - wider range
        elif year < 2000:
            reasonable_price_per_foot = (100, 5000)  # Older modern boats - wider range
        else:
            reasonable_price_per_foot = (200, 10000)  # Newer boats - wider range

        return reasonable_price_per_foot[0] <= price_per_foot <= reasonable_price_per_foot[1]

    def _validate_year_range(self, data: Dict[str, Any]) -> bool:
        """Validate year is within reasonable range"""
        year = self._extract_year(data.get('year'))

        if year is None:
            return False

        constraints = self.sailboat_schema['value_constraints']['year']
        return constraints['min'] <= year <= constraints['max']

    def _validate_dimensions_consistency(self, data: Dict[str, Any]) -> bool:
        """Check dimensional consistency"""
        length = self._extract_numeric_dimension(data.get('length'))
        beam = self._extract_numeric_dimension(data.get('beam'))
        draft = self._extract_numeric_dimension(data.get('draft'))

        issues = 0

        # Beam should be less than length
        if length and beam and beam >= length:
            issues += 1

        # Beam should be reasonable proportion of length (typically 25-40%)
        if length and beam:
            beam_ratio = beam / length
            if beam_ratio < 0.15 or beam_ratio > 0.6:
                issues += 1

        # Draft should be reasonable
        if length and draft:
            draft_ratio = draft / length
            if draft_ratio > 0.5:  # Draft shouldn't be more than 50% of length
                issues += 1

        return issues <= 1  # Allow one potential issue

    def _validate_location_format(self, data: Dict[str, Any]) -> bool:
        """Validate location format"""
        location = str(data.get('location', '')).strip()

        if len(location) < 3:
            return False

        # Should contain comma (city, state/country format)
        if ',' not in location:
            return len(location.split()) >= 2  # At least two words

        # Common location patterns
        location_patterns = [
            r'[A-Za-z\s]+,\s*[A-Z]{2}',  # City, ST
            r'[A-Za-z\s]+,\s*[A-Za-z\s]+',  # City, Country/State
        ]

        return any(re.match(pattern, location) for pattern in location_patterns)

    def _validate_url_format(self, data: Dict[str, Any]) -> bool:
        """Validate URL format"""
        url = str(data.get('url', '')).strip()

        if not url:
            return False

        # Basic URL format check
        url_pattern = re.compile(
            r'^https?://'  # http:// or https://
            r'(?:(?:[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?\.)+[A-Z]{2,6}\.?|'  # domain...
            r'localhost|'  # localhost...
            r'\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3})'  # ...or ip
            r'(?::\d+)?'  # optional port
            r'(?:/?|[/?]\S+)$', re.IGNORECASE)

        return bool(url_pattern.match(url))

    def _validate_no_placeholders(self, data: Dict[str, Any]) -> bool:
        """Check for placeholder data"""
        placeholder_terms = [
            'tbd', 'to be determined', 'coming soon', 'n/a', 'not available',
            'contact for details', 'call for price', 'xxx', 'placeholder',
            'lorem ipsum', 'sample text', 'example'
        ]

        for value in data.values():
            if isinstance(value, str):
                value_lower = value.lower().strip()
                if any(term in value_lower for term in placeholder_terms):
                    return False

        return True

    def _validate_no_duplicate_content(self, data: Dict[str, Any]) -> bool:
        """Check for duplicate content within fields"""
        text_fields = []

        for key, value in data.items():
            if isinstance(value, str) and len(value.strip()) > 10:
                text_fields.append(value.strip())

        # Check for exact duplicates
        if len(text_fields) != len(set(text_fields)):
            return False

        # Check for substantial overlaps (more than 80% similar)
        for i, text1 in enumerate(text_fields):
            for text2 in text_fields[i+1:]:
                if text_similarity(text1, text2) > 0.8:
                    return False

        return True

    # Helper methods
    def _extract_numeric_price(self, price: Any) -> Optional[float]:
        """Extract numeric value from price"""
        if isinstance(price, (int, float)):
            return float(price)

        if isinstance(price, str):
            # Remove currency symbols and commas
            price_clean = re.sub(r'[^\d.]', '', price)
            try:
                return float(price_clean)
            except (ValueError, TypeError):
                return None

        return None

    def _extract_year(self, year: Any) -> Optional[int]:
        """Extract year from various formats"""
        if isinstance(year, int):
            return year

        if isinstance(year, str):
            # Look for 4-digit year
            year_match = re.search(r'\b(19|20)\d{2}\b', year)
            if year_match:
                return int(year_match.group())

        try:
            return int(year)
        except (ValueError, TypeError):
            return None

    def _extract_numeric_dimension(self, dimension: Any) -> Optional[float]:
        """Extract numeric dimension (length, beam, draft)"""
        if isinstance(dimension, (int, float)):
            return float(dimension)

        if isinstance(dimension, str):
            # Look for number followed by optional unit
            dim_match = re.search(r'(\d+(?:\.\d+)?)', dimension)
            if dim_match:
                return float(dim_match.group(1))

        return None
