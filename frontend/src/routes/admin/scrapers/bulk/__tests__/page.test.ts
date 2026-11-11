import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import BulkScraperPage from '../+page.svelte';
import { scraperStore } from '$lib/stores/scraperStore.svelte';
import { authStore } from '$lib/stores/authStore.svelte';
import { notifications } from '$lib/stores/toastStore.svelte';

// Mock Element.prototype.animate for Svelte fade transitions (not available in happy-dom)
// Must return a proper object with onfinish setter for Svelte's transition system
Element.prototype.animate = function () {
  let _onfinish: (() => void) | null = null;
  const animation = {
    get onfinish() { return _onfinish; },
    set onfinish(fn: (() => void) | null) {
      _onfinish = fn;
      // Auto-invoke onfinish to simulate instant animation completion
      if (fn) queueMicrotask(() => fn());
    },
    cancel: vi.fn(),
    finish: vi.fn(),
    pause: vi.fn(),
    play: vi.fn(),
    reverse: vi.fn(),
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    currentTime: 0,
    playState: 'finished',
    finished: Promise.resolve(),
  };
  return animation as unknown as Animation;
};

// Mock dependencies
const mockGoto = vi.fn();
vi.mock('$app/navigation', () => ({ goto: (...args: unknown[]) => mockGoto(...args) }));
vi.mock('$app/environment', () => ({ browser: true }));
vi.mock('$app/stores', () => ({ page: { subscribe: vi.fn() } }));
vi.mock('$lib/utils/logger', () => ({
  logger: {
    error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn(),
    scoped: () => ({ error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() })
  }
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

const mockLoadScrapers = vi.fn();
const mockBulkOperation = vi.fn();
const mockStartScraper = vi.fn();
const mockStopScraper = vi.fn();
const mockUpdateScraper = vi.fn();
const mockDeleteScraper = vi.fn();
const mockCreateScraper = vi.fn();

vi.mock('$lib/stores/scraperStore.svelte', () => ({
  scraperStore: {
    scrapers: [] as any[],
    loadScrapers: (...args: unknown[]) => mockLoadScrapers(...args),
    bulkOperation: (...args: unknown[]) => mockBulkOperation(...args),
    startScraper: (...args: unknown[]) => mockStartScraper(...args),
    stopScraper: (...args: unknown[]) => mockStopScraper(...args),
    updateScraper: (...args: unknown[]) => mockUpdateScraper(...args),
    deleteScraper: (...args: unknown[]) => mockDeleteScraper(...args),
    createScraper: (...args: unknown[]) => mockCreateScraper(...args),
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    isReady: true,
    user: {
      id: '1',
      email: 'admin@test.com',
      firstName: 'Admin',
      lastName: 'User',
      roles: ['Admin', 'SuperAdmin'],
      preferences: {},
      subscription: { plan: 'enterprise', status: 'active', features: [] },
      stats: { totalSearches: 0, favoriteBoats: 0, priceAlerts: 0, timeOnPlatform: 0, lastActive: '' }
    }
  }
}));

// Helper to create mock scrapers
function makeScraper(overrides: Partial<Record<string, unknown>> = {}) {
  const defaults = {
    id: 1,
    name: 'Test Scraper',
    description: 'A test scraper for unit testing',
    targetUrl: 'https://example.com',
    isActive: true,
    status: 'idle',
    lastRun: null,
    scheduleCron: '0 */6 * * *',
    intervalMinutes: 360,
    successfulRuns: 10,
    failedRuns: 0,
    totalItemsScraped: 500,
    intelligentScrapingEnabled: false,
    dataType: 'listings',
    autoCreateBoatModels: false,
    boatSpecsEnabled: false,
    createdAt: '2025-01-01T00:00:00Z',
    updatedAt: '2025-01-01T00:00:00Z',
    createdBy: 'admin',
    config: {},
    browserConfig: {},
    discoveryConfig: {},
    domainConfig: {},
    extractionConfig: {},
    boatSpecsSchema: null,
  };
  return { ...defaults, ...overrides };
}

function setScrapers(scrapers: ReturnType<typeof makeScraper>[]) {
  (scraperStore as any).scrapers = scrapers;
}

describe('Bulk Scraper Management Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mockLoadScrapers.mockResolvedValue(undefined);
    setScrapers([]);

    // Restore admin user before each test
    (authStore as any).isReady = true;
    (authStore as any).user = {
      id: '1',
      email: 'admin@test.com',
      firstName: 'Admin',
      lastName: 'User',
      roles: ['Admin', 'SuperAdmin'],
      preferences: {},
      subscription: { plan: 'enterprise', status: 'active', features: [] },
      stats: { totalSearches: 0, favoriteBoats: 0, priceAlerts: 0, timeOnPlatform: 0, lastActive: '' }
    };
  });

  // Rendering

  describe('rendering', () => {
    it('shows loading spinner initially', () => {
      // loadScrapers never resolves during this test, so loading stays true
      mockLoadScrapers.mockReturnValue(new Promise(() => {}));
      render(BulkScraperPage);

      // AdminLoading renders a polite aria-live container with the label.
      expect(screen.getByText('Loading scrapers…')).toBeInTheDocument();
    });

    it('renders bulk scraper management heading after load', async () => {
      const scrapers = [makeScraper({ id: 1, name: 'Scraper Alpha' })];
      setScrapers(scrapers);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk scraper management')).toBeInTheDocument();
      });
    });

    it('renders scraper list with data-testid', async () => {
      const scrapers = [
        makeScraper({ id: 1, name: 'Scraper One', status: 'idle' }),
        makeScraper({ id: 2, name: 'Scraper Two', status: 'running' }),
      ];
      setScrapers(scrapers);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByTestId('bulk-scraper-management')).toBeInTheDocument();
      });

      expect(screen.getByText('Scraper One')).toBeInTheDocument();
      expect(screen.getByText('Scraper Two')).toBeInTheDocument();
    });

    it('shows error state when loading fails', async () => {
      mockLoadScrapers.mockRejectedValue(new Error('Network error'));

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Network error')).toBeInTheDocument();
      });
    });

    it('displays the selected count badge', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('0 selected')).toBeInTheDocument();
      });
    });

    it('renders page title in head', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk scraper management')).toBeInTheDocument();
      });
      expect(screen.getByText('Manage multiple scrapers at once')).toBeInTheDocument();
    });
  });

  // Filtering

  describe('filtering', () => {
    it('filters scrapers by search term on name', async () => {
      setScrapers([
        makeScraper({ id: 1, name: 'YachtWorld Scraper', description: 'Scrapes yachts' }),
        makeScraper({ id: 2, name: 'BoatTrader Scraper', description: 'Scrapes boats' }),
      ]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('YachtWorld Scraper')).toBeInTheDocument();
      });

      const searchInput = screen.getByPlaceholderText('Search scrapers...');
      await fireEvent.input(searchInput, { target: { value: 'yacht' } });

      await waitFor(() => {
        expect(screen.getByText('YachtWorld Scraper')).toBeInTheDocument();
        expect(screen.queryByText('BoatTrader Scraper')).not.toBeInTheDocument();
      });
    });

    it('filters scrapers by search term on description', async () => {
      setScrapers([
        makeScraper({ id: 1, name: 'Scraper A', description: 'Handles sailboats' }),
        makeScraper({ id: 2, name: 'Scraper B', description: 'Handles powerboats' }),
      ]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Scraper A')).toBeInTheDocument();
      });

      const searchInput = screen.getByPlaceholderText('Search scrapers...');
      await fireEvent.input(searchInput, { target: { value: 'sailboats' } });

      await waitFor(() => {
        expect(screen.getByText('Scraper A')).toBeInTheDocument();
        expect(screen.queryByText('Scraper B')).not.toBeInTheDocument();
      });
    });

    it('shows empty state when no scrapers match filters', async () => {
      setScrapers([
        makeScraper({ id: 1, name: 'Scraper A' }),
      ]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Scraper A')).toBeInTheDocument();
      });

      const searchInput = screen.getByPlaceholderText('Search scrapers...');
      await fireEvent.input(searchInput, { target: { value: 'nonexistent' } });

      await waitFor(() => {
        expect(screen.getByText('No scrapers match your filters')).toBeInTheDocument();
      });
    });

    it('displays scraper count in card header', async () => {
      setScrapers([
        makeScraper({ id: 1, name: 'S1' }),
        makeScraper({ id: 2, name: 'S2' }),
        makeScraper({ id: 3, name: 'S3' }),
      ]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Scrapers (3)')).toBeInTheDocument();
      });
    });

    it('shows search label text', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Search')).toBeInTheDocument();
      });
    });
  });

  // Selection

  describe('selection', () => {
    it('shows Select All button', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
    });

    it('toggles Select All button text to Deselect All when all selected', async () => {
      setScrapers([
        makeScraper({ id: 1, name: 'S1' }),
        makeScraper({ id: 2, name: 'S2' }),
      ]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Select All'));

      await waitFor(() => {
        expect(screen.getByText('Deselect All')).toBeInTheDocument();
        expect(screen.getByText('2 selected')).toBeInTheDocument();
      });
    });

    it('deselects all scrapers when clicking Deselect All', async () => {
      setScrapers([
        makeScraper({ id: 1, name: 'S1' }),
        makeScraper({ id: 2, name: 'S2' }),
      ]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });

      // Select all
      await fireEvent.click(screen.getByText('Select All'));
      await waitFor(() => {
        expect(screen.getByText('Deselect All')).toBeInTheDocument();
      });

      // Deselect all
      await fireEvent.click(screen.getByText('Deselect All'));
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
        expect(screen.getByText('0 selected')).toBeInTheDocument();
      });
    });
  });

  // Bulk Actions

  describe('bulk actions', () => {
    it('shows bulk actions section when scrapers are selected', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Select All'));

      await waitFor(() => {
        expect(screen.getByText('Start All')).toBeInTheDocument();
        expect(screen.getByText('Stop All')).toBeInTheDocument();
        expect(screen.getByText('Restart All')).toBeInTheDocument();
        expect(screen.getByText('Enable All')).toBeInTheDocument();
        expect(screen.getByText('Disable All')).toBeInTheDocument();
      });
    });

    it('shows confirmation panel when a bulk action is selected', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));

      await waitFor(() => {
        expect(screen.getByText('Start All')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Start All'));

      await waitFor(() => {
        expect(screen.getByTestId('bulk-action-confirm')).toBeInTheDocument();
        expect(screen.getByText('Confirm Bulk Action')).toBeInTheDocument();
        expect(screen.getByText('Execute')).toBeInTheDocument();
      });
    });

    it('executes bulk start operation via bulkOperation', async () => {
      setScrapers([
        makeScraper({ id: 1, name: 'S1' }),
        makeScraper({ id: 2, name: 'S2' }),
      ]);
      mockBulkOperation.mockResolvedValue({
        success: true,
        message: 'OK',
        affectedCount: 2,
        failedCount: 0,
        details: [],
      });

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));
      await waitFor(() => {
        expect(screen.getByText('Start All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Start All'));
      await waitFor(() => {
        expect(screen.getByText('Execute')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Execute'));

      await waitFor(() => {
        expect(mockBulkOperation).toHaveBeenCalledWith([1, 2], 'start');
      });
    });

    it('executes bulk stop operation', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1', status: 'running' })]);
      mockBulkOperation.mockResolvedValue({
        success: true,
        message: 'OK',
        affectedCount: 1,
        failedCount: 0,
        details: [],
      });

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));
      await waitFor(() => {
        expect(screen.getByText('Stop All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Stop All'));
      await waitFor(() => {
        expect(screen.getByText('Execute')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Execute'));

      await waitFor(() => {
        expect(mockBulkOperation).toHaveBeenCalledWith([1], 'stop');
      });
    });

    it('cancels bulk action when Cancel is clicked', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));
      await waitFor(() => {
        expect(screen.getByText('Start All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Start All'));

      await waitFor(() => {
        expect(screen.getByTestId('bulk-action-confirm')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Cancel'));

      await waitFor(() => {
        expect(screen.queryByTestId('bulk-action-confirm')).not.toBeInTheDocument();
      });
    });

    it('shows Delete All button only for SuperAdmin', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));

      await waitFor(() => {
        expect(screen.getByText('Delete All')).toBeInTheDocument();
      });
    });

    it('hides Delete All button for non-SuperAdmin users', async () => {
      (authStore as any).user = {
        ...((authStore as any).user),
        roles: ['Admin'],
      };
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));

      await waitFor(() => {
        expect(screen.getByText('Start All')).toBeInTheDocument();
        expect(screen.queryByText('Delete All')).not.toBeInTheDocument();
      });
    });

    it('shows success notification after successful bulk operation', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);
      mockBulkOperation.mockResolvedValue({
        success: true,
        message: 'OK',
        affectedCount: 1,
        failedCount: 0,
        details: [],
      });

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));
      await waitFor(() => {
        expect(screen.getByText('Start All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Start All'));
      await waitFor(() => {
        expect(screen.getByText('Execute')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Execute'));

      await waitFor(() => {
        expect(notifications.add).toHaveBeenCalledWith(
          expect.objectContaining({ type: 'success', title: 'Bulk Operation' })
        );
      });
    });

    it('shows warning notification when some operations fail', async () => {
      setScrapers([
        makeScraper({ id: 1, name: 'S1' }),
        makeScraper({ id: 2, name: 'S2' }),
      ]);
      mockBulkOperation.mockResolvedValue({
        success: true,
        message: 'Partial',
        affectedCount: 2,
        failedCount: 1,
        details: [{ scraperId: 2, success: false, message: 'Failed' }],
      });

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));
      await waitFor(() => {
        expect(screen.getByText('Enable All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Enable All'));
      await waitFor(() => {
        expect(screen.getByText('Execute')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Execute'));

      await waitFor(() => {
        expect(notifications.add).toHaveBeenCalledWith(
          expect.objectContaining({ type: 'warning', title: 'Bulk Operation' })
        );
      });
    });

    it('shows Duplicate button in bulk actions', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Select All')).toBeInTheDocument();
      });
      await fireEvent.click(screen.getByText('Select All'));

      await waitFor(() => {
        expect(screen.getByText('Duplicate')).toBeInTheDocument();
      });
    });
  });

  // Tabs

  describe('tab navigation', () => {
    it('renders all four tab triggers by data-value attribute', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk Actions')).toBeInTheDocument();
      });

      // Use data-value attribute to find specific tab triggers to avoid ambiguity
      const manageTrigger = document.querySelector('[data-value="manage"]');
      const exportTrigger = document.querySelector('[data-value="export"]');
      const importTrigger = document.querySelector('[data-value="import"]');
      const resultsTrigger = document.querySelector('[data-value="results"]');

      expect(manageTrigger).toBeTruthy();
      expect(exportTrigger).toBeTruthy();
      expect(importTrigger).toBeTruthy();
      expect(resultsTrigger).toBeTruthy();
    });

    it('shows results empty state when no operations performed', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk Actions')).toBeInTheDocument();
      });

      // Click on Results tab
      await fireEvent.click(screen.getByText('Results'));

      await waitFor(() => {
        expect(screen.getByText('No operations performed yet')).toBeInTheDocument();
      });
    });

    it('shows Operation Results heading in results tab', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk Actions')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Results'));

      await waitFor(() => {
        expect(screen.getByText('Operation Results')).toBeInTheDocument();
      });
    });
  });

  // Import/Export

  describe('export', () => {
    it('shows no scrapers selected alert in export tab', async () => {
      setScrapers([makeScraper({ id: 1, name: 'S1' })]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk Actions')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Export'));

      await waitFor(() => {
        expect(screen.getByText(/No scrapers selected/)).toBeInTheDocument();
      });
    });

    it('shows Export Scrapers heading in export tab', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk Actions')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Export'));

      await waitFor(() => {
        expect(screen.getByText('Export Scrapers')).toBeInTheDocument();
      });
    });
  });

  describe('import', () => {
    it('shows import textarea via data-value tab click', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk Actions')).toBeInTheDocument();
      });

      // Use data-value attribute to find the import tab trigger specifically
      const importTab = document.querySelector('[data-value="import"]') as HTMLElement;
      await fireEvent.click(importTab);

      await waitFor(() => {
        expect(screen.getByPlaceholderText('Paste JSON configuration here...')).toBeInTheDocument();
      });
    });

    it('shows Import Scrapers heading and JSON Configuration label', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk Actions')).toBeInTheDocument();
      });

      const importTab = document.querySelector('[data-value="import"]') as HTMLElement;
      await fireEvent.click(importTab);

      await waitFor(() => {
        expect(screen.getByText('Import Scrapers')).toBeInTheDocument();
        expect(screen.getByText('JSON Configuration')).toBeInTheDocument();
      });
    });
  });

  // Edge Cases

  describe('edge cases', () => {
    it('redirects non-admin users to /admin/scrapers', async () => {
      (authStore as any).user = {
        ...((authStore as any).user),
        roles: ['User'],
      };

      render(BulkScraperPage);

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/admin/scrapers');
      });
    });

    it('does not redirect admin users', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk scraper management')).toBeInTheDocument();
      });

      expect(mockGoto).not.toHaveBeenCalledWith('/admin/scrapers');
    });

    it('handles null user gracefully', async () => {
      (authStore as any).user = null;

      render(BulkScraperPage);

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/admin/scrapers');
      });
    });

    it('handles scrapers being a non-array gracefully', async () => {
      (scraperStore as any).scrapers = null;

      render(BulkScraperPage);
      await waitFor(() => {
        expect(screen.getByText('Bulk scraper management')).toBeInTheDocument();
      });

      // safeScrapers should return [] for non-array
      expect(screen.getByText('Scrapers (0)')).toBeInTheDocument();
    });

    it('calls loadScrapers on mount for admin users', async () => {
      setScrapers([]);

      render(BulkScraperPage);

      await waitFor(() => {
        expect(mockLoadScrapers).toHaveBeenCalled();
      });
    });

    it('shows New scraper button', async () => {
      setScrapers([]);

      render(BulkScraperPage);
      await waitFor(() => {
        // The button label was shortened to "New" with a Plus icon — visible
        // on sm+ screens, with screen-reader name "New".
        expect(screen.getByRole('button', { name: 'New' })).toBeInTheDocument();
      });
    });
  });
});
