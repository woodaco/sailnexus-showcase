import { filterStore, FILTER_DEFAULTS } from '../filterStore.svelte';
import type { FilterMode, FilterState } from '../filterStore.svelte';

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));
vi.mock('$app/stores', () => ({
	page: { subscribe: vi.fn() }
}));
vi.mock('$lib/utils/urlFilterSync', async (importOriginal) => {
	// Keep the real computeFilterChips / groupFilterChips / getFilterDescription
	// implementations so the filterStore.activeChips derivation works in tests,
	// while still stubbing the URL round-trip helpers.
	const actual = await importOriginal<typeof import('$lib/utils/urlFilterSync')>();
	return {
		...actual,
		filtersToUrlParams: vi.fn(() => new URLSearchParams()),
		urlParamsToFilters: vi.fn(() => ({})),
	};
});

const currentYear = new Date().getFullYear();

describe('filterStore', () => {
	afterEach(() => {
		filterStore.setMode('listings');
		filterStore.resetFilters();
	});

	// Initial State

	describe('initial state', () => {
		it('has mode set to listings by default', () => {
			expect(filterStore.mode).toBe('listings');
		});

		it('has empty search string', () => {
			expect(filterStore.state.search).toBe('');
		});

		it('has empty make array', () => {
			expect(filterStore.state.make).toEqual([]);
		});

		it('has empty model string', () => {
			expect(filterStore.state.model).toBe('');
		});

		it('has default lengthRange', () => {
			expect(filterStore.state.lengthRange).toEqual([20, 80]);
		});

		it('has default yearRange', () => {
			expect(filterStore.state.yearRange).toEqual([1960, currentYear]);
		});

		it('has default priceRange', () => {
			expect(filterStore.state.priceRange).toEqual([0, 5000000]);
		});

		it('has empty hullMaterial array', () => {
			expect(filterStore.state.hullMaterial).toEqual([]);
		});

		it('has empty rigType array', () => {
			expect(filterStore.state.rigType).toEqual([]);
		});

		it('has empty keelType array', () => {
			expect(filterStore.state.keelType).toEqual([]);
		});

		it('has dealsOnly set to false', () => {
			expect(filterStore.state.dealsOnly).toBe(false);
		});

		it('has recentlyReduced set to false', () => {
			expect(filterStore.state.recentlyReduced).toBe(false);
		});

		it('has blueWater set to false', () => {
			expect(filterStore.state.blueWater).toBe(false);
		});

		it('has hasImages set to null', () => {
			expect(filterStore.state.hasImages).toBeNull();
		});

		it('has page set to 1', () => {
			expect(filterStore.state.page).toBe(1);
		});

		it('has pageSize set to 20', () => {
			expect(filterStore.state.pageSize).toBe(20);
		});

		it('has sortBy set to updated for listings mode', () => {
			expect(filterStore.state.sortBy).toBe('updated');
		});

		it('has sortDirection set to desc', () => {
			expect(filterStore.state.sortDirection).toBe('desc');
		});

		it('has null geographic coordinates', () => {
			expect(filterStore.state.latitude).toBeNull();
			expect(filterStore.state.longitude).toBeNull();
			expect(filterStore.state.maxDistance).toBeNull();
		});

		it('has null bounding box', () => {
			expect(filterStore.state.northLat).toBeNull();
			expect(filterStore.state.southLat).toBeNull();
			expect(filterStore.state.eastLon).toBeNull();
			expect(filterStore.state.westLon).toBeNull();
		});

		it('has null accommodation filters', () => {
			expect(filterStore.state.minBerths).toBeNull();
			expect(filterStore.state.minCabins).toBeNull();
			expect(filterStore.state.minHeads).toBeNull();
		});

		it('has null comfort and bluewater ratings', () => {
			expect(filterStore.state.minBlueWaterRating).toBeNull();
			expect(filterStore.state.minComfortRating).toBeNull();
			expect(filterStore.state.maxComfortRating).toBeNull();
		});

		it('has default dimension ranges', () => {
			expect(filterStore.state.displacementRange).toEqual([0, 100000]);
			expect(filterStore.state.draftRange).toEqual([0, 15]);
			expect(filterStore.state.beamRange).toEqual([0, 30]);
		});

		it('has default capacity ranges', () => {
			expect(filterStore.state.fuelCapacityRange).toEqual([0, 500]);
			expect(filterStore.state.waterCapacityRange).toEqual([0, 500]);
		});

		it('has default engine ranges', () => {
			expect(filterStore.state.engineHoursRange).toEqual([0, 10000]);
			expect(filterStore.state.engineHPRange).toEqual([0, 500]);
		});

		it('has empty designer and builder arrays', () => {
			expect(filterStore.state.designer).toEqual([]);
			expect(filterStore.state.builder).toEqual([]);
		});

		it('has empty specification-only arrays', () => {
			expect(filterStore.state.hullType).toEqual([]);
			expect(filterStore.state.buildQuality).toEqual([]);
			expect(filterStore.state.ceCategory).toEqual([]);
		});

		it('has default specification-only ranges', () => {
			expect(filterStore.state.phrfRange).toEqual([0, 300]);
			expect(filterStore.state.hullSpeedRange).toEqual([0, 15]);
			expect(filterStore.state.capsizeScreeningRange).toEqual([0, 3]);
			expect(filterStore.state.sailAreaRange).toEqual([0, 2000]);
			expect(filterStore.state.saDisplacementRatioRange).toEqual([0, 30]);
			expect(filterStore.state.unitsBuiltRange).toEqual([0, 10000]);
		});

		it('exposes defaults object', () => {
			expect(filterStore.defaults).toBeDefined();
			expect(filterStore.defaults.priceRange).toEqual([0, 5000000]);
		});

		it('has filterCount of 0 with default state', () => {
			expect(filterStore.filterCount).toBe(0);
		});
	});

	// setFilter()

	describe('setFilter()', () => {
		it('updates a single string filter', () => {
			filterStore.setFilter('search', 'catalina');
			expect(filterStore.state.search).toBe('catalina');
		});

		it('updates a single boolean filter', () => {
			filterStore.setFilter('dealsOnly', true);
			expect(filterStore.state.dealsOnly).toBe(true);
		});

		it('updates an array filter', () => {
			filterStore.setFilter('make', ['Beneteau', 'Jeanneau']);
			expect(filterStore.state.make).toEqual(['Beneteau', 'Jeanneau']);
		});

		it('updates a range filter', () => {
			filterStore.setFilter('priceRange', [50000, 200000]);
			expect(filterStore.state.priceRange).toEqual([50000, 200000]);
		});

		it('updates a nullable number filter', () => {
			filterStore.setFilter('minDealScore', 7);
			expect(filterStore.state.minDealScore).toBe(7);
		});

		it('resets page to 1 when filter is set', () => {
			filterStore.setPage(5);
			expect(filterStore.state.page).toBe(5);
			filterStore.setFilter('search', 'test');
			expect(filterStore.state.page).toBe(1);
		});

		it('preserves other filters when setting a single filter', () => {
			filterStore.setFilter('search', 'catalina');
			filterStore.setFilter('dealsOnly', true);
			expect(filterStore.state.search).toBe('catalina');
			expect(filterStore.state.dealsOnly).toBe(true);
		});
	});

	// setFilters() (batch update)

	describe('setFilters()', () => {
		it('updates multiple filters at once', () => {
			filterStore.setFilters({
				search: 'bavaria',
				make: ['Bavaria'],
				dealsOnly: true,
			});
			expect(filterStore.state.search).toBe('bavaria');
			expect(filterStore.state.make).toEqual(['Bavaria']);
			expect(filterStore.state.dealsOnly).toBe(true);
		});

		it('resets page to 1 on batch update', () => {
			filterStore.setPage(3);
			filterStore.setFilters({ search: 'test' });
			expect(filterStore.state.page).toBe(1);
		});

		it('preserves filters not included in the update', () => {
			filterStore.setFilter('search', 'original');
			filterStore.setFilters({ dealsOnly: true });
			expect(filterStore.state.search).toBe('original');
		});
	});

	// Mode Switching

	describe('setMode()', () => {
		it('switches from listings to specifications', () => {
			filterStore.setMode('specifications');
			expect(filterStore.mode).toBe('specifications');
		});

		it('updates sortBy when switching to specifications', () => {
			filterStore.setMode('specifications');
			expect(filterStore.state.sortBy).toBe('name');
		});

		it('updates sortBy when switching back to listings', () => {
			filterStore.setMode('specifications');
			filterStore.setMode('listings');
			expect(filterStore.state.sortBy).toBe('updated');
		});

		it('resets page to 1 on mode switch', () => {
			filterStore.setPage(5);
			filterStore.setMode('specifications');
			expect(filterStore.state.page).toBe(1);
		});

		it('does not change state if mode is the same', () => {
			filterStore.setFilter('search', 'test');
			filterStore.setPage(3);
			filterStore.setMode('listings');
			// Page should remain unchanged since mode did not actually change
			expect(filterStore.state.page).toBe(3);
			expect(filterStore.state.search).toBe('test');
		});

		it('preserves non-mode-related filters on mode switch', () => {
			filterStore.setFilter('search', 'catalina');
			filterStore.setFilter('make', ['Catalina']);
			filterStore.setMode('specifications');
			expect(filterStore.state.search).toBe('catalina');
			expect(filterStore.state.make).toEqual(['Catalina']);
		});
	});

	// Range Filters

	describe('range filters', () => {
		it('sets price range', () => {
			filterStore.setFilter('priceRange', [25000, 150000]);
			expect(filterStore.state.priceRange).toEqual([25000, 150000]);
		});

		it('sets year range', () => {
			filterStore.setFilter('yearRange', [1990, 2020]);
			expect(filterStore.state.yearRange).toEqual([1990, 2020]);
		});

		it('sets length range', () => {
			filterStore.setFilter('lengthRange', [30, 50]);
			expect(filterStore.state.lengthRange).toEqual([30, 50]);
		});

		it('sets engine hours range', () => {
			filterStore.setFilter('engineHoursRange', [100, 5000]);
			expect(filterStore.state.engineHoursRange).toEqual([100, 5000]);
		});

		it('sets engine HP range', () => {
			filterStore.setFilter('engineHPRange', [20, 300]);
			expect(filterStore.state.engineHPRange).toEqual([20, 300]);
		});

		it('sets displacement range', () => {
			filterStore.setFilter('displacementRange', [5000, 50000]);
			expect(filterStore.state.displacementRange).toEqual([5000, 50000]);
		});

		it('sets draft range', () => {
			filterStore.setFilter('draftRange', [3, 8]);
			expect(filterStore.state.draftRange).toEqual([3, 8]);
		});

		it('sets beam range', () => {
			filterStore.setFilter('beamRange', [8, 15]);
			expect(filterStore.state.beamRange).toEqual([8, 15]);
		});

		it('sets fuel capacity range', () => {
			filterStore.setFilter('fuelCapacityRange', [50, 300]);
			expect(filterStore.state.fuelCapacityRange).toEqual([50, 300]);
		});

		it('sets water capacity range', () => {
			filterStore.setFilter('waterCapacityRange', [100, 400]);
			expect(filterStore.state.waterCapacityRange).toEqual([100, 400]);
		});

		it('sets PHRF range', () => {
			filterStore.setFilter('phrfRange', [50, 200]);
			expect(filterStore.state.phrfRange).toEqual([50, 200]);
		});

		it('sets hull speed range', () => {
			filterStore.setFilter('hullSpeedRange', [5, 10]);
			expect(filterStore.state.hullSpeedRange).toEqual([5, 10]);
		});

		it('sets capsize screening range', () => {
			filterStore.setFilter('capsizeScreeningRange', [0.5, 2]);
			expect(filterStore.state.capsizeScreeningRange).toEqual([0.5, 2]);
		});

		it('sets sail area range', () => {
			filterStore.setFilter('sailAreaRange', [200, 1000]);
			expect(filterStore.state.sailAreaRange).toEqual([200, 1000]);
		});
	});

	// Array Filters

	describe('array filters', () => {
		it('sets make array', () => {
			filterStore.setFilter('make', ['Beneteau']);
			expect(filterStore.state.make).toEqual(['Beneteau']);
		});

		it('sets multiple makes', () => {
			filterStore.setFilter('make', ['Beneteau', 'Jeanneau', 'Catalina']);
			expect(filterStore.state.make).toHaveLength(3);
		});

		it('clears make array by setting empty array', () => {
			filterStore.setFilter('make', ['Beneteau']);
			filterStore.setFilter('make', []);
			expect(filterStore.state.make).toEqual([]);
		});

		it('sets hullMaterial array', () => {
			filterStore.setFilter('hullMaterial', ['Fiberglass', 'Steel']);
			expect(filterStore.state.hullMaterial).toEqual(['Fiberglass', 'Steel']);
		});

		it('sets rigType array', () => {
			filterStore.setFilter('rigType', ['Sloop', 'Ketch']);
			expect(filterStore.state.rigType).toEqual(['Sloop', 'Ketch']);
		});

		it('sets keelType array', () => {
			filterStore.setFilter('keelType', ['Fin', 'Full']);
			expect(filterStore.state.keelType).toEqual(['Fin', 'Full']);
		});

		it('sets condition array', () => {
			filterStore.setFilter('condition', ['New', 'Used']);
			expect(filterStore.state.condition).toEqual(['New', 'Used']);
		});

		it('sets sellerType array', () => {
			filterStore.setFilter('sellerType', ['Dealer', 'Private']);
			expect(filterStore.state.sellerType).toEqual(['Dealer', 'Private']);
		});

		it('sets sources array', () => {
			filterStore.setFilter('sources', ['YachtWorld', 'BoatTrader']);
			expect(filterStore.state.sources).toEqual(['YachtWorld', 'BoatTrader']);
		});

		it('sets designer array', () => {
			filterStore.setFilter('designer', ['Robert Perry']);
			expect(filterStore.state.designer).toEqual(['Robert Perry']);
		});

		it('sets builder array', () => {
			filterStore.setFilter('builder', ['Hallberg-Rassy']);
			expect(filterStore.state.builder).toEqual(['Hallberg-Rassy']);
		});

		it('sets category array', () => {
			filterStore.setFilter('category', ['Cruiser', 'Racer']);
			expect(filterStore.state.category).toEqual(['Cruiser', 'Racer']);
		});

		it('sets fuelType array', () => {
			filterStore.setFilter('fuelType', ['Diesel']);
			expect(filterStore.state.fuelType).toEqual(['Diesel']);
		});
	});

	// Boolean Filters

	describe('boolean filters', () => {
		it('sets dealsOnly to true', () => {
			filterStore.setFilter('dealsOnly', true);
			expect(filterStore.state.dealsOnly).toBe(true);
		});

		it('sets dealsOnly back to false', () => {
			filterStore.setFilter('dealsOnly', true);
			filterStore.setFilter('dealsOnly', false);
			expect(filterStore.state.dealsOnly).toBe(false);
		});

		it('sets blueWater to true', () => {
			filterStore.setFilter('blueWater', true);
			expect(filterStore.state.blueWater).toBe(true);
		});

		it('sets recentlyReduced to true', () => {
			filterStore.setFilter('recentlyReduced', true);
			expect(filterStore.state.recentlyReduced).toBe(true);
		});

		it('sets hasImages to true', () => {
			filterStore.setFilter('hasImages', true);
			expect(filterStore.state.hasImages).toBe(true);
		});

		it('sets hasImages to false explicitly', () => {
			filterStore.setFilter('hasImages', false);
			expect(filterStore.state.hasImages).toBe(false);
		});

		it('sets hasImages back to null', () => {
			filterStore.setFilter('hasImages', true);
			filterStore.setFilter('hasImages', null);
			expect(filterStore.state.hasImages).toBeNull();
		});
	});

	// Geographic Filters

	describe('geographic filters', () => {
		it('sets location with setLocation', () => {
			filterStore.setLocation(42.36, -71.06);
			expect(filterStore.state.latitude).toBe(42.36);
			expect(filterStore.state.longitude).toBe(-71.06);
		});

		it('sets location with maxDistance', () => {
			filterStore.setLocation(42.36, -71.06, 50);
			expect(filterStore.state.maxDistance).toBe(50);
		});

		it('preserves existing maxDistance if not provided', () => {
			filterStore.setFilter('maxDistance', 100);
			filterStore.setLocation(42.36, -71.06);
			expect(filterStore.state.maxDistance).toBe(100);
		});

		it('resets page to 1 when location is set', () => {
			filterStore.setPage(5);
			filterStore.setLocation(42.36, -71.06);
			expect(filterStore.state.page).toBe(1);
		});

		it('clears location with clearLocation', () => {
			filterStore.setLocation(42.36, -71.06, 50);
			filterStore.clearLocation();
			expect(filterStore.state.latitude).toBeNull();
			expect(filterStore.state.longitude).toBeNull();
			expect(filterStore.state.maxDistance).toBeNull();
		});

		it('sets bounding box', () => {
			filterStore.setBoundingBox({ north: 43, south: 41, east: -70, west: -72 });
			expect(filterStore.state.northLat).toBe(43);
			expect(filterStore.state.southLat).toBe(41);
			expect(filterStore.state.eastLon).toBe(-70);
			expect(filterStore.state.westLon).toBe(-72);
		});

		it('resets page to 1 when bounding box is set', () => {
			filterStore.setPage(3);
			filterStore.setBoundingBox({ north: 43, south: 41, east: -70, west: -72 });
			expect(filterStore.state.page).toBe(1);
		});

		it('clears bounding box', () => {
			filterStore.setBoundingBox({ north: 43, south: 41, east: -70, west: -72 });
			filterStore.clearBoundingBox();
			expect(filterStore.state.northLat).toBeNull();
			expect(filterStore.state.southLat).toBeNull();
			expect(filterStore.state.eastLon).toBeNull();
			expect(filterStore.state.westLon).toBeNull();
		});

		it('resets page to 1 when bounding box is cleared', () => {
			filterStore.setBoundingBox({ north: 43, south: 41, east: -70, west: -72 });
			filterStore.setPage(4);
			filterStore.clearBoundingBox();
			expect(filterStore.state.page).toBe(1);
		});
	});

	// Pagination and Sorting

	describe('pagination and sorting', () => {
		it('sets page without resetting', () => {
			filterStore.setPage(5);
			expect(filterStore.state.page).toBe(5);
		});

		it('setPage does not reset to page 1', () => {
			filterStore.setFilter('search', 'catalina');
			filterStore.setPage(3);
			expect(filterStore.state.page).toBe(3);
		});

		it('sets sort with default direction', () => {
			filterStore.setSort('price');
			expect(filterStore.state.sortBy).toBe('price');
			expect(filterStore.state.sortDirection).toBe('desc');
		});

		it('sets sort with specified direction', () => {
			filterStore.setSort('price', 'asc');
			expect(filterStore.state.sortBy).toBe('price');
			expect(filterStore.state.sortDirection).toBe('asc');
		});

		it('resets page to 1 on sort change', () => {
			filterStore.setPage(5);
			filterStore.setSort('price');
			expect(filterStore.state.page).toBe(1);
		});
	});

	// Filter Count

	describe('filterCount', () => {
		it('returns 0 when all filters are at defaults', () => {
			expect(filterStore.filterCount).toBe(0);
		});

		it('counts search filter', () => {
			filterStore.setFilter('search', 'catalina');
			expect(filterStore.filterCount).toBe(1);
		});

		it('counts make filter', () => {
			filterStore.setFilter('make', ['Beneteau']);
			expect(filterStore.filterCount).toBe(1);
		});

		it('counts modified price range in listings mode', () => {
			filterStore.setFilter('priceRange', [50000, 200000]);
			expect(filterStore.filterCount).toBe(1);
		});

		it('counts boolean filters', () => {
			filterStore.setFilter('dealsOnly', true);
			filterStore.setFilter('blueWater', true);
			expect(filterStore.filterCount).toBe(2);
		});

		it('counts multiple active filters', () => {
			filterStore.setFilter('search', 'catalina');
			filterStore.setFilter('make', ['Catalina']);
			filterStore.setFilter('dealsOnly', true);
			filterStore.setFilter('priceRange', [50000, 300000]);
			expect(filterStore.filterCount).toBe(4);
		});

		it('does not count default range as active', () => {
			filterStore.setFilter('priceRange', [0, 5000000]);
			expect(filterStore.filterCount).toBe(0);
		});

		it('counts specifications-only filters in spec mode', () => {
			filterStore.setMode('specifications');
			filterStore.setFilter('hullType', ['Monohull']);
			expect(filterStore.filterCount).toBe(1);
		});

		it('does not count listings-only filters in spec mode', () => {
			filterStore.setMode('specifications');
			filterStore.setFilter('dealsOnly', true);
			expect(filterStore.filterCount).toBe(0);
		});

		it('does not count spec-only filters in listings mode', () => {
			filterStore.setFilter('hullType', ['Monohull']);
			expect(filterStore.filterCount).toBe(0);
		});
	});

	// Active Chips

	describe('activeChips', () => {
		it('returns empty array when no filters active', () => {
			expect(filterStore.activeChips).toEqual([]);
		});

		it('returns search chip', () => {
			filterStore.setFilter('search', 'catalina');
			const chips = filterStore.activeChips;
			expect(chips).toHaveLength(1);
			expect(chips[0].id).toBe('search');
			expect(chips[0].label).toBe('"catalina"');
			expect(chips[0].category).toBe('Search');
		});

		it('returns make chips for each make', () => {
			filterStore.setFilter('make', ['Beneteau', 'Jeanneau']);
			const chips = filterStore.activeChips;
			expect(chips).toHaveLength(2);
			expect(chips[0].id).toBe('make:Beneteau');
			expect(chips[1].id).toBe('make:Jeanneau');
		});

		it('returns model chip', () => {
			filterStore.setFilter('model', 'Oceanis 40');
			const chips = filterStore.activeChips;
			expect(chips).toHaveLength(1);
			expect(chips[0].id).toBe('model');
			expect(chips[0].label).toBe('Oceanis 40');
		});

		it('returns price range chip with both bounds modified', () => {
			filterStore.setFilter('priceRange', [50000, 200000]);
			const chips = filterStore.activeChips;
			const priceChip = chips.find(c => c.id === 'priceRange');
			expect(priceChip).toBeDefined();
			expect(priceChip!.label).toBe('$50k - $200k');
		});

		it('returns price range chip with only min modified', () => {
			filterStore.setFilter('priceRange', [100000, 5000000]);
			const chips = filterStore.activeChips;
			const priceChip = chips.find(c => c.id === 'priceRange');
			expect(priceChip).toBeDefined();
			expect(priceChip!.label).toBe('$100k+');
		});

		it('returns price range chip with only max modified', () => {
			filterStore.setFilter('priceRange', [0, 200000]);
			const chips = filterStore.activeChips;
			const priceChip = chips.find(c => c.id === 'priceRange');
			expect(priceChip).toBeDefined();
			expect(priceChip!.label).toBe('Up to $200k');
		});

		it('returns year range chip', () => {
			filterStore.setFilter('yearRange', [2000, 2020]);
			const chips = filterStore.activeChips;
			const yearChip = chips.find(c => c.id === 'yearRange');
			expect(yearChip).toBeDefined();
			expect(yearChip!.label).toBe('2000 - 2020');
		});

		it('returns blueWater chip', () => {
			filterStore.setFilter('blueWater', true);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'blueWater');
			expect(chip).toBeDefined();
			expect(chip!.label).toBe('Blue Water Capable');
		});

		it('returns dealsOnly chip in listings mode', () => {
			filterStore.setFilter('dealsOnly', true);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'dealsOnly');
			expect(chip).toBeDefined();
			expect(chip!.label).toBe('Deals Only');
		});

		it('returns recentlyReduced chip in listings mode', () => {
			filterStore.setFilter('recentlyReduced', true);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'recentlyReduced');
			expect(chip).toBeDefined();
			expect(chip!.label).toBe('Recently Reduced');
		});

		it('returns hasImages chip when true', () => {
			filterStore.setFilter('hasImages', true);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'hasImages');
			expect(chip).toBeDefined();
			expect(chip!.label).toBe('Has Photos');
		});

		it('does not return hasImages chip when false', () => {
			filterStore.setFilter('hasImages', false);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'hasImages');
			expect(chip).toBeUndefined();
		});

		it('returns location chip when lat/lon/distance set', () => {
			filterStore.setLocation(42.36, -71.06, 50);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'location');
			expect(chip).toBeDefined();
			expect(chip!.label).toBe('Within 50 mi');
		});

		it('returns bounding box chip', () => {
			filterStore.setBoundingBox({ north: 43, south: 41, east: -70, west: -72 });
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'boundingBox');
			expect(chip).toBeDefined();
			expect(chip!.label).toBe('Map Area');
		});

		it('returns accommodation chips', () => {
			filterStore.setFilter('minBerths', 4);
			filterStore.setFilter('minCabins', 2);
			filterStore.setFilter('minHeads', 1);
			const chips = filterStore.activeChips;
			expect(chips.find(c => c.id === 'minBerths')!.label).toBe('4+ Berths');
			expect(chips.find(c => c.id === 'minCabins')!.label).toBe('2+ Cabins');
			expect(chips.find(c => c.id === 'minHeads')!.label).toBe('1+ Heads');
		});

		it('returns hullMaterial chips', () => {
			filterStore.setFilter('hullMaterial', ['Fiberglass']);
			const chips = filterStore.activeChips;
			expect(chips.find(c => c.id === 'hullMaterial:Fiberglass')).toBeDefined();
		});

		it('returns daysOnMarket chip in listings mode', () => {
			filterStore.setFilter('daysOnMarket', 30);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'daysOnMarket');
			expect(chip).toBeDefined();
			expect(chip!.label).toBe('< 30 days');
		});

		it('returns hullType chips in specifications mode', () => {
			filterStore.setMode('specifications');
			filterStore.setFilter('hullType', ['Monohull']);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'hullType:Monohull');
			expect(chip).toBeDefined();
			expect(chip!.category).toBe('Hull Type');
		});

		it('does not return hullType chips in listings mode', () => {
			filterStore.setFilter('hullType', ['Monohull']);
			const chips = filterStore.activeChips;
			const chip = chips.find(c => c.id === 'hullType:Monohull');
			expect(chip).toBeUndefined();
		});
	});

	// removeFilter()

	describe('removeFilter()', () => {
		it('removes search filter', () => {
			filterStore.setFilter('search', 'catalina');
			filterStore.removeFilter('search');
			expect(filterStore.state.search).toBe('');
		});

		it('removes a specific make from the array', () => {
			filterStore.setFilter('make', ['Beneteau', 'Jeanneau']);
			filterStore.removeFilter('make:Beneteau');
			expect(filterStore.state.make).toEqual(['Jeanneau']);
		});

		it('removes model filter', () => {
			filterStore.setFilter('model', 'Oceanis 40');
			filterStore.removeFilter('model');
			expect(filterStore.state.model).toBe('');
		});

		it('resets priceRange to default', () => {
			filterStore.setFilter('priceRange', [50000, 200000]);
			filterStore.removeFilter('priceRange');
			expect(filterStore.state.priceRange).toEqual([0, 5000000]);
		});

		it('resets yearRange to default', () => {
			filterStore.setFilter('yearRange', [2000, 2020]);
			filterStore.removeFilter('yearRange');
			expect(filterStore.state.yearRange).toEqual([1960, currentYear]);
		});

		it('resets lengthRange to default', () => {
			filterStore.setFilter('lengthRange', [30, 50]);
			filterStore.removeFilter('lengthRange');
			expect(filterStore.state.lengthRange).toEqual([20, 80]);
		});

		it('removes blueWater boolean', () => {
			filterStore.setFilter('blueWater', true);
			filterStore.removeFilter('blueWater');
			expect(filterStore.state.blueWater).toBe(false);
		});

		it('removes dealsOnly boolean', () => {
			filterStore.setFilter('dealsOnly', true);
			filterStore.removeFilter('dealsOnly');
			expect(filterStore.state.dealsOnly).toBe(false);
		});

		it('removes recentlyReduced boolean', () => {
			filterStore.setFilter('recentlyReduced', true);
			filterStore.removeFilter('recentlyReduced');
			expect(filterStore.state.recentlyReduced).toBe(false);
		});

		it('removes hasImages nullable', () => {
			filterStore.setFilter('hasImages', true);
			filterStore.removeFilter('hasImages');
			expect(filterStore.state.hasImages).toBeNull();
		});

		it('removes daysOnMarket', () => {
			filterStore.setFilter('daysOnMarket', 30);
			filterStore.removeFilter('daysOnMarket');
			expect(filterStore.state.daysOnMarket).toBeNull();
		});

		it('removes location via clearLocation', () => {
			filterStore.setLocation(42.36, -71.06, 50);
			filterStore.removeFilter('location');
			expect(filterStore.state.latitude).toBeNull();
			expect(filterStore.state.longitude).toBeNull();
			expect(filterStore.state.maxDistance).toBeNull();
		});

		it('removes bounding box via clearBoundingBox', () => {
			filterStore.setBoundingBox({ north: 43, south: 41, east: -70, west: -72 });
			filterStore.removeFilter('boundingBox');
			expect(filterStore.state.northLat).toBeNull();
		});

		it('removes minBerths', () => {
			filterStore.setFilter('minBerths', 4);
			filterStore.removeFilter('minBerths');
			expect(filterStore.state.minBerths).toBeNull();
		});

		it('removes minCabins', () => {
			filterStore.setFilter('minCabins', 2);
			filterStore.removeFilter('minCabins');
			expect(filterStore.state.minCabins).toBeNull();
		});

		it('removes minHeads', () => {
			filterStore.setFilter('minHeads', 1);
			filterStore.removeFilter('minHeads');
			expect(filterStore.state.minHeads).toBeNull();
		});

		it('removes minBlueWaterRating', () => {
			filterStore.setFilter('minBlueWaterRating', 7);
			filterStore.removeFilter('minBlueWaterRating');
			expect(filterStore.state.minBlueWaterRating).toBeNull();
		});

		it('resets page to 1 on remove', () => {
			filterStore.setFilter('search', 'catalina');
			filterStore.setPage(5);
			filterStore.removeFilter('search');
			expect(filterStore.state.page).toBe(1);
		});
	});

	// resetFilters()

	describe('resetFilters()', () => {
		it('restores all filters to default state', () => {
			filterStore.setFilter('search', 'catalina');
			filterStore.setFilter('make', ['Beneteau']);
			filterStore.setFilter('dealsOnly', true);
			filterStore.setFilter('priceRange', [50000, 200000]);
			filterStore.setLocation(42.36, -71.06, 50);

			filterStore.resetFilters();

			expect(filterStore.state.search).toBe('');
			expect(filterStore.state.make).toEqual([]);
			expect(filterStore.state.dealsOnly).toBe(false);
			expect(filterStore.state.priceRange).toEqual([0, 5000000]);
			expect(filterStore.state.latitude).toBeNull();
		});

		it('preserves current mode on reset', () => {
			filterStore.setMode('specifications');
			filterStore.setFilter('search', 'test');
			filterStore.resetFilters();
			expect(filterStore.mode).toBe('specifications');
		});

		it('resets page to 1', () => {
			filterStore.setPage(5);
			filterStore.resetFilters();
			expect(filterStore.state.page).toBe(1);
		});

		it('resets sortBy to mode default', () => {
			filterStore.setSort('price', 'asc');
			filterStore.resetFilters();
			expect(filterStore.state.sortBy).toBe('updated');
		});

		it('resets sortBy to name in specifications mode', () => {
			filterStore.setMode('specifications');
			filterStore.setSort('length', 'asc');
			filterStore.resetFilters();
			expect(filterStore.state.sortBy).toBe('name');
		});

		it('results in filterCount of 0', () => {
			filterStore.setFilter('search', 'test');
			filterStore.setFilter('dealsOnly', true);
			filterStore.resetFilters();
			expect(filterStore.filterCount).toBe(0);
		});
	});

	// applyPreset()

	describe('applyPreset()', () => {
		it('applies a preset configuration', () => {
			filterStore.applyPreset({
				search: 'bluewater cruiser',
				blueWater: true,
				lengthRange: [35, 55],
			});
			expect(filterStore.state.search).toBe('bluewater cruiser');
			expect(filterStore.state.blueWater).toBe(true);
			expect(filterStore.state.lengthRange).toEqual([35, 55]);
		});

		it('resets non-preset filters to defaults', () => {
			filterStore.setFilter('dealsOnly', true);
			filterStore.applyPreset({ search: 'cruiser' });
			expect(filterStore.state.dealsOnly).toBe(false);
		});

		it('preserves current mode', () => {
			filterStore.setMode('specifications');
			filterStore.applyPreset({ search: 'cruiser' });
			expect(filterStore.mode).toBe('specifications');
		});

		it('resets page to 1', () => {
			filterStore.setPage(5);
			filterStore.applyPreset({ search: 'cruiser' });
			expect(filterStore.state.page).toBe(1);
		});
	});

	// toListingSearchRequest

	describe('toListingSearchRequest', () => {
		it('includes pagination by default', () => {
			const req = filterStore.toListingSearchRequest;
			expect(req.page).toBe(1);
			expect(req.pageSize).toBe(20);
		});

		it('includes sort info', () => {
			const req = filterStore.toListingSearchRequest;
			expect(req.sortBy).toBe('updated');
			expect(req.sortDirection).toBe('desc');
		});

		it('does not include query when search is empty', () => {
			const req = filterStore.toListingSearchRequest;
			expect(req.query).toBeUndefined();
		});

		it('includes query when search is set', () => {
			filterStore.setFilter('search', 'catalina');
			const req = filterStore.toListingSearchRequest;
			expect(req.query).toBe('catalina');
		});

		it('includes makes when set', () => {
			filterStore.setFilter('make', ['Beneteau', 'Jeanneau']);
			const req = filterStore.toListingSearchRequest;
			expect(req.makes).toEqual(['Beneteau', 'Jeanneau']);
		});

		it('does not include makes when empty', () => {
			const req = filterStore.toListingSearchRequest;
			expect(req.makes).toBeUndefined();
		});

		it('includes price range only when modified', () => {
			const defaultReq = filterStore.toListingSearchRequest;
			expect(defaultReq.minPrice).toBeUndefined();
			expect(defaultReq.maxPrice).toBeUndefined();

			filterStore.setFilter('priceRange', [50000, 200000]);
			const req = filterStore.toListingSearchRequest;
			expect(req.minPrice).toBe(50000);
			expect(req.maxPrice).toBe(200000);
		});

		it('includes length range only when modified', () => {
			filterStore.setFilter('lengthRange', [30, 50]);
			const req = filterStore.toListingSearchRequest;
			expect(req.minLength).toBe(30);
			expect(req.maxLength).toBe(50);
		});

		it('includes year range only when modified', () => {
			filterStore.setFilter('yearRange', [2000, 2020]);
			const req = filterStore.toListingSearchRequest;
			expect(req.minYear).toBe(2000);
			expect(req.maxYear).toBe(2020);
		});

		it('includes boolean flags when set', () => {
			filterStore.setFilter('dealsOnly', true);
			filterStore.setFilter('recentlyReduced', true);
			filterStore.setFilter('hasImages', true);
			const req = filterStore.toListingSearchRequest;
			expect(req.dealsOnly).toBe(true);
			expect(req.recentlyReduced).toBe(true);
			expect(req.hasImages).toBe(true);
		});

		it('does not include boolean flags when default', () => {
			const req = filterStore.toListingSearchRequest;
			expect(req.dealsOnly).toBeUndefined();
			expect(req.recentlyReduced).toBeUndefined();
			expect(req.hasImages).toBeUndefined();
		});

		it('includes geographic fields when location is set', () => {
			filterStore.setLocation(42.36, -71.06, 50);
			const req = filterStore.toListingSearchRequest;
			expect(req.latitude).toBe(42.36);
			expect(req.longitude).toBe(-71.06);
			expect(req.maxDistance).toBe(50);
		});

		it('includes bounding box when set', () => {
			filterStore.setBoundingBox({ north: 43, south: 41, east: -70, west: -72 });
			const req = filterStore.toListingSearchRequest;
			expect(req.northLat).toBe(43);
			expect(req.southLat).toBe(41);
			expect(req.eastLon).toBe(-70);
			expect(req.westLon).toBe(-72);
		});

		it('includes accommodation filters when set', () => {
			filterStore.setFilter('minBerths', 4);
			filterStore.setFilter('minCabins', 2);
			filterStore.setFilter('minHeads', 1);
			const req = filterStore.toListingSearchRequest;
			expect(req.minBerths).toBe(4);
			expect(req.minCabins).toBe(2);
			expect(req.minHeads).toBe(1);
		});

		it('includes bluewater flag and rating when set', () => {
			filterStore.setFilter('blueWater', true);
			filterStore.setFilter('minBlueWaterRating', 7);
			const req = filterStore.toListingSearchRequest;
			expect(req.bluewaterOnly).toBe(true);
			expect(req.minBluewaterRating).toBe(7);
		});

		it('includes engine ranges when modified', () => {
			filterStore.setFilter('engineHoursRange', [100, 5000]);
			filterStore.setFilter('engineHPRange', [20, 300]);
			const req = filterStore.toListingSearchRequest;
			expect(req.minEngineHours).toBe(100);
			expect(req.maxEngineHours).toBe(5000);
			expect(req.minEngineHP).toBe(20);
			expect(req.maxEngineHP).toBe(300);
		});

		it('includes array filters', () => {
			filterStore.setFilter('hullMaterial', ['Fiberglass']);
			filterStore.setFilter('condition', ['Used']);
			filterStore.setFilter('sources', ['YachtWorld']);
			const req = filterStore.toListingSearchRequest;
			expect(req.hullMaterials).toEqual(['Fiberglass']);
			expect(req.conditions).toEqual(['Used']);
			expect(req.sources).toEqual(['YachtWorld']);
		});

		it('includes displacement range when modified', () => {
			filterStore.setFilter('displacementRange', [5000, 50000]);
			const req = filterStore.toListingSearchRequest;
			expect(req.minDisplacement).toBe(5000);
			expect(req.maxDisplacement).toBe(50000);
		});

		it('includes draft range when modified', () => {
			filterStore.setFilter('draftRange', [3, 8]);
			const req = filterStore.toListingSearchRequest;
			expect(req.minDraft).toBe(3);
			expect(req.maxDraft).toBe(8);
		});

		it('includes beam range when modified', () => {
			filterStore.setFilter('beamRange', [8, 15]);
			const req = filterStore.toListingSearchRequest;
			expect(req.minBeam).toBe(8);
			expect(req.maxBeam).toBe(15);
		});
	});

	// toSpecsSearchRequest

	describe('toSpecsSearchRequest', () => {
		beforeEach(() => {
			filterStore.setMode('specifications');
		});

		it('includes pagination by default', () => {
			const req = filterStore.toSpecsSearchRequest;
			expect(req.page).toBe(1);
			expect(req.pageSize).toBe(20);
		});

		it('includes query when search is set', () => {
			filterStore.setFilter('search', 'catalina');
			const req = filterStore.toSpecsSearchRequest;
			expect(req.query).toBe('catalina');
		});

		it('includes makes', () => {
			filterStore.setFilter('make', ['Catalina']);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.makes).toEqual(['Catalina']);
		});

		it('includes hullTypes', () => {
			filterStore.setFilter('hullType', ['Monohull']);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.hullTypes).toEqual(['Monohull']);
		});

		it('includes designer as array', () => {
			filterStore.setFilter('designer', ['Robert Perry']);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.designers).toEqual(['Robert Perry']);
		});

		it('includes multiple designers as array', () => {
			filterStore.setFilter('designer', ['Robert Perry', 'Bill Crealock']);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.designers).toEqual(['Robert Perry', 'Bill Crealock']);
		});

		it('includes builder as array', () => {
			filterStore.setFilter('builder', ['Hallberg-Rassy']);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.builders).toEqual(['Hallberg-Rassy']);
		});

		it('includes length range when modified', () => {
			filterStore.setFilter('lengthRange', [30, 50]);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.minLength).toBe(30);
			expect(req.maxLength).toBe(50);
		});

		it('includes bluewater rating when blueWater is true', () => {
			filterStore.setFilter('blueWater', true);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.minBluewaterRating).toBe(7);
		});

		it('includes specific bluewater rating when set', () => {
			filterStore.setFilter('minBlueWaterRating', 8);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.minBluewaterRating).toBe(8);
		});

		it('includes displacement range when modified', () => {
			filterStore.setFilter('displacementRange', [5000, 50000]);
			const req = filterStore.toSpecsSearchRequest;
			expect(req.minDisplacement).toBe(5000);
			expect(req.maxDisplacement).toBe(50000);
		});
	});

	// hasActiveFilters (filterCount > 0)

	describe('hasActiveFilters (filterCount > 0)', () => {
		it('returns false (0) when all defaults', () => {
			expect(filterStore.filterCount).toBe(0);
		});

		it('returns true (> 0) when search is set', () => {
			filterStore.setFilter('search', 'test');
			expect(filterStore.filterCount).toBeGreaterThan(0);
		});

		it('returns true (> 0) when any boolean is active', () => {
			filterStore.setFilter('recentlyReduced', true);
			expect(filterStore.filterCount).toBeGreaterThan(0);
		});

		it('returns false (0) after reset', () => {
			filterStore.setFilter('search', 'test');
			filterStore.setFilter('dealsOnly', true);
			filterStore.resetFilters();
			expect(filterStore.filterCount).toBe(0);
		});
	});
});
