import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom (used by Svelte transitions).
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {},
      finish() {},
      pause() {},
      play() {},
      reverse() {},
      onfinish: null,
      finished: Promise.resolve(),
      currentTime: 0,
      playState: 'finished'
    };
  };
}

/** Flush all pending microtasks (resolved promises). */
function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Test Data

const mockSummary = {
  totalListings: 5,
  approvedListings: 3,
  pendingListings: 2,
  totalBoatModels: 2,
  approvedBoatModels: 1,
  pendingBoatModels: 1,
  isVerifiedSubmitter: false,
  approvalsUntilTrusted: 3
};

const mockListings = [
  {
    id: 1,
    title: '2020 Beneteau Oceanis 40',
    make: 'Beneteau',
    model: 'Oceanis 40',
    year: 2020,
    price: 200000,
    city: 'Annapolis',
    state: 'MD',
    mainImageUrl: 'https://example.com/boat1.jpg',
    submissionStatus: 'Approved'
  },
  {
    id: 2,
    title: '2018 Catalina 380',
    make: 'Catalina',
    model: '380',
    year: 2018,
    price: 150000,
    city: 'San Diego',
    state: 'CA',
    mainImageUrl: null,
    submissionStatus: 'Pending'
  }
];

const mockModels = [
  {
    id: 10,
    make: 'Hunter',
    model: '33',
    yearIntroduced: 2005,
    yearDiscontinued: null,
    lengthOverall: 33,
    designer: 'Glenn Henderson',
    riggingTypeDetailed: 'Sloop',
    submissionStatus: 'Approved'
  }
];

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn(), replaceState: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/app/my-submissions');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/my-submissions' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

// Mock cn utility
vi.mock('$lib/utils', () => ({
  cn: (...args: any[]) => args.filter(Boolean).join(' ')
}));

// Mock apiService
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getSubmissionSummary: vi.fn().mockResolvedValue({ success: true, data: mockSummary }),
    getMyListings: vi.fn().mockResolvedValue({
      success: true,
      data: { items: mockListings, totalPages: 1 }
    }),
    getMyBoatModels: vi.fn().mockResolvedValue({
      success: true,
      data: { items: mockModels, totalPages: 1 }
    }),
    deleteMyListing: vi.fn().mockResolvedValue({ success: true }),
    deleteMyBoatModel: vi.fn().mockResolvedValue({ success: true })
  }
}));

// Card, Button, Badge, Tabs, AlertDialog UI components render natively in happy-dom

// Helpers

async function renderMySubmissions() {
  mockUrl = new URL('http://localhost/app/my-submissions');
  const Page = (await import('../../../routes/app/my-submissions/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('My Submissions Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/my-submissions');

    const { apiService } = await import('$lib/services/apiService');
    vi.mocked(apiService.getSubmissionSummary).mockResolvedValue({ success: true, data: mockSummary } as any);
    vi.mocked(apiService.getMyListings).mockResolvedValue({
      success: true,
      data: { items: mockListings, totalPages: 1 }
    } as any);
    vi.mocked(apiService.getMyBoatModels).mockResolvedValue({
      success: true,
      data: { items: mockModels, totalPages: 1 }
    } as any);
    vi.mocked(apiService.deleteMyListing).mockResolvedValue({ success: true } as any);
    vi.mocked(apiService.deleteMyBoatModel).mockResolvedValue({ success: true } as any);
  });

  // Rendering

  describe('rendering', () => {
    it('renders the page heading', { timeout: 30000 }, async () => {
      await renderMySubmissions();
      expect(screen.getByText('My Submissions')).toBeInTheDocument();
    });

    it('renders the page description', async () => {
      await renderMySubmissions();
      expect(screen.getByText(/Manage your boat listings/)).toBeInTheDocument();
    });

    it('renders the add boat model button', async () => {
      await renderMySubmissions();
      expect(screen.getByText('Add Boat Model')).toBeInTheDocument();
    });

    it('renders the list a boat button', async () => {
      await renderMySubmissions();
      expect(screen.getByText('List a Boat')).toBeInTheDocument();
    });
  });

  // Data Loading

  describe('data loading', () => {
    it('calls getSubmissionSummary on mount', async () => {
      const { apiService } = await import('$lib/services/apiService');
      await renderMySubmissions();
      expect(apiService.getSubmissionSummary).toHaveBeenCalled();
    });

    it('calls getMyListings on mount', async () => {
      const { apiService } = await import('$lib/services/apiService');
      await renderMySubmissions();
      expect(apiService.getMyListings).toHaveBeenCalledWith(1, 10);
    });

    it('calls getMyBoatModels on mount', async () => {
      const { apiService } = await import('$lib/services/apiService');
      await renderMySubmissions();
      expect(apiService.getMyBoatModels).toHaveBeenCalledWith(1, 10);
    });
  });

  // Summary Cards

  describe('summary cards', () => {
    it('renders the total listings count', async () => {
      await renderMySubmissions();
      expect(screen.getByText('5')).toBeInTheDocument();
      expect(screen.getByText('Total Listings')).toBeInTheDocument();
    });

    it('renders the approved count', async () => {
      await renderMySubmissions();
      // "Approved" appears in both summary card label and listing status badges
      const approvedElements = screen.getAllByText('Approved');
      expect(approvedElements.length).toBeGreaterThanOrEqual(1);
      // Verify the count 3 is somewhere in the document
      const countElements = screen.getAllByText('3');
      expect(countElements.length).toBeGreaterThanOrEqual(1);
    });

    it('renders the boat models count', async () => {
      await renderMySubmissions();
      // Multiple "2" elements may exist; check label exists
      const boatModelsLabels = screen.getAllByText('Boat Models');
      expect(boatModelsLabels.length).toBeGreaterThanOrEqual(1);
      const countElements = screen.getAllByText('2');
      expect(countElements.length).toBeGreaterThanOrEqual(1);
    });
  });

  // Submission List

  describe('submission list', () => {
    it('renders listing titles', async () => {
      await renderMySubmissions();
      // Title text may appear in multiple elements (h3 title + img alt, etc.)
      const titleElements = screen.getAllByText('2020 Beneteau Oceanis 40');
      expect(titleElements.length).toBeGreaterThanOrEqual(1);
      const titleElements2 = screen.getAllByText('2018 Catalina 380');
      expect(titleElements2.length).toBeGreaterThanOrEqual(1);
    });

    it('shows empty state when no listings exist', async () => {
      const { apiService } = await import('$lib/services/apiService');
      vi.mocked(apiService.getMyListings).mockResolvedValueOnce({
        success: true,
        data: { items: [], totalPages: 1 }
      } as any);

      await renderMySubmissions();
      expect(screen.getByText('No Listings Yet')).toBeInTheDocument();
    });
  });

  // Tabs

  describe('tabs', () => {
    it('renders listings tab', async () => {
      await renderMySubmissions();
      expect(screen.getByText('Listings')).toBeInTheDocument();
    });

    it('renders boat models tab', async () => {
      await renderMySubmissions();
      // Look for "Boat Models" tab text (there's also a summary card with same text)
      const elements = screen.getAllByText('Boat Models');
      expect(elements.length).toBeGreaterThanOrEqual(1);
    });
  });

  // Trust Status

  describe('trust status', () => {
    it('shows trusted submitter info when not verified', async () => {
      await renderMySubmissions();
      expect(screen.getByText('Become a Trusted Submitter')).toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('uses dark mode compatible gradient background', async () => {
      await renderMySubmissions();
      const container = document.querySelector('.bg-gradient-to-b');
      expect(container).toBeInTheDocument();
    });
  });
});
