import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Hoisted mocks

const { mockGoto, mockAuthStore } = vi.hoisted(() => {
  const mockGoto = vi.fn();

  const mockAuthStore = {
    isAuthenticated: false,
    isReady: true,
    isLoading: false,
    user: null as any,
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    checkAuth: vi.fn()
  };

  return { mockGoto, mockAuthStore };
});

// Module mocks

vi.mock('$app/navigation', () => ({ goto: mockGoto }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/'),
        params: {},
        route: { id: '/' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: mockAuthStore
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

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() }
}));

// Mock pageEntrance action (uses GSAP which is not available in happy-dom)
vi.mock('$lib/actions/pageEntrance', () => ({
  pageEntrance: () => ({ destroy() {} })
}));

// Import component after mocks

let HomePage: typeof import('../../routes/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

async function renderHome() {
  const result = render(HomePage);
  await flushAsync();
  return result;
}

// Test Suite

describe('Home Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/+page.svelte');
    HomePage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.isReady = true;
    mockAuthStore.isLoading = false;
    mockAuthStore.user = null;
  });

  // Hero Section

  describe('Hero Section', () => {
    it('renders the hero heading with "Find Your Perfect" text', async () => {
      await renderHome();

      expect(screen.getByText(/Find Your Perfect/)).toBeInTheDocument();
    });

    it('renders the "Sailboat" highlight text', async () => {
      await renderHome();

      expect(screen.getByText('Sailboat')).toBeInTheDocument();
    });

    it('renders the hero subtitle about AI-powered marketplace', async () => {
      await renderHome();

      expect(screen.getByText(/world's most intelligent sailboat marketplace/i)).toBeInTheDocument();
    });

    it('renders the "Start Searching" CTA button', async () => {
      await renderHome();

      const startBtn = screen.getByText('Start Searching');
      expect(startBtn).toBeInTheDocument();
    });

    it('renders the "Browse Boats" button', async () => {
      await renderHome();

      const browseBtn = screen.getByText('Browse Boats');
      expect(browseBtn).toBeInTheDocument();
    });
  });

  // Navigation

  describe('Navigation', () => {
    it('renders the SailNexus branding', async () => {
      await renderHome();

      expect(screen.getByText('SailNexus')).toBeInTheDocument();
    });

    it('renders Sign In links', async () => {
      await renderHome();

      const signInLinks = screen.getAllByText('Sign In');
      expect(signInLinks.length).toBeGreaterThan(0);
    });

    it('renders Get Started link', async () => {
      await renderHome();

      const getStartedLink = screen.getByText('Get Started');
      expect(getStartedLink).toBeInTheDocument();
    });
  });

  // Feature Cards

  describe('Feature Cards', () => {
    it('renders the "Why SailNexus?" heading', async () => {
      await renderHome();

      expect(screen.getByText('Why SailNexus?')).toBeInTheDocument();
    });

    it('renders the Intelligent Search feature card', async () => {
      await renderHome();

      expect(screen.getByText('Intelligent Search')).toBeInTheDocument();
      expect(screen.getByText(/AI-powered search with filters/)).toBeInTheDocument();
    });

    it('renders the Global Marketplace feature card', async () => {
      await renderHome();

      expect(screen.getByText('Global Marketplace')).toBeInTheDocument();
      expect(screen.getByText(/listings from around the world/)).toBeInTheDocument();
    });

    it('renders the Market Analytics feature card', async () => {
      await renderHome();

      expect(screen.getByText('Market Analytics')).toBeInTheDocument();
      expect(screen.getByText(/price trends, and deal scoring/)).toBeInTheDocument();
    });

    it('renders the Blue Water Ratings feature card', async () => {
      await renderHome();

      expect(screen.getByText('Blue Water Ratings')).toBeInTheDocument();
      expect(screen.getByText(/seaworthiness analysis/)).toBeInTheDocument();
    });

    it('renders all four feature cards', async () => {
      await renderHome();

      const featureTitles = [
        'Intelligent Search',
        'Global Marketplace',
        'Market Analytics',
        'Blue Water Ratings'
      ];

      for (const title of featureTitles) {
        expect(screen.getByText(title)).toBeInTheDocument();
      }
    });
  });

  // Benefits Section

  describe('Benefits Section', () => {
    it('renders the benefits section heading', async () => {
      await renderHome();

      expect(screen.getByText('Everything You Need to Find the Perfect Boat')).toBeInTheDocument();
    });

    it('renders all benefit items', async () => {
      await renderHome();

      const benefits = [
        'Save time with intelligent search filters',
        'Access global boat listings in one place',
        'Get AI-powered market insights and deal analysis',
        'Compare boats side-by-side with detailed analytics',
        'Track price changes and market trends',
        'Expert blue water sailing assessments'
      ];

      for (const benefit of benefits) {
        expect(screen.getByText(benefit)).toBeInTheDocument();
      }
    });

    it('renders the "Ready to Get Started?" call-to-action card', async () => {
      await renderHome();

      expect(screen.getByText('Ready to Get Started?')).toBeInTheDocument();
    });

    it('renders the "Create Free Account" button in benefits section', async () => {
      await renderHome();

      expect(screen.getByText('Create Free Account')).toBeInTheDocument();
    });
  });

  // CTA Section

  describe('CTA Section', () => {
    it('renders the "Start Your Journey Today" heading', async () => {
      await renderHome();

      expect(screen.getByText('Start Your Journey Today')).toBeInTheDocument();
    });

    it('renders the "Get Started Free" button', async () => {
      await renderHome();

      expect(screen.getByText('Get Started Free')).toBeInTheDocument();
    });

    it('renders the dream sailboat description text', async () => {
      await renderHome();

      expect(screen.getByText(/Find your dream sailboat with the world's most advanced boat marketplace/)).toBeInTheDocument();
    });
  });

  // Page Title

  describe('Page Title', () => {
    it('sets the page title in the document head', async () => {
      await renderHome();

      expect(document.title).toBe('Find Your Perfect Sailboat — SailNexus');
    });
  });

  // Authentication Redirect

  describe('Authentication Redirect', () => {
    it('redirects authenticated users to /app', async () => {
      mockAuthStore.isAuthenticated = true;
      await renderHome();

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/app');
      });
    });

    it('does not redirect unauthenticated users', async () => {
      mockAuthStore.isAuthenticated = false;
      await renderHome();

      await flushAsync();
      expect(mockGoto).not.toHaveBeenCalled();
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders correctly when dark class is on document', async () => {
      document.documentElement.classList.add('dark');

      await renderHome();

      expect(screen.getByText(/Find Your Perfect/)).toBeInTheDocument();
      expect(screen.getByText('Sailboat')).toBeInTheDocument();
      expect(screen.getByText('Why SailNexus?')).toBeInTheDocument();
      expect(screen.getByText('SailNexus')).toBeInTheDocument();
      expect(screen.getByText('Start Searching')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders feature cards in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderHome();

      expect(screen.getByText('Intelligent Search')).toBeInTheDocument();
      expect(screen.getByText('Global Marketplace')).toBeInTheDocument();
      expect(screen.getByText('Market Analytics')).toBeInTheDocument();
      expect(screen.getByText('Blue Water Ratings')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders benefits section in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderHome();

      expect(screen.getByText('Everything You Need to Find the Perfect Boat')).toBeInTheDocument();
      expect(screen.getByText('Ready to Get Started?')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });
  });

  // Link Targets

  describe('Link Targets', () => {
    it('Start Searching links to /register', async () => {
      await renderHome();

      const startBtn = screen.getByText('Start Searching').closest('a');
      expect(startBtn?.getAttribute('href')).toBe('/register');
    });

    it('Browse Boats links to /boats', async () => {
      await renderHome();

      const browseBtn = screen.getByText('Browse Boats').closest('a');
      expect(browseBtn?.getAttribute('href')).toBe('/boats');
    });

    it('Get Started links to /register', async () => {
      await renderHome();

      const getStartedLink = screen.getByText('Get Started').closest('a');
      expect(getStartedLink?.getAttribute('href')).toBe('/register');
    });
  });
});
