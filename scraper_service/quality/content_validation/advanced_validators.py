"""Advanced (business-logic / quality / freshness) validation rules."""

import re
from datetime import datetime, timezone
from typing import Any, Dict

import structlog

logger = structlog.get_logger(__name__)
class AdvancedValidatorsMixin:
    # Advanced validation methods

    def _validate_boat_specifications_logic(self, data: Dict[str, Any]) -> bool:
        """Validate boat-specific specifications and their logical relationships"""
        try:
            # Extract key specifications
            length = self._extract_numeric_dimension(data.get('length'))
            beam = self._extract_numeric_dimension(data.get('beam'))
            draft = self._extract_numeric_dimension(data.get('draft'))
            displacement = self._extract_numeric_dimension(data.get('displacement'))
            year = self._extract_year(data.get('year'))

            validation_issues = 0

            # Beam-to-length ratio validation
            if length and beam:
                beam_ratio = beam / length
                if beam_ratio < 0.15 or beam_ratio > 0.6:  # Unrealistic beam ratios
                    validation_issues += 1

            # Draft reasonableness
            if length and draft:
                draft_ratio = draft / length
                if draft_ratio > 0.5:  # Draft shouldn't exceed 50% of length
                    validation_issues += 1

            # Displacement vs length relationship (rough validation)
            if length and displacement:
                # Very rough estimate: displacement should be roughly length^2.5 * factor
                estimated_displacement = (length ** 2.5) * 0.15  # Rough factor
                displacement_ratio = displacement / estimated_displacement
                if displacement_ratio < 0.3 or displacement_ratio > 5.0:  # Very loose bounds
                    validation_issues += 1

            # Year vs technology features validation
            combined_text = ''
            if year:
                current_year = datetime.now().year
                age = current_year - year

                # Check for anachronistic features
                description = str(data.get('description', '')).lower()
                features = str(data.get('features', '')).lower()
                combined_text = description + ' ' + features

                modern_features = ['gps', 'chartplotter', 'bow thruster', 'inverter', 'solar panel']
                if age > 30:  # Boats from before 1994
                    modern_feature_count = sum(1 for feature in modern_features if feature in combined_text)
                    if modern_feature_count > 2:  # Too many modern features for old boat
                        validation_issues += 1

            # Hull material vs year validation
            hull_material = str(data.get('hull_material', '')).lower()
            if year and hull_material:
                if year < 1960 and 'fiberglass' in hull_material:
                    validation_issues += 1  # Fiberglass wasn't common before 1960
                elif year > 1980 and 'wood' in hull_material and 'classic' not in combined_text:
                    # Wooden boats after 1980 are usually classics or specialty builds
                    validation_issues += 1

            # Return True if validation issues are within acceptable limits
            return validation_issues <= 2  # Allow up to 2 potential issues

        except Exception as e:
            logger.debug(f"Boat specifications logic validation failed: {e}")
            return True  # Don't fail validation due to processing errors

    def _validate_market_reasonableness(self, data: Dict[str, Any]) -> bool:
        """Validate market reasonableness of pricing and specifications"""
        try:
            price = self._extract_numeric_price(data.get('price'))
            year = self._extract_year(data.get('year'))
            length = self._extract_numeric_dimension(data.get('length'))
            make = str(data.get('make', '')).lower()
            condition = str(data.get('condition', '')).lower()

            if not all([price, year, length]):
                return True  # Can't validate without key data

            # Calculate price per foot
            price_per_foot = price / length

            # Define market-based price ranges by boat age and type
            current_year = datetime.now().year
            age = current_year - year

            # Base price per foot ranges (very conservative bounds)
            if age <= 5:  # New/nearly new boats
                reasonable_range = (300, 25000)
            elif age <= 15:  # Modern boats
                reasonable_range = (150, 15000)
            elif age <= 30:  # Mature boats
                reasonable_range = (100, 8000)
            else:  # Older boats
                reasonable_range = (50, 5000)

            # Adjust for known premium brands
            premium_brands = ['swan', 'hinckley', 'morris', 'sabre', 'j-boats', 'x-yachts']
            if any(brand in make for brand in premium_brands):
                reasonable_range = (reasonable_range[0], reasonable_range[1] * 2)

            # Adjust for condition
            condition_multipliers = {
                'excellent': 1.2, 'very good': 1.1, 'good': 1.0,
                'fair': 0.7, 'poor': 0.4, 'project': 0.2
            }

            condition_multiplier = 1.0
            for cond, multiplier in condition_multipliers.items():
                if cond in condition:
                    condition_multiplier = multiplier
                    break

            adjusted_range = (
                reasonable_range[0] * condition_multiplier,
                reasonable_range[1] * condition_multiplier
            )

            # Check if price per foot is within reasonable range
            return adjusted_range[0] <= price_per_foot <= adjusted_range[1]

        except Exception as e:
            logger.debug(f"Market reasonableness validation failed: {e}")
            return True  # Don't fail validation due to processing errors

    def _validate_content_quality_score(self, data: Dict[str, Any]) -> bool:
        """Validate content quality using ML-style metrics"""
        try:
            quality_score = 100  # Start with perfect score

            # Text quality assessment
            title = str(data.get('title', ''))
            description = str(data.get('description', ''))

            # Title quality
            if len(title) < 20:
                quality_score -= 15
            elif len(title) > 150:
                quality_score -= 10

            # Check for informative title
            title_lower = title.lower()
            boat_indicators = ['ft', 'foot', 'feet', "'", 'year', 'sail', 'motor', 'yacht']
            if not any(indicator in title_lower for indicator in boat_indicators):
                quality_score -= 20

            # Description quality
            if len(description) < 100:
                quality_score -= 20
            elif len(description) > 2000:
                quality_score -= 5

            # Information density
            spec_keywords = ['beam', 'draft', 'engine', 'fuel', 'condition', 'equipment']
            description_lower = description.lower()
            spec_mentions = sum(1 for keyword in spec_keywords if keyword in description_lower)
            if spec_mentions < 2:
                quality_score -= 15

            # Readability check (simple)
            if description:
                sentences = len([s for s in description.split('.') if s.strip()])
                words = len(description.split())
                if sentences > 0:
                    avg_sentence_length = words / sentences
                    if avg_sentence_length > 40:  # Too complex
                        quality_score -= 10
                    elif avg_sentence_length < 5:  # Too simple
                        quality_score -= 5

            # Professional language check
            unprofessional_terms = ['awesome', 'amazing', 'wow', 'omg', 'lol']
            for term in unprofessional_terms:
                if term in description_lower:
                    quality_score -= 5

            return quality_score >= 60  # Pass if quality score is 60% or higher

        except Exception as e:
            logger.debug(f"Content quality score validation failed: {e}")
            return True

    def _validate_data_freshness(self, data: Dict[str, Any]) -> bool:
        """Validate data freshness and currency"""
        try:
            listing_date = data.get('listing_date')
            if not listing_date:
                return False  # No listing date means we can't validate freshness

            # Parse listing date
            if isinstance(listing_date, str):
                try:
                    # Try multiple date formats
                    for fmt in ['%Y-%m-%d', '%m/%d/%Y', '%d/%m/%Y', '%Y-%m-%d %H:%M:%S']:
                        try:
                            listing_dt = datetime.strptime(listing_date, fmt)
                            break
                        except ValueError:
                            continue
                    else:
                        return True  # Can't parse date, don't fail validation
                except Exception:
                    return True
            else:
                listing_dt = listing_date

            # Calculate age in days
            age_days = (datetime.now(timezone.utc) - listing_dt).days

            # Consider data fresh if less than 180 days old
            return age_days <= 180

        except Exception as e:
            logger.debug(f"Data freshness validation failed: {e}")
            return True

    def _validate_contact_completeness(self, data: Dict[str, Any]) -> bool:
        """Validate contact information completeness"""
        try:
            contact = data.get('contact', {})

            contact_methods = 0

            # Check for phone number
            if isinstance(contact, dict):
                if contact.get('phone'):
                    contact_methods += 1
                if contact.get('email'):
                    contact_methods += 1

            # Check for contact info in description or other fields
            description = str(data.get('description', '')).lower()

            # Phone number patterns
            phone_patterns = [
                r'\(\d{3}\)\s*\d{3}-\d{4}',  # (555) 123-4567
                r'\d{3}-\d{3}-\d{4}',        # NNN-NNN-NNNN
                r'\d{3}\.\d{3}\.\d{4}',      # NNN.NNN.NNNN
                r'\d{10}'                     # 5551234567
            ]

            for pattern in phone_patterns:
                if re.search(pattern, description):
                    contact_methods += 1
                    break

            # Email patterns
            email_pattern = r'\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,}\b'
            if re.search(email_pattern, description):
                contact_methods += 1

            # Other contact indicators
            contact_indicators = ['contact', 'call', 'email', 'phone', 'text', 'message']
            if any(indicator in description for indicator in contact_indicators):
                contact_methods += 1

            return contact_methods >= 1  # At least one contact method should be available

        except Exception as e:
            logger.debug(f"Contact completeness validation failed: {e}")
            return True

    def _validate_image_quality(self, data: Dict[str, Any]) -> bool:
        """Validate image availability and quality indicators"""
        try:
            images = data.get('images', [])

            # Check if images are present
            if not images:
                return False  # No images is a quality issue

            # Convert to list if it's not already
            if isinstance(images, str):
                # Might be a single image URL or comma-separated URLs
                images = [url.strip() for url in images.split(',')]
            elif not isinstance(images, list):
                return False

            # Filter out empty/invalid entries
            valid_images = [img for img in images if img and len(str(img).strip()) > 10]

            if len(valid_images) == 0:
                return False

            quality_score = 100

            # Penalize too few images
            if len(valid_images) < 3:
                quality_score -= 20
            elif len(valid_images) < 5:
                quality_score -= 10

            # Bonus for many images
            if len(valid_images) >= 10:
                quality_score += 10

            # Check image URL quality (basic checks)
            for img_url in valid_images[:5]:  # Check first 5 images
                img_str = str(img_url).lower()

                # Check for common image formats
                if not any(ext in img_str for ext in ['.jpg', '.jpeg', '.png', '.gif', '.webp']):
                    quality_score -= 5

                # Check for suspiciously short URLs
                if len(img_str) < 20:
                    quality_score -= 5

                # Check for placeholder or default images
                placeholder_indicators = ['placeholder', 'default', 'noimage', 'missing']
                if any(indicator in img_str for indicator in placeholder_indicators):
                    quality_score -= 15

            return quality_score >= 60  # Pass if quality score is 60% or higher

        except Exception as e:
            logger.debug(f"Image quality validation failed: {e}")
            return True
