import {
	filtersToUrlParams,
	urlParamsToFilters,
	getFilterDescription,
	URL_FILTER_DEFAULTS,
	type FilterChip,
} from '../urlFilterSync';
import type { FilterState } from '../../stores/filterStore.svelte';

// Helpers

const currentYear = new Date().getFullYear();

/** Shorthand to build URLSearchParams from a plain object */
function sp(obj: Record<string, string>): URLSearchParams {
	return new URLSearchParams(obj);
}

// filtersToUrlParams

describe('filtersToUrlParams', () => {
	// Empty / default state

	it('returns empty params for an empty state', () => {
		const params = filtersToUrlParams({});
		expect(params.toString()).toBe('');
	});

	it('omits mode when it is the default "listings"', () => {
		const params = filtersToUrlParams({ mode: 'listings' });
		expect(params.has('mode')).toBe(false);
	});

	it('includes mode when set to "specifications"', () => {
		const params = filtersToUrlParams({ mode: 'specifications' });
		expect(params.get('mode')).toBe('specifications');
	});

	// Search

	it('serialises a search query', () => {
		const params = filtersToUrlParams({ search: 'catalina 30' });
		expect(params.get('q')).toBe('catalina 30');
	});

	it('omits search when empty string', () => {
		const params = filtersToUrlParams({ search: '' });
		expect(params.has('q')).toBe(false);
	});

	// Arrays (comma-separated)

	it('serialises single-value make', () => {
		const params = filtersToUrlParams({ make: ['Beneteau'] });
		expect(params.get('make')).toBe('Beneteau');
	});

	it('serialises multi-value make', () => {
		const params = filtersToUrlParams({ make: ['Beneteau', 'Catalina', 'Hunter'] });
		expect(params.get('make')).toBe('Beneteau,Catalina,Hunter');
	});

	it('omits make when array is empty', () => {
		const params = filtersToUrlParams({ make: [] });
		expect(params.has('make')).toBe(false);
	});

	it('serialises model as simple string', () => {
		const params = filtersToUrlParams({ model: 'Oceanis 40' });
		expect(params.get('model')).toBe('Oceanis 40');
	});

	it('omits model when empty', () => {
		const params = filtersToUrlParams({ model: '' });
		expect(params.has('model')).toBe(false);
	});

	it('serialises hullMaterial array', () => {
		const params = filtersToUrlParams({ hullMaterial: ['Fiberglass', 'Aluminum'] });
		expect(params.get('hull')).toBe('Fiberglass,Aluminum');
	});

	it('serialises rigType array', () => {
		const params = filtersToUrlParams({ rigType: ['Sloop'] });
		expect(params.get('rig')).toBe('Sloop');
	});

	it('serialises keelType array', () => {
		const params = filtersToUrlParams({ keelType: ['Fin', 'Full'] });
		expect(params.get('keel')).toBe('Fin,Full');
	});

	it('serialises category array', () => {
		const params = filtersToUrlParams({ category: ['Cruiser'] });
		expect(params.get('cat')).toBe('Cruiser');
	});

	it('serialises designer array', () => {
		const params = filtersToUrlParams({ designer: ['Bob Perry'] });
		expect(params.get('design')).toBe('Bob Perry');
	});

	it('serialises builder array', () => {
		const params = filtersToUrlParams({ builder: ['Hallberg-Rassy'] });
		expect(params.get('build')).toBe('Hallberg-Rassy');
	});

	it('serialises condition array', () => {
		const params = filtersToUrlParams({ condition: ['Used', 'Refurbished'] });
		expect(params.get('cond')).toBe('Used,Refurbished');
	});

	it('serialises sellerType array', () => {
		const params = filtersToUrlParams({ sellerType: ['Dealer'] });
		expect(params.get('seller')).toBe('Dealer');
	});

	it('serialises sources array', () => {
		const params = filtersToUrlParams({ sources: ['YachtWorld', 'BoatTrader'] });
		expect(params.get('src')).toBe('YachtWorld,BoatTrader');
	});

	it('serialises fuelType array', () => {
		const params = filtersToUrlParams({ fuelType: ['Diesel'] });
		expect(params.get('fuel')).toBe('Diesel');
	});

	it('serialises hullType array', () => {
		const params = filtersToUrlParams({ hullType: ['Monohull'] });
		expect(params.get('hType')).toBe('Monohull');
	});

	it('serialises buildQuality array', () => {
		const params = filtersToUrlParams({ buildQuality: ['Premium'] });
		expect(params.get('bq')).toBe('Premium');
	});

	it('serialises ceCategory array', () => {
		const params = filtersToUrlParams({ ceCategory: ['A'] });
		expect(params.get('ce')).toBe('A');
	});

	// Ranges

	it('omits priceRange when equal to default', () => {
		const params = filtersToUrlParams({ priceRange: [0, 5000000] });
		expect(params.has('minP')).toBe(false);
		expect(params.has('maxP')).toBe(false);
	});

	it('serialises priceRange when min is above default', () => {
		const params = filtersToUrlParams({ priceRange: [50000, 5000000] });
		expect(params.get('minP')).toBe('50000');
		expect(params.has('maxP')).toBe(false);
	});

	it('serialises priceRange when max is below default', () => {
		const params = filtersToUrlParams({ priceRange: [0, 200000] });
		expect(params.has('minP')).toBe(false);
		expect(params.get('maxP')).toBe('200000');
	});

	it('serialises priceRange with both min and max modified', () => {
		const params = filtersToUrlParams({ priceRange: [10000, 100000] });
		expect(params.get('minP')).toBe('10000');
		expect(params.get('maxP')).toBe('100000');
	});

	it('omits yearRange when equal to default', () => {
		const params = filtersToUrlParams({ yearRange: [1960, currentYear] });
		expect(params.has('minYr')).toBe(false);
		expect(params.has('maxYr')).toBe(false);
	});

	it('serialises yearRange when modified', () => {
		const params = filtersToUrlParams({ yearRange: [2000, 2020] });
		expect(params.get('minYr')).toBe('2000');
		expect(params.get('maxYr')).toBe('2020');
	});

	it('serialises lengthRange when modified', () => {
		const params = filtersToUrlParams({ lengthRange: [30, 50] });
		expect(params.get('minLen')).toBe('30');
		expect(params.get('maxLen')).toBe('50');
	});

	it('omits lengthRange when equal to default', () => {
		const params = filtersToUrlParams({ lengthRange: [20, 80] });
		expect(params.has('minLen')).toBe(false);
		expect(params.has('maxLen')).toBe(false);
	});

	it('serialises engineHoursRange when modified', () => {
		const params = filtersToUrlParams({ engineHoursRange: [500, 3000] });
		expect(params.get('minEH')).toBe('500');
		expect(params.get('maxEH')).toBe('3000');
	});

	it('serialises engineHPRange when modified', () => {
		const params = filtersToUrlParams({ engineHPRange: [50, 200] });
		expect(params.get('minHP')).toBe('50');
		expect(params.get('maxHP')).toBe('200');
	});

	it('serialises displacementRange when modified', () => {
		const params = filtersToUrlParams({ displacementRange: [5000, 30000] });
		expect(params.get('minDisp')).toBe('5000');
		expect(params.get('maxDisp')).toBe('30000');
	});

	it('serialises draftRange when modified', () => {
		const params = filtersToUrlParams({ draftRange: [3, 7] });
		expect(params.get('minDr')).toBe('3');
		expect(params.get('maxDr')).toBe('7');
	});

	it('serialises beamRange when modified', () => {
		const params = filtersToUrlParams({ beamRange: [10, 15] });
		expect(params.get('minBm')).toBe('10');
		expect(params.get('maxBm')).toBe('15');
	});

	it('serialises fuelCapacityRange when modified', () => {
		const params = filtersToUrlParams({ fuelCapacityRange: [50, 300] });
		expect(params.get('minFC')).toBe('50');
		expect(params.get('maxFC')).toBe('300');
	});

	it('serialises waterCapacityRange when modified', () => {
		const params = filtersToUrlParams({ waterCapacityRange: [100, 400] });
		expect(params.get('minWC')).toBe('100');
		expect(params.get('maxWC')).toBe('400');
	});

	it('serialises phrfRange when modified', () => {
		const params = filtersToUrlParams({ phrfRange: [50, 200] });
		expect(params.get('minPH')).toBe('50');
		expect(params.get('maxPH')).toBe('200');
	});

	it('serialises hullSpeedRange when modified', () => {
		const params = filtersToUrlParams({ hullSpeedRange: [5, 10] });
		expect(params.get('minHS')).toBe('5');
		expect(params.get('maxHS')).toBe('10');
	});

	it('serialises capsizeScreeningRange when modified', () => {
		const params = filtersToUrlParams({ capsizeScreeningRange: [0.5, 2] });
		expect(params.get('minCS')).toBe('0.5');
		expect(params.get('maxCS')).toBe('2');
	});

	it('serialises sailAreaRange when modified', () => {
		const params = filtersToUrlParams({ sailAreaRange: [200, 1000] });
		expect(params.get('minSA')).toBe('200');
		expect(params.get('maxSA')).toBe('1000');
	});

	it('serialises saDisplacementRatioRange when modified', () => {
		const params = filtersToUrlParams({ saDisplacementRatioRange: [10, 25] });
		expect(params.get('minSAD')).toBe('10');
		expect(params.get('maxSAD')).toBe('25');
	});

	it('serialises unitsBuiltRange when modified', () => {
		const params = filtersToUrlParams({ unitsBuiltRange: [100, 5000] });
		expect(params.get('minUB')).toBe('100');
		expect(params.get('maxUB')).toBe('5000');
	});

	// Booleans

	it('serialises blueWater=true as "1"', () => {
		const params = filtersToUrlParams({ blueWater: true });
		expect(params.get('bw')).toBe('1');
	});

	it('omits blueWater when false', () => {
		const params = filtersToUrlParams({ blueWater: false });
		expect(params.has('bw')).toBe(false);
	});

	it('serialises dealsOnly=true as "1"', () => {
		const params = filtersToUrlParams({ dealsOnly: true });
		expect(params.get('deals')).toBe('1');
	});

	it('omits dealsOnly when false', () => {
		const params = filtersToUrlParams({ dealsOnly: false });
		expect(params.has('deals')).toBe(false);
	});

	it('serialises recentlyReduced=true as "1"', () => {
		const params = filtersToUrlParams({ recentlyReduced: true });
		expect(params.get('reduced')).toBe('1');
	});

	it('serialises hasImages=true as "1"', () => {
		const params = filtersToUrlParams({ hasImages: true });
		expect(params.get('img')).toBe('1');
	});

	it('serialises hasImages=false as "0"', () => {
		const params = filtersToUrlParams({ hasImages: false });
		expect(params.get('img')).toBe('0');
	});

	it('omits hasImages when null', () => {
		const params = filtersToUrlParams({ hasImages: null });
		expect(params.has('img')).toBe(false);
	});

	// Nullable numbers

	it('serialises minBlueWaterRating', () => {
		const params = filtersToUrlParams({ minBlueWaterRating: 3.5 });
		expect(params.get('minBW')).toBe('3.5');
	});

	it('omits minBlueWaterRating when null', () => {
		const params = filtersToUrlParams({ minBlueWaterRating: null });
		expect(params.has('minBW')).toBe(false);
	});

	it('serialises minComfortRating', () => {
		const params = filtersToUrlParams({ minComfortRating: 25 });
		expect(params.get('minCR')).toBe('25');
	});

	it('serialises maxComfortRating', () => {
		const params = filtersToUrlParams({ maxComfortRating: 40 });
		expect(params.get('maxCR')).toBe('40');
	});

	it('serialises minDealScore', () => {
		const params = filtersToUrlParams({ minDealScore: 70 });
		expect(params.get('minDS')).toBe('70');
	});

	it('serialises daysOnMarket', () => {
		const params = filtersToUrlParams({ daysOnMarket: 30 });
		expect(params.get('dom')).toBe('30');
	});

	it('serialises minBerths', () => {
		const params = filtersToUrlParams({ minBerths: 4 });
		expect(params.get('berths')).toBe('4');
	});

	it('serialises minCabins', () => {
		const params = filtersToUrlParams({ minCabins: 2 });
		expect(params.get('cabins')).toBe('2');
	});

	it('serialises minHeads', () => {
		const params = filtersToUrlParams({ minHeads: 1 });
		expect(params.get('heads')).toBe('1');
	});

	// Geographic

	it('serialises geographic coordinates with 6 decimals', () => {
		const params = filtersToUrlParams({ latitude: 42.123456789, longitude: -71.987654321 });
		expect(params.get('lat')).toBe('42.123457');
		expect(params.get('lon')).toBe('-71.987654');
	});

	it('serialises maxDistance', () => {
		const params = filtersToUrlParams({ maxDistance: 50 });
		expect(params.get('dist')).toBe('50');
	});

	it('serialises bounding box', () => {
		const params = filtersToUrlParams({
			northLat: 43.0,
			southLat: 41.0,
			eastLon: -70.0,
			westLon: -72.0,
		});
		expect(params.get('nLat')).toBe('43.000000');
		expect(params.get('sLat')).toBe('41.000000');
		expect(params.get('eLon')).toBe('-70.000000');
		expect(params.get('wLon')).toBe('-72.000000');
	});

	it('omits geographic fields when null', () => {
		const params = filtersToUrlParams({
			latitude: null,
			longitude: null,
			maxDistance: null,
			northLat: null,
			southLat: null,
			eastLon: null,
			westLon: null,
		});
		expect(params.toString()).toBe('');
	});

	// Pagination & Sorting

	it('omits page when it is 1 (default)', () => {
		const params = filtersToUrlParams({ page: 1 });
		expect(params.has('page')).toBe(false);
	});

	it('includes page when greater than 1', () => {
		const params = filtersToUrlParams({ page: 3 });
		expect(params.get('page')).toBe('3');
	});

	it('omits pageSize when it is default (20)', () => {
		const params = filtersToUrlParams({ pageSize: 20 });
		expect(params.has('size')).toBe(false);
	});

	it('includes pageSize when non-default', () => {
		const params = filtersToUrlParams({ pageSize: 50 });
		expect(params.get('size')).toBe('50');
	});

	it('omits sortBy when it is "updated" (default for listings)', () => {
		const params = filtersToUrlParams({ sortBy: 'updated' });
		expect(params.has('sort')).toBe(false);
	});

	it('omits sortBy when it is "name" (default for specifications)', () => {
		const params = filtersToUrlParams({ sortBy: 'name' });
		expect(params.has('sort')).toBe(false);
	});

	it('includes sortBy when non-default', () => {
		const params = filtersToUrlParams({ sortBy: 'price' });
		expect(params.get('sort')).toBe('price');
	});

	it('omits sortDirection when it is "desc" (default)', () => {
		const params = filtersToUrlParams({ sortDirection: 'desc' });
		expect(params.has('dir')).toBe(false);
	});

	it('includes sortDirection when "asc"', () => {
		const params = filtersToUrlParams({ sortDirection: 'asc' });
		expect(params.get('dir')).toBe('asc');
	});

	// Composite / complex state

	it('serialises a complex multi-filter state', () => {
		const params = filtersToUrlParams({
			search: 'sailing',
			make: ['Beneteau', 'Catalina'],
			priceRange: [25000, 150000],
			yearRange: [2000, 2020],
			blueWater: true,
			dealsOnly: true,
			page: 2,
			pageSize: 50,
			sortBy: 'price',
			sortDirection: 'asc',
		});
		expect(params.get('q')).toBe('sailing');
		expect(params.get('make')).toBe('Beneteau,Catalina');
		expect(params.get('minP')).toBe('25000');
		expect(params.get('maxP')).toBe('150000');
		expect(params.get('minYr')).toBe('2000');
		expect(params.get('maxYr')).toBe('2020');
		expect(params.get('bw')).toBe('1');
		expect(params.get('deals')).toBe('1');
		expect(params.get('page')).toBe('2');
		expect(params.get('size')).toBe('50');
		expect(params.get('sort')).toBe('price');
		expect(params.get('dir')).toBe('asc');
	});
});

// urlParamsToFilters

describe('urlParamsToFilters', () => {
	// Empty / defaults

	it('returns mode as default "listings" for empty params', () => {
		const state = urlParamsToFilters(sp({}));
		expect(state.mode).toBe('listings');
	});

	it('respects custom default mode', () => {
		const state = urlParamsToFilters(sp({}), 'specifications');
		expect(state.mode).toBe('specifications');
	});

	it('parses mode=specifications', () => {
		const state = urlParamsToFilters(sp({ mode: 'specifications' }));
		expect(state.mode).toBe('specifications');
	});

	it('falls back to defaultMode for unknown mode value', () => {
		const state = urlParamsToFilters(sp({ mode: 'unknown' }));
		expect(state.mode).toBe('listings');
	});

	// Search

	it('parses search query', () => {
		const state = urlParamsToFilters(sp({ q: 'catalina 30' }));
		expect(state.search).toBe('catalina 30');
	});

	it('does not set search for empty q', () => {
		const state = urlParamsToFilters(sp({ q: '' }));
		expect(state.search).toBeUndefined();
	});

	// Arrays

	it('parses single make', () => {
		const state = urlParamsToFilters(sp({ make: 'Beneteau' }));
		expect(state.make).toEqual(['Beneteau']);
	});

	it('parses comma-separated makes', () => {
		const state = urlParamsToFilters(sp({ make: 'Beneteau,Catalina,Hunter' }));
		expect(state.make).toEqual(['Beneteau', 'Catalina', 'Hunter']);
	});

	it('trims whitespace from comma-separated values', () => {
		const state = urlParamsToFilters(sp({ make: ' Beneteau , Catalina ' }));
		expect(state.make).toEqual(['Beneteau', 'Catalina']);
	});

	it('filters out empty segments from comma-separated values', () => {
		const state = urlParamsToFilters(sp({ make: 'Beneteau,,Catalina,' }));
		expect(state.make).toEqual(['Beneteau', 'Catalina']);
	});

	it('does not set make for empty string', () => {
		const state = urlParamsToFilters(sp({ make: '' }));
		expect(state.make).toBeUndefined();
	});

	it('parses model', () => {
		const state = urlParamsToFilters(sp({ model: 'Oceanis 40' }));
		expect(state.model).toBe('Oceanis 40');
	});

	it('parses hullMaterial', () => {
		const state = urlParamsToFilters(sp({ hull: 'Fiberglass,Aluminum' }));
		expect(state.hullMaterial).toEqual(['Fiberglass', 'Aluminum']);
	});

	it('parses rigType', () => {
		const state = urlParamsToFilters(sp({ rig: 'Sloop' }));
		expect(state.rigType).toEqual(['Sloop']);
	});

	it('parses keelType', () => {
		const state = urlParamsToFilters(sp({ keel: 'Fin,Full' }));
		expect(state.keelType).toEqual(['Fin', 'Full']);
	});

	it('parses category', () => {
		const state = urlParamsToFilters(sp({ cat: 'Cruiser' }));
		expect(state.category).toEqual(['Cruiser']);
	});

	it('parses designer', () => {
		const state = urlParamsToFilters(sp({ design: 'Bob Perry' }));
		expect(state.designer).toEqual(['Bob Perry']);
	});

	it('parses builder', () => {
		const state = urlParamsToFilters(sp({ build: 'Hallberg-Rassy' }));
		expect(state.builder).toEqual(['Hallberg-Rassy']);
	});

	it('parses condition', () => {
		const state = urlParamsToFilters(sp({ cond: 'Used,Refurbished' }));
		expect(state.condition).toEqual(['Used', 'Refurbished']);
	});

	it('parses sellerType', () => {
		const state = urlParamsToFilters(sp({ seller: 'Dealer' }));
		expect(state.sellerType).toEqual(['Dealer']);
	});

	it('parses sources', () => {
		const state = urlParamsToFilters(sp({ src: 'YachtWorld,BoatTrader' }));
		expect(state.sources).toEqual(['YachtWorld', 'BoatTrader']);
	});

	it('parses fuelType', () => {
		const state = urlParamsToFilters(sp({ fuel: 'Diesel' }));
		expect(state.fuelType).toEqual(['Diesel']);
	});

	it('parses hullType', () => {
		const state = urlParamsToFilters(sp({ hType: 'Monohull' }));
		expect(state.hullType).toEqual(['Monohull']);
	});

	it('parses buildQuality', () => {
		const state = urlParamsToFilters(sp({ bq: 'Premium' }));
		expect(state.buildQuality).toEqual(['Premium']);
	});

	it('parses ceCategory', () => {
		const state = urlParamsToFilters(sp({ ce: 'A' }));
		expect(state.ceCategory).toEqual(['A']);
	});

	// Ranges

	it('parses priceRange with both min and max', () => {
		const state = urlParamsToFilters(sp({ minP: '50000', maxP: '200000' }));
		expect(state.priceRange).toEqual([50000, 200000]);
	});

	it('parses priceRange with only min', () => {
		const state = urlParamsToFilters(sp({ minP: '50000' }));
		expect(state.priceRange).toEqual([50000, 5000000]);
	});

	it('parses priceRange with only max', () => {
		const state = urlParamsToFilters(sp({ maxP: '200000' }));
		expect(state.priceRange).toEqual([0, 200000]);
	});

	it('parses yearRange', () => {
		const state = urlParamsToFilters(sp({ minYr: '2000', maxYr: '2020' }));
		expect(state.yearRange).toEqual([2000, 2020]);
	});

	it('parses yearRange with only min (max uses current year default)', () => {
		const state = urlParamsToFilters(sp({ minYr: '2010' }));
		expect(state.yearRange).toEqual([2010, currentYear]);
	});

	it('parses lengthRange', () => {
		const state = urlParamsToFilters(sp({ minLen: '30', maxLen: '50' }));
		expect(state.lengthRange).toEqual([30, 50]);
	});

	it('parses engineHoursRange', () => {
		const state = urlParamsToFilters(sp({ minEH: '500', maxEH: '3000' }));
		expect(state.engineHoursRange).toEqual([500, 3000]);
	});

	it('parses engineHPRange', () => {
		const state = urlParamsToFilters(sp({ minHP: '50', maxHP: '200' }));
		expect(state.engineHPRange).toEqual([50, 200]);
	});

	it('parses displacementRange', () => {
		const state = urlParamsToFilters(sp({ minDisp: '5000', maxDisp: '30000' }));
		expect(state.displacementRange).toEqual([5000, 30000]);
	});

	it('parses draftRange', () => {
		const state = urlParamsToFilters(sp({ minDr: '3', maxDr: '7' }));
		expect(state.draftRange).toEqual([3, 7]);
	});

	it('parses beamRange', () => {
		const state = urlParamsToFilters(sp({ minBm: '10', maxBm: '15' }));
		expect(state.beamRange).toEqual([10, 15]);
	});

	it('parses fuelCapacityRange', () => {
		const state = urlParamsToFilters(sp({ minFC: '50', maxFC: '300' }));
		expect(state.fuelCapacityRange).toEqual([50, 300]);
	});

	it('parses waterCapacityRange', () => {
		const state = urlParamsToFilters(sp({ minWC: '100', maxWC: '400' }));
		expect(state.waterCapacityRange).toEqual([100, 400]);
	});

	it('parses phrfRange', () => {
		const state = urlParamsToFilters(sp({ minPH: '50', maxPH: '200' }));
		expect(state.phrfRange).toEqual([50, 200]);
	});

	it('parses hullSpeedRange', () => {
		const state = urlParamsToFilters(sp({ minHS: '5', maxHS: '10' }));
		expect(state.hullSpeedRange).toEqual([5, 10]);
	});

	it('parses capsizeScreeningRange', () => {
		const state = urlParamsToFilters(sp({ minCS: '0.5', maxCS: '2.0' }));
		expect(state.capsizeScreeningRange).toEqual([0.5, 2.0]);
	});

	it('parses sailAreaRange', () => {
		const state = urlParamsToFilters(sp({ minSA: '200', maxSA: '1000' }));
		expect(state.sailAreaRange).toEqual([200, 1000]);
	});

	it('parses saDisplacementRatioRange', () => {
		const state = urlParamsToFilters(sp({ minSAD: '10', maxSAD: '25' }));
		expect(state.saDisplacementRatioRange).toEqual([10, 25]);
	});

	it('parses unitsBuiltRange', () => {
		const state = urlParamsToFilters(sp({ minUB: '100', maxUB: '5000' }));
		expect(state.unitsBuiltRange).toEqual([100, 5000]);
	});

	// NaN / invalid values

	it('ignores NaN for priceRange min', () => {
		const state = urlParamsToFilters(sp({ minP: 'abc' }));
		expect(state.priceRange).toBeUndefined();
	});

	it('treats NaN min as default when max is valid', () => {
		const state = urlParamsToFilters(sp({ minP: 'abc', maxP: '200000' }));
		expect(state.priceRange).toEqual([0, 200000]);
	});

	it('ignores NaN for standalone number fields', () => {
		const state = urlParamsToFilters(sp({ minBW: 'xyz' }));
		expect(state.minBlueWaterRating).toBeUndefined();
	});

	it('ignores NaN for daysOnMarket', () => {
		const state = urlParamsToFilters(sp({ dom: 'notanumber' }));
		expect(state.daysOnMarket).toBeUndefined();
	});

	it('ignores NaN for page', () => {
		const state = urlParamsToFilters(sp({ page: 'x' }));
		expect(state.page).toBeUndefined();
	});

	it('ignores zero or negative page', () => {
		const state = urlParamsToFilters(sp({ page: '0' }));
		expect(state.page).toBeUndefined();
	});

	it('ignores zero or negative pageSize', () => {
		const state = urlParamsToFilters(sp({ size: '-5' }));
		expect(state.pageSize).toBeUndefined();
	});

	// Booleans

	it('parses blueWater=1 as true', () => {
		const state = urlParamsToFilters(sp({ bw: '1' }));
		expect(state.blueWater).toBe(true);
	});

	it('parses blueWater=true as true', () => {
		const state = urlParamsToFilters(sp({ bw: 'true' }));
		expect(state.blueWater).toBe(true);
	});

	it('does not set blueWater for "0"', () => {
		const state = urlParamsToFilters(sp({ bw: '0' }));
		expect(state.blueWater).toBeUndefined();
	});

	it('does not set blueWater when absent', () => {
		const state = urlParamsToFilters(sp({}));
		expect(state.blueWater).toBeUndefined();
	});

	it('parses dealsOnly=1 as true', () => {
		const state = urlParamsToFilters(sp({ deals: '1' }));
		expect(state.dealsOnly).toBe(true);
	});

	it('parses recentlyReduced=1 as true', () => {
		const state = urlParamsToFilters(sp({ reduced: '1' }));
		expect(state.recentlyReduced).toBe(true);
	});

	it('parses hasImages=1 as true', () => {
		const state = urlParamsToFilters(sp({ img: '1' }));
		expect(state.hasImages).toBe(true);
	});

	it('parses hasImages=0 as false', () => {
		const state = urlParamsToFilters(sp({ img: '0' }));
		expect(state.hasImages).toBe(false);
	});

	it('does not set hasImages when absent', () => {
		const state = urlParamsToFilters(sp({}));
		expect(state.hasImages).toBeUndefined();
	});

	// Nullable numbers

	it('parses minBlueWaterRating', () => {
		const state = urlParamsToFilters(sp({ minBW: '3.5' }));
		expect(state.minBlueWaterRating).toBe(3.5);
	});

	it('parses minComfortRating', () => {
		const state = urlParamsToFilters(sp({ minCR: '25' }));
		expect(state.minComfortRating).toBe(25);
	});

	it('parses maxComfortRating', () => {
		const state = urlParamsToFilters(sp({ maxCR: '40' }));
		expect(state.maxComfortRating).toBe(40);
	});

	it('parses minDealScore', () => {
		const state = urlParamsToFilters(sp({ minDS: '70' }));
		expect(state.minDealScore).toBe(70);
	});

	it('parses daysOnMarket', () => {
		const state = urlParamsToFilters(sp({ dom: '30' }));
		expect(state.daysOnMarket).toBe(30);
	});

	it('parses minBerths', () => {
		const state = urlParamsToFilters(sp({ berths: '4' }));
		expect(state.minBerths).toBe(4);
	});

	it('parses minCabins', () => {
		const state = urlParamsToFilters(sp({ cabins: '2' }));
		expect(state.minCabins).toBe(2);
	});

	it('parses minHeads', () => {
		const state = urlParamsToFilters(sp({ heads: '1' }));
		expect(state.minHeads).toBe(1);
	});

	// Geographic

	it('parses latitude and longitude', () => {
		const state = urlParamsToFilters(sp({ lat: '42.123457', lon: '-71.987654' }));
		expect(state.latitude).toBeCloseTo(42.123457, 5);
		expect(state.longitude).toBeCloseTo(-71.987654, 5);
	});

	it('parses maxDistance', () => {
		const state = urlParamsToFilters(sp({ dist: '50' }));
		expect(state.maxDistance).toBe(50);
	});

	it('parses bounding box', () => {
		const state = urlParamsToFilters(sp({
			nLat: '43.0',
			sLat: '41.0',
			eLon: '-70.0',
			wLon: '-72.0',
		}));
		expect(state.northLat).toBe(43.0);
		expect(state.southLat).toBe(41.0);
		expect(state.eastLon).toBe(-70.0);
		expect(state.westLon).toBe(-72.0);
	});

	// Pagination & Sorting

	it('parses page', () => {
		const state = urlParamsToFilters(sp({ page: '3' }));
		expect(state.page).toBe(3);
	});

	it('parses pageSize', () => {
		const state = urlParamsToFilters(sp({ size: '50' }));
		expect(state.pageSize).toBe(50);
	});

	it('parses sortBy', () => {
		const state = urlParamsToFilters(sp({ sort: 'price' }));
		expect(state.sortBy).toBe('price');
	});

	it('parses sortDirection=asc', () => {
		const state = urlParamsToFilters(sp({ dir: 'asc' }));
		expect(state.sortDirection).toBe('asc');
	});

	it('parses sortDirection=desc', () => {
		const state = urlParamsToFilters(sp({ dir: 'desc' }));
		expect(state.sortDirection).toBe('desc');
	});

	it('ignores invalid sortDirection', () => {
		const state = urlParamsToFilters(sp({ dir: 'random' }));
		expect(state.sortDirection).toBeUndefined();
	});
});

// Round-trip tests

describe('round-trip: filtersToUrlParams -> urlParamsToFilters', () => {
	it('preserves search query', () => {
		const original: Partial<FilterState> = { search: 'catalina 30' };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.search).toBe('catalina 30');
	});

	it('preserves make array', () => {
		const original: Partial<FilterState> = { make: ['Beneteau', 'Catalina'] };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.make).toEqual(['Beneteau', 'Catalina']);
	});

	it('preserves priceRange', () => {
		const original: Partial<FilterState> = { priceRange: [25000, 150000] };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.priceRange).toEqual([25000, 150000]);
	});

	it('preserves yearRange', () => {
		const original: Partial<FilterState> = { yearRange: [2000, 2020] };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.yearRange).toEqual([2000, 2020]);
	});

	it('preserves lengthRange', () => {
		const original: Partial<FilterState> = { lengthRange: [30, 50] };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.lengthRange).toEqual([30, 50]);
	});

	it('preserves boolean filters', () => {
		const original: Partial<FilterState> = { blueWater: true, dealsOnly: true, recentlyReduced: true };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.blueWater).toBe(true);
		expect(result.dealsOnly).toBe(true);
		expect(result.recentlyReduced).toBe(true);
	});

	it('preserves hasImages=true', () => {
		const original: Partial<FilterState> = { hasImages: true };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.hasImages).toBe(true);
	});

	it('preserves hasImages=false', () => {
		const original: Partial<FilterState> = { hasImages: false };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.hasImages).toBe(false);
	});

	it('preserves specifications mode', () => {
		const original: Partial<FilterState> = { mode: 'specifications' };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.mode).toBe('specifications');
	});

	it('preserves geographic coordinates through round-trip', () => {
		const original: Partial<FilterState> = { latitude: 42.123456, longitude: -71.987654 };
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.latitude).toBeCloseTo(42.123456, 5);
		expect(result.longitude).toBeCloseTo(-71.987654, 5);
	});

	it('preserves pagination and sorting', () => {
		const original: Partial<FilterState> = {
			page: 5,
			pageSize: 50,
			sortBy: 'price',
			sortDirection: 'asc',
		};
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.page).toBe(5);
		expect(result.pageSize).toBe(50);
		expect(result.sortBy).toBe('price');
		expect(result.sortDirection).toBe('asc');
	});

	it('preserves a complex multi-filter state', () => {
		const original: Partial<FilterState> = {
			mode: 'specifications',
			search: 'cruiser',
			make: ['Beneteau', 'Catalina'],
			hullMaterial: ['Fiberglass'],
			rigType: ['Sloop'],
			keelType: ['Fin'],
			lengthRange: [30, 50],
			yearRange: [2000, 2020],
			blueWater: true,
			minBlueWaterRating: 3.5,
			minBerths: 4,
			phrfRange: [100, 250],
		};
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.mode).toBe('specifications');
		expect(result.search).toBe('cruiser');
		expect(result.make).toEqual(['Beneteau', 'Catalina']);
		expect(result.hullMaterial).toEqual(['Fiberglass']);
		expect(result.rigType).toEqual(['Sloop']);
		expect(result.keelType).toEqual(['Fin']);
		expect(result.lengthRange).toEqual([30, 50]);
		expect(result.yearRange).toEqual([2000, 2020]);
		expect(result.blueWater).toBe(true);
		expect(result.minBlueWaterRating).toBe(3.5);
		expect(result.minBerths).toBe(4);
		expect(result.phrfRange).toEqual([100, 250]);
	});

	it('preserves nullable numbers', () => {
		const original: Partial<FilterState> = {
			minDealScore: 70,
			daysOnMarket: 30,
			minCabins: 2,
			minHeads: 1,
		};
		const result = urlParamsToFilters(filtersToUrlParams(original));
		expect(result.minDealScore).toBe(70);
		expect(result.daysOnMarket).toBe(30);
		expect(result.minCabins).toBe(2);
		expect(result.minHeads).toBe(1);
	});

	it('empty state round-trips to default mode only', () => {
		const result = urlParamsToFilters(filtersToUrlParams({}));
		expect(result.mode).toBe('listings');
		expect(result.search).toBeUndefined();
		expect(result.make).toBeUndefined();
		expect(result.priceRange).toBeUndefined();
	});
});

// getFilterDescription

describe('getFilterDescription', () => {
	it('returns "all boats" for empty state', () => {
		expect(getFilterDescription({})).toBe('all boats');
	});

	it('includes search query', () => {
		expect(getFilterDescription({ search: 'catalina 30' })).toBe('searching "catalina 30"');
	});

	it('includes make names', () => {
		expect(getFilterDescription({ make: ['Beneteau'] })).toBe('Beneteau');
	});

	it('includes multiple makes comma-separated', () => {
		expect(getFilterDescription({ make: ['Beneteau', 'Catalina'] })).toBe('Beneteau, Catalina');
	});

	it('formats price range with min and max', () => {
		expect(getFilterDescription({ priceRange: [50000, 200000] })).toBe('$50k-$200k');
	});

	it('formats price range with only min', () => {
		expect(getFilterDescription({ priceRange: [100000, 5000000] })).toBe('$100k+');
	});

	it('formats price range with only max', () => {
		expect(getFilterDescription({ priceRange: [0, 150000] })).toBe('under $150k');
	});

	it('formats length range with min and max', () => {
		expect(getFilterDescription({ lengthRange: [30, 50] })).toBe('30-50 ft');
	});

	it('formats length range with only min', () => {
		expect(getFilterDescription({ lengthRange: [30, 80] })).toBe('30+ ft');
	});

	it('formats length range with only max', () => {
		expect(getFilterDescription({ lengthRange: [20, 50] })).toBe('under 50 ft');
	});

	it('includes "blue water capable" when blueWater is true', () => {
		expect(getFilterDescription({ blueWater: true })).toBe('blue water capable');
	});

	it('includes "deals only" when dealsOnly is true', () => {
		expect(getFilterDescription({ dealsOnly: true })).toBe('deals only');
	});

	it('joins multiple description parts with commas', () => {
		const desc = getFilterDescription({
			search: 'sailing',
			make: ['Beneteau'],
			priceRange: [50000, 200000],
			blueWater: true,
		});
		expect(desc).toBe('searching "sailing", Beneteau, $50k-$200k, blue water capable');
	});

	it('does not include blueWater when false', () => {
		expect(getFilterDescription({ blueWater: false })).toBe('all boats');
	});

	it('does not include dealsOnly when false', () => {
		expect(getFilterDescription({ dealsOnly: false })).toBe('all boats');
	});

	it('ignores default priceRange', () => {
		expect(getFilterDescription({ priceRange: [0, 5000000] })).toBe('all boats');
	});

	it('ignores default lengthRange', () => {
		expect(getFilterDescription({ lengthRange: [20, 80] })).toBe('all boats');
	});

	it('ignores empty make array', () => {
		expect(getFilterDescription({ make: [] })).toBe('all boats');
	});
});

// URL_FILTER_DEFAULTS export

describe('URL_FILTER_DEFAULTS', () => {
	it('exposes priceRange defaults', () => {
		expect(URL_FILTER_DEFAULTS.priceRange).toEqual([0, 5000000]);
	});

	it('exposes yearRange defaults with current year', () => {
		expect(URL_FILTER_DEFAULTS.yearRange).toEqual([1960, currentYear]);
	});

	it('exposes lengthRange defaults', () => {
		expect(URL_FILTER_DEFAULTS.lengthRange).toEqual([20, 80]);
	});

	it('exposes displacementRange defaults', () => {
		expect(URL_FILTER_DEFAULTS.displacementRange).toEqual([0, 100000]);
	});

	it('exposes draftRange defaults', () => {
		expect(URL_FILTER_DEFAULTS.draftRange).toEqual([0, 15]);
	});

	it('exposes beamRange defaults', () => {
		expect(URL_FILTER_DEFAULTS.beamRange).toEqual([0, 30]);
	});
});
