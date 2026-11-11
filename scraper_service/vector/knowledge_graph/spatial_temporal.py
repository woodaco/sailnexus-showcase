"""Temporal + spatial relationship augmentation."""

import re
from datetime import datetime
from typing import Any, Dict, List, Optional
from collections import defaultdict

import structlog

logger = structlog.get_logger(__name__)
class SpatialTemporalMixin:
    async def _add_temporal_relationships(self, content_items: List[Dict[str, Any]]):
        """Add temporal relationships based on content timestamps"""
        try:
            # Group content by time periods
            time_groups = defaultdict(list)

            for item in content_items:
                try:
                    # Extract timestamp from various possible fields
                    timestamp = None
                    for time_field in ['timestamp', 'created_at', 'published_at', 'listing_date']:
                        if time_field in item and item[time_field]:
                            try:
                                timestamp = datetime.fromisoformat(str(item[time_field]).replace('Z', '+00:00'))
                                break
                            except (ValueError, TypeError):
                                continue

                    if not timestamp:
                        continue

                    # Create time-based groupings
                    week_key = timestamp.strftime('%Y-W%U')  # Year-Week
                    month_key = timestamp.strftime('%Y-%m')  # Year-Month

                    time_groups[f'week_{week_key}'].append(item)
                    time_groups[f'month_{month_key}'].append(item)

                    # Add temporal metadata to the item
                    if 'temporal_metadata' not in item:
                        item['temporal_metadata'] = {}

                    item['temporal_metadata'].update({
                        'week_group': week_key,
                        'month_group': month_key,
                        'day_of_week': timestamp.strftime('%A'),
                        'season': self._get_season(timestamp.month)
                    })

                except Exception as item_error:
                    logger.debug(f"Failed to process temporal data for item: {item_error}")
                    continue

            # Create relationships between items in same time periods
            for time_group, items in time_groups.items():
                if len(items) > 1:
                    # Add temporal similarity relationships
                    for i, item1 in enumerate(items):
                        for item2 in items[i+1:]:
                            # Create temporal relationship
                            relationship = {
                                'type': 'temporal_similarity',
                                'source_id': item1.get('id', hash(str(item1))),
                                'target_id': item2.get('id', hash(str(item2))),
                                'time_group': time_group,
                                'strength': self._calculate_temporal_strength(item1, item2),
                                'metadata': {
                                    'time_period': time_group,
                                    'item_count': len(items)
                                }
                            }

                            if 'relationships' not in self.graph:
                                self.graph['relationships'] = []
                            self.graph['relationships'].append(relationship)

            logger.debug(f"Added temporal relationships for {len(time_groups)} time periods")

        except Exception as e:
            logger.error(f"Failed to add temporal relationships: {e}")

    def _get_season(self, month: int) -> str:
        """Get season from month number"""
        if month in [12, 1, 2]:
            return 'winter'
        elif month in [3, 4, 5]:
            return 'spring'
        elif month in [6, 7, 8]:
            return 'summer'
        else:
            return 'fall'

    def _calculate_temporal_strength(self, item1: Dict[str, Any], item2: Dict[str, Any]) -> float:
        """Calculate strength of temporal relationship"""
        try:
            # Base strength for being in same time period
            strength = 0.3

            # Increase strength if items have similar characteristics
            if item1.get('location') == item2.get('location'):
                strength += 0.2

            if item1.get('boat_type') == item2.get('boat_type'):
                strength += 0.2

            # Price similarity
            price1 = item1.get('price', 0)
            price2 = item2.get('price', 0)
            if price1 > 0 and price2 > 0:
                price_ratio = min(price1, price2) / max(price1, price2)
                if price_ratio > 0.8:  # Within 20% of each other
                    strength += 0.15

            return min(strength, 1.0)

        except (KeyError, TypeError, ZeroDivisionError) as e:
            logger.debug(f"Relationship strength calculation fell back to default: {e}")
            return 0.3  # Default strength

    async def _add_spatial_relationships(self, content_items: List[Dict[str, Any]]):
        """Add spatial/geographic relationships"""
        try:
            # Group content by geographic locations
            location_groups = defaultdict(list)
            coordinate_groups = defaultdict(list)

            for item in content_items:
                try:
                    # Extract location information
                    location_fields = ['location', 'city', 'state', 'country', 'port', 'marina']
                    location_data = {}

                    for field in location_fields:
                        if field in item and item[field]:
                            location_data[field] = str(item[field]).strip()

                    if not location_data:
                        continue

                    # Normalize and group locations
                    primary_location = self._normalize_location(location_data)
                    if primary_location:
                        location_groups[primary_location].append(item)

                        # Add spatial metadata to the item
                        if 'spatial_metadata' not in item:
                            item['spatial_metadata'] = {}

                        item['spatial_metadata'].update({
                            'normalized_location': primary_location,
                            'location_type': self._classify_location_type(primary_location),
                            'region': self._get_region(primary_location)
                        })

                    # Handle coordinates if available
                    lat = item.get('latitude') or item.get('lat')
                    lng = item.get('longitude') or item.get('lng') or item.get('lon')

                    if lat and lng:
                        try:
                            lat_float = float(lat)
                            lng_float = float(lng)

                            # Group by approximate coordinate regions (grid-based)
                            lat_grid = round(lat_float, 1)  # ~11km resolution
                            lng_grid = round(lng_float, 1)
                            coord_key = f"{lat_grid},{lng_grid}"

                            coordinate_groups[coord_key].append(item)

                            if 'spatial_metadata' not in item:
                                item['spatial_metadata'] = {}

                            item['spatial_metadata'].update({
                                'coordinates': [lat_float, lng_float],
                                'coordinate_grid': coord_key,
                                'coastal_region': self._classify_coastal_region(lat_float, lng_float)
                            })

                        except (ValueError, TypeError):
                            continue

                except Exception as item_error:
                    logger.debug(f"Failed to process spatial data for item: {item_error}")
                    continue

            # Create relationships between items in same geographic areas
            all_groups = {**location_groups, **coordinate_groups}

            for group_key, items in all_groups.items():
                if len(items) > 1:
                    # Add spatial similarity relationships
                    for i, item1 in enumerate(items):
                        for item2 in items[i+1:]:
                            # Create spatial relationship
                            relationship = {
                                'type': 'spatial_proximity',
                                'source_id': item1.get('id', hash(str(item1))),
                                'target_id': item2.get('id', hash(str(item2))),
                                'location_group': group_key,
                                'strength': self._calculate_spatial_strength(item1, item2, group_key),
                                'metadata': {
                                    'location': group_key,
                                    'item_count': len(items),
                                    'group_type': 'coordinate' if ',' in group_key else 'location'
                                }
                            }

                            if 'relationships' not in self.graph:
                                self.graph['relationships'] = []
                            self.graph['relationships'].append(relationship)

            logger.debug(f"Added spatial relationships for {len(all_groups)} geographic areas")

        except Exception as e:
            logger.error(f"Failed to add spatial relationships: {e}")

    def _normalize_location(self, location_data: Dict[str, str]) -> Optional[str]:
        """Normalize location data to a standard format"""
        try:
            # Priority order for location fields
            primary_fields = ['city', 'location', 'port', 'marina']
            secondary_fields = ['state', 'country']

            location_parts = []

            # Get primary location
            for field in primary_fields:
                if field in location_data and location_data[field]:
                    location_parts.append(location_data[field])
                    break

            # Add state/country if available
            for field in secondary_fields:
                if field in location_data and location_data[field]:
                    location_parts.append(location_data[field])
                    break

            if location_parts:
                normalized = ', '.join(location_parts)
                # Clean up common patterns
                normalized = re.sub(r'\s+', ' ', normalized)
                normalized = normalized.strip(', ')
                return normalized.lower()

            return None

        except (ValueError, AttributeError, TypeError) as e:
            logger.debug(f"Location normalization failed: {e}")
            return None

    def _classify_location_type(self, location: str) -> str:
        """Classify the type of location"""
        location_lower = location.lower()

        if any(term in location_lower for term in ['marina', 'harbor', 'harbour', 'port']):
            return 'marina'
        elif any(term in location_lower for term in ['bay', 'cove', 'sound']):
            return 'bay'
        elif any(term in location_lower for term in ['river', 'creek', 'inlet']):
            return 'river'
        elif any(term in location_lower for term in ['island', 'key']):
            return 'island'
        else:
            return 'coastal_city'

    def _get_region(self, location: str) -> str:
        """Get general region for location"""
        location_lower = location.lower()

        # US regions
        if any(state in location_lower for state in ['fl', 'florida', 'ga', 'georgia', 'sc', 'south carolina', 'nc', 'north carolina']):
            return 'us_southeast'
        elif any(state in location_lower for state in ['ny', 'new york', 'ct', 'connecticut', 'ma', 'massachusetts', 'ri', 'rhode island', 'me', 'maine']):
            return 'us_northeast'
        elif any(state in location_lower for state in ['ca', 'california', 'or', 'oregon', 'wa', 'washington']):
            return 'us_west_coast'
        elif any(country in location_lower for country in ['canada', 'british columbia', 'ontario']):
            return 'canada'
        elif any(country in location_lower for country in ['uk', 'england', 'scotland', 'wales', 'ireland']):
            return 'uk_ireland'
        elif any(country in location_lower for country in ['france', 'spain', 'italy', 'greece', 'croatia']):
            return 'mediterranean'
        else:
            return 'other'

    def _classify_coastal_region(self, lat: float, lng: float) -> str:
        """Classify coastal region based on coordinates"""
        # Simplified coastal region classification
        if 24 <= lat <= 35 and -85 <= lng <= -75:  # US Southeast Coast
            return 'us_southeast_coast'
        elif 35 <= lat <= 45 and -75 <= lng <= -65:  # US Northeast Coast
            return 'us_northeast_coast'
        elif 30 <= lat <= 50 and -125 <= lng <= -115:  # US West Coast
            return 'us_west_coast'
        elif 40 <= lat <= 60 and -10 <= lng <= 10:  # European Coast
            return 'european_coast'
        elif 35 <= lat <= 45 and 10 <= lng <= 25:  # Mediterranean
            return 'mediterranean'
        else:
            return 'other_coastal'

    def _calculate_spatial_strength(self, item1: Dict[str, Any], item2: Dict[str, Any], group_key: str) -> float:
        """Calculate strength of spatial relationship"""
        try:
            # Base strength for being in same location
            strength = 0.4

            # Increase strength for coordinate-based proximity
            if ',' in group_key:  # Coordinate group
                strength += 0.2

            # Increase strength if items have similar characteristics
            if item1.get('boat_type') == item2.get('boat_type'):
                strength += 0.2

            # Size similarity
            length1 = item1.get('length_overall', 0)
            length2 = item2.get('length_overall', 0)
            if length1 > 0 and length2 > 0:
                length_ratio = min(length1, length2) / max(length1, length2)
                if length_ratio > 0.8:  # Within 20% of each other
                    strength += 0.1

            # Same marina/port increases strength
            if item1.get('marina') and item1.get('marina') == item2.get('marina'):
                strength += 0.1

            return min(strength, 1.0)

        except (KeyError, TypeError, ZeroDivisionError) as e:
            logger.debug(f"Spatial relationship strength calculation fell back to default: {e}")
            return 0.4  # Default strength
