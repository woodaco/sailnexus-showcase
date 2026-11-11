import { describe, it, expect } from 'vitest';
import {
	indexDreamMatchesByKey,
	buildDreamBoatEntries,
	type DreamBoatRawItem
} from '../dreamBoatService';
import type { JourneyEvent, JourneyBoatContext } from '../../types/journey';

function makeEvent(overrides: Partial<JourneyEvent> = {}): JourneyEvent {
	return {
		id: 'evt-1',
		type: 43, // DreamBoatListingMatched
		category: 1,
		timestamp: '2026-05-10T12:00:00Z',
		title: 'Match',
		metadata: {},
		icon: 'star',
		gradientFrom: '#fff',
		gradientTo: '#000',
		isMilestone: false,
		...overrides
	} as JourneyEvent;
}

function makeBoatCtx(overrides: Partial<JourneyBoatContext> = {}): JourneyBoatContext {
	return {
		boatListingId: 100,
		title: 'A nice boat',
		make: 'Catalina',
		model: '320',
		year: 2010,
		price: 50000,
		currency: 'USD',
		thumbnailUrl: 'https://x/img.jpg',
		...overrides
	};
}

function makeRaw(overrides: Partial<DreamBoatRawItem> = {}): DreamBoatRawItem {
	return {
		id: 1,
		boatId: 10,
		make: 'Catalina',
		model: '320',
		yearIntroduced: 2010,
		primaryImageUrl: 'thumb.jpg',
		dateAdded: '2026-01-01T00:00:00Z',
		...overrides
	};
}

describe('dreamBoatService', () => {
	describe('indexDreamMatchesByKey', () => {
		it('returns empty map for empty events', () => {
			expect(indexDreamMatchesByKey([]).size).toBe(0);
		});

		it('skips events whose type is not 43 (DreamBoatListingMatched)', () => {
			const events = [
				makeEvent({ type: 1, boat: makeBoatCtx() }), // FirstLogin
				makeEvent({ type: 12, boat: makeBoatCtx() }) // BoatViewed
			];
			expect(indexDreamMatchesByKey(events).size).toBe(0);
		});

		it('groups multiple matches under the same make+model key', () => {
			const events = [
				makeEvent({ id: 'a', boat: makeBoatCtx({ boatListingId: 1 }) }),
				makeEvent({ id: 'b', boat: makeBoatCtx({ boatListingId: 2 }) })
			];
			const idx = indexDreamMatchesByKey(events);
			expect(idx.size).toBe(1);
			const list = idx.get('catalina|320');
			expect(list).toHaveLength(2);
		});

		it('keys are case-insensitive on both make and model', () => {
			const events = [
				makeEvent({ id: 'a', boat: makeBoatCtx({ make: 'CATALINA', model: '320' }) }),
				makeEvent({ id: 'b', boat: makeBoatCtx({ make: 'catalina', model: '320' }) })
			];
			const idx = indexDreamMatchesByKey(events);
			expect(idx.size).toBe(1);
			expect(idx.get('catalina|320')).toHaveLength(2);
		});

		it('uses metadata.dreamMake / dreamModel when present, overriding boat.*', () => {
			const events = [
				makeEvent({
					boat: makeBoatCtx({ make: 'Catalina', model: '320' }),
					metadata: { dreamMake: 'Beneteau', dreamModel: '40' }
				})
			];
			const idx = indexDreamMatchesByKey(events);
			expect(idx.has('beneteau|40')).toBe(true);
			expect(idx.has('catalina|320')).toBe(false);
		});

		it('null model produces a key with empty model segment', () => {
			const events = [
				makeEvent({ boat: makeBoatCtx({ make: 'Pearson', model: null }) })
			];
			const idx = indexDreamMatchesByKey(events);
			expect(idx.has('pearson|')).toBe(true);
		});

		it('drops events with no boat context entirely', () => {
			const events = [makeEvent({ boat: null })];
			const idx = indexDreamMatchesByKey(events);
			// Key is created (with empty make/model) but no list entry pushed.
			const list = idx.get('|');
			expect(list).toEqual([]);
		});

		it('match-list entry preserves price/currency/location/timestamp', () => {
			const events = [
				makeEvent({
					timestamp: '2026-04-01T00:00:00Z',
					boat: makeBoatCtx({ price: 75000, currency: 'EUR', thumbnailUrl: 'a.jpg' }),
					location: { displayName: 'Annapolis, MD' }
				})
			];
			const list = indexDreamMatchesByKey(events).get('catalina|320');
			expect(list).toEqual([
				{
					boatListingId: 100,
					title: 'A nice boat',
					price: 75000,
					currency: 'EUR',
					thumbnailUrl: 'a.jpg',
					location: 'Annapolis, MD',
					listedAt: '2026-04-01T00:00:00Z'
				}
			]);
		});

		it('null fields on boat default through to null in the entry', () => {
			const events = [
				makeEvent({
					boat: makeBoatCtx({ price: null, currency: null, thumbnailUrl: null, title: null })
				})
			];
			const list = indexDreamMatchesByKey(events).get('catalina|320')!;
			expect(list[0].title).toBe('New listing'); // fallback
			expect(list[0].price).toBeNull();
			expect(list[0].currency).toBeNull();
			expect(list[0].thumbnailUrl).toBeNull();
		});
	});

	describe('buildDreamBoatEntries', () => {
		it('returns [] for empty raw items', () => {
			expect(buildDreamBoatEntries([], new Map())).toEqual([]);
		});

		it('maps raw items to entries with default fields', () => {
			const entries = buildDreamBoatEntries([makeRaw()], new Map());
			expect(entries).toHaveLength(1);
			expect(entries[0]).toMatchObject({
				id: 1,
				userFavoriteBoatId: 1,
				boatId: 10,
				make: 'Catalina',
				model: '320',
				year: 2010,
				thumbnailUrl: 'thumb.jpg',
				alertEnabled: true,
				createdAt: '2026-01-01T00:00:00Z'
			});
		});

		it('attaches matches by case-insensitive make+model lookup', () => {
			const idx = new Map([
				[
					'catalina|320',
					[
						{ boatListingId: 1, title: 't', price: 1, currency: 'USD', thumbnailUrl: null, location: null, listedAt: '2026' }
					]
				]
			]);
			const entries = buildDreamBoatEntries([makeRaw({ make: 'CATALINA', model: '320' })], idx);
			expect(entries[0].recentMatches).toHaveLength(1);
		});

		it('caps recentMatches at 3', () => {
			const fakeMatches = Array.from({ length: 7 }, (_, i) => ({
				boatListingId: i,
				title: 't',
				price: 1,
				currency: 'USD',
				thumbnailUrl: null,
				location: null,
				listedAt: '2026'
			}));
			const idx = new Map([['catalina|320', fakeMatches]]);
			const entries = buildDreamBoatEntries([makeRaw()], idx);
			expect(entries[0].recentMatches).toHaveLength(3);
		});

		it('returns empty match list when no match index entry exists', () => {
			const entries = buildDreamBoatEntries([makeRaw()], new Map());
			expect(entries[0].recentMatches).toEqual([]);
		});

		it('handles missing boat fields with null/empty defaults', () => {
			const entries = buildDreamBoatEntries(
				[
					{
						id: 5,
						boatId: 50,
						dateAdded: '2026-02-01T00:00:00Z'
					}
				],
				new Map()
			);
			expect(entries[0].make).toBe('');
			expect(entries[0].model).toBeNull();
			expect(entries[0].year).toBeNull();
			expect(entries[0].thumbnailUrl).toBeNull();
		});
	});
});
