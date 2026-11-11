/**
 * Boat comparison store — owns the comparison trays for both boat listings
 * and boat models, including session-storage persistence so the user's
 * comparison survives navigation between routes.
 *
 * Extracted from boatStore as part of Phase F2 store consolidation. The
 * boatStore re-exports the methods here as a facade, so existing call
 * sites (`boatStore.addToComparison`, `boatStore.comparisonBoats`, etc.)
 * keep working unchanged.
 *
 * UI feedback (toasts) is the responsibility of the calling component —
 * the store mutates state only. This lets each call site provide the
 * most contextual feedback (e.g. the boat detail page surfaces a
 * "View comparison" action link, whereas a quick-add from a list view
 * uses a shorter confirmation).
 */
import { LocalStorageKeys } from '../constants/localStorage';
import type { Boat, BoatListing } from '../types/boat';

const COMPARISON_BOATS_KEY = LocalStorageKeys.ComparisonBoats;
const COMPARISON_MODELS_KEY = LocalStorageKeys.ComparisonModels;
const MAX_COMPARISON = 3;

function loadFromSession<T>(key: string): T[] {
  if (typeof window === 'undefined') return [];
  try {
    const stored = sessionStorage.getItem(key);
    if (stored) {
      const parsed = JSON.parse(stored);
      return Array.isArray(parsed) ? parsed : [];
    }
  } catch {
    // ignore parse errors
  }
  return [];
}

function saveToSession<T>(key: string, items: T[]): void {
  if (typeof window === 'undefined') return;
  try {
    sessionStorage.setItem(key, JSON.stringify(items));
  } catch {
    // ignore storage errors
  }
}

function createBoatComparisonStore() {
  const state = $state({
    listings: loadFromSession<BoatListing>(COMPARISON_BOATS_KEY),
    models: loadFromSession<Boat>(COMPARISON_MODELS_KEY),
  });

  return {
    get listings() { return state.listings; },
    get models() { return state.models; },

    addListing(boat: BoatListing) {
      if (state.listings.find(b => b.id === boat.id)) return;
      if (state.listings.length >= MAX_COMPARISON) {
        state.listings = [boat, ...state.listings.slice(0, MAX_COMPARISON - 1)];
      } else {
        state.listings = [boat, ...state.listings];
      }
      saveToSession(COMPARISON_BOATS_KEY, state.listings);
    },

    removeListing(boatId: number | string) {
      const id = typeof boatId === 'string' ? parseInt(boatId, 10) : boatId;
      state.listings = state.listings.filter(b => b.id !== id);
      saveToSession(COMPARISON_BOATS_KEY, state.listings);
    },

    clearListings() {
      state.listings = [];
      saveToSession(COMPARISON_BOATS_KEY, state.listings);
    },

    addModel(boat: Boat) {
      if (state.models.find(b => b.id === boat.id)) return;
      if (state.models.length >= MAX_COMPARISON) {
        state.models = [boat, ...state.models.slice(0, MAX_COMPARISON - 1)];
      } else {
        state.models = [boat, ...state.models];
      }
      saveToSession(COMPARISON_MODELS_KEY, state.models);
    },

    removeModel(boatId: number | string) {
      const id = typeof boatId === 'string' ? parseInt(boatId, 10) : boatId;
      state.models = state.models.filter(b => b.id !== id);
      saveToSession(COMPARISON_MODELS_KEY, state.models);
    },

    clearModels() {
      state.models = [];
      saveToSession(COMPARISON_MODELS_KEY, state.models);
    },

    /** Reset both comparison trays. Used on logout. */
    reset() {
      state.listings = [];
      state.models = [];
      if (typeof window !== 'undefined') {
        try {
          sessionStorage.removeItem(COMPARISON_BOATS_KEY);
          sessionStorage.removeItem(COMPARISON_MODELS_KEY);
        } catch {
          // ignore
        }
      }
    },
  };
}

export const boatComparisonStore = createBoatComparisonStore();
