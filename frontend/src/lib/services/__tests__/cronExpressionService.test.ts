import { describe, it, expect } from 'vitest';
import {
	validateCronExpression,
	describeCronExpression,
	getNextRunTime,
	cronPresets,
	timeZones
} from '../cronExpressionService';

describe('cronExpressionService', () => {
	describe('validateCronExpression', () => {
		it.each(cronPresets.map(p => [p.label, p.value]))(
			'accepts preset %s (%s)',
			(_label, value) => {
				expect(validateCronExpression(value)).toBe(true);
			}
		);

		it('rejects expression with too few parts', () => {
			expect(validateCronExpression('* * * * *')).toBe(false);
		});

		it('rejects expression with too many parts', () => {
			expect(validateCronExpression('* * * * * * *')).toBe(false);
		});

		it('rejects empty string', () => {
			expect(validateCronExpression('')).toBe(false);
		});

		it('tolerates extra whitespace between parts', () => {
			expect(validateCronExpression('0   0   0   *   *   *')).toBe(true);
		});

		it('accepts ranges within field bounds (9-17 hours)', () => {
			expect(validateCronExpression('0 0 9-17 * * 1-5')).toBe(true);
		});

		it('accepts step values (*/5 minutes)', () => {
			expect(validateCronExpression('0 */5 * * * *')).toBe(true);
		});

		it('accepts comma-separated values', () => {
			expect(validateCronExpression('0 0 6,12,18 * * *')).toBe(true);
		});

		it.each([
			['seconds=60', '60 0 0 * * *'],
			['minutes=60', '0 60 0 * * *'],
			['hours=24', '0 0 24 * * *'],
			['day=0', '0 0 0 0 * *'],
			['day=32', '0 0 0 32 * *'],
			['month=0', '0 0 0 * 0 *'],
			['month=13', '0 0 0 * 13 *'],
			['dayOfWeek=7', '0 0 0 * * 7']
		])('rejects out-of-range %s', (_label, expr) => {
			expect(validateCronExpression(expr)).toBe(false);
		});

		it('rejects garbage syntax', () => {
			expect(validateCronExpression('abc def ghi jkl mno pqr')).toBe(false);
		});

		it('rejects ranges where start > end', () => {
			expect(validateCronExpression('0 0 17-9 * * *')).toBe(false);
		});

		it('rejects ranges with out-of-bounds endpoints', () => {
			expect(validateCronExpression('0 0 0-25 * * *')).toBe(false);
		});
	});

	describe('describeCronExpression', () => {
		it('returns the preset description for an exact preset match', () => {
			const preset = cronPresets[0];
			expect(describeCronExpression(preset.value)).toBe(preset.description);
		});

		it.each(cronPresets)('matches preset %#: %s', (preset) => {
			expect(describeCronExpression(preset.value)).toBe(preset.description);
		});

		it('returns "Invalid cron expression" for wrong-arity input', () => {
			expect(describeCronExpression('* * * * *')).toBe('Invalid cron expression');
			expect(describeCronExpression('')).toBe('Invalid cron expression');
		});

		it('returns "Custom schedule:" prefix for valid 6-part non-preset', () => {
			const expr = '0 0 9 * * 1-5';
			expect(describeCronExpression(expr)).toBe(`Custom schedule: ${expr}`);
		});
	});

	describe('getNextRunTime', () => {
		it('returns null for wrong-arity expression', () => {
			expect(getNextRunTime('* * * * *')).toBeNull();
		});

		it('returns null for malformed expression', () => {
			// parseField throws if it can't make sense of the field; outer try/catch
			// returns null.
			expect(getNextRunTime('xx yy zz aa bb cc')).toBeNull();
		});

		it('returns a Date in the future for "every minute"', () => {
			const next = getNextRunTime('0 * * * * *');
			expect(next).toBeInstanceOf(Date);
			expect(next!.getTime()).toBeGreaterThan(Date.now());
		});

		it('"every minute" resolves within the next 65 seconds', () => {
			const next = getNextRunTime('0 * * * * *');
			expect(next!.getTime() - Date.now()).toBeLessThan(65_000);
		});

		it('"daily at midnight" lands at hour=0 minute=0', () => {
			const next = getNextRunTime('0 0 0 * * *');
			expect(next!.getHours()).toBe(0);
			expect(next!.getMinutes()).toBe(0);
		});

		it('"weekly on Monday" lands on Monday (getDay() === 1)', () => {
			const next = getNextRunTime('0 0 0 * * 1');
			expect(next!.getDay()).toBe(1);
		});
	});

	describe('constants', () => {
		it('cronPresets is non-empty', () => {
			expect(cronPresets.length).toBeGreaterThan(0);
		});

		it('every preset has label, value, description', () => {
			for (const p of cronPresets) {
				expect(p.label).toBeTruthy();
				expect(p.value).toBeTruthy();
				expect(p.description).toBeTruthy();
			}
		});

		it('timeZones contains UTC', () => {
			expect(timeZones).toContain('UTC');
		});

		it('every preset value passes validateCronExpression (cross-check)', () => {
			for (const p of cronPresets) {
				expect(validateCronExpression(p.value)).toBe(true);
			}
		});
	});
});
