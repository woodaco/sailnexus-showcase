import {
	parseListingSearchCriteria,
	parseModelSearchCriteria,
	listingRequestToFilterState,
	boatModelCriteriaToFilterState,
	listingRequestToUrlParams,
	boatModelCriteriaToUrlParams
} from '../savedSearchConversion';
import { URL_FILTER_DEFAULTS } from '../urlFilterSync';
import type { BoatListingSearchRequest, BoatModelSearchCriteria } from '../../types/boat';

/**
 * savedSearchConversion is the round-trip every saved-search consumer (save modal,
 * sidebar, dashboard, alerts page) is required to go through, and its own docstring
 * promises that "every filter field is preserved end-to-end".
 *
 * NOTE (documented finding, pinned NOT endorsed): that promise is not kept.
 * `listingRequestToFilterState` never reads `city`, `state`, `country` or `features`
 * (FilterState has no home for them), and `boatModelCriteriaToFilterState` never reads
 * `maxCapsizeRatio`. A user who saves "Florida, with a survey, capsize ratio under 1.8"
 * and reloads the search silently gets a broader result set. The tests below pin the
 * CURRENT drop set exactly, so adding the mapping makes them fail loudly rather than
 * silently — update them when the mapping lands, do not delete them.
 */

// Helpers

const DEFAULT_PRICE = URL_FILTER_DEFAULTS.priceRange;
const DEFAULT_LENGTH = URL_FILTER_DEFAULTS.lengthRange;
const DEFAULT_YEAR = URL_FILTER_DEFAULTS.yearRange;

/** A BoatListingSearchRequest with EVERY key of the interface set to a non-default value. */
function fullListingRequest(): Required<BoatListingSearchRequest> {
	return {
		query: 'sparkman',
		model: 'Oceanis 41',
		minPrice: 1000,
		maxPrice: 250000,
		minLength: 30,
		maxLength: 45,
		minYear: 1990,
		maxYear: 2010,
		city: 'Miami',
		state: 'FL',
		country: 'USA',
		sortBy: 'price',
		sortDirection: 'asc',
		page: 2,
		pageSize: 50,
		makes: ['Catalina'],
		features: [{ name: 'Windvane', required: true }],
		rigTypes: ['Sloop'],
		hullMaterials: ['Fiberglass'],
		maxDistance: 100,
		latitude: 25.7617,
		longitude: -80.1918,
		northLat: 26,
		southLat: 25,
		eastLon: -79,
		westLon: -81,
		bluewaterOnly: true,
		minBluewaterRating: 30,
		minEngineHours: 10,
		maxEngineHours: 500,
		minEngineHP: 10,
		maxEngineHP: 100,
		minBerths: 6,
		minCabins: 2,
		minHeads: 1,
		sellerTypes: ['Broker'],
		keelTypes: ['Fin'],
		fuelTypes: ['Diesel'],
		minDisplacement: 5000,
		maxDisplacement: 20000,
		minDraft: 3,
		maxDraft: 6,
		minBeam: 10,
		maxBeam: 14,
		minFuelCapacity: 20,
		maxFuelCapacity: 80,
		minWaterCapacity: 30,
		maxWaterCapacity: 120,
		designers: ['Perry'],
		builders: ['Valiant'],
		categories: ['Cruiser'],
		conditions: ['Used'],
		dealsOnly: true,
		minDealScore: 70,
		minComfortRating: 25,
		maxComfortRating: 40,
		hasImages: true,
		recentlyReduced: true,
		daysOnMarket: 30,
		sources: ['YachtWorld']
	};
}

/** A BoatModelSearchCriteria with EVERY key of the interface set to a non-default value. */
function fullModelCriteria(): Required<BoatModelSearchCriteria> {
	return {
		query: 'valiant',
		makes: ['Valiant'],
		model: '40',
		designers: ['Perry'],
		builders: ['Valiant Yachts'],
		hullTypes: ['Monohull'],
		rigTypes: ['Cutter'],
		keelTypes: ['Fin'],
		categories: ['Bluewater Cruiser'],
		minLength: 38,
		maxLength: 42,
		minYear: 1975,
		maxYear: 2005,
		minDisplacement: 20000,
		maxDisplacement: 30000,
		minDraft: 5,
		maxDraft: 7,
		minBeam: 11,
		maxBeam: 13,
		minComfortRatio: 33,
		maxCapsizeRatio: 1.8,
		blueWaterCapable: true,
		minBerths: 6,
		minCabins: 2,
		sortBy: 'length',
		sortDirection: 'desc'
	};
}

/**
 * Which keys of `source` have NO observable effect on the produced filter state when
 * set on their own? That is the drop set the module's docstring promises is empty.
 */
function findDroppedKeys<T extends object>(
	source: T,
	convert: (input: T) => Record<string, unknown>,
	baseline: Record<string, unknown>
): string[] {
	const dropped: string[] = [];
	for (const key of Object.keys(source)) {
		const single = { [key]: (source as Record<string, unknown>)[key] } as T;
		if (JSON.stringify(convert(single)) === JSON.stringify(baseline)) {
			dropped.push(key);
		}
	}
	return dropped.sort();
}

// parseListingSearchCriteria

describe('parseListingSearchCriteria', () => {
	it('parses a valid JSON object into the typed request', () => {
		expect(parseListingSearchCriteria('{"minPrice":5}')).toEqual({ minPrice: 5 });
	});

	it('parses a fully populated saved criteria string without loss', () => {
		const req = fullListingRequest();
		expect(parseListingSearchCriteria(JSON.stringify(req))).toEqual(req);
	});

	it('returns {} for malformed JSON', () => {
		expect(parseListingSearchCriteria('{not json')).toEqual({});
	});

	it('returns {} for an empty string', () => {
		expect(parseListingSearchCriteria('')).toEqual({});
	});

	it('returns {} for null', () => {
		expect(parseListingSearchCriteria(null)).toEqual({});
	});

	it('returns {} for undefined', () => {
		expect(parseListingSearchCriteria(undefined)).toEqual({});
	});

	it('returns {} for a bare JSON literal that is falsy', () => {
		// '0' and 'null' parse successfully to falsy scalars — the guard is on the raw
		// string, not the parsed value, so JSON.parse still runs here.
		expect(parseListingSearchCriteria('null')).toBeNull();
		expect(parseListingSearchCriteria('0')).toBe(0);
	});

	it('does not throw on a truncated array payload', () => {
		expect(parseListingSearchCriteria('{"makes":["Catalina"')).toEqual({});
	});

	it('preserves unicode values verbatim', () => {
		expect(parseListingSearchCriteria('{"query":"Bénéteau ⛵"}')).toEqual({
			query: 'Bénéteau ⛵'
		});
	});
});

// parseModelSearchCriteria

describe('parseModelSearchCriteria', () => {
	it('parses a valid JSON object into the typed criteria', () => {
		expect(parseModelSearchCriteria('{"minLength":30}')).toEqual({ minLength: 30 });
	});

	it('parses a fully populated saved criteria string without loss', () => {
		const criteria = fullModelCriteria();
		expect(parseModelSearchCriteria(JSON.stringify(criteria))).toEqual(criteria);
	});

	it('returns {} for malformed JSON', () => {
		expect(parseModelSearchCriteria('{not json')).toEqual({});
	});

	it('returns {} for an empty string', () => {
		expect(parseModelSearchCriteria('')).toEqual({});
	});

	it('returns {} for null', () => {
		expect(parseModelSearchCriteria(null)).toEqual({});
	});

	it('returns {} for undefined', () => {
		expect(parseModelSearchCriteria(undefined)).toEqual({});
	});
});

// listingRequestToFilterState — field preservation

describe('listingRequestToFilterState field preservation', () => {
	it('maps every mapped field of a fully populated request to its exact filter-state value', () => {
		const state = listingRequestToFilterState(fullListingRequest());

		expect(state).toEqual({
			mode: 'listings',
			search: 'sparkman',
			model: 'Oceanis 41',
			make: ['Catalina'],
			hullMaterial: ['Fiberglass'],
			rigType: ['Sloop'],
			keelType: ['Fin'],
			fuelType: ['Diesel'],
			category: ['Cruiser'],
			designer: ['Perry'],
			builder: ['Valiant'],
			sellerType: ['Broker'],
			condition: ['Used'],
			sources: ['YachtWorld'],
			priceRange: [1000, 250000],
			lengthRange: [30, 45],
			yearRange: [1990, 2010],
			engineHoursRange: [10, 500],
			engineHPRange: [10, 100],
			displacementRange: [5000, 20000],
			draftRange: [3, 6],
			beamRange: [10, 14],
			fuelCapacityRange: [20, 80],
			waterCapacityRange: [30, 120],
			blueWater: true,
			minBlueWaterRating: 30,
			minComfortRating: 25,
			maxComfortRating: 40,
			dealsOnly: true,
			minDealScore: 70,
			recentlyReduced: true,
			hasImages: true,
			daysOnMarket: 30,
			minBerths: 6,
			minCabins: 2,
			minHeads: 1,
			latitude: 25.7617,
			longitude: -80.1918,
			maxDistance: 100,
			northLat: 26,
			southLat: 25,
			eastLon: -79,
			westLon: -81,
			sortBy: 'price',
			sortDirection: 'asc'
		});
	});

	it('drops exactly city, country, features, page, pageSize and state — and nothing else', () => {
		// PINNED FINDING: city/state/country/features are genuine losses the module's own
		// docstring says must not happen (FilterState has no field for them at all), while
		// page/pageSize are intentionally not part of the filter state. If the mapping is
		// fixed this assertion SHOULD fail — shrink the list, do not weaken the test.
		const dropped = findDroppedKeys(
			fullListingRequest(),
			(req) => listingRequestToFilterState(req) as Record<string, unknown>,
			{ mode: 'listings' }
		);

		expect(dropped).toEqual(['city', 'country', 'features', 'page', 'pageSize', 'state']);
	});

	it('never emits a hullType — BoatListingSearchRequest has no hullTypes field at all', () => {
		const state = listingRequestToFilterState(fullListingRequest());
		expect(state.hullType).toBeUndefined();
	});

	it('returns exactly {mode:"listings"} for null', () => {
		expect(listingRequestToFilterState(null)).toEqual({ mode: 'listings' });
	});

	it('returns exactly {mode:"listings"} for undefined', () => {
		expect(listingRequestToFilterState(undefined)).toEqual({ mode: 'listings' });
	});

	it('returns exactly {mode:"listings"} for an empty request', () => {
		expect(listingRequestToFilterState({})).toEqual({ mode: 'listings' });
	});
});

// listingRequestToFilterState — range bound handling

describe('listingRequestToFilterState range bounds', () => {
	it('treats a zero lower price bound as present, not falsy', () => {
		// `!= null`, not truthiness — a "$0 and up" saved search must survive.
		expect(listingRequestToFilterState({ minPrice: 0 }).priceRange).toEqual([
			0,
			DEFAULT_PRICE[1]
		]);
	});

	it('fills the lower price bound from the default when only maxPrice is given', () => {
		expect(listingRequestToFilterState({ maxPrice: 250000 }).priceRange).toEqual([
			DEFAULT_PRICE[0],
			250000
		]);
	});

	it('leaves priceRange undefined when neither bound is given', () => {
		expect(listingRequestToFilterState({ query: 'x' }).priceRange).toBeUndefined();
	});

	it('treats a zero upper price bound as present', () => {
		expect(listingRequestToFilterState({ maxPrice: 0 }).priceRange).toEqual([
			DEFAULT_PRICE[0],
			0
		]);
	});

	it('fills the missing bound from the default for lengthRange', () => {
		expect(listingRequestToFilterState({ minLength: 30 }).lengthRange).toEqual([
			30,
			DEFAULT_LENGTH[1]
		]);
		expect(listingRequestToFilterState({ maxLength: 45 }).lengthRange).toEqual([
			DEFAULT_LENGTH[0],
			45
		]);
	});

	it('fills the missing bound from the default for yearRange', () => {
		expect(listingRequestToFilterState({ minYear: 1990 }).yearRange).toEqual([
			1990,
			DEFAULT_YEAR[1]
		]);
		expect(listingRequestToFilterState({ maxYear: 2010 }).yearRange).toEqual([
			DEFAULT_YEAR[0],
			2010
		]);
	});

	it('preserves negative bounds verbatim rather than coercing them', () => {
		expect(listingRequestToFilterState({ minPrice: -5 }).priceRange).toEqual([
			-5,
			DEFAULT_PRICE[1]
		]);
	});
});

// listingRequestToFilterState — falsy handling

describe('listingRequestToFilterState falsy flag handling', () => {
	it('preserves an explicit hasImages:false (guarded with != null)', () => {
		expect(listingRequestToFilterState({ hasImages: false }).hasImages).toBe(false);
	});

	it('preserves hasImages:true', () => {
		expect(listingRequestToFilterState({ hasImages: true }).hasImages).toBe(true);
	});

	it('drops dealsOnly:false because the guard is truthiness, not != null', () => {
		// PINNED INCONSISTENCY: hasImages round-trips a false, these three do not.
		expect(listingRequestToFilterState({ dealsOnly: false }).dealsOnly).toBeUndefined();
	});

	it('drops recentlyReduced:false because the guard is truthiness', () => {
		expect(
			listingRequestToFilterState({ recentlyReduced: false }).recentlyReduced
		).toBeUndefined();
	});

	it('drops bluewaterOnly:false because the guard is truthiness', () => {
		expect(listingRequestToFilterState({ bluewaterOnly: false }).blueWater).toBeUndefined();
	});

	it('maps bluewaterOnly:true to blueWater:true (renamed field)', () => {
		expect(listingRequestToFilterState({ bluewaterOnly: true }).blueWater).toBe(true);
	});

	it('drops an empty query string', () => {
		expect(listingRequestToFilterState({ query: '' }).search).toBeUndefined();
	});

	it('keeps a zero-valued numeric flag that is guarded with != null', () => {
		expect(listingRequestToFilterState({ minDealScore: 0 }).minDealScore).toBe(0);
		expect(listingRequestToFilterState({ daysOnMarket: 0 }).daysOnMarket).toBe(0);
		expect(listingRequestToFilterState({ minBerths: 0 }).minBerths).toBe(0);
		expect(listingRequestToFilterState({ latitude: 0 }).latitude).toBe(0);
		expect(listingRequestToFilterState({ longitude: 0 }).longitude).toBe(0);
	});
});

// listingRequestToFilterState — empty arrays

describe('listingRequestToFilterState empty arrays', () => {
	it('treats an empty makes array as absent', () => {
		expect(listingRequestToFilterState({ makes: [] }).make).toBeUndefined();
	});

	it('treats every empty multi-select array as absent', () => {
		const state = listingRequestToFilterState({
			makes: [],
			hullMaterials: [],
			rigTypes: [],
			keelTypes: [],
			fuelTypes: [],
			categories: [],
			designers: [],
			builders: [],
			sellerTypes: [],
			conditions: [],
			sources: []
		});

		expect(state).toEqual({ mode: 'listings' });
	});

	it('keeps a single-element array as an array', () => {
		expect(listingRequestToFilterState({ makes: ['Catalina'] }).make).toEqual(['Catalina']);
	});
});

// boatModelCriteriaToFilterState

describe('boatModelCriteriaToFilterState', () => {
	it('maps every mapped field of a fully populated criteria to its exact value', () => {
		const state = boatModelCriteriaToFilterState(fullModelCriteria());

		expect(state).toEqual({
			mode: 'specifications',
			search: 'valiant',
			make: ['Valiant'],
			model: '40',
			hullType: ['Monohull'],
			rigType: ['Cutter'],
			keelType: ['Fin'],
			designer: ['Perry'],
			builder: ['Valiant Yachts'],
			category: ['Bluewater Cruiser'],
			lengthRange: [38, 42],
			yearRange: [1975, 2005],
			displacementRange: [20000, 30000],
			draftRange: [5, 7],
			beamRange: [11, 13],
			minComfortRating: 33,
			blueWater: true,
			minBerths: 6,
			minCabins: 2,
			sortBy: 'length',
			sortDirection: 'desc'
		});
	});

	it('drops exactly maxCapsizeRatio — and nothing else', () => {
		// PINNED FINDING: a saved spec search filtered to "capsize ratio at most 1.8"
		// silently reloads without that constraint.
		const dropped = findDroppedKeys(
			fullModelCriteria(),
			(criteria) => boatModelCriteriaToFilterState(criteria) as Record<string, unknown>,
			{ mode: 'specifications' }
		);

		expect(dropped).toEqual(['maxCapsizeRatio']);
	});

	it('returns exactly {mode:"specifications"} for a criteria carrying only maxCapsizeRatio', () => {
		expect(boatModelCriteriaToFilterState({ maxCapsizeRatio: 1.8 })).toEqual({
			mode: 'specifications'
		});
	});

	it('returns exactly {mode:"specifications"} for undefined', () => {
		expect(boatModelCriteriaToFilterState(undefined)).toEqual({ mode: 'specifications' });
	});

	it('returns exactly {mode:"specifications"} for null', () => {
		expect(boatModelCriteriaToFilterState(null)).toEqual({ mode: 'specifications' });
	});

	it('returns exactly {mode:"specifications"} for an empty criteria', () => {
		expect(boatModelCriteriaToFilterState({})).toEqual({ mode: 'specifications' });
	});

	it('maps minComfortRatio onto minComfortRating (renamed field)', () => {
		expect(boatModelCriteriaToFilterState({ minComfortRatio: 33 }).minComfortRating).toBe(33);
	});

	it('drops blueWaterCapable:false because the guard is truthiness', () => {
		expect(boatModelCriteriaToFilterState({ blueWaterCapable: false }).blueWater).toBeUndefined();
	});

	it('fills the missing bound from the default for lengthRange', () => {
		expect(boatModelCriteriaToFilterState({ minLength: 38 }).lengthRange).toEqual([
			38,
			DEFAULT_LENGTH[1]
		]);
		expect(boatModelCriteriaToFilterState({ maxLength: 42 }).lengthRange).toEqual([
			DEFAULT_LENGTH[0],
			42
		]);
	});

	it('treats empty multi-select arrays as absent', () => {
		expect(
			boatModelCriteriaToFilterState({
				makes: [],
				hullTypes: [],
				rigTypes: [],
				keelTypes: [],
				designers: [],
				builders: [],
				categories: []
			})
		).toEqual({ mode: 'specifications' });
	});

	it('always tags the state as specifications mode, never listings', () => {
		expect(boatModelCriteriaToFilterState(fullModelCriteria()).mode).toBe('specifications');
		expect(boatModelCriteriaToFilterState({}).mode).toBe('specifications');
		expect(boatModelCriteriaToFilterState(null).mode).toBe('specifications');
	});
});

// listingRequestToUrlParams

describe('listingRequestToUrlParams', () => {
	it('serializes makes and a length range to the exact golden query string', () => {
		const params = listingRequestToUrlParams({
			makes: ['Catalina', 'Beneteau'],
			minLength: 30,
			maxLength: 40
		});

		expect(params.toString()).toBe('make=Catalina%2CBeneteau&minLen=30&maxLen=40');
	});

	it('produces an empty query string for a null request (listings mode is the default)', () => {
		expect(listingRequestToUrlParams(null).toString()).toBe('');
		expect(listingRequestToUrlParams(undefined).toString()).toBe('');
		expect(listingRequestToUrlParams({}).toString()).toBe('');
	});

	it('serializes the boolean flags to the exact golden query string', () => {
		const params = listingRequestToUrlParams({
			bluewaterOnly: true,
			dealsOnly: true,
			recentlyReduced: true,
			hasImages: false
		});

		expect(params.toString()).toBe('bw=1&deals=1&reduced=1&img=0');
	});

	it('serializes geography with six-decimal fixed precision', () => {
		const params = listingRequestToUrlParams({
			latitude: 25.7617,
			longitude: -80.1918,
			maxDistance: 100
		});

		expect(params.toString()).toBe('lat=25.761700&lon=-80.191800&dist=100');
	});

	it('does not leak page or pageSize into the URL', () => {
		const params = listingRequestToUrlParams({ page: 3, pageSize: 50, query: 'perry' });

		expect(params.toString()).toBe('q=perry');
	});

	it('is deterministic — the same request always serializes identically', () => {
		const req: BoatListingSearchRequest = { makes: ['Catalina'], minPrice: 1000 };

		expect(listingRequestToUrlParams(req).toString()).toBe(
			listingRequestToUrlParams(req).toString()
		);
	});
});

// boatModelCriteriaToUrlParams

describe('boatModelCriteriaToUrlParams', () => {
	it('always emits the specifications mode marker', () => {
		expect(boatModelCriteriaToUrlParams(null).toString()).toBe('mode=specifications');
		expect(boatModelCriteriaToUrlParams({}).toString()).toBe('mode=specifications');
	});

	it('serializes makes plus a hull type to the exact golden query string', () => {
		const params = boatModelCriteriaToUrlParams({
			makes: ['Valiant'],
			hullTypes: ['Monohull'],
			blueWaterCapable: true
		});

		expect(params.toString()).toBe('mode=specifications&make=Valiant&hType=Monohull&bw=1');
	});

	it('omits the dropped maxCapsizeRatio from the URL entirely', () => {
		// The same pinned loss, observed at the URL boundary the alerts page navigates to.
		const params = boatModelCriteriaToUrlParams({ maxCapsizeRatio: 1.8 });

		expect(params.toString()).toBe('mode=specifications');
		expect(params.get('maxCS')).toBeNull();
	});
});
