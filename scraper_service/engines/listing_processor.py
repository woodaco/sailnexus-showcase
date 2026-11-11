"""
Listing Processor - Dedup, quality scoring, validation, and URL categorization.

Extracted from ScrapingOrchestrator to handle:
- Deduplication logic (URL-level, listing-level, run-level)
- Quality scoring and thresholds
- Validation rules for extracted listings
- Sailboat-specific content validation
- Data normalization
- URL categorization and prioritization
"""

import re
from typing import Dict, List, Any
from datetime import datetime, timezone
from urllib.parse import urlparse, parse_qsl, urlencode, urlunparse

import structlog

logger = structlog.get_logger(__name__)
from config import config


class ListingProcessor:
    """
    Handles listing validation, deduplication, quality scoring, and URL management.

    This class is purely computational (no I/O except DI component calls for
    dedup and enrichment). It operates on lists of extracted items and returns
    validated/enriched versions.
    """

    def __init__(
        self,
        content_validator=None,
        quality_scorer=None,
        duplicate_detector=None,
        enrichment_pipeline=None,
    ):
        self._content_validator = content_validator
        self._quality_scorer = quality_scorer
        self._duplicate_detector = duplicate_detector
        self._enrichment_pipeline = enrichment_pipeline

    # Validation and Enrichment

    async def validate_and_enrich_content(
        self,
        extracted_items: List[Dict[str, Any]],
        request
    ) -> List[Dict[str, Any]]:
        """Validate and enrich content using quality layer."""
        try:
            if request.quality_threshold is None:
                content_type = self.detect_content_type(extracted_items, request)
                request.quality_threshold = config.get_quality_threshold(content_type)
                logger.info(f"Detected content type: {content_type}, threshold: {request.quality_threshold}")

            logger.info(f"Validating and enriching {len(extracted_items)} extracted items")
            validated_items = []

            if self._content_validator is None:
                logger.warning("Content validator not available, assigning default quality scores")
                for item in extracted_items:
                    item['_quality_score'] = 50.0
                    item['_quality_grade'] = 'default'
                    item['_validation_score'] = 50.0
                    item['_is_valid'] = True
                return extracted_items

            for i, item in enumerate(extracted_items):
                try:
                    item_title = item.get('title', item.get('name', f'Item {i+1}'))
                    item = self.normalize_data_types(item)

                    validation_result = await self._content_validator.validate_content(item)
                    logger.debug(f"Item {i+1} validation score: {validation_result.overall_score:.2f}")

                    if validation_result.overall_score >= request.quality_threshold:
                        if self._quality_scorer is not None:
                            quality_assessment = await self._quality_scorer.calculate_quality_score(item)
                        else:
                            class _FallbackAssessment:
                                overall_score = validation_result.overall_score
                                quality_grade = 'default'
                            quality_assessment = _FallbackAssessment()

                        if request.enable_enrichment and self._enrichment_pipeline:
                            enrichment_result = await self._enrichment_pipeline.enrich_data(item)
                            if enrichment_result.is_valid:
                                item = enrichment_result.enriched_data

                        item['_quality_score'] = quality_assessment.overall_score
                        item['_quality_grade'] = quality_assessment.quality_grade
                        item['_validation_score'] = validation_result.overall_score
                        item['_is_valid'] = validation_result.is_valid

                        if self.validate_sailboat_data(item):
                            item['_sailboat_validated'] = True
                            validated_items.append(item)
                            logger.info(f"[OK] Item {i+1} '{item_title}' passed (score: {validation_result.overall_score:.2f})")
                        else:
                            logger.warning(f"Item {i+1} '{item_title}' failed sailboat validation")
                    else:
                        logger.info(f"[FAIL] Item {i+1} '{item_title}' below threshold ({validation_result.overall_score:.2f} < {request.quality_threshold})")

                except Exception as item_error:
                    logger.error(f"Error processing item {i+1}: {item_error}")
                    continue

            logger.info(f"Validation complete: {len(validated_items)}/{len(extracted_items)} items passed")
            return validated_items

        except Exception as e:
            logger.error(f"Content validation and enrichment failed: {e}")
            return extracted_items

    async def validate_and_enrich_sailboat_content(
        self, items: List[Dict], request, url_info: Dict
    ) -> List[Dict]:
        """Validate and enrich sailboat content with extra metadata."""
        try:
            validated = await self.validate_and_enrich_content(items, request)
            for item in validated:
                item['_sailboat_validated'] = True
                item['_source_url_type'] = url_info.get('type', 'unknown')
            return validated
        except Exception as e:
            logger.error(f"Sailboat content validation failed: {e}")
            return items

    # Content Type Detection

    def detect_content_type(self, extracted_items: List[Dict[str, Any]], request) -> str:
        """Detect content type from extracted items and request context."""
        try:
            if hasattr(request, 'urls'):
                urls = request.urls if isinstance(request.urls, list) else [request.urls]
                for url in urls:
                    url_lower = url.lower()
                    if any(term in url_lower for term in ['boat', 'yacht', 'sail', 'marine', 'vessel']):
                        return 'sailboat'

            boat_indicators = 0
            total_items = len(extracted_items)

            for item in extracted_items[:5]:
                boat_fields = ['beam', 'draft', 'displacement', 'length_overall', 'hull_material', 'keel_type', 'rigging']
                item_boat_fields = sum(1 for field in boat_fields if field in item)

                text_content = ' '.join([
                    str(item.get('title', '')),
                    str(item.get('description', '')),
                    str(item.get('make', '')),
                    str(item.get('model', ''))
                ]).lower()

                boat_terms = ['boat', 'yacht', 'sailboat', 'catamaran', 'vessel', 'hull', 'sail', 'marina', 'nautical']
                text_boat_terms = sum(1 for term in boat_terms if term in text_content)

                if item_boat_fields >= 2 or text_boat_terms >= 2:
                    boat_indicators += 1

            if total_items > 0 and (boat_indicators / total_items) >= 0.6:
                return 'sailboat'

            return 'general'

        except Exception as e:
            logger.debug(f"Content type detection failed: {e}")
            return 'general'

    # Sailboat Content Checks

    def is_sailboat_content(self, item: Dict) -> bool:
        """Check if extracted content is sailboat-related."""
        try:
            if item.get('_extraction_failed'):
                return False
            boat_fields = [
                'make', 'model', 'year', 'price', 'length_overall', 'length',
                'beam', 'draft', 'hull_material', 'engine_type', 'berths'
            ]
            if item.get('_extraction_method') == 'crawl4ai_llm':
                # LLM extraction still needs at least a title or boat-specific fields
                has_title = bool(item.get('title'))
                has_boat_fields = any(field in item for field in boat_fields)
                return has_title or has_boat_fields
            has_title = bool(item.get('title'))
            has_boat_fields = any(field in item for field in boat_fields)
            return has_title and has_boat_fields
        except Exception as e:
            logger.debug(f"is_sailboat_content check failed: {e}")
            return False

    def validate_sailboat_data(self, item: Dict) -> bool:
        """Validate sailboat data structure and content quality."""
        try:
            has_title = item.get('title') and len(str(item.get('title', '')).strip()) > 0
            has_price = item.get('price') is not None
            has_identifying_info = (
                item.get('make') or item.get('model') or
                item.get('year') or item.get('length_overall') or item.get('length')
            )

            # Require title AND some identifying info (not just a title alone)
            if not has_title:
                return False
            if not (has_identifying_info or has_price):
                return False

            title = str(item.get('title', '')).lower()
            make = str(item.get('make', '')).lower()
            model = str(item.get('model', '')).lower()
            description = str(item.get('description', '')).lower()[:500] if item.get('description') else ''
            combined_text = f"{title} {make} {model} {description}"

            boat_indicators = [
                'boat', 'yacht', 'sailboat', 'vessel', 'ship', 'craft',
                'cruiser', 'catamaran', 'monohull', 'trimaran',
                'length', 'beam', 'draft', 'loa', 'lwl',
                'beneteau', 'jeanneau', 'catalina', 'hunter', 'bavaria', 'dufour',
                'hanse', 'swan', 'oyster', 'hallberg', 'rassy', 'nautor',
                'keel', 'hull', 'mast', 'sail', 'engine', 'cabin', 'berth',
                'galley', 'head', 'cockpit', 'deck', 'rigging'
            ]

            has_boat_content = (
                any(indicator in combined_text for indicator in boat_indicators) or
                (item.get('price') and (item.get('year') or item.get('length_overall') or item.get('length'))) or
                ('yachtworld' in str(item.get('source_url', '')).lower() or
                 'boattrader' in str(item.get('source_url', '')).lower() or
                 'sailboat' in str(item.get('source_url', '')).lower())
            )

            has_meaningful_content = (
                len(title.strip()) > 3 and
                not any(spam_word in title for spam_word in ['test', 'example', 'lorem', 'placeholder'])
            )

            url = item.get('url', '')
            has_valid_url = not url or (url.startswith('http') and len(url) > 10)

            specs_valid = True
            if 'specifications' in item and item['specifications']:
                specs = item['specifications']
                for key, value in specs.items():
                    if value and isinstance(value, str) and len(value.strip()) < 2:
                        specs_valid = False
                        break

            return has_boat_content and has_meaningful_content and has_valid_url and specs_valid

        except Exception as e:
            logger.warning(f"Validation error, rejecting item: {e}")
            return False

    def validate_sailboat_schema(self, item: Dict) -> bool:
        """Validate that extracted item has minimum required fields for database insertion."""
        try:
            required_fields = ['title', 'url']
            for field in required_fields:
                if field not in item or not item[field]:
                    return False
                if isinstance(item[field], str) and len(item[field].strip()) == 0:
                    return False

            boat_fields = ['make', 'model', 'year', 'price', 'length', 'length_overall', 'location']
            has_boat_data = any(field in item and item[field] for field in boat_fields)
            return has_boat_data

        except Exception as e:
            logger.debug(f"Schema validation failed: {e}")
            return False

    def enhance_sailboat_item(self, item: Dict, url_info: Dict) -> Dict:
        """Enhance extracted item with sailboat-specific metadata."""
        try:
            enhanced = dict(item)
            enhanced.update({
                '_sailboat_focused': True,
                '_url_type': url_info.get('type', 'unknown'),
                '_discovery_priority': url_info.get('priority', 3),
                '_sailboat_confidence': self.calculate_sailboat_confidence(item)
            })

            if 'url' not in enhanced:
                if 'source_url' in enhanced:
                    enhanced['url'] = enhanced['source_url']
                elif 'url' in url_info:
                    enhanced['url'] = url_info['url']

            return enhanced
        except Exception as e:
            logger.debug(f"Sailboat item enhancement failed: {e}")
            return item

    def calculate_sailboat_confidence(self, item: Dict) -> float:
        """Calculate confidence score for sailboat content."""
        try:
            score = 0.0
            content = str(item.get('content', '')).lower()

            high_confidence = ['sailboat', 'yacht', 'sailing yacht', 'cruising sailboat']
            for term in high_confidence:
                if term in content:
                    score += 0.3

            medium_confidence = ['sail', 'mast', 'rigging', 'keel', 'galley']
            for term in medium_confidence:
                if term in content:
                    score += 0.1

            if any(spec in content for spec in ['length', 'beam', 'draft']):
                score += 0.2

            return min(score, 1.0)
        except Exception as e:
            logger.error(f"Confidence calculation failed: {e}")
            raise

    # Data Normalization

    def normalize_data_types(self, item: Dict[str, Any]) -> Dict[str, Any]:
        """Normalize data types to match database expectations."""
        try:
            normalized_item = dict(item)

            decimal_fields = [
                'price', 'length_overall', 'beam', 'draft', 'displacement',
                'mainsail_area', 'jib_area', 'total_sail_area',
                'fuel_capacity', 'water_capacity', 'holding_tank_capacity',
                'latitude', 'longitude'
            ]

            integer_fields = [
                'year', 'engine_horsepower', 'engine_year', 'engine_hours',
                'berths', 'heads', 'cabins'
            ]

            for field in decimal_fields:
                if field in normalized_item and normalized_item[field] is not None:
                    if isinstance(normalized_item[field], (int, float)):
                        continue
                    try:
                        value_str = str(normalized_item[field])
                        value_str = value_str.replace('$', '').replace(',', '').replace(' feet', '').replace(' ft', '').replace(' gallons', '').replace(' gal', '').replace(' sq ft', '').replace(' hp', '').strip()
                        value_str = re.sub(r'[^\d.]', '', value_str)
                        if value_str and value_str != '.':
                            normalized_item[field] = float(value_str)
                        else:
                            normalized_item[field] = None
                    except (ValueError, TypeError):
                        normalized_item[field] = None

            for field in integer_fields:
                if field in normalized_item and normalized_item[field] is not None:
                    if isinstance(normalized_item[field], int):
                        continue
                    try:
                        value_str = str(normalized_item[field])
                        value_str = re.sub(r'[^\d]', '', value_str)
                        if value_str:
                            normalized_item[field] = int(value_str)
                        else:
                            normalized_item[field] = None
                    except (ValueError, TypeError):
                        normalized_item[field] = None

            string_fields = [
                'title', 'make', 'model', 'condition', 'description', 'source_url',
                'engine_type', 'engine_make', 'hull_material', 'hull_configuration',
                'keel_type', 'rig_type', 'city', 'state', 'country',
                'broker_name', 'broker_company', 'broker_phone', 'broker_email',
                'seller_type', 'main_image_url', 'equipment', 'electronics',
                'safety', 'external_listing_id', 'source'
            ]

            for field in string_fields:
                if field in normalized_item and normalized_item[field] is not None:
                    normalized_item[field] = str(normalized_item[field]).strip()
                    if not normalized_item[field]:
                        normalized_item[field] = None

            if 'images' in normalized_item and normalized_item['images']:
                if isinstance(normalized_item['images'], list):
                    normalized_item['images'] = [str(img).strip() for img in normalized_item['images'] if str(img).strip()]
                else:
                    img_str = str(normalized_item['images']).strip()
                    normalized_item['images'] = [img_str] if img_str else []

            if not normalized_item.get('source_url'):
                if normalized_item.get('url'):
                    normalized_item['source_url'] = normalized_item['url']

            normalized_item['_data_normalized'] = True
            normalized_item['_normalization_timestamp'] = datetime.now(timezone.utc).isoformat()

            return normalized_item

        except Exception as e:
            logger.error(f"Data normalization failed: {e}")
            return item

    # Quality Scoring

    def calculate_quality_scores(self, items: List[Dict[str, Any]]) -> Dict[str, float]:
        """Calculate aggregated quality scores."""
        if not items:
            return {}

        scores = [item.get('_quality_score', 0) for item in items if '_quality_score' in item]
        validation_scores = [item.get('_validation_score', 0) for item in items if '_validation_score' in item]

        return {
            'avg_quality_score': sum(scores) / len(scores) if scores else 0,
            'min_quality_score': min(scores) if scores else 0,
            'max_quality_score': max(scores) if scores else 0,
            'avg_validation_score': sum(validation_scores) / len(validation_scores) if validation_scores else 0,
            'total_items': len(items),
            'high_quality_items': len([s for s in scores if s >= 80]),
            'valid_items': len([item for item in items if item.get('_is_valid', False)])
        }

    def calculate_sailboat_quality_scores(self, listings: List[Dict]) -> Dict:
        """Calculate quality scores with sailboat-specific metrics."""
        try:
            base_scores = self.calculate_quality_scores(listings)
            sailboat_scores = {
                'avg_sailboat_confidence': sum(
                    item.get('_sailboat_confidence', 0.5) for item in listings
                ) / len(listings) if listings else 0,
                'sailboat_completeness': sum(
                    1 for item in listings
                    if self.has_complete_sailboat_data(item)
                ) / len(listings) if listings else 0
            }
            base_scores.update(sailboat_scores)
            return base_scores
        except Exception as e:
            logger.debug(f"Sailboat quality score calculation failed: {e}")
            return {}

    def has_complete_sailboat_data(self, item: Dict) -> bool:
        """Check if sailboat listing has complete data."""
        required_fields = ['title', 'price', 'year', 'length']
        return sum(1 for field in required_fields if item.get(field)) >= 3

    def is_valid_field(self, value) -> bool:
        """Check if a field value is valid."""
        if value is None:
            return False
        if isinstance(value, str):
            value = value.strip()
            if not value or value.lower() in ['none', 'n/a', 'unknown', 'null', '']:
                return False
        if isinstance(value, (list, dict)) and len(value) == 0:
            return False
        return True

    def has_valid_numeric_fields(self, item: Dict) -> bool:
        """Check if numeric fields have valid values within expected ranges."""
        try:
            numeric_fields = {
                'price': (100, 10000000),
                'length_overall': (10, 200),
                'year': (1900, 2030),
                'beam': (3, 50),
                'draft': (1, 30),
            }

            valid_count = 0
            checked_count = 0

            for field, (min_val, max_val) in numeric_fields.items():
                if field in item and item[field] is not None:
                    checked_count += 1
                    try:
                        value = float(item[field]) if not isinstance(item[field], (int, float)) else item[field]
                        if min_val <= value <= max_val:
                            valid_count += 1
                    except (ValueError, TypeError):
                        pass

            return (valid_count / checked_count) >= 0.5 if checked_count > 0 else False

        except (ValueError, KeyError, TypeError, ZeroDivisionError):
            return False

    # Deduplication

    def extract_unique_items(self, items: List[Dict[str, Any]], dedup_result) -> List[Dict[str, Any]]:
        """Extract unique items from deduplication result."""
        if not dedup_result.duplicate_groups:
            return items

        items_to_keep = set()
        for group in dedup_result.duplicate_groups:
            items_to_keep.add(group[0])

        all_grouped_items = set()
        for group in dedup_result.duplicate_groups:
            all_grouped_items.update(group)

        for i, item in enumerate(items):
            item_id = item.get('id', f'item_{i}')
            if item_id not in all_grouped_items:
                items_to_keep.add(item_id)

        return [item for i, item in enumerate(items)
               if item.get('id', f'item_{i}') in items_to_keep]

    async def deduplicate_urls(self, urls: List[str]) -> List[str]:
        """Remove duplicate URLs using multiple strategies."""
        try:
            unique_urls = []
            seen_urls = set()
            seen_canonical = set()

            for url in urls:
                normalized = url.lower().rstrip('/')
                normalized = re.sub(r'[?&](utm_[^&]+|source=[^&]+|medium=[^&]+)', '', normalized)
                canonical = re.sub(r'[?&]sort=[^&]+', '', normalized)

                if normalized not in seen_urls and canonical not in seen_canonical:
                    unique_urls.append(url)
                    seen_urls.add(normalized)
                    seen_canonical.add(canonical)

            return unique_urls

        except Exception as e:
            logger.debug(f"URL deduplication failed: {e}")
            return urls

    async def deduplicate_sailboat_listings(self, listings: List[Dict]):
        """Advanced deduplication specifically for sailboat listings."""
        try:
            return await self._duplicate_detector.detect_duplicates(listings)
        except Exception as e:
            logger.warning(f"Sailboat listing deduplication failed: {e}")
            from collections import namedtuple
            DeduplicationResult = namedtuple('DeduplicationResult', ['duplicates_found', 'unique_listings', 'duplicate_groups'])
            return DeduplicationResult(duplicates_found=0, unique_listings=listings, duplicate_groups=[])

    @staticmethod
    def canonicalize_url(u: str) -> str:
        """Canonicalize a URL by stripping tracking params, fragments, and normalizing."""
        try:
            if not u:
                return ""
            parsed = urlparse(str(u).strip())
            scheme = (parsed.scheme or "").lower()
            netloc = (parsed.netloc or "").lower()

            drop_params = {
                "fbclid", "gclid", "msclkid", "igshid",
                "_ga", "_gid", "ref", "ref_",
                "source", "medium", "campaign",
            }
            kept = []
            for k, v in parse_qsl(parsed.query, keep_blank_values=False):
                kl = (k or "").lower()
                if kl.startswith("utm_"):
                    continue
                if kl in drop_params:
                    continue
                kept.append((k, v))
            kept.sort()

            canonical = urlunparse((
                scheme, netloc, parsed.path, parsed.params,
                urlencode(kept, doseq=True), "",
            ))
            return canonical.rstrip("/")
        except (ValueError, TypeError, AttributeError):
            return str(u).strip().rstrip("/")

    # NOTE: URL categorization and prioritization were removed in the Phase 5
    # rewrite. The frontier (FrontierService) now owns URL ordering via
    # best-first priority queueing backed by UrlScoringService's two-tier
    # scorer. Callers that used categorize_sailboat_urls / prioritize_sailboat_urls
    # should use FrontierService.run() — it handles URL discovery, scoring,
    # exclusion, and prioritization inline in a single best-first crawl.

    # Helper Methods

    def extract_success_indicators(self, item: Dict) -> List[str]:
        """Extract indicators that led to successful sailboat extraction."""
        indicators = []
        content = str(item.get('content', '')).lower()
        if 'price' in content:
            indicators.append('has_price')
        if 'length' in content or 'feet' in content or 'ft' in content:
            indicators.append('has_length')
        if 'year' in content or any(str(year) in content for year in range(1950, 2025)):
            indicators.append('has_year')
        return indicators
