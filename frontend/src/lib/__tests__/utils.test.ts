/**
 * Tests for the cn() utility function.
 *
 * cn() combines clsx (conditional class merging) with tailwind-merge
 * (intelligent Tailwind CSS class deduplication).
 */
import { cn } from '../utils';

describe('cn() basic class merging', () => {
	it('returns an empty string when called with no arguments', () => {
		expect(cn()).toBe('');
	});

	it('returns a single class name unchanged', () => {
		expect(cn('text-red-500')).toBe('text-red-500');
	});

	it('merges multiple class names', () => {
		const result = cn('font-bold', 'text-lg');
		expect(result).toContain('font-bold');
		expect(result).toContain('text-lg');
	});

	it('preserves non-conflicting classes', () => {
		const result = cn('flex', 'items-center', 'gap-4');
		expect(result).toBe('flex items-center gap-4');
	});
});

describe('cn() falsy value filtering', () => {
	it('filters out undefined values', () => {
		expect(cn('flex', undefined, 'gap-2')).toBe('flex gap-2');
	});

	it('filters out null values', () => {
		expect(cn('flex', null, 'gap-2')).toBe('flex gap-2');
	});

	it('filters out false values', () => {
		expect(cn('flex', false, 'gap-2')).toBe('flex gap-2');
	});

	it('filters out empty strings', () => {
		expect(cn('flex', '', 'gap-2')).toBe('flex gap-2');
	});

	it('filters out zero', () => {
		expect(cn('flex', 0, 'gap-2')).toBe('flex gap-2');
	});

	it('returns empty string when all values are falsy', () => {
		expect(cn(undefined, null, false, '')).toBe('');
	});
});

describe('cn() conditional classes (clsx patterns)', () => {
	it('includes class when condition is true', () => {
		const isActive = true;
		expect(cn('btn', isActive && 'btn-active')).toBe('btn btn-active');
	});

	it('excludes class when condition is false', () => {
		const isActive = false;
		expect(cn('btn', isActive && 'btn-active')).toBe('btn');
	});

	it('handles object syntax for conditional classes', () => {
		expect(cn({ 'font-bold': true, 'text-red-500': false, 'underline': true })).toBe(
			'font-bold underline'
		);
	});

	it('handles array syntax', () => {
		expect(cn(['flex', 'items-center'])).toBe('flex items-center');
	});
});

describe('cn() tailwind-merge deduplication', () => {
	it('deduplicates conflicting padding classes (last wins)', () => {
		expect(cn('p-4', 'p-2')).toBe('p-2');
	});

	it('deduplicates conflicting margin classes', () => {
		expect(cn('m-4', 'm-8')).toBe('m-8');
	});

	it('deduplicates conflicting text color classes', () => {
		expect(cn('text-red-500', 'text-blue-700')).toBe('text-blue-700');
	});

	it('deduplicates conflicting background color classes', () => {
		expect(cn('bg-white', 'bg-gray-100')).toBe('bg-gray-100');
	});

	it('deduplicates conflicting font-size classes', () => {
		expect(cn('text-sm', 'text-lg')).toBe('text-lg');
	});

	it('keeps non-conflicting utility classes alongside deduplicated ones', () => {
		const result = cn('p-4', 'font-bold', 'p-2');
		expect(result).toBe('font-bold p-2');
	});

	it('deduplicates conflicting display classes', () => {
		expect(cn('block', 'flex')).toBe('flex');
	});

	it('deduplicates conflicting width classes', () => {
		expect(cn('w-full', 'w-1/2')).toBe('w-1/2');
	});
});
