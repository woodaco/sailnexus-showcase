// Minimal query-state store for the recommendations filter UI.
//
// The recommendations page itself owns a `filters` object (single-select
// state, etc.) for backwards compatibility with existing callers and the
// `RecommendationFilters` component prop contract. This store holds the
// multi-select query slices that were added by T-0182:
//
//   - states:    US-state multi-select
//   - makes:     boat-make multi-select (autocompleted from
//                /api/listings/filter-options when available)
//   - boatTypes: boat-type multi-select (fixed enum)
//
// The component below reads/writes this store directly and merges the
// values into the outgoing `RecommendationFilters` payload on apply.

import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';

const log = logger.scoped('RecommendationStore');

export interface RecommendationQueryState {
  states: string[];
  makes: string[];
  boatTypes: string[];
}

function createRecommendationQueryState() {
  let states = $state<string[]>([]);
  let makes = $state<string[]>([]);
  let boatTypes = $state<string[]>([]);
  let availableMakes = $state<string[]>([]);
  let makesLoaded = $state(false);
  let makesLoading = $state(false);

  return {
    get states() { return states; },
    set states(value: string[]) { states = value; },

    get makes() { return makes; },
    set makes(value: string[]) { makes = value; },

    get boatTypes() { return boatTypes; },
    set boatTypes(value: string[]) { boatTypes = value; },

    get availableMakes() { return availableMakes; },
    get makesLoading() { return makesLoading; },

    toggleState(value: string) {
      states = states.includes(value)
        ? states.filter((s) => s !== value)
        : [...states, value];
    },

    toggleMake(value: string) {
      makes = makes.includes(value)
        ? makes.filter((m) => m !== value)
        : [...makes, value];
    },

    toggleBoatType(value: string) {
      boatTypes = boatTypes.includes(value)
        ? boatTypes.filter((t) => t !== value)
        : [...boatTypes, value];
    },

    reset() {
      states = [];
      makes = [];
      boatTypes = [];
      availableMakes = [];
      makesLoaded = false;
      makesLoading = false;
    },

    hydrateFrom(filters: { state?: string; makes?: string[]; boatTypes?: string[] }) {
      if (filters.state) states = [filters.state];
      if (filters.makes) makes = [...filters.makes];
      if (filters.boatTypes) boatTypes = [...filters.boatTypes];
    },

    async loadAvailableMakes(): Promise<void> {
      if (makesLoaded || makesLoading) return;
      makesLoading = true;
      try {
        const response = await apiService.getBoatListingFilterOptions();
        if (response.success && response.data?.makes) {
          availableMakes = [...response.data.makes].sort((a, b) =>
            a.localeCompare(b)
          );
          makesLoaded = true;
        }
      } catch (e) {
        // Non-fatal — the component falls back to the curated popular-makes list and free-text input.
        log.debug('Filter-options endpoint unavailable; using curated popular-makes fallback', { error: e });
      } finally {
        makesLoading = false;
      }
    }
  };
}

export const recommendationQueryState = createRecommendationQueryState();
