"""Feature extraction mixin for QualityPredictor."""

from typing import Dict, Any
from urllib.parse import urlparse, parse_qs

from .types import QualityFeatures

import structlog

logger = structlog.get_logger(__name__)
class FeatureExtractionMixin:
    def _initialize_feature_extractors(self) -> Dict[str, callable]:
        """Initialize feature extraction functions"""
        return {
            'url_features': self._extract_url_features,
            'content_features': self._extract_content_features,
            'domain_features': self._extract_domain_features,
            'historical_features': self._extract_historical_features,
            'technical_features': self._extract_technical_features,
            'sailboat_features': self._extract_sailboat_features
        }

    async def _extract_features(
        self,
        url: str,
        content: str,
        metadata: Dict[str, Any]
    ) -> QualityFeatures:
        """Extract features for quality prediction"""
        try:
            parsed_url = urlparse(url)
            domain = parsed_url.netloc.lower()

            # Initialize features
            features = QualityFeatures(
                domain=domain,
                url_depth=len([p for p in parsed_url.path.split('/') if p]),
                url_parameters=len(parse_qs(parsed_url.query)),
                has_pagination=False,
                is_detail_page=False,
                content_length=len(content),
                html_structure_score=0.0,
                text_density=0.0,
                image_count=0,
                domain_success_rate=0.0,
                recent_extraction_quality=0.0,
                time_since_last_success=0.0,
                response_time=0.0,
                status_code=200,
                content_encoding="utf-8",
                has_boat_keywords=False,
                has_price_indicators=False,
                has_specification_sections=False,
                has_contact_info=False
            )

            # Extract features using specialized extractors
            for extractor_name, extractor_func in self.feature_extractors.items():
                try:
                    extractor_features = await extractor_func(url, content, metadata)
                    # Update features object with extracted values
                    for key, value in extractor_features.items():
                        if hasattr(features, key):
                            setattr(features, key, value)
                except Exception as e:
                    logger.debug(f"Feature extractor {extractor_name} failed: {e}")
                    continue

            return features

        except Exception as e:
            logger.error(f"Feature extraction failed: {e}")
            # Return minimal features
            return QualityFeatures(
                domain=urlparse(url).netloc.lower(),
                url_depth=1,
                url_parameters=0,
                has_pagination=False,
                is_detail_page=False,
                content_length=len(content),
                html_structure_score=0.5,
                text_density=0.5,
                image_count=0,
                domain_success_rate=0.5,
                recent_extraction_quality=0.5,
                time_since_last_success=0.0,
                response_time=1.0,
                status_code=200,
                content_encoding="utf-8",
                has_boat_keywords=False,
                has_price_indicators=False,
                has_specification_sections=False,
                has_contact_info=False
            )

    async def _extract_url_features(
        self,
        url: str,
        content: str,
        metadata: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Extract URL-based features"""
        try:
            parsed = urlparse(url)

            # Pagination indicators
            has_pagination = any(keyword in url.lower() for keyword in [
                'page=', 'p=', 'offset=', 'start=', 'pagenum='
            ])

            # Detail page indicators
            is_detail_page = any(keyword in url.lower() for keyword in [
                '/boat/', '/listing/', '/detail/', '/view/', '/show/'
            ]) or len(parsed.path.split('/')) > 4

            return {
                'has_pagination': has_pagination,
                'is_detail_page': is_detail_page,
                'url_depth': len([p for p in parsed.path.split('/') if p]),
                'url_parameters': len(parse_qs(parsed.query))
            }

        except Exception as e:
            logger.debug(f"URL feature extraction failed: {e}")
            return {}

    async def _extract_content_features(
        self,
        url: str,
        content: str,
        metadata: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Extract content-based features"""
        try:
            from bs4 import BeautifulSoup

            soup = BeautifulSoup(content, 'html.parser')

            # HTML structure analysis
            total_tags = len(soup.find_all())
            structural_tags = len(soup.find_all(['div', 'section', 'article', 'header', 'footer']))
            html_structure_score = min(structural_tags / max(total_tags, 1), 1.0)

            # Text density
            text_content = soup.get_text()
            text_density = len(text_content.strip()) / max(len(content), 1)

            # Image count
            image_count = len(soup.find_all('img'))

            return {
                'content_length': len(content),
                'html_structure_score': html_structure_score,
                'text_density': text_density,
                'image_count': image_count
            }

        except Exception as e:
            logger.debug(f"Content feature extraction failed: {e}")
            return {
                'content_length': len(content),
                'html_structure_score': 0.5,
                'text_density': 0.5,
                'image_count': 0
            }

    async def _extract_domain_features(
        self,
        url: str,
        content: str,
        metadata: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Extract domain-specific features"""
        try:
            domain = urlparse(url).netloc.lower()

            # Get domain performance from pattern learning service
            domain_success_rate = 0.5
            recent_quality = 0.5
            time_since_success = 0.0

            if self.pattern_learning and hasattr(self.pattern_learning, 'get_domain_performance'):
                domain_perf = self.pattern_learning.get_domain_performance(domain)
                if domain_perf:
                    domain_success_rate = domain_perf.get('success_rate', 0.5)
                    recent_quality = domain_perf.get('recent_quality', 0.5)
                    time_since_success = domain_perf.get('time_since_last_success', 0.0)

            return {
                'domain_success_rate': domain_success_rate,
                'recent_extraction_quality': recent_quality,
                'time_since_last_success': time_since_success
            }

        except Exception as e:
            logger.debug(f"Domain feature extraction failed: {e}")
            return {
                'domain_success_rate': 0.5,
                'recent_extraction_quality': 0.5,
                'time_since_last_success': 0.0
            }

    async def _extract_historical_features(
        self,
        url: str,
        content: str,
        metadata: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Extract historical performance features"""
        try:
            # Get from metadata if available
            response_time = metadata.get('response_time', 1.0)
            status_code = metadata.get('status_code', 200)

            return {
                'response_time': response_time,
                'status_code': status_code
            }

        except Exception as e:
            logger.debug(f"Historical feature extraction failed: {e}")
            return {
                'response_time': 1.0,
                'status_code': 200
            }

    async def _extract_technical_features(
        self,
        url: str,
        content: str,
        metadata: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Extract technical features"""
        try:
            # Content encoding detection
            content_encoding = "utf-8"
            if isinstance(content, bytes):
                try:
                    content.decode('utf-8')
                    content_encoding = "utf-8"
                except UnicodeDecodeError:
                    content_encoding = "other"

            return {
                'content_encoding': content_encoding
            }

        except Exception as e:
            logger.debug(f"Technical feature extraction failed: {e}")
            return {
                'content_encoding': "utf-8"
            }

    async def _extract_sailboat_features(
        self,
        url: str,
        content: str,
        metadata: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Extract sailboat-specific features"""
        try:
            content_lower = content.lower()

            # Boat keywords
            boat_keywords = [
                'sailboat', 'yacht', 'sail', 'boat', 'vessel',
                'catamaran', 'monohull', 'keel', 'mast', 'beam'
            ]
            has_boat_keywords = any(keyword in content_lower for keyword in boat_keywords)

            # Price indicators
            price_indicators = ['$', 'price', 'cost', 'asking', 'obo', 'reduced']
            has_price_indicators = any(indicator in content_lower for indicator in price_indicators)

            # Specification sections
            spec_keywords = [
                'specifications', 'specs', 'length', 'beam', 'draft',
                'displacement', 'sail area', 'engine', 'fuel capacity'
            ]
            has_specification_sections = any(keyword in content_lower for keyword in spec_keywords)

            # Contact information
            contact_keywords = ['contact', 'phone', 'email', 'broker', 'dealer']
            has_contact_info = any(keyword in content_lower for keyword in contact_keywords)

            return {
                'has_boat_keywords': has_boat_keywords,
                'has_price_indicators': has_price_indicators,
                'has_specification_sections': has_specification_sections,
                'has_contact_info': has_contact_info
            }

        except Exception as e:
            logger.debug(f"Sailboat feature extraction failed: {e}")
            return {
                'has_boat_keywords': False,
                'has_price_indicators': False,
                'has_specification_sections': False,
                'has_contact_info': False
            }
