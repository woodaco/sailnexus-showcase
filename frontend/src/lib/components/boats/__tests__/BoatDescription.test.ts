import { describe, expect, it } from 'vitest';

function toParagraphs(value: string | null | undefined): string[] {
	if (!value) return [];
	return value
		.split(/\n{2,}/)
		.map((p) => p.trim())
		.filter((p) => p.length > 0);
}

describe('BoatDescription paragraph splitter', () => {
	it('returns empty array for null', () => {
		expect(toParagraphs(null)).toEqual([]);
	});

	it('returns empty array for undefined', () => {
		expect(toParagraphs(undefined)).toEqual([]);
	});

	it('returns empty array for empty string', () => {
		expect(toParagraphs('')).toEqual([]);
	});

	it('returns empty array for whitespace-only input', () => {
		expect(toParagraphs('   \n\n   ')).toEqual([]);
	});

	it('returns single paragraph for non-split text', () => {
		expect(toParagraphs('A tight polished marketing description.')).toEqual([
			'A tight polished marketing description.',
		]);
	});

	it('splits on double newline into two paragraphs', () => {
		const input = 'First paragraph describes the hull.\n\nSecond describes the rig.';
		expect(toParagraphs(input)).toEqual([
			'First paragraph describes the hull.',
			'Second describes the rig.',
		]);
	});

	it('collapses three or more consecutive newlines into one break', () => {
		const input = 'Para one.\n\n\n\nPara two.';
		expect(toParagraphs(input)).toEqual(['Para one.', 'Para two.']);
	});

	it('trims leading and trailing whitespace on each paragraph', () => {
		const input = '  leading space  \n\n  trailing  ';
		expect(toParagraphs(input)).toEqual(['leading space', 'trailing']);
	});

	it('drops paragraphs that are blank after trim', () => {
		const input = 'Good content.\n\n   \n\nMore content.';
		expect(toParagraphs(input)).toEqual(['Good content.', 'More content.']);
	});

	it('handles a realistic LLM-generated description', () => {
		const input =
			"Classic blue-water cruiser with teak trim throughout and a wide, stable hull.\n\n" +
			"Rig updated 2018. Electronics include chartplotter, radar, AIS transceiver.\n\n" +
			"Life raft, EPIRB, and full set of safety equipment included in sale.";
		const paras = toParagraphs(input);
		expect(paras.length).toBe(3);
		expect(paras[0]).toContain('teak trim');
		expect(paras[2]).toContain('EPIRB');
	});

	it('preserves single newlines within a paragraph', () => {
		const input = 'First line.\nStill first paragraph.\n\nSecond paragraph.';
		const paras = toParagraphs(input);
		expect(paras.length).toBe(2);
		expect(paras[0]).toBe('First line.\nStill first paragraph.');
	});
});
