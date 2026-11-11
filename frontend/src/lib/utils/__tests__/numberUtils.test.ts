import {
	isValidNumber,
	safeNumber,
	safeDivide,
	safeMultiply,
	safePercentage,
	safeRatio
} from '../numberUtils';

// isValidNumber
describe('isValidNumber', () => {
	// Valid numbers
	it('returns true for positive integer', () => {
		expect(isValidNumber(42)).toBe(true);
	});

	it('returns true for negative integer', () => {
		expect(isValidNumber(-7)).toBe(true);
	});

	it('returns true for zero', () => {
		expect(isValidNumber(0)).toBe(true);
	});

	it('returns true for positive float', () => {
		expect(isValidNumber(3.14)).toBe(true);
	});

	it('returns true for negative float', () => {
		expect(isValidNumber(-0.5)).toBe(true);
	});

	it('returns true for Number.MAX_SAFE_INTEGER', () => {
		expect(isValidNumber(Number.MAX_SAFE_INTEGER)).toBe(true);
	});

	it('returns true for Number.MIN_SAFE_INTEGER', () => {
		expect(isValidNumber(Number.MIN_SAFE_INTEGER)).toBe(true);
	});

	// Invalid number types
	it('returns false for NaN', () => {
		expect(isValidNumber(NaN)).toBe(false);
	});

	it('returns false for Infinity', () => {
		expect(isValidNumber(Infinity)).toBe(false);
	});

	it('returns false for -Infinity', () => {
		expect(isValidNumber(-Infinity)).toBe(false);
	});

	// Non-number types
	it('returns false for a numeric string', () => {
		expect(isValidNumber('42')).toBe(false);
	});

	it('returns false for an empty string', () => {
		expect(isValidNumber('')).toBe(false);
	});

	it('returns false for null', () => {
		expect(isValidNumber(null)).toBe(false);
	});

	it('returns false for undefined', () => {
		expect(isValidNumber(undefined)).toBe(false);
	});

	it('returns false for a plain object', () => {
		expect(isValidNumber({})).toBe(false);
	});

	it('returns false for an array', () => {
		expect(isValidNumber([1, 2])).toBe(false);
	});

	it('returns false for boolean true', () => {
		expect(isValidNumber(true)).toBe(false);
	});

	it('returns false for boolean false', () => {
		expect(isValidNumber(false)).toBe(false);
	});
});

// safeNumber
describe('safeNumber', () => {
	// Undefined / null
	it('returns default (0) for undefined', () => {
		expect(safeNumber(undefined)).toBe(0);
	});

	it('returns custom default for undefined', () => {
		expect(safeNumber(undefined, -1)).toBe(-1);
	});

	it('returns default (0) for null', () => {
		expect(safeNumber(null)).toBe(0);
	});

	it('returns custom default for null', () => {
		expect(safeNumber(null, 99)).toBe(99);
	});

	// Finite numbers pass through
	it('passes through a positive integer', () => {
		expect(safeNumber(42)).toBe(42);
	});

	it('passes through zero', () => {
		expect(safeNumber(0)).toBe(0);
	});

	it('passes through a negative float', () => {
		expect(safeNumber(-3.14)).toBe(-3.14);
	});

	// Infinity / NaN defaults
	it('returns default for Infinity', () => {
		expect(safeNumber(Infinity)).toBe(0);
	});

	it('returns default for -Infinity', () => {
		expect(safeNumber(-Infinity)).toBe(0);
	});

	it('returns default for NaN', () => {
		expect(safeNumber(NaN)).toBe(0);
	});

	it('returns custom default for Infinity', () => {
		expect(safeNumber(Infinity, 5)).toBe(5);
	});

	// String parsing
	it('parses a plain numeric string', () => {
		expect(safeNumber('123')).toBe(123);
	});

	it('parses a float string', () => {
		expect(safeNumber('3.14')).toBe(3.14);
	});

	it('parses a negative numeric string', () => {
		expect(safeNumber('-7')).toBe(-7);
	});

	it('parses a string with currency symbol $1,500', () => {
		expect(safeNumber('$1,500')).toBe(1500);
	});

	it('parses a string with multiple commas $1,234,567', () => {
		expect(safeNumber('$1,234,567')).toBe(1234567);
	});

	it('parses a string with leading/trailing whitespace', () => {
		expect(safeNumber('  42  ')).toBe(42);
	});

	it('returns default for an empty string', () => {
		expect(safeNumber('')).toBe(0);
	});

	it('returns default for a whitespace-only string', () => {
		expect(safeNumber('   ')).toBe(0);
	});

	it('returns default for a non-numeric string', () => {
		expect(safeNumber('abc')).toBe(0);
	});

	it('returns custom default for a non-numeric string', () => {
		expect(safeNumber('abc', -1)).toBe(-1);
	});

	// Non-handled types fall to default
	it('returns default for boolean true', () => {
		expect(safeNumber(true)).toBe(0);
	});

	it('returns default for an object', () => {
		expect(safeNumber({ value: 1 })).toBe(0);
	});

	it('returns default for an array', () => {
		expect(safeNumber([1, 2])).toBe(0);
	});
});

// safeDivide
describe('safeDivide', () => {
	it('returns default when denominator is zero', () => {
		expect(safeDivide(10, 0)).toBe(0);
	});

	it('returns custom default when denominator is zero', () => {
		expect(safeDivide(10, 0, -1)).toBe(-1);
	});

	it('divides two valid numbers', () => {
		expect(safeDivide(10, 2)).toBe(5);
	});

	it('handles float division', () => {
		expect(safeDivide(7, 2)).toBe(3.5);
	});

	it('handles negative numerator', () => {
		expect(safeDivide(-10, 2)).toBe(-5);
	});

	it('handles negative denominator', () => {
		expect(safeDivide(10, -2)).toBe(-5);
	});

	it('returns 0 when numerator is zero', () => {
		expect(safeDivide(0, 5)).toBe(0);
	});

	it('returns default when both are zero', () => {
		expect(safeDivide(0, 0)).toBe(0);
	});

	it('handles string inputs', () => {
		expect(safeDivide('100', '4')).toBe(25);
	});

	it('returns default when numerator is invalid string', () => {
		expect(safeDivide('abc', 2)).toBe(0);
	});

	it('returns default when denominator is null', () => {
		expect(safeDivide(10, null)).toBe(0);
	});
});

// safeMultiply
describe('safeMultiply', () => {
	it('returns 0 for empty args', () => {
		expect(safeMultiply()).toBe(0);
	});

	it('returns the value for a single valid number', () => {
		expect(safeMultiply(5)).toBe(5);
	});

	it('multiplies two valid numbers', () => {
		expect(safeMultiply(3, 4)).toBe(12);
	});

	it('multiplies three valid numbers', () => {
		expect(safeMultiply(2, 3, 4)).toBe(24);
	});

	it('returns 0 when any value is NaN', () => {
		expect(safeMultiply(2, NaN, 3)).toBe(0);
	});

	it('returns 0 when any value is non-numeric string', () => {
		expect(safeMultiply(2, 'abc', 3)).toBe(0);
	});

	it('returns 0 when any value is null (safeNumber with NaN default)', () => {
		expect(safeMultiply(2, null, 3)).toBe(0);
	});

	it('returns 0 when any value is undefined', () => {
		expect(safeMultiply(2, undefined, 3)).toBe(0);
	});

	it('handles multiplication by zero', () => {
		expect(safeMultiply(5, 0)).toBe(0);
	});

	it('handles negative numbers', () => {
		expect(safeMultiply(-2, 3)).toBe(-6);
	});

	it('returns 0 when result overflows to Infinity', () => {
		expect(safeMultiply(Number.MAX_VALUE, Number.MAX_VALUE)).toBe(0);
	});

	it('handles string numbers that parse successfully', () => {
		expect(safeMultiply('3', '4')).toBe(12);
	});
});

// safePercentage
describe('safePercentage', () => {
	it('returns "0%" when value is 0 and total is 0', () => {
		expect(safePercentage(0, 0)).toBe('0%');
	});

	it('returns "0%" when value is 0 and total is valid', () => {
		expect(safePercentage(0, 100)).toBe('0%');
	});

	it('calculates 50% correctly', () => {
		expect(safePercentage(50, 100)).toBe('50.0%');
	});

	it('calculates 100% correctly', () => {
		expect(safePercentage(100, 100)).toBe('100.0%');
	});

	it('calculates a fractional percentage', () => {
		expect(safePercentage(1, 3)).toBe('33.3%');
	});

	it('respects custom decimal places', () => {
		expect(safePercentage(1, 3, 2)).toBe('33.33%');
	});

	it('handles zero decimals', () => {
		expect(safePercentage(1, 3, 0)).toBe('33%');
	});

	it('returns "0.0%" when total is zero and value is non-zero', () => {
		// value=5, total=0 => safeDivide(500, 0) => 0 => percentage=0
		// but safeNumber(5)!==0 so it goes to the else branch
		expect(safePercentage(5, 0)).toBe('0.0%');
	});
});

// safeRatio
describe('safeRatio', () => {
	it('returns formatted ratio for valid inputs', () => {
		expect(safeRatio(10, 2)).toBe('5.0');
	});

	it('returns "0.0" when denominator is zero (default multiplier)', () => {
		// safeDivide(10,0) => 0, then 0 * 1 => 0, which is finite
		expect(safeRatio(10, 0)).toBe('0.0');
	});

	it('applies multiplier correctly', () => {
		// safeDivide(3,4) => 0.75, * 100 => 75
		expect(safeRatio(3, 4, 100)).toBe('75.0');
	});

	it('respects custom decimal places', () => {
		expect(safeRatio(1, 3, 1, 3)).toBe('0.333');
	});

	it('handles zero decimals', () => {
		expect(safeRatio(10, 3, 1, 0)).toBe('3');
	});

	it('returns "N/A" when result is Infinity', () => {
		// safeDivide returns 0 for division by zero, so we need a scenario
		// where safeDivide(n, d) * multiplier => Infinity
		// safeDivide(MAX_VALUE, 1) => MAX_VALUE, * MAX_VALUE => Infinity
		expect(safeRatio(Number.MAX_VALUE, 1, Number.MAX_VALUE)).toBe('N/A');
	});

	it('handles string inputs', () => {
		expect(safeRatio('10', '4')).toBe('2.5');
	});

	it('handles null numerator', () => {
		// safeNumber(null) => 0, safeDivide(0, 5) => 0, * 1 => 0
		expect(safeRatio(null, 5)).toBe('0.0');
	});
});
