export type ViewType = 'globe' | 'search' | 'dashboard' | 'boat-details' | 'comparison' | 'analytics';

export interface AppState {
  currentView: ViewType;
  isLoading: boolean;
  isMobile: boolean;
  sidebarOpen: boolean;
  searchQuery: string;
  selectedBoatId: string | null;
}

// Main app state using Svelte 5 runes
const initialState: AppState = {
  currentView: 'globe',
  isLoading: false,
  isMobile: false,
  sidebarOpen: false,
  searchQuery: '',
  selectedBoatId: null
};

function createAppStore() {
  let state = $state(initialState);

  return {
    get currentView() { return state.currentView; },
    get isLoading() { return state.isLoading; },
    get isMobile() { return state.isMobile; },
    get sidebarOpen() { return state.sidebarOpen; },
    get searchQuery() { return state.searchQuery; },
    get selectedBoatId() { return state.selectedBoatId; },
    get state() { return state; },

    setView: (view: ViewType) => { state.currentView = view; },
    setLoading: (isLoading: boolean) => { state.isLoading = isLoading; },
    setMobile: (isMobile: boolean) => { state.isMobile = isMobile; },
    toggleSidebar: () => { state.sidebarOpen = !state.sidebarOpen; },
    setSidebarOpen: (open: boolean) => { state.sidebarOpen = open; },
    setSearchQuery: (query: string) => { state.searchQuery = query; },
    selectBoat: (boatId: string) => {
      state.selectedBoatId = boatId;
      state.currentView = 'boat-details';
    },
    reset: () => { state = { ...initialState }; }
  };
}

export const appStore = createAppStore();

// Client-side analytics event tracker using Svelte 5 runes
export interface AnalyticsEvent {
  id: string;
  type: string;
  data: Record<string, unknown>;
  timestamp: Date;
}

function createClientAnalyticsStore() {
  let events = $state<AnalyticsEvent[]>([]);

  return {
    get events() { return events; },
    track: (type: string, data: Record<string, unknown> = {}) => {
      const event: AnalyticsEvent = {
        id: crypto.randomUUID(),
        type,
        data,
        timestamp: new Date()
      };

      events = [event, ...events.slice(0, 99)]; // Keep last 100 events

      // Send to analytics service if available
      if (typeof window !== 'undefined' && window.gtag) {
        window.gtag('event', type, data);
      }
    },
    clear: () => { events = []; }
  };
}

export const clientAnalyticsStore = createClientAnalyticsStore();
