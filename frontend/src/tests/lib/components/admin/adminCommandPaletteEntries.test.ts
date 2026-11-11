import { describe, it, expect } from 'vitest';
import { buildAdminMenuGroups } from '$lib/components/admin/sidebar/adminMenuConfig';
import {
	buildPaletteEntries,
	highlightParts,
	scoreEntry
} from '$lib/components/admin/adminCommandPaletteEntries';

describe('buildPaletteEntries', () => {
	it('emits exactly one row per href across the real admin menu', () => {
		// The palette keys its result list by entry id; a duplicate key makes
		// Svelte throw each_key_duplicate while mounting and Cmd-K does nothing.
		const entries = buildPaletteEntries(buildAdminMenuGroups());
		const ids = entries.map((e) => e.id);
		expect(new Set(ids).size).toBe(ids.length);
		const hrefs = entries.map((e) => e.href);
		expect(new Set(hrefs).size).toBe(hrefs.length);
		expect(entries.length).toBeGreaterThan(20);
	});

	it('lets the parent row win over an Overview child that shares its href', () => {
		const entries = buildPaletteEntries(buildAdminMenuGroups());
		const clusters = entries.filter((e) => e.href === '/admin/clusters');
		expect(clusters).toHaveLength(1);
		expect(clusters[0].name).toBe('Clusters');
	});

	it('skips items without an href', () => {
		const entries = buildPaletteEntries([
			{
				label: 'G',
				items: [
					{ name: 'Parent', children: [{ name: 'Child', href: '/admin/child' }] },
					{ name: 'Leaf', href: '/admin/leaf' }
				]
			} as never
		]);
		expect(entries.map((e) => e.href)).toEqual(['/admin/child', '/admin/leaf']);
		expect(entries[0].group).toBe('G');
		expect(entries[0].parents).toEqual(['Parent']);
		expect(entries[1].parents).toEqual([]);
	});
});

describe('scoreEntry', () => {
	it('finds a page by the name of its href-less parent section', () => {
		// "Moderation" is a parent with no route of its own; typing it must
		// still surface /admin/moderation as the first result.
		const entries = buildPaletteEntries(buildAdminMenuGroups());
		const ranked = entries
			.map((e) => ({ e, s: scoreEntry(e, 'moderation') }))
			.filter((x) => x.s > 0)
			.sort((a, b) => b.s - a.s);
		expect(ranked.length).toBeGreaterThan(0);
		expect(ranked[0].e.href).toBe('/admin/moderation');
	});

	it('ranks an own-name prefix above a parent prefix above a substring', () => {
		const base = { id: '', href: '', group: 'G', parents: [] as string[] };
		const own = { ...base, name: 'Scrapers' };
		const parent = { ...base, name: 'Overview', parents: ['Scrapers'] };
		const sub = { ...base, name: 'Python scrapers' };
		const desc = { ...base, name: 'Jobs', description: 'scraper runs' };
		expect(scoreEntry(own, 'scr')).toBeGreaterThan(scoreEntry(parent, 'scr'));
		expect(scoreEntry(parent, 'scr')).toBeGreaterThan(scoreEntry(sub, 'scr'));
		expect(scoreEntry(sub, 'scr')).toBeGreaterThan(scoreEntry(desc, 'scr'));
		expect(scoreEntry(desc, 'nothing')).toBe(0);
	});
});

describe('highlightParts', () => {
	it('returns the whole text unmatched for an empty query', () => {
		expect(highlightParts('Scrapers', '  ')).toEqual([{ match: false, value: 'Scrapers' }]);
	});

	it('keeps repeated matches as separate positional parts', () => {
		// "Live LLM activity" matched on "l" yields two identical {L,true}
		// parts — a content-derived key would collide, so callers key by index.
		const parts = highlightParts('Live LLM activity', 'l');
		const matched = parts.filter((p) => p.match).map((p) => p.value);
		expect(matched).toEqual(['L', 'L', 'L']);
		expect(parts.map((p) => p.value).join('')).toBe('Live LLM activity');
	});

	it('escapes regex metacharacters in the query', () => {
		expect(highlightParts('a+b', '+')).toEqual([
			{ match: false, value: 'a' },
			{ match: true, value: '+' },
			{ match: false, value: 'b' }
		]);
	});
});
