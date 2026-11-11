/**
 * Safe number utility functions to prevent NaN display issues
 */

/**
 * Check if a value is a valid, finite number
 */
export function isValidNumber(value: unknown): value is number {
	return typeof value === 'number' && !Number.isNaN(value) && Number.isFinite(value);
}

/**
 * Convert a value to a number with a fallback default
 * Handles undefined, null, NaN, Infinity, and string parsing
 */
export function safeNumber(value: unknown, defaultValue: number = 0): number {
	if (value === undefined || value === null) {
		return defaultValue;
	}

	if (typeof value === 'number') {
		return Number.isFinite(value) ? value : defaultValue;
	}

	if (typeof value === 'string') {
		const trimmed = value.trim();
		if (trimmed === '') return defaultValue;

		// Remove currency symbols and commas for parsing
		const cleaned = trimmed.replace(/[$,]/g, '');
		const parsed = parseFloat(cleaned);

		return Number.isFinite(parsed) ? parsed : defaultValue;
	}

	return defaultValue;
}

/**
 * Safely divide two numbers, returning a default value if division would produce NaN or Infinity
 */
export function safeDivide(
	numerator: unknown,
	denominator: unknown,
	defaultValue: number = 0
): number {
	const num = safeNumber(numerator);
	const den = safeNumber(denominator);

	if (den === 0) {
		return defaultValue;
	}

	const result = num / den;
	return Number.isFinite(result) ? result : defaultValue;
}

/**
 * Safely multiply numbers, returning default if any value is invalid
 */
export function safeMultiply(...values: unknown[]): number {
	if (values.length === 0) return 0;

	let result = 1;
	for (const value of values) {
		const num = safeNumber(value, NaN);
		if (!Number.isFinite(num)) {
			return 0;
		}
		result *= num;
	}

	return Number.isFinite(result) ? result : 0;
}

/**
 * Format a number as a percentage with validation
 */
export function safePercentage(
	value: unknown,
	total: unknown,
	decimals: number = 1
): string {
	const percentage = safeDivide(safeNumber(value) * 100, total);
	if (percentage === 0 && safeNumber(value) === 0) {
		return '0%';
	}
	return `${percentage.toFixed(decimals)}%`;
}

/**
 * Calculate a ratio with validation (e.g., ballast ratio, price per foot)
 */
export function safeRatio(
	numerator: unknown,
	denominator: unknown,
	multiplier: number = 1,
	decimals: number = 1
): string {
	const result = safeDivide(numerator, denominator) * multiplier;
	if (!Number.isFinite(result)) {
		return 'N/A';
	}
	return result.toFixed(decimals);
}
