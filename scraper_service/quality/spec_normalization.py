"""
Data Enrichment Pipeline 
Advanced data enrichment and enhancement pipeline for sailboat listings.
Cleans, standardizes, enriches, and validates scraped data through multiple stages.
"""

import re
import time
from typing import Dict, List, Optional, Any, Callable
from datetime import datetime

from utils.data_utils import extract_numeric_value
# NB: `from .enrichment_stages import ...` is deferred until after the
# normalize_* module-level helpers + dataclass re-exports below — those
# names are imported by the mixins, so they must exist at the moment
# enrichment_stages is loaded. The deferred import lives just before
# `class DataEnrichmentPipeline`.

import structlog

logger = structlog.get_logger(__name__)
# ---------------------------------------------------------------------------
# Spec unit normalization — single source of truth
# ---------------------------------------------------------------------------
#
# These module-level helpers harden parsing of length, weight, and other
# numeric specs against the messy raw strings scrapers see in the wild:
#
#   * `12'6"`, `12 ft 6 in`, `12.5 ft`  -> 12.5 feet
#   * `5,400 lbs`, `5400lbs`, `5.4k lbs`, `5400 pounds` -> 5400 lbs
#   * empty / whitespace / "Unknown" / "N/A" / "-" -> None  (NOT 0)
#   * negative values -> None  (never persisted as -100)
#   * length > 200 ft -> None + warning  (sanity ceiling)
#   * weight > 5_000_000 lbs -> None + warning
#
# The parsers operate purely on the input string/number; they do not consult
# any external service. They are deterministic and side-effect-free apart
# from emitting a single warning log when sanity-clipping.

# Sentinel strings that signify "value was missing in source data".
# Anything that case-folds to one of these returns None — never zero.
_NULL_SENTINELS = frozenset({
    "", "-", "--", "n/a", "na", "none", "null", "nil", "unknown",
    "tbd", "tba", "?", "??", "???", "not specified", "not listed",
    "not available", "not provided", "not given", "n.a.", "n/k",
    "unknown.", "varies", "various",
})

# Sanity ceilings — values above these are physically implausible
# for sailboats and are treated as parse errors, not data.
LENGTH_MAX_FEET = 200.0           # Largest sailing yacht ever built ~ 590 ft;
                                  # 200 ft is the realistic ceiling for the
                                  # marketplace and catches OCR / unit errors.
WEIGHT_MAX_LBS = 5_000_000.0      # 5 million lbs; megayacht territory.

# Multiplier suffixes seen in listings (`5.4k`, `1.2m`).
_MULTIPLIER_SUFFIXES = {
    "k": 1_000.0,
    "m": 1_000_000.0,
}


def _is_null_sentinel(value: Any) -> bool:
    """True if `value` represents a missing/unknown spec."""
    if value is None:
        return True
    if isinstance(value, str):
        return value.strip().lower() in _NULL_SENTINELS
    return False


def _coerce_float(token: str) -> Optional[float]:
    """Parse a single numeric token (with optional k/m suffix) to float.

    Handles: '12', '12.5', '5,400', '5.4k', '1.2M'. Returns None if the
    token isn't a clean number.
    """
    if not token:
        return None
    s = token.strip().replace(",", "").replace(" ", "")
    if not s:
        return None

    multiplier = 1.0
    if s and s[-1].lower() in _MULTIPLIER_SUFFIXES:
        multiplier = _MULTIPLIER_SUFFIXES[s[-1].lower()]
        s = s[:-1]
    if not s:
        return None
    try:
        return float(s) * multiplier
    except (ValueError, TypeError):
        return None


# Length parser.
#
# Accepts any of:
#   "12.5"            -> 12.5  (assumed feet)
#   "12.5 ft"         -> 12.5
#   "12'"             -> 12.0
#   "12'6\""          -> 12.5
#   "12 ft 6 in"      -> 12.5
#   "12 feet 6 inches"-> 12.5
#   "150 cm"          -> 4.92...    (cm -> ft)
#   "3.81 m"          -> 12.5       (meters -> ft)
#   "150 in"          -> 12.5       (inches -> ft)
#
# Returns None for sentinels, negatives, parse failures, and values that
# exceed LENGTH_MAX_FEET (with a warning).
_LEN_FEET_INCH_RE = re.compile(
    r"""^\s*
        (?P<feet>-?\d+(?:\.\d+)?)\s*
        (?:'|ft\b|foot\b|feet\b)\s*
        (?:
            (?P<inch>-?\d+(?:\.\d+)?)\s*
            (?:\"|''|in\b|inch\b|inches\b)?
        )?
        \s*$
    """,
    re.IGNORECASE | re.VERBOSE,
)
_LEN_INCH_ONLY_RE = re.compile(
    r"^\s*(?P<inch>-?\d+(?:\.\d+)?)\s*(?:\"|''|in\b|inch\b|inches\b)\s*$",
    re.IGNORECASE,
)
_LEN_METERS_RE = re.compile(
    r"^\s*(?P<m>-?\d+(?:\.\d+)?)\s*(?:m|meter|metre|meters|metres)\s*$",
    re.IGNORECASE,
)
_LEN_CM_RE = re.compile(
    r"^\s*(?P<cm>-?\d+(?:\.\d+)?)\s*(?:cm|centimeter|centimetre|centimeters|centimetres)\s*$",
    re.IGNORECASE,
)


def normalize_length_feet(value: Any) -> Optional[float]:
    """Normalize an arbitrary length input to a feet decimal.

    See module docstring for accepted forms. Returns None for any value
    that cannot be confidently interpreted as a non-negative length under
    LENGTH_MAX_FEET.
    """
    if _is_null_sentinel(value):
        return None

    # Numeric input — assume already in feet.
    if isinstance(value, (int, float)) and not isinstance(value, bool):
        return _finalize_length(float(value))

    if not isinstance(value, str):
        return None

    s = value.strip()
    if not s:
        return None

    # feet+inches combined ("12'6\"" or "12 ft 6 in")
    m = _LEN_FEET_INCH_RE.match(s)
    if m:
        feet = _coerce_float(m.group("feet"))
        if feet is None:
            return None
        inches_str = m.group("inch")
        inches = _coerce_float(inches_str) if inches_str else 0.0
        if inches is None:
            return None
        # Negative inches with positive feet is nonsense.
        if inches < 0:
            return None
        return _finalize_length(feet + (inches / 12.0))

    # inches only
    m = _LEN_INCH_ONLY_RE.match(s)
    if m:
        inches = _coerce_float(m.group("inch"))
        if inches is None:
            return None
        return _finalize_length(inches / 12.0)

    # meters
    m = _LEN_METERS_RE.match(s)
    if m:
        meters = _coerce_float(m.group("m"))
        if meters is None:
            return None
        return _finalize_length(meters * 3.280839895)

    # centimeters
    m = _LEN_CM_RE.match(s)
    if m:
        cm = _coerce_float(m.group("cm"))
        if cm is None:
            return None
        return _finalize_length(cm * 0.0328083990)

    # bare number with optional ft suffix already handled above; try a final
    # fallback for "12.5" with stray whitespace/units we don't recognize.
    bare = _coerce_float(s)
    if bare is not None:
        return _finalize_length(bare)

    return None


def _finalize_length(feet: float) -> Optional[float]:
    """Apply sign + sanity ceiling to a feet value."""
    if feet < 0:
        return None
    if feet > LENGTH_MAX_FEET:
        logger.warning(
            "spec_normalization: length out of range",
            extra={"value_feet": feet, "ceiling": LENGTH_MAX_FEET},
        )
        return None
    return round(feet, 4)


# Weight parser.
#
# Accepts any of:
#   5400              -> 5400.0  (assumed lbs)
#   "5,400 lbs"       -> 5400.0
#   "5400lbs"         -> 5400.0
#   "5400 pounds"     -> 5400.0
#   "5.4k lbs"        -> 5400.0
#   "2450 kg"         -> 5401.2
#   "2.45 t"          -> 5401.2 (metric tonnes)
#
_WEIGHT_LBS_RE = re.compile(
    r"^\s*(?P<n>-?\d+(?:[.,]\d+)?(?:[kKmM])?)\s*"
    r"(?:lbs?|pounds?|#)\s*$",
    re.IGNORECASE,
)
_WEIGHT_KG_RE = re.compile(
    r"^\s*(?P<n>-?\d+(?:[.,]\d+)?(?:[kKmM])?)\s*"
    r"(?:kg|kilogram|kilograms|kilo|kilos)\s*$",
    re.IGNORECASE,
)
_WEIGHT_TONNE_RE = re.compile(
    r"^\s*(?P<n>-?\d+(?:[.,]\d+)?)\s*"
    r"(?:t|tonne|tonnes|metric\s*ton|metric\s*tons)\s*$",
    re.IGNORECASE,
)


def normalize_weight_lbs(value: Any) -> Optional[float]:
    """Normalize an arbitrary weight input to a pounds decimal.

    See module docstring for accepted forms. Returns None for sentinels,
    negatives, parse failures, and values exceeding WEIGHT_MAX_LBS.
    """
    if _is_null_sentinel(value):
        return None

    if isinstance(value, (int, float)) and not isinstance(value, bool):
        return _finalize_weight(float(value))

    if not isinstance(value, str):
        return None

    s = value.strip()
    if not s:
        return None

    m = _WEIGHT_LBS_RE.match(s)
    if m:
        n = _coerce_float(m.group("n").replace(",", ""))
        return _finalize_weight(n) if n is not None else None

    m = _WEIGHT_KG_RE.match(s)
    if m:
        n = _coerce_float(m.group("n").replace(",", ""))
        if n is None:
            return None
        return _finalize_weight(n * 2.2046226218)

    m = _WEIGHT_TONNE_RE.match(s)
    if m:
        n = _coerce_float(m.group("n").replace(",", ""))
        if n is None:
            return None
        return _finalize_weight(n * 2204.6226218)

    # Bare number — assume lbs.
    bare = _coerce_float(s)
    if bare is not None:
        return _finalize_weight(bare)

    return None


def _finalize_weight(lbs: float) -> Optional[float]:
    if lbs < 0:
        return None
    if lbs > WEIGHT_MAX_LBS:
        logger.warning(
            "spec_normalization: weight out of range",
            extra={"value_lbs": lbs, "ceiling": WEIGHT_MAX_LBS},
        )
        return None
    return round(lbs, 4)


def normalize_optional_numeric(
    value: Any,
    *,
    minimum: float = 0.0,
    maximum: Optional[float] = None,
    field_name: str = "value",
) -> Optional[float]:
    """Generic numeric normalizer for fields without unit suffixes.

    Returns None for sentinels, negatives below `minimum`, and values
    above `maximum` (with warning). Used for beam, draft, displacement,
    etc., when a stricter range than length/weight is appropriate.
    """
    if _is_null_sentinel(value):
        return None

    n: Optional[float]
    if isinstance(value, (int, float)) and not isinstance(value, bool):
        n = float(value)
    elif isinstance(value, str):
        n = _coerce_float(value.strip())
    else:
        return None

    if n is None:
        return None
    if n < minimum:
        return None
    if maximum is not None and n > maximum:
        logger.warning(
            "spec_normalization: value out of range",
            extra={"field": field_name, "value": n, "ceiling": maximum},
        )
        return None
    return n


# Public enum/dataclass re-exports — defined in _enrichment_types.py to break
# the orchestrator ↔ mixin circular import. Importers continue to use:
#   from quality.spec_normalization import EnrichmentStage, EnrichmentResult, ...
from ._enrichment_types import (
    EnrichmentAction,
    EnrichmentResult,
    EnrichmentStage,
    EnrichmentStatus,
)

# Deferred mixin import — placed AFTER the normalize_* helpers + dataclass
# re-exports above so the mixin module can re-import those names without
# hitting a partially-initialized parent module.
from .enrichment_stages import (  # noqa: E402
    EnrichmentStageRunnersMixin,
    EnrichmentStandardizersMixin,
)


class DataEnrichmentPipeline(
    EnrichmentStageRunnersMixin,
    EnrichmentStandardizersMixin,
):
    """ data enrichment pipeline for sailboat listings"""
    
    
    def __init__(self, vector_service: Any = None, llm_service: Any = None) -> None:
        self.vector_service = vector_service
        self.llm_service = llm_service
        self.enrichment_rules = self._initialize_enrichment_rules()
        self.standardization_mappings = self._initialize_standardization_mappings()
        self.enhancement_strategies = self._initialize_enhancement_strategies()
        self.performance_metrics: Dict[str, Any] = {
            'total_enrichments': 0,
            'avg_processing_time_ms': 0,
            'avg_quality_improvement': 0.0,
            'stage_success_rates': {stage.value: 0.0 for stage in EnrichmentStage},
            'actions_performed': {action: 0 for action in [
                'field_cleaning', 'data_standardization', 'value_extraction',
                'format_correction', 'data_completion', 'quality_enhancement'
            ]}
        }
        self.enrichment_history: List[Dict[str, Any]] = []
        
        
    def _initialize_enrichment_rules(self) -> Dict[str, Any]:
        """Initialize enrichment rules and patterns"""
        return {
            'cleaning_patterns': {
                'price': [
                    (r'[^\d.,]', ''),  # Remove non-numeric except decimals/commas
                    (r',(?=\d{1,2}$)', '.'),  # Convert comma decimal to period
                    (r',(?=\d{3})', ''),  # Remove thousands separators
                ],
                'year': [
                    (r'[^\d]', ''),  # Keep only digits
                ],
                'length': [
                    (r'[^\d.,\']', ''),  # Keep numbers, decimals, feet symbols
                    (r'\'', ''),  # Remove feet symbol after extraction
                ],
                'location': [
                    (r'\s+', ' '),  # Normalize whitespace
                    (r'^[,\s]+|[,\s]+$', ''),  # Trim commas and spaces
                ],
                'title': [
                    (r'\s+', ' '),  # Normalize whitespace
                    (r'^[^\w]+|[^\w]+$', ''),  # Remove leading/trailing non-word chars
                ]
            },
            'extraction_patterns': {
                'year_from_text': r'\b(19|20)\d{2}\b',
                'length_from_text': r'(\d+(?:\.\d+)?)\s*(?:ft|foot|feet|\'|\s*f\b)',
                'price_from_text': r'\$?([\d,]+(?:\.\d{2})?)',
                'location_from_text': r'(?:in|at|located)\s+([A-Za-z\s,]+)(?:\.|,|$)',
                'phone_from_text': r'(\(?\d{3}\)?[-.\s]?\d{3}[-.\s]?\d{4})',
                'email_from_text': r'\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,}\b'
            },
            'validation_rules': {
                'price_range': (1000, 50000000),
                'year_range': (1900, datetime.now().year + 2),
                'length_range': (10, 500),
                'beam_range': (3, 100),
                'draft_range': (0.5, 50),
                'required_title_length': 10,
                'max_description_length': 10000
            }
        }
    
    
    def _initialize_standardization_mappings(self) -> Dict[str, Any]:
        """Initialize standardization mappings"""
        return {
            'boat_types': {
                'sailing': ['sail', 'sailing', 'sailboat', 'sloop', 'ketch', 'schooner', 'catamaran'],
                'motor': ['motor', 'power', 'powerboat', 'cruiser', 'express'],
                'yacht': ['yacht', 'mega yacht', 'superyacht'],
                'catamaran': ['cat', 'catamaran', 'multi-hull'],
                'trimaran': ['tri', 'trimaran', 'three-hull']
            },
            'conditions': {
                'excellent': ['excellent', 'pristine', 'perfect', 'mint', 'like new',
                              'immaculate', 'superb', 'outstanding', 'very good',
                              'fantastic', 'great', 'bristol', 'turnkey', 'turn key',
                              'ready to sail', 'cruise ready', 'show condition'],
                'new': ['brand new', 'never used', 'unused', 'factory fresh', 'new'],
                'good': ['good', 'solid', 'well maintained', 'well-maintained', 'clean',
                          'above average', 'nice', 'cared for', 'no issues'],
                'fair': ['fair', 'okay', 'ok', 'decent', 'average', 'functional', 'usable',
                          'weathered', 'tired', 'showing age', 'needs cosmetic',
                          'some work', 'minor repair', 'needs tlc', 'needs attention'],
                'poor': ['poor', 'project', 'fixer', 'rough', 'damaged', 'derelict',
                          'needs work', 'needs major', 'significant work', 'restoration',
                          'restore', 'salvage', 'fixer upper', 'as-is', 'as is',
                          'parts boat', 'hull damage']
            },
            'hull_materials': {
                'fiberglass': ['fiberglass', 'fibreglass', 'grp', 'composite'],
                'wood': ['wood', 'wooden', 'timber', 'teak', 'mahogany'],
                'aluminum': ['aluminum', 'aluminium', 'metal'],
                'steel': ['steel', 'metal'],
                'carbon_fiber': ['carbon', 'carbon fiber', 'carbon fibre']
            },
            'fuel_types': {
                'diesel': ['diesel', 'gas oil'],
                'gasoline': ['gas', 'gasoline', 'petrol'],
                'electric': ['electric', 'battery'],
                'hybrid': ['hybrid'],
                'sail': ['wind', 'sail only', 'no engine']
            },
            'locations': {
                # State abbreviation standardization
                'states': {
                    'fl': 'Florida', 'ca': 'California', 'ny': 'New York',
                    'tx': 'Texas', 'wa': 'Washington', 'ma': 'Massachusetts',
                    'ct': 'Connecticut', 'ri': 'Rhode Island', 'nc': 'North Carolina',
                    'sc': 'South Carolina', 'ga': 'Georgia', 'md': 'Maryland',
                    'va': 'Virginia', 'nj': 'New Jersey', 'me': 'Maine'
                }
            }
        }
    
    
    def _initialize_enhancement_strategies(self) -> Dict[str, Callable[..., Any]]:
        """Initialize enhancement strategies"""
        return {
            'extract_missing_specs': self._extract_missing_specifications,
            'infer_boat_type': self._infer_boat_type,
            'standardize_location': self._standardize_location,
            'extract_contact_info': self._extract_contact_information,
            'enhance_description': self._enhance_description,
            'calculate_derived_fields': self._calculate_derived_fields,
            'add_market_context': self._add_market_context,
            'validate_consistency': self._validate_data_consistency
        }
    
    
    async def enrich_data(
        self,
        raw_data: Dict[str, Any],
        stages: Optional[List[EnrichmentStage]] = None
    ) -> EnrichmentResult:
        """Execute complete data enrichment pipeline"""
        start_time = time.time()
        
        try:
            logger.debug(f"Starting data enrichment for record with {len(raw_data)} fields")
            
            # Initialize result tracking
            enriched_data = raw_data.copy()
            actions_performed = []
            warnings = []
            errors = []
            stages_completed = []
            
            # Define stage execution order
            if stages is None:
                stages = [
                    EnrichmentStage.CLEANING,
                    EnrichmentStage.EXTRACTION,
                    EnrichmentStage.STANDARDIZATION,
                    EnrichmentStage.VALIDATION,
                    EnrichmentStage.ENHANCEMENT,
                    EnrichmentStage.COMPLETION,
                    EnrichmentStage.QUALITY_SCORING
                ]
            
            # Execute each stage
            for stage in stages:
                try:
                    stage_actions = await self._execute_stage(stage, enriched_data)
                    actions_performed.extend(stage_actions)
                    stages_completed.append(stage)
                    
                    # Collect warnings and errors from stage
                    stage_warnings = [a.message for a in stage_actions if a.status == EnrichmentStatus.WARNING]
                    stage_errors = [a.message for a in stage_actions if a.status == EnrichmentStatus.ERROR]
                    
                    warnings.extend(stage_warnings)
                    errors.extend(stage_errors)
                    
                    logger.debug(f"Completed {stage.value} stage with {len(stage_actions)} actions")
                    
                except Exception as e:
                    error_msg = f"Stage {stage.value} failed: {str(e)}"
                    errors.append(error_msg)
                    logger.error(error_msg)
                    
                    actions_performed.append(EnrichmentAction(
                        stage=stage,
                        action='stage_execution',
                        status=EnrichmentStatus.ERROR,
                        message=error_msg
                    ))
            
            # Calculate final quality score
            quality_score = await self._calculate_enrichment_quality_score(
                raw_data, enriched_data, actions_performed
            )
            
            # Determine if data is valid after enrichment
            is_valid = len(errors) == 0 and quality_score >= 60
            
            processing_time = (time.time() - start_time) * 1000
            
            result = EnrichmentResult(
                original_data=raw_data,
                enriched_data=enriched_data,
                actions_performed=actions_performed,
                quality_score=quality_score,
                is_valid=is_valid,
                warnings=warnings,
                errors=errors,
                processing_time_ms=processing_time,
                stages_completed=stages_completed
            )
            
            # Update metrics
            self._update_metrics(result)
            
            # Store in history (keep last 500)
            self.enrichment_history.append({
                'timestamp': result.timestamp.isoformat(),
                'quality_improvement': quality_score,
                'actions_count': len(actions_performed),
                'processing_time_ms': processing_time
            })
            
            if len(self.enrichment_history) > 500:
                self.enrichment_history = self.enrichment_history[-500:]
            
            logger.debug(f"Enrichment complete: quality_score={quality_score:.1f}, actions={len(actions_performed)}")
            
            return result
            
        except Exception as e:
            logger.error(f"Data enrichment failed: {e}")
            return EnrichmentResult(
                original_data=raw_data,
                enriched_data=raw_data.copy(),
                actions_performed=[EnrichmentAction(
                    stage=EnrichmentStage.CLEANING,
                    action='pipeline_execution',
                    status=EnrichmentStatus.ERROR,
                    message=f"Enrichment pipeline failed: {str(e)}"
                )],
                quality_score=0,
                is_valid=False,
                warnings=[],
                errors=[f"Pipeline execution error: {str(e)}"],
                processing_time_ms=(time.time() - start_time) * 1000,
                stages_completed=[]
            )
    
    
    async def _execute_stage(
        self,
        stage: EnrichmentStage,
        data: Dict[str, Any]
    ) -> List[EnrichmentAction]:
        """Execute specific enrichment stage"""
        actions: List[EnrichmentAction] = []
        
        if stage == EnrichmentStage.CLEANING:
            actions.extend(await self._execute_cleaning_stage(data))
        elif stage == EnrichmentStage.EXTRACTION:
            actions.extend(await self._execute_extraction_stage(data))
        elif stage == EnrichmentStage.STANDARDIZATION:
            actions.extend(await self._execute_standardization_stage(data))
        elif stage == EnrichmentStage.VALIDATION:
            actions.extend(await self._execute_validation_stage(data))
        elif stage == EnrichmentStage.ENHANCEMENT:
            actions.extend(await self._execute_enhancement_stage(data))
        elif stage == EnrichmentStage.COMPLETION:
            actions.extend(await self._execute_completion_stage(data))
        elif stage == EnrichmentStage.QUALITY_SCORING:
            actions.extend(await self._execute_quality_scoring_stage(data))
        
        return actions
    
    
    def _calculate_completeness_score(self, data: Dict[str, Any]) -> float:
        """Calculate data completeness score"""
        important_fields = [
            'title', 'price', 'year', 'length', 'location', 'make', 'model',
            'description', 'images', 'contact', 'boat_type', 'condition'
        ]
        
        present_fields = sum(1 for field in important_fields if data.get(field))
        return (present_fields / len(important_fields)) * 100
    
    
    def _calculate_consistency_score(self, data: Dict[str, Any]) -> float:
        """Calculate data consistency score"""
        consistency_score = 100
        
        # Check various consistency rules
        price = extract_numeric_value(data.get('price'))
        length = extract_numeric_value(data.get('length'))
        year = extract_numeric_value(data.get('year'))
        
        # Price-length consistency
        if price and length and length > 0:
            price_per_foot = price / length
            if price_per_foot < 100 or price_per_foot > 50000:
                consistency_score -= 20
        
        # Year reasonableness
        if year:
            current_year = datetime.now().year
            if year < 1900 or year > current_year + 2:
                consistency_score -= 30
        
        return max(0, consistency_score)
    
    
    async def _calculate_enrichment_quality_score(
        self,
        original_data: Dict[str, Any],
        enriched_data: Dict[str, Any],
        actions: List[EnrichmentAction]
    ) -> float:
        """Calculate overall enrichment quality score"""
        
        # Base score from successful actions
        successful_actions = [a for a in actions if a.status == EnrichmentStatus.SUCCESS]
        base_score = min(100, len(successful_actions) * 5)  # 5 points per successful action
        
        # Bonus for completeness improvement
        original_completeness = self._calculate_completeness_score(original_data)
        enriched_completeness = self._calculate_completeness_score(enriched_data)
        completeness_improvement = enriched_completeness - original_completeness
        completeness_bonus = completeness_improvement * 0.5
        
        # Penalty for errors
        error_actions = [a for a in actions if a.status == EnrichmentStatus.ERROR]
        error_penalty = len(error_actions) * 10
        
        # Bonus for high-confidence actions
        high_confidence_actions = [a for a in actions if getattr(a, 'confidence', 0) > 0.8]
        confidence_bonus = len(high_confidence_actions) * 2
        
        final_score = base_score + completeness_bonus + confidence_bonus - error_penalty
        return max(0, min(100, final_score))
    
    
    def _update_metrics(self, result: EnrichmentResult) -> None:
        """Update performance metrics"""
        self.performance_metrics['total_enrichments'] += 1
        
        # Update processing time average
        current_avg_time = self.performance_metrics['avg_processing_time_ms']
        total_count = self.performance_metrics['total_enrichments']
        new_avg_time = ((current_avg_time * (total_count - 1)) + result.processing_time_ms) / total_count
        self.performance_metrics['avg_processing_time_ms'] = new_avg_time
        
        # Update quality improvement average
        current_avg_quality = self.performance_metrics['avg_quality_improvement']
        new_avg_quality = ((current_avg_quality * (total_count - 1)) + result.quality_score) / total_count
        self.performance_metrics['avg_quality_improvement'] = new_avg_quality
        
        # Update stage success rates
        for stage in result.stages_completed:
            stage_actions = [a for a in result.actions_performed if a.stage == stage]
            successful_stage_actions = [a for a in stage_actions if a.status == EnrichmentStatus.SUCCESS]
            
            if stage_actions:
                success_rate = len(successful_stage_actions) / len(stage_actions)
                current_rate = self.performance_metrics['stage_success_rates'][stage.value]
                # Simple moving average
                new_rate = (current_rate + success_rate) / 2
                self.performance_metrics['stage_success_rates'][stage.value] = new_rate
        
        # Update action counts
        for action in result.actions_performed:
            if action.action in self.performance_metrics['actions_performed']:
                self.performance_metrics['actions_performed'][action.action] += 1
    
    
    def get_enrichment_statistics(self) -> Dict[str, Any]:
        """Get enrichment pipeline statistics"""
        return {
            'performance_metrics': self.performance_metrics,
            'enrichment_history_size': len(self.enrichment_history),
            'recent_quality_scores': [h['quality_improvement'] for h in self.enrichment_history[-50:]],
            'stage_completion_rates': {
                stage: rate for stage, rate in self.performance_metrics['stage_success_rates'].items()
            }
        }
