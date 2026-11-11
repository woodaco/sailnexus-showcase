"""JSON parser with multiple fallback repair strategies."""

import re
import json
from typing import Dict, Any, Optional, List, Tuple
from dataclasses import dataclass

import structlog

logger = structlog.get_logger(__name__)
# Try to import json5 for lenient parsing
try:
    import json5
    HAS_JSON5 = True
except ImportError:
    HAS_JSON5 = False
    logger.warning("json5 not available - some JSON repair features will be limited")


@dataclass
class JsonRepairResult:
    """Result of JSON repair attempt"""
    success: bool
    data: Optional[Dict[str, Any]]
    method_used: str
    original_error: Optional[str] = None
    repair_notes: Optional[List[str]] = None


class JsonParser:
    """
    JSON parser with multiple fallback strategies.

    Designed specifically for LLM output which commonly has:
    - Unescaped newlines in string values
    - Truncated JSON (incomplete output)
    - Invalid control characters
    - Extra text before/after JSON
    """

    def __init__(self):
        self.repair_notes: List[str] = []

    def parse(self, text: str) -> JsonRepairResult:
        """
        Attempt to parse JSON with multiple repair strategies.

        Order of attempts:
        1. Direct parse (fast path for valid JSON)
        2. Basic cleanup + parse
        3. Character-by-character sanitization + parse
        4. Nuclear cleanup (remove ALL control chars) + parse
        5. Truncation repair + parse
        6. Regex field extraction (last resort)
        """
        self.repair_notes = []

        if not text or not text.strip():
            return JsonRepairResult(
                success=False,
                data=None,
                method_used="none",
                original_error="Empty input"
            )

        # Strategy 1: Direct parse (fast path)
        result = self._try_direct_parse(text)
        if result.success:
            return result

        original_error = result.original_error

        # Strategy 2: Basic cleanup (extract JSON, fix common issues)
        cleaned = self._basic_cleanup(text)
        result = self._try_direct_parse(cleaned)
        if result.success:
            result.method_used = "basic_cleanup"
            result.repair_notes = self.repair_notes.copy()
            return result

        # Strategy 3: Character-by-character sanitization
        sanitized = self._sanitize_control_characters(cleaned)
        result = self._try_direct_parse(sanitized)
        if result.success:
            result.method_used = "control_char_sanitization"
            result.repair_notes = self.repair_notes.copy()
            return result

        # Strategy 4: Try json5 if available (handles trailing commas, comments, etc.)
        if HAS_JSON5:
            result = self._try_json5_parse(sanitized)
            if result.success:
                result.method_used = "json5_lenient"
                result.repair_notes = self.repair_notes.copy()
                return result

        # Strategy 5: Nuclear cleanup (remove ALL control characters)
        nuclear = self._nuclear_cleanup(cleaned)
        result = self._try_direct_parse(nuclear)
        if result.success:
            result.method_used = "nuclear_cleanup"
            result.repair_notes = self.repair_notes.copy()
            return result

        # Strategy 6: Truncation repair
        repaired = self._repair_truncation(sanitized)
        if repaired != sanitized:
            self.repair_notes.append("Applied truncation repair")
            result = self._try_direct_parse(repaired)
            if result.success:
                result.method_used = "truncation_repair"
                result.repair_notes = self.repair_notes.copy()
                return result

            # Try json5 on repaired
            if HAS_JSON5:
                result = self._try_json5_parse(repaired)
                if result.success:
                    result.method_used = "truncation_repair_json5"
                    result.repair_notes = self.repair_notes.copy()
                    return result

        # Strategy 7: Field-by-field regex extraction (last resort)
        result = self._extract_fields_regex(text)
        if result.success:
            result.original_error = original_error
            result.repair_notes = self.repair_notes.copy()
            return result

        # All strategies failed
        return JsonRepairResult(
            success=False,
            data=None,
            method_used="all_failed",
            original_error=original_error,
            repair_notes=self.repair_notes
        )

    def _try_direct_parse(self, text: str) -> JsonRepairResult:
        """Attempt direct JSON parsing"""
        try:
            data = json.loads(text)
            return JsonRepairResult(success=True, data=data, method_used="direct")
        except json.JSONDecodeError as e:
            return JsonRepairResult(
                success=False,
                data=None,
                method_used="direct",
                original_error=str(e)
            )

    def _try_json5_parse(self, text: str) -> JsonRepairResult:
        """Attempt json5 parsing (more lenient)"""
        if not HAS_JSON5:
            return JsonRepairResult(success=False, data=None, method_used="json5_unavailable")

        try:
            data = json5.loads(text)
            return JsonRepairResult(success=True, data=data, method_used="json5")
        except Exception as e:
            return JsonRepairResult(
                success=False,
                data=None,
                method_used="json5",
                original_error=str(e)
            )

    def _basic_cleanup(self, text: str) -> str:
        """Basic cleanup: extract JSON, normalize whitespace"""
        # Strip leading/trailing whitespace
        text = text.strip()

        # Remove markdown code blocks
        if '```json' in text:
            start = text.find('```json') + 7
            end = text.find('```', start)
            if end > start:
                text = text[start:end].strip()
                self.repair_notes.append("Extracted from markdown json block")
        elif '```' in text:
            start = text.find('```') + 3
            end = text.find('```', start)
            if end > start:
                inner = text[start:end].strip()
                if '{' in inner:
                    text = inner
                    self.repair_notes.append("Extracted from markdown code block")

        # Extract JSON object/array from surrounding text
        if '{' in text:
            first_brace = text.find('{')
            last_brace = text.rfind('}')
            if last_brace > first_brace:
                text = text[first_brace:last_brace + 1]
                self.repair_notes.append("Extracted JSON object from surrounding text")

        # Normalize Windows line endings
        text = text.replace('\r\n', '\n').replace('\r', '\n')

        # Remove single-line comments (//...)
        text = re.sub(r'//[^\n]*\n', '\n', text)

        # Remove trailing commas before closing brackets
        text = re.sub(r',(\s*[}\]])', r'\1', text)

        return text

    def _sanitize_control_characters(self, text: str) -> str:
        """
        Sanitize control characters by walking through the text
        and properly handling characters inside vs outside strings.

        This is the key fix for LLM output with literal newlines in strings.
        """
        result = []
        in_string = False
        escape_next = False
        i = 0

        while i < len(text):
            char = text[i]
            code = ord(char)

            if escape_next:
                # After a backslash, keep the character as-is
                # But validate it's a valid escape sequence
                if char in 'nrtbf"\\/u':
                    result.append(char)
                elif char == '\n':
                    # Backslash followed by actual newline - replace with \n
                    result.append('n')
                    self.repair_notes.append("Fixed backslash-newline sequence")
                else:
                    # Unknown escape - keep it but this might be invalid
                    result.append(char)
                escape_next = False
                i += 1
                continue

            if char == '\\':
                if in_string:
                    result.append(char)
                    escape_next = True
                else:
                    result.append(char)
                i += 1
                continue

            if char == '"':
                in_string = not in_string
                result.append(char)
                i += 1
                continue

            # Handle control characters
            if code < 32 or code == 127:
                if in_string:
                    # Inside string: convert control chars to proper escapes
                    if code == 10:  # \n
                        result.append(' ')  # Replace newline with space
                        self.repair_notes.append("Replaced literal newline with space in string")
                    elif code == 13:  # \r
                        pass  # Skip carriage return
                    elif code == 9:  # \t
                        result.append(' ')  # Replace tab with space
                    else:
                        # Other control char - skip it
                        pass
                else:
                    # Outside string: only keep structural whitespace
                    if code in (10, 13, 9, 32):  # newline, cr, tab, space
                        result.append(char)
            # Other control chars outside strings are skipped
            else:
                result.append(char)

            i += 1

        return ''.join(result)

    def _nuclear_cleanup(self, text: str) -> str:
        """
        Nuclear option: remove ALL control characters.
        Replaces them with spaces to preserve word boundaries.
        """
        # Replace all control characters with space
        result = re.sub(r'[\x00-\x1f\x7f]', ' ', text)
        # Collapse multiple spaces
        result = re.sub(r'  +', ' ', result)
        self.repair_notes.append("Applied nuclear cleanup - removed all control characters")
        return result

    def _repair_truncation(self, text: str) -> str:
        """
        Repair truncated JSON by:
        1. Closing unclosed strings
        2. Removing incomplete trailing content
        3. Adding missing closing braces/brackets
        """
        if not text:
            return text

        text = text.strip()

        # Check if we're inside an unclosed string
        in_string = False
        escape_next = False
        for char in text:
            if escape_next:
                escape_next = False
                continue
            if char == '\\' and in_string:
                escape_next = True
                continue
            if char == '"':
                in_string = not in_string

        if in_string:
            # Close the unclosed string
            text = text + '"'
            self.repair_notes.append("Closed unclosed string")

        # Find last safe position (after a complete value)
        # Look for the last comma or colon followed by a value
        last_safe_pos = self._find_last_safe_position(text)
        if last_safe_pos > 0 and last_safe_pos < len(text) - 1:
            truncated_part = text[last_safe_pos + 1:].strip()
            # If there's incomplete content after the last safe position
            if truncated_part and not truncated_part.startswith('}') and not truncated_part.startswith(']'):
                text = text[:last_safe_pos + 1]
                self.repair_notes.append(f"Truncated incomplete content: '{truncated_part[:50]}...'")

        # Count and fix bracket imbalance
        open_braces = text.count('{') - text.count('}')
        open_brackets = text.count('[') - text.count(']')

        if open_braces > 0 or open_brackets > 0:
            # Add closing brackets in correct order
            # We need to close arrays before objects they're in
            closing = ''

            # Try to determine correct closing order by parsing structure
            # Simple heuristic: close arrays first, then objects
            closing = ']' * open_brackets + '}' * open_braces

            text = text.rstrip(',') + closing  # Remove trailing comma before closing
            self.repair_notes.append(f"Added missing closing: {closing}")

        return text

    def _find_last_safe_position(self, text: str) -> int:
        """Find the position after the last complete JSON value"""
        in_string = False
        escape_next = False
        last_safe = -1
        brace_depth = 0
        bracket_depth = 0

        for i, char in enumerate(text):
            if escape_next:
                escape_next = False
                continue

            if char == '\\' and in_string:
                escape_next = True
                continue

            if char == '"':
                in_string = not in_string
                if not in_string:
                    # Just closed a string - this is a safe position
                    last_safe = i
                continue

            if in_string:
                continue

            if char == '{':
                brace_depth += 1
            elif char == '}':
                brace_depth -= 1
                last_safe = i
            elif char == '[':
                bracket_depth += 1
            elif char == ']':
                bracket_depth -= 1
                last_safe = i
            elif char == ',':
                # Comma at the current nesting level is a safe point
                last_safe = i
            elif char in '0123456789':
                # Number - safe position
                last_safe = i
            elif char in 'tfn':
                # Potentially true/false/null
                last_safe = i

        return last_safe

    def _extract_fields_regex(self, text: str) -> JsonRepairResult:
        """
        Last resort: extract known fields using regex patterns.
        This works even when JSON is severely malformed.
        """
        self.repair_notes.append("Using regex field extraction fallback")

        extracted = {}

        # Patterns for common field types
        patterns = {
            # String fields
            'title': r'"title"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'make': r'"make"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'model': r'"model"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'location': r'"location"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'city': r'"city"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'state': r'"state"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'country': r'"country"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'currency': r'"currency"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'hull_material': r'"hull_material"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'engine_type': r'"engine_type"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'fuel_type': r'"fuel_type"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'boat_type': r'"boat_type"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'condition': r'"condition"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'broker_name': r'"broker_name"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'broker_phone': r'"broker_phone"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'main_image': r'"main_image"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',
            'source_url': r'"source_url"\s*:\s*"([^"]*(?:\\.[^"]*)*)"',

            # Number fields
            'year': r'"year"\s*:\s*(\d{4})',
            'price': r'"price"\s*:\s*(\d+(?:\.\d+)?)',
            'length_overall': r'"length_overall"\s*:\s*(\d+(?:\.\d+)?)',
            'beam': r'"beam"\s*:\s*(\d+(?:\.\d+)?)',
            'draft': r'"draft"\s*:\s*(\d+(?:\.\d+)?)',
            'engine_horsepower': r'"engine_horsepower"\s*:\s*(\d+)',
        }

        # Try to extract each field
        for field, pattern in patterns.items():
            match = re.search(pattern, text, re.IGNORECASE | re.DOTALL)
            if match:
                value = match.group(1)
                # Convert to appropriate type
                if field in ('year', 'engine_horsepower'):
                    try:
                        extracted[field] = int(value)
                    except ValueError:
                        extracted[field] = value
                elif field in ('price', 'length_overall', 'beam', 'draft'):
                    try:
                        extracted[field] = float(value)
                    except ValueError:
                        extracted[field] = value
                else:
                    # Clean up string values
                    extracted[field] = self._clean_extracted_string(value)

        # Special handling for description (may have newlines)
        desc_match = re.search(r'"description"\s*:\s*"((?:[^"\\]|\\.)*)"', text, re.DOTALL)
        if desc_match:
            desc = desc_match.group(1)
            desc = self._clean_extracted_string(desc)
            # Truncate long descriptions
            if len(desc) > 500:
                desc = desc[:497] + '...'
            extracted['description'] = desc

        # Try to extract images array
        images_match = re.search(r'"images"\s*:\s*\[(.*?)\]', text, re.DOTALL)
        if images_match:
            images_content = images_match.group(1)
            images = re.findall(r'"([^"]+)"', images_content)
            if images:
                extracted['images'] = images

        if extracted:
            self.repair_notes.append(f"Extracted {len(extracted)} fields via regex")
            return JsonRepairResult(
                success=True,
                data=extracted,
                method_used="regex_extraction"
            )

        return JsonRepairResult(
            success=False,
            data=None,
            method_used="regex_extraction",
            original_error="No fields could be extracted via regex"
        )

    def _clean_extracted_string(self, value: str) -> str:
        """Clean up an extracted string value"""
        if not value:
            return value

        # Unescape JSON escapes
        value = value.replace('\\n', ' ')
        value = value.replace('\\r', '')
        value = value.replace('\\t', ' ')
        value = value.replace('\\"', '"')
        value = value.replace('\\\\', '\\')

        # Remove actual control characters
        value = re.sub(r'[\x00-\x1f\x7f]', ' ', value)

        # Collapse multiple spaces
        value = re.sub(r'  +', ' ', value)

        return value.strip()


def sanitize_llm_json(text: str) -> Tuple[str, List[str]]:
    """
    Quick sanitization function for LLM JSON output.
    Returns (sanitized_text, list_of_repairs_made)
    """
    parser = JsonParser()

    # Apply basic cleanup
    cleaned = parser._basic_cleanup(text)

    # Apply control char sanitization
    sanitized = parser._sanitize_control_characters(cleaned)

    # Apply truncation repair if needed
    repaired = parser._repair_truncation(sanitized)

    return repaired, parser.repair_notes


def parse_llm_json(text: str) -> JsonRepairResult:
    """
    Main entry point for parsing potentially malformed LLM JSON.
    Uses all available repair strategies.
    """
    parser = JsonParser()
    return parser.parse(text)


def extract_boat_data_from_malformed_json(text: str) -> Optional[Dict[str, Any]]:
    """
    Convenience function specifically for boat listing extraction.
    Returns extracted data or None if extraction fails.
    """
    result = parse_llm_json(text)

    if result.success:
        logger.info(f"JSON parsed successfully using method: {result.method_used}")
        if result.repair_notes:
            for note in result.repair_notes:
                logger.debug(f"{note}")
        return result.data
    else:
        logger.error(f"JSON parsing failed: {result.original_error}")
        if result.repair_notes:
            for note in result.repair_notes:
                logger.debug(f"{note}")
        return None
