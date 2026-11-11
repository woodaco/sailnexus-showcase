"""Node creation + property extraction for KnowledgeGraphBuilder."""

import json
import re
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
class NodesMixin:
    async def _create_content_nodes(self, content_items: List[Dict[str, Any]]):
        """Create graph nodes from content items"""
        try:
            for i, item in enumerate(content_items):
                node_id = self._generate_node_id(item, i)

                # Extract node properties
                node_properties = await self._extract_node_properties(item)

                # Generate node embedding for similarity calculations
                content_text = self._extract_text_for_embedding(item)
                embedding = None
                if content_text and self.vector_service:
                    embedding = await self.vector_service._get_embedding(content_text)

                # Create node
                self.knowledge_graph['nodes'][node_id] = {
                    'id': node_id,
                    'type': node_properties['type'],
                    'properties': node_properties,
                    'embedding': embedding,
                    'content_hash': self._hash_content(content_text or ''),
                    'created_at': datetime.now(timezone.utc).isoformat(),
                    'relationships': []
                }

                self.graph_metrics['nodes_created'] += 1

            logger.info(f"Created {len(self.knowledge_graph['nodes'])} content nodes")

        except Exception as e:
            logger.error(f"Failed to create content nodes: {e}")

    async def _extract_node_properties(self, item: Dict[str, Any]) -> Dict[str, Any]:
        """Extract node properties from content item"""
        properties = {
            'type': 'general_content',
            'url': item.get('url', ''),
            'title': '',
            'description': '',
            'content_type': 'unknown',
            'quality_score': 0.5,
            'extraction_metadata': {}
        }

        # Extract URL information
        if properties['url']:
            parsed_url = urlparse(properties['url'])
            properties['domain'] = parsed_url.netloc
            properties['path_depth'] = len(parsed_url.path.strip('/').split('/')) if parsed_url.path.strip('/') else 0

        # Extract content based on item structure
        if isinstance(item, dict):
            # Look for common content fields
            for field in ['title', 'name', 'heading']:
                if field in item and item[field]:
                    properties['title'] = str(item[field])[:200]
                    break

            for field in ['description', 'content', 'text', 'summary']:
                if field in item and item[field]:
                    properties['description'] = str(item[field])[:500]
                    break

            # Determine content type
            properties['content_type'] = self._classify_content_type(item)

            # Extract boat-specific properties if applicable
            if properties['content_type'] in ['boat_listing', 'boat_specification']:
                properties.update(self._extract_boat_properties(item))

            # Calculate quality score
            properties['quality_score'] = self._calculate_content_quality(item)

            # Store extraction metadata
            if 'metadata' in item:
                properties['extraction_metadata'] = item['metadata']

        return properties

    def _classify_content_type(self, item: Dict[str, Any]) -> str:
        """Classify content type based on content analysis"""
        # Convert item to text for analysis
        text = json.dumps(item, default=str).lower()

        # Boat listing indicators
        boat_listing_indicators = ['price', 'for sale', 'contact seller', 'year', 'make', 'model', 'length']
        if sum(1 for indicator in boat_listing_indicators if indicator in text) >= 3:
            return 'boat_listing'

        # Boat specification indicators
        spec_indicators = ['length', 'beam', 'draft', 'displacement', 'engine', 'fuel capacity']
        if sum(1 for indicator in spec_indicators if indicator in text) >= 3:
            return 'boat_specification'

        # Dealer/broker page
        dealer_indicators = ['dealer', 'broker', 'inventory', 'boats for sale', 'contact us']
        if sum(1 for indicator in dealer_indicators if indicator in text) >= 2:
            return 'dealer_page'

        # Navigation/category page
        nav_indicators = ['browse', 'search', 'category', 'filter', 'sort by']
        if sum(1 for indicator in nav_indicators if indicator in text) >= 2:
            return 'navigation_page'

        return 'general_content'

    def _extract_boat_properties(self, item: Dict[str, Any]) -> Dict[str, Any]:
        """Extract boat-specific properties"""
        boat_props = {}

        # Look for common boat fields
        text = json.dumps(item, default=str).lower()

        # Extract year
        import re
        year_match = re.search(r'\b(19|20)\d{2}\b', text)
        if year_match:
            boat_props['year'] = int(year_match.group())

        # Extract length
        length_match = re.search(r'(\d+(?:\.\d+)?)\s*(?:ft|feet|foot)', text)
        if length_match:
            boat_props['length'] = float(length_match.group(1))

        # Extract make/manufacturer
        common_makes = ['beneteau', 'catalina', 'hunter', 'jeanneau', 'pearson', 'c&c', 'bavaria', 'hanse']
        for make in common_makes:
            if make in text:
                boat_props['make'] = make.title()
                break

        # Extract price
        price_match = re.search(r'\$[\d,]+', text)
        if price_match:
            price_str = price_match.group().replace('$', '').replace(',', '')
            try:
                boat_props['price'] = int(price_str)
            except ValueError:
                pass

        return boat_props

    def _calculate_content_quality(self, item: Dict[str, Any]) -> float:
        """Calculate content quality score"""
        try:
            score = 0.0

            # Text length factor
            text = json.dumps(item, default=str)
            word_count = len(text.split())
            score += min(word_count / 100, 1.0) * 0.3

            # Structure factor
            if isinstance(item, dict):
                field_count = len(item)
                score += min(field_count / 20, 1.0) * 0.2

            # Data richness factor
            numeric_count = len(re.findall(r'\d+', text))
            score += min(numeric_count / 10, 1.0) * 0.2

            # URL quality factor
            url = item.get('url', '')
            if url:
                if len(urlparse(url).path.split('/')) > 2:
                    score += 0.2
                if '?' not in url:  # Clean URLs are better
                    score += 0.1

            return min(score, 1.0)

        except Exception as e:
            # Calculate fallback quality based on available safe metrics
            logger.debug(f"Error in quality calculation, using fallback: {e}")
            fallback_score = 0.0

            try:
                # Content completeness - check for basic required fields
                if isinstance(item, dict):
                    # Award points for having common important fields
                    important_fields = ['url', 'title', 'name', 'content', 'description', 'price']
                    present_fields = sum(1 for field in important_fields if item.get(field))
                    fallback_score += (present_fields / len(important_fields)) * 0.4

                    # Award points for dictionary size (more fields = more complete)
                    field_count = len(item)
                    if field_count > 0:
                        fallback_score += min(field_count / 15, 1.0) * 0.3

                    # Award points for non-empty string values
                    non_empty_values = sum(1 for v in item.values() if v and str(v).strip())
                    if field_count > 0:
                        fallback_score += (non_empty_values / field_count) * 0.3
                else:
                    # Non-dict items get base score for existing
                    fallback_score = 0.3

                return min(fallback_score, 1.0)

            except (TypeError, ValueError, ZeroDivisionError) as e:
                # Absolute fallback - return minimal quality score
                logger.debug(f"Quality score fallback calculation failed: {e}")
                return 0.2

    def _extract_text_for_embedding(self, item: Dict[str, Any]) -> Optional[str]:
        """Extract text content for embedding generation"""
        if not item:
            return None

        # Try different content fields
        for field in ['content', 'description', 'text', 'title', 'name']:
            if field in item and item[field]:
                return str(item[field])[:2000]  # Limit length

        # Fallback to JSON representation
        try:
            return json.dumps(item, default=str)[:2000]
        except (TypeError, ValueError):
            return None
