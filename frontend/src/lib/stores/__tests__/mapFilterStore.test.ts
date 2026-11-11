import type { MapBounds } from '../mapFilterStore.svelte';

// Re-import fresh store for each test to avoid state leaking between tests.
async function freshMapFilterStore() {
  vi.resetModules();
  const mod = await import('../mapFilterStore.svelte');
  return mod.mapFilterStore;
}

const sampleViewport: MapBounds = {
  north: 42.5,
  south: 41.0,
  east: -70.0,
  west: -71.5,
};

const sampleDrawnShape: MapBounds = {
  north: 42.0,
  south: 41.5,
  east: -70.2,
  west: -71.0,
};

describe('MapFilterStore', () => {
  describe('initial state', () => {
    it('should have viewport as null', async () => {
      const store = await freshMapFilterStore();
      expect(store.viewport).toBeNull();
    });

    it('should have syncViewportWithSearch as false', async () => {
      const store = await freshMapFilterStore();
      expect(store.syncViewportWithSearch).toBe(false);
    });

    it('should have drawingMode as none', async () => {
      const store = await freshMapFilterStore();
      expect(store.drawingMode).toBe('none');
    });

    it('should have drawnShape as null', async () => {
      const store = await freshMapFilterStore();
      expect(store.drawnShape).toBeNull();
    });

    it('should have showSearchAreaButton as false', async () => {
      const store = await freshMapFilterStore();
      expect(store.showSearchAreaButton).toBe(false);
    });

    it('should have viewportChanged as false', async () => {
      const store = await freshMapFilterStore();
      expect(store.viewportChanged).toBe(false);
    });

    it('should have estimatedCount as null', async () => {
      const store = await freshMapFilterStore();
      expect(store.estimatedCount).toBeNull();
    });

    it('should have isLoading as false', async () => {
      const store = await freshMapFilterStore();
      expect(store.isLoading).toBe(false);
    });

    it('should have activeBounds as null when no viewport or drawn shape', async () => {
      const store = await freshMapFilterStore();
      expect(store.activeBounds).toBeNull();
    });
  });

  describe('setViewport', () => {
    it('should update viewport bounds', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      expect(store.viewport).toEqual(sampleViewport);
    });

    it('should set viewportChanged to true when viewport is first set', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      expect(store.viewportChanged).toBe(true);
    });

    it('should set showSearchAreaButton to true when viewport changes and sync is off', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      expect(store.showSearchAreaButton).toBe(true);
    });

    it('should not show search area button when sync is enabled', async () => {
      const store = await freshMapFilterStore();
      store.setSyncViewportWithSearch(true);
      store.setViewport(sampleViewport);
      expect(store.showSearchAreaButton).toBe(false);
    });

    it('should detect change when bounds differ from current viewport', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      store.clearViewportChanged();

      const newBounds: MapBounds = {
        north: 43.0,
        south: 41.5,
        east: -69.5,
        west: -72.0,
      };
      store.setViewport(newBounds);
      expect(store.viewportChanged).toBe(true);
    });

    it('should not detect change when bounds are identical to current viewport', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      store.clearViewportChanged();

      store.setViewport({ ...sampleViewport });
      expect(store.viewportChanged).toBe(false);
    });
  });

  describe('activeBounds priority', () => {
    it('should return viewport when no drawn shape exists', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      expect(store.activeBounds).toEqual(sampleViewport);
    });

    it('should return drawn shape when it exists (priority over viewport)', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      store.setDrawnShape(sampleDrawnShape);
      expect(store.activeBounds).toEqual(sampleDrawnShape);
    });

    it('should fall back to viewport when drawn shape is cleared', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      store.setDrawnShape(sampleDrawnShape);
      store.clearDrawnShape();
      expect(store.activeBounds).toEqual(sampleViewport);
    });
  });

  describe('setDrawingMode', () => {
    it('should update drawing mode to rectangle', async () => {
      const store = await freshMapFilterStore();
      store.setDrawingMode('rectangle');
      expect(store.drawingMode).toBe('rectangle');
    });

    it('should update drawing mode to polygon', async () => {
      const store = await freshMapFilterStore();
      store.setDrawingMode('polygon');
      expect(store.drawingMode).toBe('polygon');
    });

    it('should clear drawn shape when mode is set to none', async () => {
      const store = await freshMapFilterStore();
      store.setDrawnShape(sampleDrawnShape);
      store.setDrawingMode('none');
      expect(store.drawnShape).toBeNull();
    });

    it('should preserve existing drawn shape when mode is set to rectangle', async () => {
      const store = await freshMapFilterStore();
      store.setDrawnShape(sampleDrawnShape);
      // Note: setDrawnShape sets mode to 'none', so we set the shape directly via state
      // Actually, after setDrawnShape, drawnShape is set and mode is 'none'.
      // Setting mode to 'rectangle' should keep drawnShape because mode !== 'none'
      store.setDrawingMode('rectangle');
      expect(store.drawnShape).toEqual(sampleDrawnShape);
    });
  });

  describe('setDrawnShape', () => {
    it('should set the drawn shape bounds', async () => {
      const store = await freshMapFilterStore();
      store.setDrawnShape(sampleDrawnShape);
      expect(store.drawnShape).toEqual(sampleDrawnShape);
    });

    it('should reset drawing mode to none when shape is set', async () => {
      const store = await freshMapFilterStore();
      store.setDrawingMode('rectangle');
      store.setDrawnShape(sampleDrawnShape);
      expect(store.drawingMode).toBe('none');
    });

    it('should accept null to clear the shape', async () => {
      const store = await freshMapFilterStore();
      store.setDrawnShape(sampleDrawnShape);
      store.setDrawnShape(null);
      expect(store.drawnShape).toBeNull();
    });
  });

  describe('clearDrawnShape', () => {
    it('should remove the drawn shape', async () => {
      const store = await freshMapFilterStore();
      store.setDrawnShape(sampleDrawnShape);
      store.clearDrawnShape();
      expect(store.drawnShape).toBeNull();
    });
  });

  describe('setSyncViewportWithSearch', () => {
    it('should enable sync mode', async () => {
      const store = await freshMapFilterStore();
      store.setSyncViewportWithSearch(true);
      expect(store.syncViewportWithSearch).toBe(true);
    });

    it('should disable sync mode', async () => {
      const store = await freshMapFilterStore();
      store.setSyncViewportWithSearch(true);
      store.setSyncViewportWithSearch(false);
      expect(store.syncViewportWithSearch).toBe(false);
    });

    it('should hide search area button when sync is enabled', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      expect(store.showSearchAreaButton).toBe(true);

      store.setSyncViewportWithSearch(true);
      expect(store.showSearchAreaButton).toBe(false);
    });

    it('should show search area button when sync is disabled and viewport has changed', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      store.setSyncViewportWithSearch(true);
      // viewportChanged is still true from setViewport
      store.setSyncViewportWithSearch(false);
      expect(store.showSearchAreaButton).toBe(true);
    });
  });

  describe('clearViewportChanged', () => {
    it('should reset viewportChanged to false', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      expect(store.viewportChanged).toBe(true);

      store.clearViewportChanged();
      expect(store.viewportChanged).toBe(false);
    });

    it('should hide search area button', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      store.clearViewportChanged();
      expect(store.showSearchAreaButton).toBe(false);
    });
  });

  describe('setEstimatedCount', () => {
    it('should set a numeric count', async () => {
      const store = await freshMapFilterStore();
      store.setEstimatedCount(42);
      expect(store.estimatedCount).toBe(42);
    });

    it('should accept null to clear count', async () => {
      const store = await freshMapFilterStore();
      store.setEstimatedCount(42);
      store.setEstimatedCount(null);
      expect(store.estimatedCount).toBeNull();
    });
  });

  describe('setLoading', () => {
    it('should set loading to true', async () => {
      const store = await freshMapFilterStore();
      store.setLoading(true);
      expect(store.isLoading).toBe(true);
    });

    it('should set loading to false', async () => {
      const store = await freshMapFilterStore();
      store.setLoading(true);
      store.setLoading(false);
      expect(store.isLoading).toBe(false);
    });
  });

  describe('reset', () => {
    it('should restore all state to initial values', async () => {
      const store = await freshMapFilterStore();
      // Mutate everything
      store.setViewport(sampleViewport);
      store.setDrawnShape(sampleDrawnShape);
      store.setSyncViewportWithSearch(true);
      store.setEstimatedCount(100);
      store.setLoading(true);

      store.reset();

      expect(store.viewport).toBeNull();
      expect(store.drawnShape).toBeNull();
      expect(store.syncViewportWithSearch).toBe(false);
      expect(store.showSearchAreaButton).toBe(false);
      expect(store.viewportChanged).toBe(false);
      expect(store.drawingMode).toBe('none');
      expect(store.estimatedCount).toBeNull();
      expect(store.isLoading).toBe(false);
      expect(store.activeBounds).toBeNull();
    });
  });

  describe('boundsContainPoint', () => {
    it('should return true when no active bounds exist', async () => {
      const store = await freshMapFilterStore();
      expect(store.boundsContainPoint(42.0, -70.5)).toBe(true);
    });

    it('should return true for a point inside the bounds', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      // Point inside: lat between 41.0..42.5, lon between -71.5..-70.0
      expect(store.boundsContainPoint(41.5, -70.5)).toBe(true);
    });

    it('should return false for a point outside the bounds', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      // Point outside bounds (lat too high)
      expect(store.boundsContainPoint(43.0, -70.5)).toBe(false);
    });

    it('should return true for a point on the boundary edge', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      expect(store.boundsContainPoint(42.5, -70.0)).toBe(true);
    });
  });

  describe('getBoundsCenter', () => {
    it('should return null when no active bounds exist', async () => {
      const store = await freshMapFilterStore();
      expect(store.getBoundsCenter()).toBeNull();
    });

    it('should return the center of active bounds', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      const center = store.getBoundsCenter();
      expect(center).toEqual({
        lat: (42.5 + 41.0) / 2,   // 41.75
        lon: (-70.0 + -71.5) / 2, // -70.75
      });
    });
  });

  describe('getBoundsAreaSqMi', () => {
    it('should return null when no active bounds exist', async () => {
      const store = await freshMapFilterStore();
      expect(store.getBoundsAreaSqMi()).toBeNull();
    });

    it('should return a positive number for valid bounds', async () => {
      const store = await freshMapFilterStore();
      store.setViewport(sampleViewport);
      const area = store.getBoundsAreaSqMi();
      expect(area).not.toBeNull();
      expect(area!).toBeGreaterThan(0);
    });

    it('should compute approximate area correctly', async () => {
      const store = await freshMapFilterStore();
      const bounds: MapBounds = { north: 1, south: 0, east: 1, west: 0 };
      store.setViewport(bounds);
      const area = store.getBoundsAreaSqMi()!;
      // latMiles = 1 * 69 = 69
      // avgLat = 0.5
      // lonMiles = 1 * 69 * cos(0.5 * pi/180) = ~68.997
      // area = 69 * 68.997 ~= 4760.8
      const latMiles = 69;
      const lonMiles = 69 * Math.cos(0.5 * Math.PI / 180);
      const expectedArea = Math.abs(latMiles * lonMiles);
      expect(area).toBeCloseTo(expectedArea, 1);
    });
  });
});
