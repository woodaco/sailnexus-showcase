import { appStore } from '../appStore.svelte';
import type { ViewType } from '../appStore.svelte';

describe('appStore', () => {
  afterEach(() => {
    appStore.reset();
  });

  describe('initial state', () => {
    it('has currentView set to "globe"', () => {
      expect(appStore.currentView).toBe('globe');
    });

    it('has isLoading set to false', () => {
      expect(appStore.isLoading).toBe(false);
    });

    it('has isMobile set to false', () => {
      expect(appStore.isMobile).toBe(false);
    });

    it('has sidebarOpen set to false', () => {
      expect(appStore.sidebarOpen).toBe(false);
    });

    it('has searchQuery set to empty string', () => {
      expect(appStore.searchQuery).toBe('');
    });

    it('has selectedBoatId set to null', () => {
      expect(appStore.selectedBoatId).toBeNull();
    });
  });

  describe('setView()', () => {
    it('updates currentView to the given view', () => {
      appStore.setView('search');
      expect(appStore.currentView).toBe('search');
    });

    it('accepts all valid view types', () => {
      const views: ViewType[] = ['globe', 'search', 'dashboard', 'boat-details', 'comparison', 'analytics'];
      for (const view of views) {
        appStore.setView(view);
        expect(appStore.currentView).toBe(view);
      }
    });
  });

  describe('setLoading()', () => {
    it('sets isLoading to true', () => {
      appStore.setLoading(true);
      expect(appStore.isLoading).toBe(true);
    });

    it('sets isLoading to false', () => {
      appStore.setLoading(true);
      appStore.setLoading(false);
      expect(appStore.isLoading).toBe(false);
    });
  });

  describe('setMobile()', () => {
    it('sets isMobile to true', () => {
      appStore.setMobile(true);
      expect(appStore.isMobile).toBe(true);
    });

    it('sets isMobile to false', () => {
      appStore.setMobile(true);
      appStore.setMobile(false);
      expect(appStore.isMobile).toBe(false);
    });
  });

  describe('toggleSidebar()', () => {
    it('opens sidebar when it is closed', () => {
      expect(appStore.sidebarOpen).toBe(false);
      appStore.toggleSidebar();
      expect(appStore.sidebarOpen).toBe(true);
    });

    it('closes sidebar when it is open', () => {
      appStore.toggleSidebar();
      expect(appStore.sidebarOpen).toBe(true);
      appStore.toggleSidebar();
      expect(appStore.sidebarOpen).toBe(false);
    });
  });

  describe('setSidebarOpen()', () => {
    it('opens the sidebar', () => {
      appStore.setSidebarOpen(true);
      expect(appStore.sidebarOpen).toBe(true);
    });

    it('closes the sidebar', () => {
      appStore.setSidebarOpen(true);
      appStore.setSidebarOpen(false);
      expect(appStore.sidebarOpen).toBe(false);
    });
  });

  describe('setSearchQuery()', () => {
    it('updates searchQuery', () => {
      appStore.setSearchQuery('catamaran');
      expect(appStore.searchQuery).toBe('catamaran');
    });

    it('can set query to empty string', () => {
      appStore.setSearchQuery('test');
      appStore.setSearchQuery('');
      expect(appStore.searchQuery).toBe('');
    });
  });

  describe('selectBoat()', () => {
    it('sets selectedBoatId to the given id', () => {
      appStore.selectBoat('boat-123');
      expect(appStore.selectedBoatId).toBe('boat-123');
    });

    it('changes currentView to boat-details', () => {
      appStore.setView('search');
      appStore.selectBoat('boat-456');
      expect(appStore.currentView).toBe('boat-details');
    });
  });

  describe('reset()', () => {
    it('restores all state to initial values', () => {
      appStore.setView('search');
      appStore.setLoading(true);
      appStore.setMobile(true);
      appStore.setSidebarOpen(true);
      appStore.setSearchQuery('test');
      appStore.selectBoat('boat-1');

      appStore.reset();

      expect(appStore.currentView).toBe('globe');
      expect(appStore.isLoading).toBe(false);
      expect(appStore.isMobile).toBe(false);
      expect(appStore.sidebarOpen).toBe(false);
      expect(appStore.searchQuery).toBe('');
      expect(appStore.selectedBoatId).toBeNull();
    });
  });
});
