import { describe, it, expect } from 'vitest';
import {
	FILTER_DEFAULTS,
	isRangeModified,
	createInitialFilterState,
	toListingSearchRequest,
	toBoatModelCriteria,
	toSpecsSearchRequest
} from '../filterService';
import type { FilterState } from '../../stores/filterStore.svelte';

describe('filterService', () => {
	describe('FILTER_DEFAULTS', () => {
		it('exposes the canonical range tuples', () => {
			expect(FILTER_DEFAULTS.priceRange).toEqual([0, 5000000]);
			expect(FILTER_DEFAULTS.lengthRange).toEqual([20, 80]);
			expect(FILTER_DEFAULTS.engineHoursRange).toEqual([0, 10000]);
			expect(FILTER_DEFAULTS.draftRange).toEqual([0, 15]);
			expect(FILTER_DEFAULTS.beamRange).toEqual([0, 30]);
		});

		it('yearRange upper bound tracks the current year', () => {
			expect(FILTER_DEFAULTS.yearRange[1]).toBe(new Date().getFullYear());
			expect(FILTER_DEFAULTS.yearRange[0]).toBe(1960);
		});
	});

	describe('isRangeModified', () => {
		it('returns false when range is undefined', () => {
			expect(isRangeModified(undefined, [0, 100])).toBe(false);
		});

		it('returns false when range matches default exactly', () => {
			expect(isRangeModified([0, 100], [0, 100])).toBe(false);
		});

		it('returns true when only lower bound differs', () => {
			expect(isRangeModified([5, 100], [0, 100])).toBe(true);
		});

		it('returns true when only upper bound differs', () => {
			expect(isRangeModified([0, 90], [0, 100])).toBe(true);
		});

		it('returns true when both bounds differ', () => {
			expect(isRangeModified([5, 90], [0, 100])).toBe(true);
		});
	});

	describe('createInitialFilterState', () => {
		it('defaults mode to listings', () => {
			expect(createInitialFilterState().mode).toBe('listings');
		});

		it('listings mode sorts by updated desc', () => {
			const s = createInitialFilterState('listings');
			expect(s.sortBy).toBe('updated');
			expect(s.sortDirection).toBe('desc');
		});

		it('specs mode sorts by name desc', () => {
			const s = createInitialFilterState('specifications');
			expect(s.sortBy).toBe('name');
		});

		it('all range fields are independent copies (not shared refs)', () => {
			const a = createInitialFilterState();
			const b = createInitialFilterState();
			a.priceRange[0] = 999;
			expect(b.priceRange[0]).toBe(0); // mutating a must not leak into b
		});

		it('arrays start empty', () => {
			const s = createInitialFilterState();
			expect(s.make).toEqual([]);
			expect(s.hullMaterial).toEqual([]);
			expect(s.sources).toEqual([]);
		});

		it('paging defaults to page=1, pageSize=20', () => {
			const s = createInitialFilterState();
			expect(s.page).toBe(1);
			expect(s.pageSize).toBe(20);
		});

		it('boolean toggles default to false; nullable enums to null', () => {
			const s = createInitialFilterState();
			expect(s.dealsOnly).toBe(false);
			expect(s.blueWater).toBe(false);
			expect(s.recentlyReduced).toBe(false);
			expect(s.hasImages).toBeNull();
			expect(s.minDealScore).toBeNull();
		});
	});

	describe('toListingSearchRequest — minimal payload from default state', () => {
		const defaultState = (): FilterState => createInitialFilterState();

		it('emits only paging + sort fields', () => {
			const req = toListingSearchRequest(defaultState());
			expect(req).toEqual({
				page: 1,
				pageSize: 20,
				sortBy: 'updated',
				sortDirection: 'desc'
			});
		});

		it('does not emit query when search is empty', () => {
			const req = toListingSearchRequest(defaultState());
			expect(req.query).toBeUndefined();
		});

		it('does not emit minPrice/maxPrice when priceRange is default', () => {
			const req = toListingSearchRequest(defaultState());
			expect(req.minPrice).toBeUndefined();
			expect(req.maxPrice).toBeUndefined();
		});

		it('does not emit any range fields when ranges are default', () => {
			const req = toListingSearchRequest(defaultState()) as Record<string, unknown>;
			for (const k of [
				'minPrice', 'maxPrice', 'minLength', 'maxLength',
				'minYear', 'maxYear', 'minEngineHours', 'maxEngineHours',
				'minEngineHP', 'maxEngineHP', 'minDisplacement', 'maxDisplacement',
				'minDraft', 'maxDraft', 'minBeam', 'maxBeam'
			]) {
				expect(req[k]).toBeUndefined();
			}
		});
	});

	describe('toListingSearchRequest — modifications surface', () => {
		it('search → request.query', () => {
			const s = createInitialFilterState();
			s.search = 'sloop';
			expect(toListingSearchRequest(s).query).toBe('sloop');
		});

		it('non-empty makes → request.makes', () => {
			const s = createInitialFilterState();
			s.make = ['Catalina', 'Beneteau'];
			expect(toListingSearchRequest(s).makes).toEqual(['Catalina', 'Beneteau']);
		});

		it('priceRange [0, 100k] → only maxPrice (lower bound is the default 0)', () => {
			const s = createInitialFilterState();
			s.priceRange = [0, 100000];
			const req = toListingSearchRequest(s);
			expect(req.minPrice).toBeUndefined();
			expect(req.maxPrice).toBe(100000);
		});

		it('priceRange [50k, 5M] → only minPrice (upper bound is the default cap)', () => {
			const s = createInitialFilterState();
			s.priceRange = [50000, FILTER_DEFAULTS.priceRange[1]];
			const req = toListingSearchRequest(s);
			expect(req.minPrice).toBe(50000);
			expect(req.maxPrice).toBeUndefined();
		});

		it('priceRange [50k, 100k] → both minPrice and maxPrice', () => {
			const s = createInitialFilterState();
			s.priceRange = [50000, 100000];
			const req = toListingSearchRequest(s);
			expect(req.minPrice).toBe(50000);
			expect(req.maxPrice).toBe(100000);
		});

		it('lat/lon set → request.latitude + request.longitude (and maxDistance when present)', () => {
			const s = createInitialFilterState();
			s.latitude = 37.7;
			s.longitude = -122.4;
			s.maxDistance = 50;
			const req = toListingSearchRequest(s);
			expect(req.latitude).toBe(37.7);
			expect(req.longitude).toBe(-122.4);
			expect(req.maxDistance).toBe(50);
		});

		it('partial bounding box (3 of 4 fields) → no bounding box emitted', () => {
			const s = createInitialFilterState();
			s.northLat = 40;
			s.southLat = 35;
			s.eastLon = -120;
			// westLon left null
			const req = toListingSearchRequest(s) as Record<string, unknown>;
			expect(req.northLat).toBeUndefined();
			expect(req.southLat).toBeUndefined();
		});

		it('full bounding box → all four edges emitted', () => {
			const s = createInitialFilterState();
			s.northLat = 40;
			s.southLat = 35;
			s.eastLon = -120;
			s.westLon = -125;
			const req = toListingSearchRequest(s);
			expect(req.northLat).toBe(40);
			expect(req.southLat).toBe(35);
			expect(req.eastLon).toBe(-120);
			expect(req.westLon).toBe(-125);
		});

		it('feature flags map through (dealsOnly, blueWater, recentlyReduced)', () => {
			const s = createInitialFilterState();
			s.dealsOnly = true;
			s.blueWater = true;
			s.recentlyReduced = true;
			const req = toListingSearchRequest(s);
			expect(req.dealsOnly).toBe(true);
			expect(req.bluewaterOnly).toBe(true);
			expect(req.recentlyReduced).toBe(true);
		});
	});

	describe('toBoatModelCriteria', () => {
		it('default state emits only sort fields', () => {
			const c = toBoatModelCriteria(createInitialFilterState('specifications'));
			expect(c).toEqual({ sortBy: 'name', sortDirection: 'desc' });
		});

		it('search + makes + designers surface', () => {
			const s = createInitialFilterState('specifications');
			s.search = 'cruiser';
			s.make = ['Tartan'];
			s.designer = ['Sparkman & Stephens'];
			const c = toBoatModelCriteria(s);
			expect(c.query).toBe('cruiser');
			expect(c.makes).toEqual(['Tartan']);
			expect(c.designers).toEqual(['Sparkman & Stephens']);
		});
	});

	describe('toSpecsSearchRequest', () => {
		it('default state returns a non-null search request', () => {
			const r = toSpecsSearchRequest(createInitialFilterState('specifications'));
			expect(r).toBeDefined();
			// Whatever the precise shape, page+pageSize+sort are always there
			expect(r.page).toBe(1);
			expect(r.pageSize).toBe(20);
		});
	});
});
