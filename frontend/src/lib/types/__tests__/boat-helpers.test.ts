import { describe, expect, it } from 'vitest';
import {
	formatPrice,
	formatLength,
	formatWeight,
	getBoatAge,
	getPricePerFoot,
	getRatingColor,
	getRatingLabel,
} from '../boat';

describe('formatPrice', () => {
	it('returns N/A for null', () => {
		expect(formatPrice(null)).toBe('N/A');
	});
	it('returns N/A for undefined', () => {
		expect(formatPrice(undefined)).toBe('N/A');
	});
	it('returns N/A for NaN', () => {
		expect(formatPrice(Number.NaN)).toBe('N/A');
	});
	it('returns N/A for Infinity', () => {
		expect(formatPrice(Number.POSITIVE_INFINITY)).toBe('N/A');
	});
	it('returns N/A for non-numeric string', () => {
		expect(formatPrice('contact us')).toBe('N/A');
	});
	it('formats integer as USD with no decimals', () => {
		expect(formatPrice(289000)).toBe('$289,000');
	});
	it('rounds decimals to nearest dollar', () => {
		expect(formatPrice(289000.75)).toBe('$289,001');
	});
	it('parses numeric string', () => {
		expect(formatPrice('289000')).toBe('$289,000');
	});
	it('formats with custom currency code', () => {
		const out = formatPrice(100000, 'EUR');
		expect(out).toMatch(/100,000/);
	});
});

describe('formatLength', () => {
	it('appends foot-tick', () => {
		expect(formatLength(41)).toBe("41'");
	});
	it('keeps decimal places', () => {
		expect(formatLength(41.5)).toBe("41.5'");
	});
});

describe('formatWeight', () => {
	it('formats with thousands separator and lbs suffix', () => {
		expect(formatWeight(12500)).toBe('12,500 lbs');
	});
});

describe('getBoatAge', () => {
	it('returns positive age for past year', () => {
		const currentYear = new Date().getFullYear();
		expect(getBoatAge(currentYear - 10)).toBe(10);
	});
	it('returns zero for current year', () => {
		expect(getBoatAge(new Date().getFullYear())).toBe(0);
	});
});

describe('getPricePerFoot', () => {
	it('divides price by length and rounds', () => {
		expect(getPricePerFoot(200000, 40)).toBe(5000);
	});
	it('returns 0 on zero length (no division by zero)', () => {
		expect(getPricePerFoot(200000, 0)).toBe(0);
	});
	it('returns 0 on negative length', () => {
		expect(getPricePerFoot(200000, -5)).toBe(0);
	});
	it('returns 0 on invalid price', () => {
		expect(getPricePerFoot(Number.NaN, 40)).toBe(0);
		expect(getPricePerFoot(Number.POSITIVE_INFINITY, 40)).toBe(0);
	});
	it('accepts numeric strings', () => {
		expect(getPricePerFoot('200000', '40')).toBe(5000);
	});
});

describe('getRatingColor', () => {
	it('returns green for high ratings', () => {
		expect(getRatingColor(9)).toBe('text-green-600');
		expect(getRatingColor(8)).toBe('text-green-600');
	});
	it('returns yellow for mid-high', () => {
		expect(getRatingColor(7)).toBe('text-yellow-600');
		expect(getRatingColor(6)).toBe('text-yellow-600');
	});
	it('returns orange for mid-low', () => {
		expect(getRatingColor(5)).toBe('text-orange-600');
		expect(getRatingColor(4)).toBe('text-orange-600');
	});
	it('returns red for low', () => {
		expect(getRatingColor(3)).toBe('text-red-600');
		expect(getRatingColor(0)).toBe('text-red-600');
	});
});

describe('getRatingLabel', () => {
	it('labels 9+ as Exceptional', () => {
		expect(getRatingLabel(10)).toBe('Exceptional');
		expect(getRatingLabel(9)).toBe('Exceptional');
	});
	it('labels 8 as Excellent', () => {
		expect(getRatingLabel(8)).toBe('Excellent');
	});
	it('labels 7 as Very Good', () => {
		expect(getRatingLabel(7)).toBe('Very Good');
	});
	it('labels 6 as Good', () => {
		expect(getRatingLabel(6)).toBe('Good');
	});
	it('labels 5 as Fair', () => {
		expect(getRatingLabel(5)).toBe('Fair');
	});
	it('labels very low as Very Poor', () => {
		expect(getRatingLabel(0)).toBe('Very Poor');
		expect(getRatingLabel(2)).toBe('Very Poor');
	});
});
