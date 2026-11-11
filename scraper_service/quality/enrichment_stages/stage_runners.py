"""Per-stage runners and field-derivation helpers

Auto-extracted from spec_normalization.py during the P5 large-file split.
Behavior is unchanged; this module is a mixin consumed by
DataEnrichmentPipeline so the orchestrator stays under 1500 LOC.
"""

from __future__ import annotations

import re
from datetime import datetime
from typing import Any, Dict, List, Optional

import structlog

logger = structlog.get_logger(__name__)
from utils.data_utils import extract_numeric_value

from .._enrichment_types import (
    EnrichmentAction,
    EnrichmentStage,
    EnrichmentStatus,
)


class EnrichmentStageRunnersMixin:
    """Cleaning/extraction/standardization/validation/enhancement/completion/quality stage executors and their per-field derivation helpers."""

    
    async def _execute_cleaning_stage(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Execute data cleaning stage"""
        actions: List[EnrichmentAction] = []
        
        for field, value in data.items():
            if value is None or (isinstance(value, str) and not value.strip()):
                continue
            
            # Apply field-specific cleaning patterns
            if field in self.enrichment_rules['cleaning_patterns']:
                original_value = value
                cleaned_value = self._apply_cleaning_patterns(field, str(value))
                
                if cleaned_value != str(original_value):
                    data[field] = cleaned_value
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.CLEANING,
                        action='pattern_cleaning',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Cleaned {field} using pattern rules",
                        field=field,
                        original_value=original_value,
                        new_value=cleaned_value
                    ))
            
            # General cleaning for string fields
            if isinstance(value, str):
                cleaned = self._general_string_cleaning(value)
                if cleaned != value:
                    data[field] = cleaned
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.CLEANING,
                        action='general_cleaning',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Applied general cleaning to {field}",
                        field=field,
                        original_value=value,
                        new_value=cleaned
                    ))
        
        return actions



    async def _execute_extraction_stage(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """
        Execute extraction stage — secondary catch-all that mines description text
        for fields still missing after json_repair's array mining.
        """
        actions: List[EnrichmentAction] = []
        text = ' '.join([
            str(data.get('description', '') or ''),
            str(data.get('title', '') or ''),
        ]).lower()

        if not text.strip():
            return actions

        # Mine accommodations from description
        if not data.get('cabins'):
            m = re.search(r'(\d+)\s*(?:cabin|stateroom)s?', text)
            if m:
                val = int(m.group(1))
                if 0 < val <= 50:
                    data['cabins'] = val
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.EXTRACTION,
                        action='extract_cabins',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Extracted cabins={val} from description",
                        field='cabins',
                        new_value=val
                    ))

        if not data.get('berths'):
            m = re.search(r'(\d+)\s*(?:berth|sleep(?:ing)?(?:\s*place)?|bed)s?', text)
            if m:
                val = int(m.group(1))
                if 0 < val <= 50:
                    data['berths'] = val
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.EXTRACTION,
                        action='extract_berths',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Extracted berths={val} from description",
                        field='berths',
                        new_value=val
                    ))

        if not data.get('heads'):
            m = re.search(r'(\d+)\s*(?:head|toilet|bathroom|wc)s?', text)
            if m:
                val = int(m.group(1))
                if 0 < val <= 20:
                    data['heads'] = val
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.EXTRACTION,
                        action='extract_heads',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Extracted heads={val} from description",
                        field='heads',
                        new_value=val
                    ))

        # Mine keel type from description
        if not data.get('keel_type'):
            keel_match = re.search(
                r'(fin\s*keel|full\s*keel|wing\s*keel|bulb\s*keel|lifting\s*keel|'
                r'centerboard|daggerboard|shoal\s*draft|twin\s*keel|'
                r'modified\s*fin|long\s*keel|encapsulated\s*keel)',
                text
            )
            if keel_match:
                keel_val = keel_match.group(1).strip()
                data['keel_type'] = keel_val
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.EXTRACTION,
                    action='extract_keel_type',
                    status=EnrichmentStatus.SUCCESS,
                    message=f"Extracted keel_type='{keel_val}' from description",
                    field='keel_type',
                    new_value=keel_val
                ))

        # Mine rig type from description
        if not data.get('rig_type'):
            rig_match = re.search(
                r'\b(sloop|cutter|ketch|yawl|schooner|cat\s*rig|fractional\s*rig|masthead)\b',
                text
            )
            if rig_match:
                rig_val = rig_match.group(1).strip()
                data['rig_type'] = rig_val
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.EXTRACTION,
                    action='extract_rig_type',
                    status=EnrichmentStatus.SUCCESS,
                    message=f"Extracted rig_type='{rig_val}' from description",
                    field='rig_type',
                    new_value=rig_val
                ))

        # Mine cruising speed from description
        if not data.get('cruising_speed'):
            speed_match = re.search(r'cruises?\s+(?:at\s+)?(\d+(?:\.\d+)?)\s*(?:knots?|kts?)', text)
            if speed_match:
                speed_val = float(speed_match.group(1))
                if 0 < speed_val <= 100:
                    data['cruising_speed'] = speed_val
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.EXTRACTION,
                        action='extract_cruising_speed',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Extracted cruising_speed={speed_val} from description",
                        field='cruising_speed',
                        new_value=speed_val
                    ))

        return actions



    async def _execute_standardization_stage(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Execute data standardization stage"""
        actions: List[EnrichmentAction] = []

        # Standardize boat type
        boat_type = data.get('boat_type', '')
        if boat_type:
            standardized_type = self._standardize_boat_type(boat_type)
            if standardized_type != boat_type:
                data['boat_type'] = standardized_type
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.STANDARDIZATION,
                    action='standardize_boat_type',
                    status=EnrichmentStatus.SUCCESS,
                    message="Standardized boat type",
                    field='boat_type',
                    original_value=boat_type,
                    new_value=standardized_type
                ))
        
        # Standardize condition
        condition = data.get('condition', '')
        if condition:
            standardized_condition = self._standardize_condition(condition)
            if standardized_condition != condition:
                data['condition'] = standardized_condition
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.STANDARDIZATION,
                    action='standardize_condition',
                    status=EnrichmentStatus.SUCCESS,
                    message="Standardized condition",
                    field='condition',
                    original_value=condition,
                    new_value=standardized_condition
                ))
        
        # Standardize hull material
        hull_material = data.get('hull_material', '')
        if hull_material:
            standardized_hull = self._standardize_hull_material(hull_material)
            if standardized_hull != hull_material:
                data['hull_material'] = standardized_hull
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.STANDARDIZATION,
                    action='standardize_hull_material',
                    status=EnrichmentStatus.SUCCESS,
                    message="Standardized hull material",
                    field='hull_material',
                    original_value=hull_material,
                    new_value=standardized_hull
                ))
        
        # T-0425: Standardize manufacturer (make) + model casing so 'CAL' / 'Cal'
        # don't collapse downstream into separate manufacturer rows. Curated alias
        # map preserves canonical brand casing (BABA, C&C, S2, J/Boats, X-Yachts).
        for field in ('make', 'model'):
            value = data.get(field)
            if isinstance(value, str) and value.strip():
                normalized = self._standardize_make_or_model(field, value)
                if normalized and normalized != value:
                    data[field] = normalized
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.STANDARDIZATION,
                        action=f'standardize_{field}',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Standardized {field} casing",
                        field=field,
                        original_value=value,
                        new_value=normalized
                    ))

        # Standardize numeric fields
        numeric_fields = ['price', 'year', 'length', 'beam', 'draft']
        for field in numeric_fields:
            if field in data:
                standardized_value = self._standardize_numeric_field(field, data[field])
                if standardized_value != data[field]:
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.STANDARDIZATION,
                        action='standardize_numeric',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Standardized numeric field {field}",
                        field=field,
                        original_value=data[field],
                        new_value=standardized_value
                    ))
                    data[field] = standardized_value
        
        return actions
    

    
    async def _execute_validation_stage(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Execute data validation stage"""
        actions: List[EnrichmentAction] = []
        
        # Validate numeric ranges
        validation_rules = self.enrichment_rules['validation_rules']
        
        for field, (min_val, max_val) in [
            ('price', validation_rules['price_range']),
            ('year', validation_rules['year_range']),
            ('length', validation_rules['length_range'])
        ]:
            if field in data:
                value = extract_numeric_value(data[field])
                if value is not None:
                    if value < min_val or value > max_val:
                        actions.append(EnrichmentAction(
                            stage=EnrichmentStage.VALIDATION,
                            action='range_validation',
                            status=EnrichmentStatus.WARNING,
                            message=f"{field} value {value} outside expected range [{min_val}, {max_val}]",
                            field=field,
                            original_value=value
                        ))
        
        # Validate required fields
        required_fields = ['title', 'price', 'year', 'length']
        for field in required_fields:
            if not data.get(field):
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.VALIDATION,
                    action='required_field_check',
                    status=EnrichmentStatus.ERROR,
                    message=f"Required field {field} is missing or empty",
                    field=field
                ))
        
        # Validate title quality
        title = data.get('title', '')
        if title and len(title) < validation_rules['required_title_length']:
            actions.append(EnrichmentAction(
                stage=EnrichmentStage.VALIDATION,
                action='title_quality_check',
                status=EnrichmentStatus.WARNING,
                message=f"Title too short ({len(title)} chars, minimum {validation_rules['required_title_length']})",
                field='title',
                original_value=title
            ))
        
        return actions
    

    
    async def _execute_enhancement_stage(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Execute data enhancement stage"""
        actions: List[EnrichmentAction] = []
        
        # Execute enhancement strategies
        for strategy_name, strategy_func in self.enhancement_strategies.items():
            try:
                strategy_actions = await strategy_func(data)
                actions.extend(strategy_actions)
            except Exception as e:
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.ENHANCEMENT,
                    action=strategy_name,
                    status=EnrichmentStatus.ERROR,
                    message=f"Enhancement strategy failed: {str(e)}"
                ))
        
        return actions
    

    
    async def _execute_completion_stage(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Execute data completion stage"""
        actions: List[EnrichmentAction] = []
        
        # Try to extract missing information from existing fields
        missing_fields = ['make', 'model', 'location', 'year', 'length']
        
        for field in missing_fields:
            if not data.get(field):
                # Try to extract from title or description
                extracted_value = await self._extract_field_from_text(field, data)
                if extracted_value:
                    data[field] = extracted_value
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.COMPLETION,
                        action='field_extraction',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Extracted {field} from text",
                        field=field,
                        new_value=extracted_value,
                        confidence=0.7
                    ))
        
        # Complete contact information
        if not data.get('contact'):
            contact_info = await self._extract_contact_information(data)
            if contact_info:
                for action in contact_info:
                    if action.status == EnrichmentStatus.SUCCESS:
                        actions.append(action)
        
        return actions
    

    
    async def _execute_quality_scoring_stage(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Execute quality scoring stage"""
        actions: List[EnrichmentAction] = []
        
        # Calculate completeness score
        completeness = self._calculate_completeness_score(data)
        actions.append(EnrichmentAction(
            stage=EnrichmentStage.QUALITY_SCORING,
            action='completeness_scoring',
            status=EnrichmentStatus.SUCCESS,
            message=f"Calculated completeness score: {completeness:.1f}%",
            metadata={'completeness_score': completeness}
        ))
        
        # Calculate consistency score
        consistency = self._calculate_consistency_score(data)
        actions.append(EnrichmentAction(
            stage=EnrichmentStage.QUALITY_SCORING,
            action='consistency_scoring',
            status=EnrichmentStatus.SUCCESS,
            message=f"Calculated consistency score: {consistency:.1f}%",
            metadata={'consistency_score': consistency}
        ))
        
        return actions
    
    # Enhancement strategy implementations
    

    
    # Enhancement strategy implementations
    
    async def _extract_missing_specifications(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Extract missing specifications from description or title"""
        actions: List[EnrichmentAction] = []
        description = data.get('description', '') + ' ' + data.get('title', '')
        
        if not description.strip():
            return actions
        
        # Extract year if missing
        if not data.get('year'):
            year_match = re.search(self.enrichment_rules['extraction_patterns']['year_from_text'], description)
            if year_match:
                year = int(year_match.group())
                data['year'] = year
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.ENHANCEMENT,
                    action='extract_year',
                    status=EnrichmentStatus.SUCCESS,
                    message="Extracted year from text",
                    field='year',
                    new_value=year,
                    confidence=0.9
                ))
        
        # Extract length if missing
        if not data.get('length'):
            length_match = re.search(self.enrichment_rules['extraction_patterns']['length_from_text'], description)
            if length_match:
                length = float(length_match.group(1))
                data['length'] = length
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.ENHANCEMENT,
                    action='extract_length',
                    status=EnrichmentStatus.SUCCESS,
                    message="Extracted length from text",
                    field='length',
                    new_value=length,
                    confidence=0.8
                ))
        
        return actions
    

    
    async def _infer_boat_type(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Infer boat type from other fields"""
        actions: List[EnrichmentAction] = []
        
        if data.get('boat_type'):
            return actions  # Already has boat type
        
        # Infer from title and description
        text = (data.get('title', '') + ' ' + data.get('description', '')).lower()
        
        for boat_type, keywords in self.standardization_mappings['boat_types'].items():
            for keyword in keywords:
                if keyword in text:
                    data['boat_type'] = boat_type
                    actions.append(EnrichmentAction(
                        stage=EnrichmentStage.ENHANCEMENT,
                        action='infer_boat_type',
                        status=EnrichmentStatus.SUCCESS,
                        message=f"Inferred boat type as {boat_type}",
                        field='boat_type',
                        new_value=boat_type,
                        confidence=0.7,
                        metadata={'keyword_found': keyword}
                    ))
                    return actions  # Return after first match
        
        return actions
    

    
    async def _standardize_location(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Standardize location format"""
        actions: List[EnrichmentAction] = []
        location = data.get('location')
        
        if not location:
            return actions
        
        original_location = location
        standardized_location = location
        
        # Expand state abbreviations
        for abbrev, full_name in self.standardization_mappings['locations']['states'].items():
            pattern = rf'\b{abbrev.upper()}\b'
            if re.search(pattern, standardized_location, re.IGNORECASE):
                standardized_location = re.sub(pattern, full_name, standardized_location, flags=re.IGNORECASE)
        
        # Clean up formatting
        standardized_location = re.sub(r'\s+', ' ', standardized_location.strip())
        standardized_location = re.sub(r',\s*,', ',', standardized_location)
        
        if standardized_location != original_location:
            data['location'] = standardized_location
            actions.append(EnrichmentAction(
                stage=EnrichmentStage.ENHANCEMENT,
                action='standardize_location',
                status=EnrichmentStatus.SUCCESS,
                message="Standardized location format",
                field='location',
                original_value=original_location,
                new_value=standardized_location
            ))
        
        return actions
    

    
    async def _extract_contact_information(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Extract contact information from text fields"""
        actions: List[EnrichmentAction] = []
        text = data.get('description', '') + ' ' + data.get('title', '')
        
        if not text.strip():
            return actions
        
        contact_info = data.get('contact', {})
        if not isinstance(contact_info, dict):
            contact_info = {}
        
        # Extract phone numbers
        if 'phone' not in contact_info:
            phone_match = re.search(self.enrichment_rules['extraction_patterns']['phone_from_text'], text)
            if phone_match:
                phone = phone_match.group(1)
                contact_info['phone'] = phone
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.ENHANCEMENT,
                    action='extract_phone',
                    status=EnrichmentStatus.SUCCESS,
                    message="Extracted phone number",
                    field='contact.phone',
                    new_value=phone,
                    confidence=0.8
                ))
        
        # Extract email addresses
        if 'email' not in contact_info:
            email_match = re.search(self.enrichment_rules['extraction_patterns']['email_from_text'], text)
            if email_match:
                email = email_match.group()
                contact_info['email'] = email
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.ENHANCEMENT,
                    action='extract_email',
                    status=EnrichmentStatus.SUCCESS,
                    message="Extracted email address",
                    field='contact.email',
                    new_value=email,
                    confidence=0.9
                ))
        
        # Update contact info in data
        if contact_info:
            data['contact'] = contact_info
        
        return actions
    

    
    async def _enhance_description(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Enhance description with additional context"""
        actions: List[EnrichmentAction] = []
        description = data.get('description', '')
        
        if not description or len(description) > 1000:
            return actions  # Skip if no description or already long
        
        # Add basic boat information to short descriptions
        enhancements = []
        
        if data.get('year') and str(data['year']) not in description:
            enhancements.append(f"Built in {data['year']}")
        
        if data.get('length') and str(data['length']) not in description:
            enhancements.append(f"{data['length']} feet in length")
        
        if data.get('make') and data['make'] not in description:
            enhancements.append(f"Manufactured by {data['make']}")
        
        if enhancements:
            enhanced_description = description + '. ' + '. '.join(enhancements) + '.'
            data['description'] = enhanced_description
            
            actions.append(EnrichmentAction(
                stage=EnrichmentStage.ENHANCEMENT,
                action='enhance_description',
                status=EnrichmentStatus.SUCCESS,
                message=f"Enhanced description with {len(enhancements)} additional details",
                field='description',
                original_value=description,
                new_value=enhanced_description,
                confidence=0.6
            ))
        
        return actions
    

    
    async def _calculate_derived_fields(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Calculate derived fields from existing data"""
        actions: List[EnrichmentAction] = []
        
        # Calculate price per foot if possible
        price = extract_numeric_value(data.get('price'))
        length = extract_numeric_value(data.get('length'))
        
        if price and length and length > 0:
            price_per_foot = price / length
            data['price_per_foot'] = round(price_per_foot, 2)
            
            actions.append(EnrichmentAction(
                stage=EnrichmentStage.ENHANCEMENT,
                action='calculate_price_per_foot',
                status=EnrichmentStatus.SUCCESS,
                message=f"Calculated price per foot: ${price_per_foot:.2f}",
                field='price_per_foot',
                new_value=price_per_foot,
                confidence=1.0
            ))
        
        # Calculate beam-to-length ratio if possible
        beam = extract_numeric_value(data.get('beam'))
        if beam and length and length > 0:
            beam_ratio = beam / length
            data['beam_to_length_ratio'] = round(beam_ratio, 3)
            
            actions.append(EnrichmentAction(
                stage=EnrichmentStage.ENHANCEMENT,
                action='calculate_beam_ratio',
                status=EnrichmentStatus.SUCCESS,
                message=f"Calculated beam-to-length ratio: {beam_ratio:.3f}",
                field='beam_to_length_ratio',
                new_value=beam_ratio,
                confidence=1.0
            ))
        
        return actions
    

    
    async def _add_market_context(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Add market context information"""
        actions: List[EnrichmentAction] = []
        
        # This would integrate with market data APIs in a real implementation
        # For now, add basic market context based on boat characteristics
        
        year = extract_numeric_value(data.get('year'))
        if year:
            current_year = datetime.now().year
            age = current_year - year
            
            if age <= 5:
                market_category = 'new'
            elif age <= 15:
                market_category = 'modern'
            elif age <= 30:
                market_category = 'mature'
            else:
                market_category = 'classic'
            
            data['market_category'] = market_category
            
            actions.append(EnrichmentAction(
                stage=EnrichmentStage.ENHANCEMENT,
                action='add_market_category',
                status=EnrichmentStatus.SUCCESS,
                message=f"Added market category: {market_category}",
                field='market_category',
                new_value=market_category,
                confidence=0.9
            ))
        
        return actions
    

    
    async def _validate_data_consistency(self, data: Dict[str, Any]) -> List[EnrichmentAction]:
        """Validate data consistency and flag inconsistencies"""
        actions: List[EnrichmentAction] = []
        
        # Check price-to-length ratio consistency
        price = extract_numeric_value(data.get('price'))
        length = extract_numeric_value(data.get('length'))
        
        if price and length and length > 0:
            price_per_foot = price / length
            
            # Flag unusual price-per-foot ratios
            if price_per_foot < 100 or price_per_foot > 50000:
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.ENHANCEMENT,
                    action='consistency_check',
                    status=EnrichmentStatus.WARNING,
                    message=f"Unusual price-per-foot ratio: ${price_per_foot:.2f}",
                    field='price_per_foot',
                    metadata={'ratio': price_per_foot}
                ))
        
        # Check year vs condition consistency
        year = extract_numeric_value(data.get('year'))
        condition = data.get('condition', '').lower()
        
        if year and condition:
            current_year = datetime.now().year
            age = current_year - year
            
            if age > 30 and condition in ['excellent', 'new']:
                actions.append(EnrichmentAction(
                    stage=EnrichmentStage.ENHANCEMENT,
                    action='consistency_check',
                    status=EnrichmentStatus.WARNING,
                    message=f"Inconsistency: {age}-year-old boat listed as '{condition}'",
                    metadata={'age': age, 'condition': condition}
                ))
        
        return actions
    
    # Helper methods
    

    
    async def _extract_field_from_text(self, field: str, data: Dict[str, Any]) -> Optional[Any]:
        """Extract specific field from text using patterns"""
        text = data.get('description', '') + ' ' + data.get('title', '')
        
        if field == 'year':
            match = re.search(self.enrichment_rules['extraction_patterns']['year_from_text'], text)
            return int(match.group()) if match else None
        
        elif field == 'length':
            match = re.search(self.enrichment_rules['extraction_patterns']['length_from_text'], text)
            return float(match.group(1)) if match else None
        
        elif field == 'location':
            match = re.search(self.enrichment_rules['extraction_patterns']['location_from_text'], text, re.IGNORECASE)
            return match.group(1).strip() if match else None
        
        return None
    
