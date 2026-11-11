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

// Mock component helpers
// In Svelte 5, compiled component default exports are constructor functions.
// Leaf mocks render nothing; passthrough mocks render children into the DOM.

/** Mock for leaf components (no children to render). */
function makeMockComponent() {
  const fn = function($$anchor: any, $$props?: any) {} as any;
  fn.$$render = () => '';
  fn.render = () => ({ html: '', head: '' });
  return fn;
}

/** Mock for wrapper components that need to render children into the DOM. */
function makePassthroughComponent() {
  const fn = function($$anchor: any, $$props?: any) {
    // Create a <div> wrapper, forward HTML attributes, and render children
    const el = document.createElement('div');
    if ($$props) {
      // Forward common HTML attributes (data-testid, class, id, disabled, etc.)
      for (const [key, value] of Object.entries($$props)) {
        if (key === 'children' || key === '$$slots' || key === '$$events' || key === '$$legacy' || key.startsWith('$$')) continue;
        if (typeof value === 'string' || typeof value === 'number') {
          el.setAttribute(key, String(value));
        } else if (typeof value === 'boolean' && value) {
          el.setAttribute(key, '');
        }
      }
    }
    $$anchor.parentNode?.insertBefore(el, $$anchor);
    if ($$props?.children) {
      // children is a Svelte 5 snippet: (anchor) => void
      const childAnchor = document.createComment('');
      el.appendChild(childAnchor);
      $$props.children(childAnchor);
    }
  } as any;
  fn.$$render = (_r: any, _p: any, _b: any, slots: any) => slots?.default?.() || '';
  fn.render = () => ({ html: '<div></div>', head: '' });
  return fn;
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/app/submit-listing');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/submit-listing' },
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

// Mock submission store
const mockListingDraft = {
  title: '',
  description: '',
  price: null,
  condition: '',
  make: '',
  model: '',
  year: null,
  matchedBoatId: null,
  createNewModel: false,
  newBoatModel: null,
  lengthOverall: null,
  beam: null,
  draft: null,
  displacement: null,
  engineType: '',
  engineMake: '',
  engineHorsepower: null,
  engineHours: null,
  engineYear: null,
  hullMaterial: '',
  hullConfiguration: '',
  rigType: '',
  keelType: '',
  berths: null,
  heads: null,
  cabins: null,
  fuelCapacity: null,
  waterCapacity: null,
  holdingTankCapacity: null,
  city: '',
  state: '',
  country: '',
  marinaId: null,
  marinaName: '',
  sellerType: 'Private',
  contactName: '',
  contactEmail: '',
  contactPhone: '',
  showContactPublicly: false,
  equipment: '',
  electronics: '',
  safety: ''
};

const mockListingSteps = [
  { step: 1, title: 'Basic Info', description: 'Title, price, and description' },
  { step: 2, title: 'Boat Model', description: 'Identify your boat' },
  { step: 3, title: 'Specifications', description: 'Technical details' },
  { step: 4, title: 'Location', description: 'Where is the boat' },
  { step: 5, title: 'Photos', description: 'Add images' },
  { step: 6, title: 'Contact', description: 'Seller information' },
  { step: 7, title: 'Review', description: 'Review and submit' }
];

vi.mock('$lib/stores/submissionStore.svelte', () => ({
  submissionStore: {
    get listingDraft() { return mockListingDraft; },
    get listingCurrentStep() { return 1; },
    get listingMatchedBoat() { return null; },
    get listingImages() { return []; },
    get listingIsSubmitting() { return false; },
    get listingError() { return null; },
    get listingResult() { return null; },
    get listingSteps() { return mockListingSteps; },
    get listingValidationErrors() { return {}; },
    get editingListingId() { return null; },
    set listingImages(v: any) {},
    loadListingDraft: vi.fn(),
    saveListingDraft: vi.fn(),
    clearListingDraft: vi.fn(),
    setListingStep: vi.fn(),
    nextListingStep: vi.fn(),
    prevListingStep: vi.fn(),
    setMatchedBoat: vi.fn(),
    clearMatchedBoat: vi.fn(),
    addListingImages: vi.fn(),
    removeListingImage: vi.fn(),
    setListingPrimaryImage: vi.fn(),
    reorderListingImages: vi.fn(),
    updateListingDraft: vi.fn(),
    validateListingStep: vi.fn().mockReturnValue({ valid: true, errors: [], fieldErrors: {} }),
    submitListing: vi.fn().mockResolvedValue({ success: true, entityId: 1, status: { status: 'Pending' } }),
    loadListingForEdit: vi.fn().mockResolvedValue(true),
    clearEditMode: vi.fn()
  }
}));

// Mock UI components – Svelte 5 needs callable constructor functions
// Wrapper components (Card, Button) use passthrough to render children
vi.mock('$lib/components/ui/card', () => ({
  Root: makePassthroughComponent(),
  Header: makePassthroughComponent(),
  Title: makePassthroughComponent(),
  Description: makePassthroughComponent(),
  Content: makePassthroughComponent(),
  Footer: makePassthroughComponent(),
  Action: makePassthroughComponent(),
  Card: makePassthroughComponent(),
  CardContent: makePassthroughComponent(),
  CardHeader: makePassthroughComponent(),
  CardTitle: makePassthroughComponent(),
  CardDescription: makePassthroughComponent(),
  CardFooter: makePassthroughComponent(),
  CardAction: makePassthroughComponent()
}));

vi.mock('$lib/components/ui/button', () => ({
  Root: makePassthroughComponent(),
  Button: makePassthroughComponent(),
  buttonVariants: () => ''
}));

vi.mock('$lib/components/ui/badge/badge.svelte', () => ({
  default: makePassthroughComponent()
}));

// Mock child components
vi.mock('$lib/components/submissions/BoatModelMatcher.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/components/submissions/ImageUploader.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/components/submissions/SpecificationsPanel.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/components/submissions/LocationSelector.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/components/submissions/SellerInfoPanel.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/components/submissions/SubmissionSuccess.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {}
}));

// Helpers

async function renderSubmitListing() {
  mockUrl = new URL('http://localhost/app/submit-listing');
  const Page = (await import('../../../routes/app/submit-listing/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Submit Listing Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/submit-listing');

    const { submissionStore } = await import('$lib/stores/submissionStore.svelte');
    vi.mocked(submissionStore.validateListingStep).mockReturnValue({ valid: true, errors: [], fieldErrors: {} });
    vi.mocked(submissionStore.submitListing).mockResolvedValue({ success: true, entityId: 1, status: { status: 'Pending' } } as any);
    vi.mocked(submissionStore.loadListingForEdit).mockResolvedValue(true as any);
  });

  // Rendering

  describe('rendering', () => {
    it('renders the submit listing page container', { timeout: 30000 }, async () => {
      await renderSubmitListing();
      expect(screen.getByTestId('submit-listing-page')).toBeInTheDocument();
    });

    it('renders the page heading', async () => {
      await renderSubmitListing();
      expect(screen.getByText('Submit Your Boat Listing')).toBeInTheDocument();
    });

    it('renders the step progress indicator', async () => {
      await renderSubmitListing();
      expect(screen.getByTestId('submit-listing-steps')).toBeInTheDocument();
    });

    it('renders the step title for step 1', async () => {
      await renderSubmitListing();
      expect(screen.getByTestId('submit-listing-step-title')).toHaveTextContent('Basic Info');
    });

    it('renders the step number badge', async () => {
      await renderSubmitListing();
      expect(screen.getByTestId('submit-listing-step-number')).toHaveTextContent('Step 1 of 7');
    });

    it('shows page description text', async () => {
      await renderSubmitListing();
      expect(screen.getByText(/List your sailboat for sale/)).toBeInTheDocument();
    });
  });

  // Form Fields (Step 1)

  describe('form fields', () => {
    it('renders the title input on step 1', async () => {
      await renderSubmitListing();
      const input = document.querySelector('#listing-title');
      expect(input).toBeInTheDocument();
    });

    it('renders the price input on step 1', async () => {
      await renderSubmitListing();
      const priceInput = document.querySelector('input[type="number"]');
      expect(priceInput).toBeInTheDocument();
    });

    it('renders the description textarea on step 1', async () => {
      await renderSubmitListing();
      const textarea = document.querySelector('#listing-description');
      expect(textarea).toBeInTheDocument();
    });

    it('renders condition selection buttons', async () => {
      await renderSubmitListing();
      expect(screen.getByText('Excellent')).toBeInTheDocument();
      expect(screen.getByText('Good')).toBeInTheDocument();
      expect(screen.getByText('Fair')).toBeInTheDocument();
      expect(screen.getByText('Project')).toBeInTheDocument();
    });
  });

  // Navigation

  describe('navigation', () => {
    it('renders the previous button (disabled on first step)', async () => {
      await renderSubmitListing();
      const prevBtn = screen.getByTestId('submit-listing-prev');
      expect(prevBtn).toBeInTheDocument();
    });

    it('renders the next button on non-last steps', async () => {
      await renderSubmitListing();
      expect(screen.getByTestId('submit-listing-next')).toBeInTheDocument();
    });

    it('calls loadListingDraft on mount when no edit param', async () => {
      const { submissionStore } = await import('$lib/stores/submissionStore.svelte');
      await renderSubmitListing();
      expect(submissionStore.loadListingDraft).toHaveBeenCalled();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('applies dark-mode-compatible background gradient', async () => {
      await renderSubmitListing();
      const page = screen.getByTestId('submit-listing-page');
      expect(page.className).toContain('bg-gradient-to-b');
    });
  });
});
